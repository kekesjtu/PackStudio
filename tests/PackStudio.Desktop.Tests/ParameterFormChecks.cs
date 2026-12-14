using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Newtonsoft.Json.Linq;
using PackStudio.Core;
using PackStudio.Desktop;

namespace PackStudio.Desktop.Tests;

static class ParameterFormChecks
{
    public static void Run(MainWindow window, Workspace workspace, ListBox steps, StackPanel panel)
    {
        steps.SelectedValue = "modeling";
        window.UpdateLayout();
        var grid = Descendants<CheckBox>(panel).Single(b => b.Content?.ToString() == "局部网格");
        var density = Descendants<ComboBox>(panel).Single(b => BindingOperations.GetBindingExpression(b, Selector.SelectedValueProperty)?.ParentBinding.Source is ParameterField { Key: "grid.density" });
        bool original = grid.IsChecked == true;
        var originalDensity = density.SelectedValue;
        grid.IsChecked = false;
        window.UpdateLayout();
        if (workspace.Document.Values["grid.enabled"].Flag() || !Descendants<ComboBox>(panel).Contains(density) ||
            !density.IsEnabled || !Equals(originalDensity, density.SelectedValue))
            throw new Exception("grid density must remain visible, editable and retain its value");
        grid.IsChecked = true;
        window.UpdateLayout();
        if (!workspace.Document.Values["grid.enabled"].Flag() || !Descendants<ComboBox>(panel).Contains(density))
            throw new Exception("field visibility binding did not restore grid settings");
        grid.IsChecked = original;
        var form = new ParameterForm(workspace);
        var power = form.Fields.Single(f => f.Key == "die.power");
        string savedPower = power.TextValue;
        power.TextValue = "1.";
        int unrelatedNotifications = 0, densityChanges = 0;
        power.PropertyChanged += (_, _) => unrelatedNotifications++;
        form.Fields.Single(f => f.Key == "grid.density").PropertyChanged += (_, e) => { if (e.PropertyName == nameof(ParameterField.Visible)) densityChanges++; };
        var enabled = form.Fields.Single(f => f.Key == "grid.enabled");
        enabled.BooleanValue = !original;
        if (unrelatedNotifications != 0 || densityChanges != 0 || power.TextValue != "1.")
            throw new Exception("field dependency propagation touched unrelated input");
        enabled.BooleanValue = original;
        power.TextValue = savedPower;
        if (workspace.Document.TemplateId is "cbga_fc" or "pbga_fc")
        {
            CheckSlugCoverSwitch(form);
            CheckCoverOptions(workspace.Document.TemplateId, steps, panel);
            if (workspace.Document.TemplateId == "pbga_fc")
                foreach (string region in new[] { "upper", "lower" })
                {
                    var active = form.Fields.Single(f => f.Key == region + ".enabled");
                    bool initial = active.BooleanValue;
                    active.BooleanValue = true;
                    CheckSwitch(form, region + ".filled", region + ".plating", false);
                    active.BooleanValue = initial;
                }
        }
        if (form.Fields.Any(f => f.Key == "bga.ball_map_enabled"))
        {
            CheckSwitch(form, "bga.center_solder_enabled", "bga.center_staggered", true);
            CheckBgaLayout(window, workspace, steps, panel);
        }
    }

    static void CheckSwitch(ParameterForm form, string parent, string child, bool visibleWhen)
    {
        var toggle = form.Fields.Single(f => f.Key == parent);
        var field = form.Fields.Single(f => f.Key == child);
        bool original = toggle.BooleanValue;
        toggle.BooleanValue = !visibleWhen;
        if (field.Visible) throw new Exception(child + " remained visible");
        toggle.BooleanValue = visibleWhen;
        if (!field.Visible) throw new Exception(child + " was not restored");
        toggle.BooleanValue = original;
    }

