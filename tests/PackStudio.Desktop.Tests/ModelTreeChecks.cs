using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using AvalonDock.Layout;
using HelixToolkit.Wpf;
using Newtonsoft.Json.Linq;
using PackStudio.Core;
using static PackStudio.Desktop.Tests.PreviewGeometryChecks;
using PackStudio.Desktop;

namespace PackStudio.Desktop.Tests;

static class ModelTreeChecks
{
    static void Require(bool success, string message)
    {
        if (!success) throw new Exception(message);
    }

    static void Click(TreeViewItem item)
    {
        item.UpdateLayout();
        var header = (FrameworkElement)item.Header;
        header.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            { RoutedEvent = Mouse.PreviewMouseDownEvent });
        item.UpdateLayout();
    }

    static IEnumerable<TreeViewItem> Items(TreeViewItem parent)
    {
        yield return parent;
        foreach (var item in WorkspaceChecks.Descendants(parent).OfType<TreeViewItem>())
            if (item.Tag is ModelNode) yield return item;
    }

    static string Id(TreeViewItem item) => ((ModelNode)item.Tag).Id;

    static async Task CheckSolderHighlightAsync(MainWindow window, Workspace workspace)
    {
        workspace.Select("pbga_fc", "PBGAFC_49_6X6mm");
        await workspace.GenerateAsync();
        Require(workspace.CanExport, workspace.Status);
        var tree = (TreeView)window.FindName("ModelTree");
        var view = (HelixViewport3D)window.FindName("Viewport");
        var previous = view.Camera;
        view.Camera = new PerspectiveCamera(new(5, 17, 5), new(-5, -17, -4), new(0, 0, 1), 40);
        view.ZoomExtents(0);
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ContextIdle);

        var solder = Items((TreeViewItem)tree.Items[0]).Single(item => item.Tag is ModelNode { Block.StructureType: "solder_ball" });
        var block = ((ModelNode)solder.Tag).Block!;
        var original = Surfaces(view).Select(surface => surface.Material).ToArray();
        Click(solder);
        Require(workspace.Selected.SetEquals([block.Id]), "tree selected a different block");
        var image = NewPackageChecks.Capture(window, "model-solder-highlight.png");

        // 检查受光面的实际显示颜色，避免材质的画刷是蓝色、渲染结果却发白。
        var face = new Point3D(block.Origin.X + block.Size.X / 2, block.Origin.Y + block.Size.Y,
            block.Origin.Z + block.Size.Z / 2);
        var projected = view.Viewport.GetTotalTransform().Transform(face);
        var content = (FrameworkElement)window.Content;
        var point = view.Viewport.TranslatePoint(new Point(projected.X, projected.Y), content);
        point.Offset(content.Margin.Left, content.Margin.Top);
        var pixel = new byte[4];
        image.CopyPixels(new Int32Rect((int)point.X, (int)point.Y, 1, 1), pixel, 4, 0);
        Require(pixel[0] > pixel[2] + 60 && pixel[1] > pixel[2],
            $"selected solder must render blue, got RGB({pixel[2]}, {pixel[1]}, {pixel[0]})");

        Click(solder);
        Require(Surfaces(view).Select(surface => surface.Material).SequenceEqual(original),
            "deselecting the solder did not restore the original materials");
        view.Camera = previous;
    }

    static async Task CheckDisplayModes(MainWindow window, Workspace workspace)
    {
        var doc = workspace.Catalog.Create(workspace.Catalog.Load("pbga_fc"), "PBGAFC_49_6X6mm");
        var v = doc.Values;
        v["bga.representation"] = "discrete";
        v["bga.ball_map_enabled"] = true;
        v["bga.ball_map"] = new JArray(
            new JObject { ["id"] = "A1", ["x"] = -1.6, ["y"] = 1.2 },
            new JObject { ["id"] = "C3", ["x"] = 0, ["y"] = 0 },
            new JObject { ["id"] = "E5", ["x"] = 1.6, ["y"] = -1.2 });
        workspace.Load(doc);
        await workspace.GenerateAsync();
        Require(workspace.CanExport, workspace.Status);
        var view = (HelixViewport3D)window.FindName("Viewport");
        var camera = view.Camera;
        var model = workspace.Model!;
        long revision = workspace.Revision;
        var tree = (TreeView)window.FindName("ModelTree");
        var menu = (Fluent.DropDownButton)window.FindName("DisplayModeButton");
        var options = menu.Items.Cast<Fluent.MenuItem>().ToList();
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var presenter = (ModelPresenter)typeof(MainWindow).GetField("models", flags)!.GetValue(window)!;
        var pick = typeof(ModelPresenter).GetMethod("SelectViewportBlock", flags)!;
        async Task Mode(ModelDisplayMode mode)
        {
            var item = options.Single(i => Equals(i.Tag, mode));
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, item));
            await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ContextIdle);
            Require(workspace.DisplayMode == mode && options.Single(i => i.IsChecked) == item &&
                workspace.CanExport && workspace.Revision == revision && ReferenceEquals(workspace.Model, model), "显示模式改变了模型或菜单未同步");
        }
        view.Camera = new PerspectiveCamera(new(6.4, -10.4, -8.1), new(-6.4, 10.4, 9), new(0, 0, 1), 40);
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ContextIdle);
        var group = ((TreeViewItem)tree.Items[0]).Items.Cast<TreeViewItem>().Single(i => Id(i) == "group-solder-ball");
        Require(group.Items.Cast<ModelNode>().Select(n => n.Name).SequenceEqual(["A1", "C3", "E5"]), "模型树没有显示焊球 ID");
        var ball = (ModelNode)group.Items[2];
        var cameraPosition = view.Camera.Position;
        await Mode(ModelDisplayMode.Wireframe);
        Require(Outlined(view) == model.Blocks.Count && Surfaces(view).All(s => s.Material == null && s.BackMaterial == null),
            "线框应显示全部棱线并隐藏填充面");
        var b = ball.Block!;
        var edge = view.Viewport.GetTotalTransform().Transform(new Point3D(b.Origin.X + b.Size.X / 2, b.Origin.Y, b.Origin.Z));
        pick.Invoke(presenter, [new Point(edge.X, edge.Y)]);
        Require(workspace.Selected.SetEquals([ball.Id]), "线框点击未命中第三个坐标表焊球");
        NewPackageChecks.Capture(window, "wireframe.png");
        var hidden = ((ModelNode)group.Items[0]).Id;
        workspace.ChangeVisibility([hidden], false);
        await Mode(ModelDisplayMode.Solid);
        Require(Outlined(view) == 0 && Surfaces(view).All(s => s.Material != null) && Count(view) == model.Blocks.Count - 1,
            "实体模式仍有边线或恢复了隐藏块");
        NewPackageChecks.Capture(window, "solid.png");
        await Mode(ModelDisplayMode.SolidWithEdges);
        Require(Outlined(view) == model.Blocks.Count - 1 && workspace.Selected.SetEquals([ball.Id]) &&
            workspace.Hidden.SetEquals([hidden]) && view.Camera.Position == cameraPosition, "切换显示模式丢失边线、选择、显隐或视角");
        NewPackageChecks.Capture(window, "solid-edges.png");
        workspace.ShowAllCommand.Execute(null);
        await Mode(ModelDisplayMode.Automatic);
        PreviewGeometryChecks.Check(view, model);
        view.Camera = camera;
        Console.WriteLine("PASS four display modes, named ball picking, camera and visibility preservation");
    }

    public static async Task PreviewAsync(MainWindow window, Workspace workspace)
    {
        WorkspaceChecks.CheckMinimumSize(window, workspace);
        await CheckSolderHighlightAsync(window, workspace);
        await CheckDisplayModes(window, workspace);
        workspace.Select("chip_array");
        var hint = (TextBlock)window.FindName("ViewportHint");
        var scale = (Border)window.FindName("ViewportScaleOverlay");
        var tab = (LayoutDocument)window.FindName("ModelDocument");
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
        Require(hint.Text.Contains("生成模型") && !scale.IsVisible, "empty viewport has a scale or lacks instructions");
        var values = workspace.Document.Values;
        values["bga.center_solder_enabled"] = true;
        values["bga.center_solder_rows"] = values["bga.center_solder_columns"] = 1;
        values["bga.center_staggered"] = false;
        await workspace.GenerateAsync();
        Require(workspace.CanExport, workspace.Status);
        window.UpdateLayout();
        var tree = (TreeView)window.FindName("ModelTree");
        var viewport = (HelixViewport3D)window.FindName("Viewport");
        var inspector = (TextBlock)window.FindName("Inspector");
        var root = (TreeViewItem)tree.Items[0];
        var balls = root.Items.Cast<TreeViewItem>().Single(i => Id(i) == "group-solder-ball");
        var center = balls.Items.OfType<TreeViewItem>().Single(i => Id(i) == "group-center-solder-ball");
        var child = (ModelNode)center.Items[0];
        var scroll = WorkspaceChecks.Descendants(tree).OfType<ScrollViewer>().First();
        async Task<TreeViewItem> ShowChild()
        {
            scroll.ScrollToEnd();
            await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ContextIdle);
            return center.ItemContainerGenerator.ContainerFromIndex(0) as TreeViewItem
                ?? throw new Exception("central ball not realized after scrolling");
        }
        var leaf = await ShowChild();
        var group = (ModelNode)balls.Tag;
        var all = workspace.Model!.Blocks.Where(b => b.StructureType == "solder_ball").ToList();
        Require(all.Count > 1 && group.Blocks.SequenceEqual(all), "parent must include the central array in the original block order");
        var boxes = Surfaces(viewport).Select(b => b.Geometry).ToArray();
        int total = workspace.Model.Blocks.Count;
        var fills = Surfaces(viewport).Select(b => b.Material).ToArray();
        Click(leaf);
        var marked = Surfaces(viewport).Where(b => !fills.Contains(b.Material)).ToArray();
        Require(marked.Length == 1 && ((MeshGeometry3D)marked[0].Geometry).Positions.Count == 24 &&
            Count(viewport) == total, "selecting a single block should change just its fill");
        balls.IsExpanded = false;
        window.UpdateLayout();
        Require(workspace.Selected.SetEquals([child.Id]), "collapsing a parent lost the selected descendant");
        balls.IsExpanded = true;
        leaf = await ShowChild();
        Require(TreeRow.GetIsHighlighted(leaf), "expanding a parent lost the selected descendant");
        var header = leaf.Header;
        Click(balls);
        Require(inspector.Text.Contains($"矩形块数：{all.Count}") && Surfaces(viewport).Select(b => b.Material).SequenceEqual(fills),
            "inspecting the parent must include its descendants and restore the block colors");
        workspace.ChangeVisibility(group.Blocks.Select(b => b.Id), false);
        Require(workspace.Hidden.Contains(Id(leaf)) && inspector.Text.Contains("可见块数：0") &&
            Count(viewport) == total - all.Count, "hiding a group left a descendant visible");
        workspace.ChangeVisibility(group.Blocks.Select(b => b.Id), true);
        Require(ItemsControl.ContainerFromElement(null, (TreeRow)leaf.Header) == leaf,
            "the shared context menu cannot resolve a nested tree row");
        workspace.ChangeVisibility([Id(leaf)], true, only: true);
        Require(Count(viewport) == 1 && workspace.Hidden.Count == total - 1 &&
            !workspace.Hidden.Contains(Id(leaf)) && ((TreeRow)leaf.Header).Opacity == 1,
            "isolation must preserve only the clicked block");
        workspace.ChangeVisibility(all.Select(b => b.Id), true);
        Require(Count(viewport) == all.Count && inspector.Text.Contains($"可见块数：{all.Count}"),
            "restoring a group after isolation changed other groups");
        workspace.ShowAllCommand.Execute(null);
        workspace.MaterialColors = true;
        Require(Surfaces(viewport).All(b => b.Material is DiffuseMaterial { IsFrozen: true } && b.BackMaterial == b.Material),
            "material view must update both faces");
        workspace.MaterialColors = false;
        Require(Surfaces(viewport).Select(b => b.Geometry).SequenceEqual(boxes) &&
            leaf.Header == header, "interaction rebuilt tree rows or 3D geometry");
        scroll.ScrollToTop();
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ContextIdle);
        WorkspaceChecks.CheckModelRoot(window);
        Run(window, workspace);
        workspace.HideAllCommand.Execute(null);
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
        Require(!scale.IsVisible && hint.Text.Contains("显示全部"), "empty view does not explain how to restore hidden blocks");
        workspace.ShowAllCommand.Execute(null);
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
        Require(scale.IsVisible && hint.Text.Length == 0 && Surfaces(viewport).Select(b => b.Geometry).SequenceEqual(boxes),
            "showing all lost the scale, original order or geometry");
        await ViewportScaleChecks.Run(window);
        workspace.Rename("edited");
        Require(!workspace.CanExport && tab.Title.Contains("待重新生成"), "old preview is not identified after editing");
        workspace.SelectNode(child);
        workspace.ChangeVisibility([child.Id], false);
        var pending = workspace.GenerateAsync();
        workspace.Select("bare_die");
        string status = workspace.Status;
        await pending;
        Require(workspace.Status == status && !workspace.IsCurrent && !workspace.IsBusy && workspace.Result == null &&
            tab.Title == "三维模型", "a previous generation updated the new workspace");
        Require(workspace.Hidden.Count == 0 && workspace.Selected.Count == 0 && workspace.RangeAnchor == null &&
            workspace.InspectedGroup == null && tree.Items.Count == 0 && viewport.Children.Count == 1,
            "opening a project retained the previous preview state");
        Console.WriteLine("PASS preview hierarchy, recursive visibility, selection and geometry reuse");
    }

    public static void Run(MainWindow window, Workspace workspace)
    {
        var tree = (TreeView)window.FindName("ModelTree");
        var inspector = (TextBlock)window.FindName("Inspector");
        var root = (TreeViewItem)tree.Items[0];
        var group = (TreeViewItem)root.Items[0];
        tree.UpdateLayout();
        List<TreeViewItem> Leaves() => Items(root).Where(item => item.Tag is ModelNode { Block: not null }).Take(2).ToList();
        var leaves = Leaves();
        var leaf = leaves[0];
        Click(leaf);
        Require(workspace.Selected.SetEquals([Id(leaf)]) && leaf.IsSelected && TreeRow.GetIsHighlighted(leaf),
            "leaf click did not select matching block and row");
        Require(inspector.Text.Contains("kx / ky / kz"), "leaf properties missing");
        Click(leaf);
        Require(workspace.Selected.Count == 0 && !leaf.IsSelected && !TreeRow.GetIsHighlighted(leaf),
            "clicking selected leaf again must deselect it");
        Require(Items(root).All(item => !item.IsSelected && !TreeRow.GetIsHighlighted(item)), "stale tree highlight");

        Click(leaf);
        Click(root);
        Require(root.IsExpanded && root.IsSelected && TreeRow.GetIsHighlighted(root),
            $"root selection and expansion: expanded={root.IsExpanded}, selected={root.IsSelected}, highlighted={TreeRow.GetIsHighlighted(root)}, inspector={inspector.Text}");
        Require(workspace.Selected.Count == 0 && !leaf.IsSelected && !TreeRow.GetIsHighlighted(leaf),
            "root click retained leaf selection");
        Require(inspector.Text.StartsWith("封装概览\n" + workspace.Model!.Name) &&
            inspector.Text.Contains("矩形块数：" + workspace.Model.Blocks.Count) && inspector.Text.Contains("封装类型："),
            "root must show package summary and full block count");
        if (workspace.Model.TemplateId == "qfn") NewPackageChecks.Capture(window, "model-root-info.png");

        string rootInfo = inspector.Text;
        Click(group);
        Require(group.IsSelected && TreeRow.GetIsHighlighted(group) && !root.IsSelected && !TreeRow.GetIsHighlighted(root),
            "group click retained root selection");
        Require(inspector.Text.StartsWith("组件分组\n") && inspector.Text != rootInfo && inspector.Text.Contains("所属封装："),
            "group must show different information from package root");
        string groupInfo = inspector.Text;
        group.IsExpanded = false;
        Require(inspector.Text == groupInfo && group.IsSelected, "collapsing group changed inspected node");
        group.IsExpanded = true;
        var blocks = ((ModelNode)group.Tag).Blocks;
        workspace.ChangeVisibility([blocks[0].Id], false);
        Require(inspector.Text.Contains("可见块数：" + (blocks.Count - 1)), "group visible count did not update");
        workspace.ChangeVisibility([blocks[0].Id], true);
        if (workspace.Model.TemplateId == "qfn") NewPackageChecks.Capture(window, "model-group-info.png");

        tree.UpdateLayout();
        leaves = Leaves();
        leaf = leaves[0];
        if (leaves.Count > 1)
        {
            var presenter = (ModelPresenter)typeof(MainWindow).GetField("models", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!;
            Click(leaf);
            presenter.SelectTreeNode((ModelNode)leaves[1].Tag, ModifierKeys.Control);
            Require(workspace.Selected.SetEquals(leaves.Select(Id)), "Ctrl no longer adds a leaf");
            presenter.SelectTreeNode((ModelNode)leaf.Tag, ModifierKeys.Control);
            Require(workspace.Selected.SetEquals([Id(leaves[1])]) && !TreeRow.GetIsHighlighted(leaf), "Ctrl no longer removes a leaf");
            Click(leaf);
            presenter.SelectTreeNode((ModelNode)leaves[1].Tag, ModifierKeys.Shift);
            Require(workspace.Selected.SetEquals(leaves.Select(Id)), "Shift no longer selects the visible range");
            Click(root);
            Require(workspace.Selected.Count == 0 && inspector.Text.StartsWith("封装概览"), "root retained multi selection");
        }

        // Native keyboard/accessibility selection must use the same inspector state.
        leaf.IsSelected = true;
        Require(workspace.Selected.SetEquals([Id(leaf)]) && inspector.Text.Contains("kx / ky / kz"),
            "native selection did not update block inspector");
        Click(leaf);
        Require(workspace.Selected.Count == 0 && Items(root).All(item => !TreeRow.GetIsHighlighted(item)),
            "leaf remained highlighted after deselection");
    }
}
