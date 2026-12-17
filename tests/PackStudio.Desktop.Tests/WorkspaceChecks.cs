using System.IO;
using System.Reflection;
using System.Xml.Linq;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using HelixToolkit.Wpf;
using PackStudio.Desktop;
using PackStudio.Core;

namespace PackStudio.Desktop.Tests;

static class WorkspaceChecks
{
    static T Find<T>(MainWindow window, string name) where T : FrameworkElement => (T)window.FindName(name);
    static void Require(bool success, string message)
    {
        if (!success) throw new Exception(message);
    }

    public static void CheckMinimumSize(MainWindow window, Workspace workspace)
    {
        var size = new Size(window.Width, window.Height);
        try
        {
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            workspace.Select("pbga_fc");
            var steps = Find<ListBox>(window, "StepList");
            var grid = Find<Grid>(window, "WorkspaceGrid");
            steps.SelectedValue = "solder_removal";
            window.UpdateLayout();
            var fields = Find<StackPanel>(window, "FieldsPanel");
            var scroll = Find<ScrollViewer>(window, "FieldScroller");
            var bottom = scroll.TranslatePoint(new Point(0, scroll.ActualHeight), grid).Y;
            Require(bottom <= grid.ActualHeight + 1, $"wizard extends below workspace: {bottom} > {grid.ActualHeight}");
            scroll.ScrollToBottom();
            window.UpdateLayout();
            Require(fields.TranslatePoint(new Point(0, fields.ActualHeight), scroll).Y <= scroll.ActualHeight + 1,
                "last parameter is inaccessible at minimum height");
            steps.SelectedValue = "solder_balls";
            window.UpdateLayout();
            Require(scroll.VerticalOffset == 0, "changing steps retained the previous scroll position");
            NewPackageChecks.Capture(window, "workspace-minimum.png");
        }
        finally
        {
            window.Width = size.Width;
            window.Height = size.Height;
            window.UpdateLayout();
        }
    }

    public static async Task CheckExportAsync(MainWindow window, Workspace workspace)
    {
        workspace.Select("bare_die");
        await workspace.GenerateAsync();
        var button = Find<FrameworkElement>(window, "ExportButton");
        var directory = Directory.CreateDirectory(Program.OutputDirectory);
        string path = Path.Combine(directory.FullName, Guid.NewGuid() + ".packstudio.xml");
        try
        {
            try
            {
                await workspace.ExportAsync(Path.Combine(path, "model.xml"), pta: false);
                throw new Exception("export to a missing directory succeeded");
            }
            catch (DirectoryNotFoundException) { }
            Require(workspace.CanExport && !workspace.IsExporting && button.IsEnabled, "failed export disabled retry");
            int count = workspace.Model!.Blocks.Count;
            var writing = workspace.ExportAsync(path, pta: false);
            Require(writing.IsCompleted || workspace.IsExporting && !button.IsEnabled, "duplicate export remains enabled");
            workspace.Select("qfn");
            string status = workspace.Status;
            await writing;
            Require(XDocument.Load(path).Descendants("block").Count() == count, "export did not keep the chosen model");
            Require(!workspace.IsExporting && !button.IsEnabled && workspace.Status == status, "old export changed the new project");
            Console.WriteLine("PASS background XML export, retry and project isolation");
        }
        finally { File.Delete(path); }
    }