    static void CheckCoverOptions(string family, ListBox steps, StackPanel panel)
    {
        steps.SelectedValue = "top_cover";
        ParameterField Field(string key) => panel.Children.OfType<FrameworkElement>()
            .Select(e => e.DataContext).OfType<ParameterField>().First(f => f.Key == key);
        bool Visible(string key) => panel.Children.OfType<FrameworkElement>().Any(e => e.Visibility == Visibility.Visible &&
            e.DataContext is ParameterField field && field.Key == key);
        var cover = Field("cover.type");
        var original = cover.Value!.DeepClone();
        foreach (var (type, toggle, child) in new[] { ("lid", "stiffener.enabled", "lid.base_thickness"), ("encapsulant", "cover.flush", "cover.thickness") })
        {
            cover.ChoiceValue = new JValue(type);
            var parent = Field(toggle);
            bool initial = parent.BooleanValue;
            parent.BooleanValue = true;
            if (Visible(child)) throw new Exception(child + " still visible");
            parent.BooleanValue = false;
            if (!Visible(child)) throw new Exception(child + " still hidden");
            parent.BooleanValue = initial;
        }
        cover.ChoiceValue = new JValue("plate");
        const string mold = "$material:group-plate-mold", adhesive = "$material:group-plate-adhesive";
        void CheckOrder(params string[] keys)
        {
            var rows = panel.Children.OfType<FrameworkElement>().Where(e => e.Visibility == Visibility.Visible)
                .Select(e => e.DataContext).OfType<ParameterField>().Select(f => f.Key).Distinct().ToList();
            if (!rows.TakeLast(keys.Length).SequenceEqual(keys))
                throw new Exception(family + " plate fields out of order: " + string.Join(", ", rows));
        }
        if (family == "cbga_fc")
        {
            if (Visible("plate.underfill_mold") || Visible("plate.adhesive_enabled") || Visible(mold) || Visible(adhesive))
                throw new Exception("FC CBGA exposes FC PBGA plate options");
            CheckOrder("$material:group-plate", "plate.die_attach", "$material:group-plate-die-attach");
        }
        else
        {
            var fill = Field("plate.underfill_mold");
            var glue = Field("plate.adhesive_enabled");
            if (!fill.Visible || Visible(mold) || glue.Visible || Visible(adhesive)) throw new Exception("unexpected plate defaults");
            fill.ChoiceValue = new JValue("yes");
            if (!Visible(mold) || !glue.Visible || Visible(adhesive)) throw new Exception("incorrect plate mold options");
            glue.BooleanValue = true;
            if (!Visible(adhesive)) throw new Exception("missing plate adhesive material");
            CheckOrder("$material:group-plate", "plate.die_attach", "$material:group-plate-die-attach",
                "plate.underfill_mold", mold, "plate.adhesive_enabled", adhesive);
            fill.ChoiceValue = new JValue("no");
            if (Visible(mold) || glue.Visible || Visible(adhesive)) throw new Exception("plate children still visible");
            glue.BooleanValue = false;
        }
        cover.ChoiceValue = original;
    }