    public static async Task DiagnosticsAsync(MainWindow window, Workspace workspace)
    {
        var panel = Find<IssuePanel>(window, "Diagnostics");
        var toggle = (Button)panel.FindName("IssuesToggle");
        var list = (ListBox)panel.FindName("IssuesList");
        var surface = (Grid)panel.FindName("Surface");
        workspace.Select("bare_die");
        await workspace.GenerateAsync();
        Require(workspace.CanExport && panel.Visibility == Visibility.Collapsed, "empty issue panel is visible");
        workspace.Select("qfn");
        await workspace.GenerateAsync();
        window.UpdateLayout();
        Find<HelixViewport3D>(window, "Viewport").ZoomExtents(0);
        Require(surface.HorizontalAlignment == HorizontalAlignment.Right && panel.VerticalAlignment == VerticalAlignment.Top,
            "diagnostics must stay at top right");
        Require(panel.IsVisible && !list.IsVisible && AutomationProperties.GetName(toggle) == $"重叠 {workspace.Issues.Count}",
            "overlaps must start collapsed and must not count twice");
        NewPackageChecks.Capture(window, "warnings-collapsed.png");
        toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.UpdateLayout();
        Require(list.IsVisible && list.IsHitTestVisible && list.Items.Count == workspace.Issues.Count, "overlap list did not expand");
        list.SelectedIndex = 0;
        Require(workspace.Selected.SetEquals(workspace.Issues[0].EntityIds), "overlap did not select its blocks");
        var names = Descendants(list).OfType<TextBlock>().Select(t => t.Text).ToHashSet();
        Require(workspace.Model!.Blocks.Where(b => workspace.Selected.Contains(b.Id)).All(b => names.Contains(b.Name)),
            "overlap pair is missing a block name");
        NewPackageChecks.Capture(window, "warnings-expanded.png");
        list.ScrollIntoView(list.Items[^1]);
        window.UpdateLayout();
        Require(list.ItemContainerGenerator.ContainerFromIndex(list.Items.Count - 1) != null, "last overlap is unreachable");
        toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(!list.IsVisible, "overlap list did not collapse");

        var steps = Find<ListBox>(window, "StepList");
        var fields = Find<StackPanel>(window, "FieldsPanel");
        void Edit(string key, string value)
        {
            steps.SelectedValue = workspace.Template.DisplayFields.Single(f => f["key"].Text() == key)["step"].Text();
            fields.Children.OfType<Grid>().Select(r => r.DataContext).OfType<ParameterField>()
                .Single(f => f.Key == key).TextValue = value;
        }
        Edit("pad.length", "5");
        Edit("pad.exposed_length", "5");
        Require(!panel.IsVisible, "stale issues were not cleared");
        await workspace.GenerateAsync();
        Require(workspace.CanExport && AutomationProperties.GetName(toggle).StartsWith("警告 1，重叠 "), "warning and overlap counts");
        toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        NewPackageChecks.Capture(window, "warnings-mixed.png");
        Require(list.ItemContainerGenerator.ContainerFromIndex(0) is ListBoxItem { IsVisible: true },
            "fresh warnings were hidden below the previous scroll position");
        Edit("leads.thickness", "0.1");
        Edit("encapsulant.thickness", "0.25");
        await workspace.GenerateAsync();
        Require(list.IsVisible && !workspace.CanExport && AutomationProperties.GetName(toggle) == "错误 2，警告 1", "error grouping and auto expand");
        list.SelectedIndex = 0;
        Require(list.SelectedValue is ValidationIssue { Severity: IssueSeverity.Error }, "an error should come first");
        NewPackageChecks.Capture(window, "warnings-errors.png");
        double width = window.Width;
        window.Width = window.MinWidth;
        window.UpdateLayout();
        Require(surface.ActualWidth <= panel.ActualWidth + 1, "diagnostics wider than the model viewport");
        NewPackageChecks.Capture(window, "warnings-narrow.png");
        window.Width = width;
        CheckLinkedParameters(window, workspace, list);
        await CheckLinkedCellsAsync(window, workspace, list);
        workspace.Select("pbga_fc");
        workspace.Document.Values["upper.enabled"] = true;
        workspace.Document.Values["upper.thickness"] = 0.1;
        workspace.Document.MaterialAssignments["group-upper"] = "";
        await workspace.GenerateAsync();
        list.SelectedIndex = 0;
        window.UpdateLayout();
        Require(Find<ListBox>(window, "StepList").SelectedValue?.ToString() == "upper_built_up",
            "material issue did not locate the build-up step");
        workspace.Select("qfn");
        await workspace.GenerateAsync();
        Console.WriteLine("PASS diagnostics counts, overlay layout, linked parameter navigation and export");
    }

    internal static void ClickSelectedIssue(MainWindow window, ListBox list)
    {
        list.ScrollIntoView(list.SelectedItem);
        window.UpdateLayout();
        var row = (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem);
        Descendants(row).OfType<TextBlock>().First().RaiseEvent(
            new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            { RoutedEvent = Mouse.PreviewMouseDownEvent });
        window.UpdateLayout();
    }