    static void CheckBgaLayout(MainWindow window, Workspace workspace, ListBox steps, StackPanel panel)
    {
        steps.SelectedValue = "modeling";
        window.UpdateLayout();
        var representation = (ParameterField)Descendants<ComboBox>(panel).Single(box => box.DataContext is ParameterField { Key: "bga.representation" }).DataContext;
        var originalRepresentation = representation.Value!.DeepClone();
        var equivalent = representation.Options.FirstOrDefault(option => option["value"].Text() != "discrete")?["value"] ?? new JValue("discrete");
        steps.SelectedValue = "solder_balls";
        window.UpdateLayout();
        var mapToggle = Descendants<CheckBox>(panel).Single(box => box.DataContext is ParameterField { Key: "bga.ball_map_enabled" });
        bool originalMapEnabled = mapToggle.IsChecked == true;
        mapToggle.IsChecked = false;
        var edit = Descendants<Button>(panel).Single(button => button.DataContext is ParameterField { Key: "bga.ball_map" });
        var mapField = (ParameterField)edit.DataContext;
        var originalMap = mapField.Value!.DeepClone();
        window.UpdateLayout();
        if (edit.IsEnabled || Descendants<DataGrid>(panel).Any()) throw new Exception("Ball Map must start with a disabled edit button and no inline grid");
        representation.ChoiceValue = equivalent;
        mapToggle.IsChecked = true;
        window.UpdateLayout();
        if (!edit.IsEnabled || representation.Value.Text() != "discrete" || representation.Enabled ||
            equivalent.Text() != "discrete" && !workspace.Status.Contains("discrete"))
            throw new Exception("enabling Ball Map did not enable its editor, switch representation and notify the user");
        representation.ChoiceValue = equivalent;
        if (representation.Value.Text() != "discrete" || string.IsNullOrEmpty(((ParameterField)mapToggle.DataContext).Notice))
            throw new Exception("active Ball Map allowed equivalent modeling or lost its persistent notice");
        if (workspace.Document.TemplateId == "pbga_fc") NewPackageChecks.Capture(window, "bga-ball-map-enabled.png");
        BallMapChecks.Run(edit, workspace);
        mapToggle.IsChecked = false;
        mapToggle.IsChecked = true;
        if (mapField.Value![0]!["id"].Text() != "A1") throw new Exception("Ball Map toggle discarded coordinates");
        mapToggle.IsChecked = false;
        mapField.Set(originalMap);

        steps.SelectedValue = "solder_removal";
        window.UpdateLayout();
        var center = Descendants<CheckBox>(panel).Single(box => box.DataContext is ParameterField { Key: "bga.solder_removal_enabled" });
        var explicitToggle = Descendants<CheckBox>(panel).Single(box => box.DataContext is ParameterField { Key: "bga.omitted_cells" });
        var explicitField = (ParameterField)explicitToggle.DataContext;
        bool originalCenter = center.IsChecked == true, originalEnabled = explicitField.MatrixEnabled;
        center.IsChecked = false;
        if (panel.Children.OfType<FrameworkElement>().Any(row => row.IsVisible &&
            row.DataContext is ParameterField { Key: "bga.populated_rows" or "bga.populated_columns" }))
            throw new Exception("center removal is off but peripheral counts are visible");
        explicitToggle.IsChecked = false;
        representation.ChoiceValue = equivalent;
        var originalCells = explicitField.Value!.DeepClone();
        explicitToggle.IsChecked = true;
        window.UpdateLayout();
        if (center.IsChecked != false || representation.Value.Text() != "discrete" || representation.Enabled || explicitField.Notice.Length == 0 ||
            equivalent.Text() != "discrete" && !workspace.Status.Contains("discrete"))
            throw new Exception("explicit removal did not independently switch representation and notify the user");
        if (workspace.Document.TemplateId == "pbga_fc") NewPackageChecks.Capture(window, "bga-explicit-discrete.png");
        long revision = workspace.Revision;
        explicitToggle.IsChecked = false;
        if (workspace.Revision != revision + 1 || !JToken.DeepEquals(originalCells, explicitField.Value) ||
            workspace.Document.Values["bga.explicit_removal_enabled"].Flag() || !representation.Enabled)
            throw new Exception("disabling explicit removal did not persist its state, preserve selection and unlock representation");
        explicitToggle.IsChecked = true;
        mapToggle.IsChecked = true;
        explicitToggle.IsChecked = false;
        if (representation.Enabled) throw new Exception("representation unlocked while Ball Map was still active");
        mapToggle.IsChecked = false;
        if (!representation.Enabled) throw new Exception("representation remained locked after both features were disabled");
        explicitToggle.IsChecked = originalEnabled;
        center.IsChecked = originalCenter;
        mapToggle.IsChecked = originalMapEnabled;
        representation.ChoiceValue = originalRepresentation;
        var imported = workspace.Document.Clone();
        imported.Values["bga.explicit_removal_enabled"] = true;
        imported.Values["bga.representation"] = equivalent.DeepClone();
        var importedWorkspace = new Workspace();
        importedWorkspace.Load(imported);
        var importedForm = new ParameterForm(importedWorkspace);
        if (importedWorkspace.Document.Values["bga.representation"].Text() != "discrete" ||
            importedForm.Fields.Single(field => field.Key == "bga.representation").Enabled)
            throw new Exception("opening enabled explicit removal did not normalize and lock its representation");
        if (equivalent.Text() != "discrete" && !importedWorkspace.Status.Contains("discrete"))
            throw new Exception("opening conflicting BGA settings silently changed representation");
        Console.WriteLine("PASS " + workspace.Document.TemplateId + " BGA enable switches, discrete lock and persistent notice");
    }