    static void CheckLinkedParameters(MainWindow window, Workspace workspace, ListBox list)
    {
        var steps = Find<ListBox>(window, "StepList");
        var fields = Find<StackPanel>(window, "FieldsPanel");
        var highlight = window.FindResource("RelatedParameterBrush");
        void CheckHighlights(string[] sections, params string[] keys)
        {
            var marked = steps.Items.Cast<WizardStep>().Where(s => s.IsIssueRelated).Select(s => s.Key);
            var rows = fields.Children.OfType<Grid>().Where(r => r.Background == highlight);
            Require(marked.ToHashSet().SetEquals(sections), "关联栏目标记与当前问题不符");
            Require(rows.Select(r => ((ParameterField)r.DataContext).Key).ToHashSet().SetEquals(keys), "关联参数未同时高亮或残留其他问题的高亮");
        }
        TextBox CheckFocus(string key)
        {
            window.UpdateLayout();
            var editor = Descendants(fields).OfType<TextBox>().Single(t => t.DataContext is ParameterField f && f.Key == key);
            Require(FocusManager.GetFocusedElement(FocusManager.GetFocusScope(editor)) == editor, $"输入焦点没有移到 {key}");
            Require(editor.Text.Length > 0 && editor.SelectedText == editor.Text, $"没有定位并全选 {key}");
            editor.Select(0, 0);
            return editor;
        }

        var leads = workspace.Issues.Single(i => i.Code == "input.qfn.lead_height");
        var stack = workspace.Issues.Single(i => i.Code == "input.encapsulant.stack");
        list.SelectedValue = leads;
        CheckFocus("leads.exposed_thickness");
        CheckHighlights(["lead_solder_interconnect"], "leads.exposed_thickness", "leads.thickness");
        list.SelectedValue = stack;
        CheckFocus("leads.thickness");
        string[] sections = ["lead_solder_interconnect", "die", "overall_package"];
        CheckHighlights(sections, "leads.thickness");
        ClickSelectedIssue(window, list);
        CheckHighlights(sections, "die.attach", "die.thickness");
        NewPackageChecks.Capture(window, "linked-parameters.png");
        CheckFocus("die.attach");
        ClickSelectedIssue(window, list);
        CheckFocus("die.thickness");
        CheckHighlights(sections, "die.attach", "die.thickness");
        ClickSelectedIssue(window, list);
        CheckFocus("encapsulant.thickness");
        CheckHighlights(sections, "encapsulant.thickness");
        ClickSelectedIssue(window, list);
        CheckFocus("leads.thickness");
        list.SelectedValue = leads;
        CheckFocus("leads.exposed_thickness");
        list.SelectedValue = stack;
        CheckFocus("leads.thickness").Text = "0.2";
        CheckHighlights([]);
    }

    static async Task CheckLinkedCellsAsync(MainWindow window, Workspace workspace, ListBox list)
    {
        workspace.Select("pbga_wb");
        var values = workspace.Document.Values;
        values["metal.layers"]![0]!["thickness"] = values["substrate.thickness"]!.DeepClone();
        await workspace.GenerateAsync();
        list.SelectedValue = workspace.Issues.Single(i => i.Code == "input.layer.surfaces");
        window.UpdateLayout();
        var fields = Find<StackPanel>(window, "FieldsPanel");
        var grid = Descendants(fields).OfType<DataGrid>().Single();
        var highlight = window.FindResource("RelatedParameterBrush");
        var cells = Descendants(grid).OfType<DataGridCell>().Where(c => c.Background == highlight);
        Require(cells.Where(c => c.Column.SortMemberPath == "thickness").Select(c => c.DataContext).ToHashSet()
            .SetEquals([grid.Items[0], grid.Items[^1]]), "表面金属层厚度单元格未同时高亮");
        Require(grid.SelectedIndex == 0 && grid.CurrentColumn.SortMemberPath == "thickness", "未定位到首行厚度");
        var bottom = grid.Items[^1];
        grid.Items.SortDescriptions.Add(new("thickness", System.ComponentModel.ListSortDirection.Ascending));
        ClickSelectedIssue(window, list);
        Require(grid.CurrentCell.Item == bottom && grid.CurrentColumn.SortMemberPath == "thickness", "排序后未定位到底层厚度");
        ClickSelectedIssue(window, list);
        Require(Equals(Find<ListBox>(window, "StepList").SelectedValue, "package_substrate"), "未从层表跳转到基板栏目");
    }