    static void CheckSlugCoverSwitch(ParameterForm form)
    {
        var cover = form.Fields.Single(f => f.Key == "cover.type");
        var slug = form.Fields.Single(f => f.Key == "slug.enabled");
        var length = form.Fields.Single(f => f.Key == "slug.length");
        var originalCover = cover.Value!.DeepClone();
        var originalLength = length.Value?.DeepClone() ?? JValue.CreateNull();
        bool originalSlug = slug.BooleanValue;
        var box = Descendants<CheckBox>(FieldView.Create(slug)).Single();

        cover.ChoiceValue = new JValue("encapsulant");
        box.IsChecked = true;
        length.Set(new JValue(3.5));
        cover.ChoiceValue = new JValue("lid");
        if (box.IsChecked != false || box.IsEnabled || slug.BooleanValue || length.Visible)
            throw new Exception("leaving encapsulant did not clear and disable the slug checkbox");

        cover.ChoiceValue = new JValue("encapsulant");
        if (box.IsChecked != false || !box.IsEnabled || length.Visible)
            throw new Exception("returning to encapsulant did not leave the slug off and available");
        box.IsChecked = true;
        if (!length.Visible || length.Value.Number() != 3.5)
            throw new Exception("re-enabling slug did not restore its edited parameters");

        cover.ChoiceValue = originalCover;
        slug.BooleanValue = originalSlug;
        length.Set(originalLength);
    }

    public static async Task ValidationAsync(MainWindow window, Workspace workspace)
    {
        var steps = (ListBox)window.FindName("StepList");
        var fields = (StackPanel)window.FindName("FieldsPanel");
        steps.SelectedValue = "die";
        var length = fields.Children.OfType<FrameworkElement>().Select(row => row.DataContext)
            .OfType<ParameterField>().Single(f => f.Key == "die.length");
        string original = length.TextValue;
        length.TextValue = "-1";
        steps.SelectedValue = "summary";
        if (length.HasError || workspace.CanExport) throw new Exception("editing validated input or allowed stale export");
        var openInPta = (Fluent.Button)window.FindName("PtaButton");
        if (!openInPta.IsEnabled || !ReferenceEquals(openInPta.Command, window.SendToPtaCommand))
            throw new Exception("PTA button must accept a model with pending parameter changes");
        await window.SendToPtaCommand.ExecuteAsync(null);
        var issue = workspace.Issues.FirstOrDefault(i => i.Severity == IssueSeverity.Error && i.ParameterPaths.Contains("die.length"));
        if (issue == null || workspace.Model != null || workspace.CanExport || !length.HasError)
            throw new Exception("invalid input did not produce a structured blocking field issue");
        var issues = (ListBox)((IssuePanel)window.FindName("Diagnostics")).FindName("IssuesList");
        if (!issues.IsHitTestVisible) throw new Exception("issue list cannot receive clicks");
        window.UpdateLayout();
        if (issues.Visibility != Visibility.Visible) throw new Exception("errors did not expand the issue list");
        issues.SelectedValue = issue;
        if (steps.SelectedValue?.ToString() != length.Step || length.TextValue != "-1")
            throw new Exception("issue navigation changed input or did not locate its parameter step");
        steps.SelectedValue = "summary";
        issues.ScrollIntoView(issues.SelectedItem);
        window.UpdateLayout();
        var row = (ListBoxItem)issues.ItemContainerGenerator.ContainerFromItem(issues.SelectedItem);
        var message = Descendants<TextBlock>(row).First();
        void ClickIssue() => message.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            { RoutedEvent = Mouse.PreviewMouseDownEvent });
        ClickIssue();
        window.UpdateLayout();
        if (!Equals(steps.SelectedValue, length.Step) || !Equals(issues.SelectedValue, issue))
            throw new Exception("重复点击相同错误后没有返回对应参数栏目");
        var editor = Descendants<TextBox>(fields).Single(box => box.DataContext == length);
        editor.Select(1, 0);
        ClickIssue();
        if (editor.SelectedText != "-1")
            throw new Exception($"重复点击相同错误后没有重新选中参数值，输入为「{editor.Text}」，选中「{editor.SelectedText}」");
        length.TextValue = original;
        await workspace.GenerateAsync();
        if (!workspace.CanExport) throw new Exception("corrected input did not restore export");
        var overlap = workspace.Issues.FirstOrDefault(i => i.EntityIds.Count == 2);
        if (overlap != null)
        {
            issues.SelectedValue = overlap;
            if (!workspace.Selected.SetEquals(overlap.EntityIds) || overlap.EntityIds.Any(workspace.Hidden.Contains))
                throw new Exception("geometry issue did not highlight its affected pair");
            workspace.ClearSelection();
        }
        Console.WriteLine("PASS validation stages, issue navigation, geometry selection and export gating");
    }

    static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is UIElement { Visibility: not Visibility.Visible }) yield break;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is UIElement { Visibility: not Visibility.Visible }) continue;
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }
}