    public static void Run(MainWindow window, Workspace workspace)
    {
        var viewport = Find<HelixViewport3D>(window, "Viewport");
        Require(viewport.RotateGesture.MouseAction == MouseAction.LeftClick && viewport.RotateGesture.Modifiers == ModifierKeys.None,
            "left drag must rotate without modifiers");
        Require(viewport.PanGesture.MouseAction == MouseAction.RightClick && viewport.PanGesture.Modifiers == ModifierKeys.None,
            "right drag must pan without modifiers");
        Require(!viewport.IsInertiaEnabled, "viewport rotation must stop with the pointer");
        Require(viewport.IsZoomEnabled && viewport.ShowCoordinateSystem && !viewport.ShowViewCube &&
            viewport.CoordinateSystemHorizontalPosition == HorizontalAlignment.Right &&
            viewport.CoordinateSystemVerticalPosition == VerticalAlignment.Bottom, "viewport controls and orientation");

        Require(Find<StatusBar>(window, "OperationStatusBar").Items.Count == 1, "units legend remains");

        var grid = Find<Grid>(window, "WorkspaceGrid");
        foreach (string name in new[] { "LeftColumnSplitter", "RightColumnSplitter" })
        {
            var splitter = Find<GridSplitter>(window, name);
            var savedWidths = grid.ColumnDefinitions.Select(c => c.Width).ToArray();
            int left = Grid.GetColumn(splitter) - 1, right = left + 2;
            double beforeLeft = grid.ColumnDefinitions[left].ActualWidth;
            double beforeRight = grid.ColumnDefinitions[right].ActualWidth;
            splitter.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            splitter.RaiseEvent(new DragDeltaEventArgs(24, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            window.UpdateLayout();
            Require(Math.Abs(grid.ColumnDefinitions[left].ActualWidth - beforeLeft - 24) < 1 &&
                Math.Abs(grid.ColumnDefinitions[right].ActualWidth - beforeRight + 24) < 1,
                name + " did not resize both adjacent regions before drag completed");
            NewPackageChecks.Capture(window, name + "-during-drag.png");
            splitter.RaiseEvent(new DragCompletedEventArgs(24, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            for (int i = 0; i < savedWidths.Length; i++) grid.ColumnDefinitions[i].Width = savedWidths[i];
            window.UpdateLayout();
        }

        // A moved pointer must preserve selection even when released over another block.
        string selectedId = workspace.Model!.Blocks[0].Id;
        workspace.Selected.Add(selectedId);
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var presenter = (ModelPresenter)typeof(MainWindow).GetField("models", flags)!.GetValue(window)!;
        var current = Mouse.GetPosition(viewport.Viewport);
        typeof(ModelPresenter).GetField("pointerOrigin", flags)!.SetValue(presenter, new Point(current.X - 100, current.Y));
        typeof(ModelPresenter).GetField("pointerDragged", flags)!.SetValue(presenter, false);
        typeof(ModelPresenter).GetMethod("Viewport_PointerUp", flags)!.Invoke(presenter,
            [viewport, new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)]);
        Require(workspace.Selected.SetEquals([selectedId]), "rotate release changed model selection");
        workspace.Selected.Clear();

        CheckTree(Find<TreeView>(window, "ModelTree"));
        CheckMaterials(workspace);
        CheckFieldLayout(window, workspace);
        NewPackageChecks.Capture(window, "workspace-interactions.png");
        Console.WriteLine("PASS gestures, rotate selection, live splitters, warning overlay and tree rows");
    }

    static void CheckMaterials(Workspace workspace)
    {
        var window = new MaterialWindow(workspace) { ShowInTaskbar = false, ShowActivated = false, Opacity = 0 };
        window.Show();
        try
        {
            var tree = Descendants(window).OfType<TreeView>().Single();
            foreach (TreeViewItem category in tree.Items) category.IsExpanded = true;
            window.UpdateLayout();
            CheckTree(tree);
            foreach (TreeViewItem category in tree.Items)
                foreach (TreeViewItem item in category.Items)
                {
                    var material = (Material)item.Tag;
                    var row = (TreeRow)item.Header;
                    bool marked = row.Children.OfType<TextBlock>().Any(t => t.Text == "物性待核实");
                    Require(marked == (material.Density == 1 || material.SpecificHeat == 1), "material quality label mismatch");
                }
            var first = (TreeViewItem)((TreeViewItem)tree.Items[0]).Items[0];
            first.IsSelected = true;
            Require(tree.SelectedItem == first, "material selection broken");
            window.UpdateLayout();
            NewPackageChecks.Capture(window, "material-tree-spacing.png");
        }
        finally { window.Close(); }
    }

    static void CheckFieldLayout(MainWindow window, Workspace workspace)
    {
        var steps = Find<ListBox>(window, "StepList");
        steps.SelectedValue = "die";
        window.UpdateLayout();
        var fields = Find<StackPanel>(window, "FieldsPanel");
        var rows = fields.Children.OfType<Grid>().ToList();
        var materialRow = rows.First(row => row.Children.OfType<ComboBox>().Any());
        var numberRow = rows.First(row => row.Children.OfType<StackPanel>().Any(panel => panel.Children.OfType<Border>().Any()));
        var material = materialRow.Children.OfType<ComboBox>().Single();
        var numeric = numberRow.Children.OfType<StackPanel>().Single().Children.OfType<Border>().First();
        Require(Math.Abs(material.ActualWidth - numeric.ActualWidth) < 0.5, "numeric and material widths differ");
        foreach (var combo in rows.SelectMany(row => row.Children.OfType<ComboBox>()).Where(box => box.ItemTemplate != null))
            foreach (var item in combo.Items)
            {
                var materialProperty = item.GetType().GetProperty("Material");
                if (materialProperty?.GetValue(item) is not Material value) continue;
                bool marked = (bool)item.GetType().GetProperty("NeedsReview")!.GetValue(item)!;
                Require(marked == (value.Density == 1 || value.SpecificHeat == 1), "material choice quality mismatch");
            }
    }

    static void CheckTree(TreeView tree)
    {
        tree.UpdateLayout();
        var rows = Descendants(tree).OfType<TreeViewItem>().Where(i => i.IsVisible).ToList();
        Require(rows.Count > 1, "tree rows were not generated");
        foreach (var row in rows)
        {
            var background = (Border)row.Template.FindName("RowBackground", row);
            Require(Math.Abs(background.ActualHeight - 28) < 0.1, "inconsistent tree row height");
            Require(row.Header is TreeRow, "tree row lost structured header");
        }
        var root = (TreeViewItem)tree.Items[0];
        var group = root is ModelRootItem ? (TreeViewItem)root.Items[0] : root;
        bool expanded = group.IsExpanded;
        group.IsExpanded = false;
        tree.UpdateLayout();
        Require(group.ActualHeight == 28, "collapsed group still has excess spacing");
        group.IsExpanded = expanded;
        tree.UpdateLayout();
    }

    public static void CheckModelRoot(MainWindow window)
    {
        var tree = Find<TreeView>(window, "ModelTree");
        var root = (TreeViewItem)tree.Items[0];
        root.IsExpanded = false;
        tree.UpdateLayout();
        Require(root.IsExpanded, "model root collapsed");
        Require(!Descendants(root).OfType<ToggleButton>().Any(button =>
            ReferenceEquals(button.TemplatedParent, root)), "root still has an expander");
        var peer = FrameworkElementAutomationPeer.CreatePeerForElement(root)!;
        var expansion = (IExpandCollapseProvider)peer.GetPattern(PatternInterface.ExpandCollapse);
        expansion.Collapse();
        Require(expansion.ExpandCollapseState == ExpandCollapseState.Expanded, "automation collapsed model root");
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var presenter = (ModelPresenter)typeof(MainWindow).GetField("models", flags)!.GetValue(window)!;
        var expand = typeof(ModelPresenter).GetMethod("ExpandTree")!;
        expand.Invoke(presenter, [false]);
        Require(root.IsExpanded && root.Items.Cast<TreeViewItem>().All(group => !group.IsExpanded),
            "collapse all must preserve root and collapse subgroups");
        expand.Invoke(presenter, [true]);
        tree.UpdateLayout();
        Require(root.IsExpanded && root.Items.Cast<TreeViewItem>().All(group => group.IsExpanded), "expand all failed");
    }

    internal static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var item in Descendants(child)) yield return item;
        }
    }
}
