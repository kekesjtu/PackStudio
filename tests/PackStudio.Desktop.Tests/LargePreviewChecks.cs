using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Xml;
using System.Windows.Input;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using HelixToolkit.Wpf;
using PackStudio.Core;
using static PackStudio.Desktop.Tests.PreviewGeometryChecks;

namespace PackStudio.Desktop.Tests;

static class LargePreviewChecks
{
    static void Require(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    // 用正常的建模入口构造完整离散阵列。记录耗时以便同机比较，不依赖机器速度判定通过与否。
    static ProjectDocument ArrayProject(Workspace workspace, int side)
    {
        if (side is < 2 or > 300) throw new ArgumentOutOfRangeException(nameof(side));
        var doc = workspace.Catalog.Create(workspace.Catalog.Load("pbga_wb"));
        var values = doc.Values;
        values["package.length"] = values["package.width"] = 60;
        values["bga.rows"] = values["bga.columns"] = side;
        values["bga.diameter"] = 0.15;
        values["bga.height"] = 0.1;
        values["bga.pitch"] = 0.2;
        values["bga.representation"] = "discrete";
        values["bga.staggered"] = values["bga.solder_removal_enabled"] = values["bga.center_solder_enabled"] = false;
        values["bga.explicit_removal_enabled"] = values["bga.ball_map_enabled"] = false;
        return doc;
    }

    // 与预览使用相同的密集阵列，独立测量 Core 和文件导出。流式读取结果，避免测量中再构建一份 XML 树。
    public static void CheckExports(Workspace workspace, int side)
    {
        var project = ArrayProject(workspace, side);
        var catalog = workspace.Catalog;
        var template = catalog.Load(project.TemplateId);
        Directory.CreateDirectory(Program.OutputDirectory);
        var timer = new Stopwatch();
        long allocated = 0;
        void Start()
        {
            allocated = GC.GetAllocatedBytesForCurrentThread();
            timer.Restart();
        }
        void Report(string label)
        {
            timer.Stop();
            long delta = GC.GetAllocatedBytesForCurrentThread() - allocated;
            Console.WriteLine($"PBGA {side}×{side} {label}: {timer.Elapsed.TotalMilliseconds:F0} ms, {delta / 1048576.0:F1} MiB allocated");
        }

        Start();
        var result = ModelBuilder.Generate(project, template, catalog.Materials, catalog.Groups);
        Report("Core");
        Require(result.CanExport && result.Model!.Blocks.Count >= side * side, "large array generation failed");
        foreach (bool pta in new[] { false, true })
        {
            string format = pta ? "pta" : "packstudio";
            string file = Path.Combine(Program.OutputDirectory, $"discrete-{side}.{format}.xml");
            Start();
            if (pta) PtaProjectExporter.Save(result, file);
            else ModelXmlExporter.Save(result, file);
            Report(format);
            int balls = 0;
            using var reader = XmlReader.Create(file);
            bool inRect = false;
            while (reader.Read())
            {
                if (reader.LocalName == "Rect") inRect = reader.NodeType == XmlNodeType.Element;
                if (reader.NodeType != XmlNodeType.Element) continue;
                string? name = pta
                    ? inRect && reader.LocalName == "Name" ? reader.ReadString() : null
                    : reader.LocalName == "block" ? reader.GetAttribute("name") : null;
                if (name?.StartsWith("solder-ball-r", StringComparison.Ordinal) == true) balls++;
            }
            Require(balls == side * side, $"{format} solder ball count {balls}");
        }
    }

    public static async Task RunAsync(MainWindow window, Workspace workspace, int side)
    {
        workspace.Load(ArrayProject(workspace, side));
        var view = (HelixViewport3D)window.FindName("Viewport");
        var tree = (TreeView)window.FindName("ModelTree");
        async Task Idle() => await window.Dispatcher.InvokeAsync(() => window.UpdateLayout(), DispatcherPriority.ContextIdle);
        await Idle();
        long initial = GC.GetTotalAllocatedBytes(true);
        var timer = Stopwatch.StartNew();
        double modelReady = 0;
        void OnIssues() => modelReady = timer.Elapsed.TotalMilliseconds;
        workspace.IssuesChanged += OnIssues;
        await workspace.GenerateAsync();
        workspace.IssuesChanged -= OnIssues;
        double generated = timer.Elapsed.TotalMilliseconds;
        Require(workspace.CanExport, workspace.Status + " " + string.Join(" ", workspace.Issues.Take(5).Select(i => i.Message)));
        await Idle();
        double layout = timer.Elapsed.TotalMilliseconds;
        long allocated = GC.GetTotalAllocatedBytes(true) - initial;
        var model = workspace.Model!;
        var balls = model.Blocks.Where(b => b.GroupId == "group-solder-ball").ToArray();
        Require(balls.Length == side * side, "discrete ball count");
        Console.WriteLine($"PBGA {side}×{side}, blocks={model.Blocks.Count}, generate={generated:F0} ms, to issues={modelReady:F0} ms, with layout={layout:F0} ms, managed allocation={allocated / 1048576.0:F1} MiB, viewport children={view.Children.Count}, tree rows={RealizedRows(tree)}");
        view.Camera = new PerspectiveCamera(new(12, -42, -108), new(-12, 42, 108), new(0, 0, 1), 40);
        view.ZoomExtents(0);
        await Idle();
        var bitmap = new RenderTargetBitmap((int)view.ActualWidth, (int)view.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        timer.Restart();
        bitmap.Render(view);
        Console.WriteLine($"Offscreen {bitmap.PixelWidth}×{bitmap.PixelHeight}: {timer.Elapsed.TotalMilliseconds:F0} ms");
        timer.Restart();
        workspace.MaterialColors = true;
        double recolor = timer.Elapsed.TotalMilliseconds;
        workspace.ChangeVisibility([balls[^1].Id], false);
        workspace.ChangeVisibility([balls[^1].Id], true);
        double toggle = timer.Elapsed.TotalMilliseconds - recolor;
        Console.WriteLine($"Recolor={recolor:F1} ms, hide + show one={toggle:F1} ms");
        Require(workspace.Hidden.Count == 0 && workspace.CanExport && workspace.Model == model, "preview modified model state");
        NewPackageChecks.Capture(window, $"discrete-{side}.png");
        Require(Count(view) == model.Blocks.Count, "incomplete far view");
        void Wheel() => view.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, 0)
            { RoutedEvent = Mouse.PreviewMouseWheelEvent });
        if (side >= 50)
        {
            Require(RealizedRows(tree) < 200 && view.Children.Count < model.Blocks.Count / 10, "one visual per block");
            Require(Outlined(view) < balls.Length, "distant array still draws every edge");
            var exact = Surfaces(view).Select(b => b.Geometry).ToArray();
            timer.Restart();
            Wheel();
            double switchTime = timer.Elapsed.TotalMilliseconds;
            int moving = Count(view);
            timer.Restart();
            bitmap.Render(view);
            Console.WriteLine($"Offscreen moving={timer.Elapsed.TotalMilliseconds:F0} ms, switch={switchTime:F1} ms, boxes={moving}");
            Require(moving < balls.Length / 2, "navigation did not simplify subpixel gaps");
            await Task.Delay(220);
            await Idle();
            Require(Surfaces(view).Select(b => b.Geometry).SequenceEqual(exact), "settling did not restore all exact meshes");
            timer.Restart();
            workspace.DisplayMode = ModelDisplayMode.Wireframe;
            int wires = Outlined(view);
            double wireTime = timer.Elapsed.TotalMilliseconds;
            Require(wires >= balls.Length && Surfaces(view).All(s => s.Material == null), "far wireframe dropped blocks");
            Wheel();
            Require(Outlined(view) < balls.Length / 2, "wireframe did not use the motion mesh");
            workspace.DisplayMode = ModelDisplayMode.Solid;
            await Task.Delay(220);
            await Idle();
            Require(Outlined(view) == 0 && Surfaces(view).Select(b => b.Geometry).SequenceEqual(exact), "solid view did not restore the exact geometry");
            workspace.DisplayMode = ModelDisplayMode.Automatic;
            Console.WriteLine($"Wireframe={wireTime:F0} ms, outlines={wires}, solid and automatic restored");
        }

        var root = (TreeViewItem)tree.Items[0];
        var group = root.Items.OfType<TreeViewItem>().Single(i => ((ModelNode)i.Tag).Id == "group-solder-ball");
        var last = (ModelNode)group.Items[^1];
        var scroll = WorkspaceChecks.Descendants(tree).OfType<ScrollViewer>().First();
        var inspector = (TextBlock)window.FindName("Inspector");
        workspace.SelectNode((ModelNode)group.Tag);
        string groupInfo = inspector.Text;
        workspace.ChangeVisibility([last.Id], false);
        Require(inspector.Text.Contains($"可见块数：{balls.Length - 1}"), "offscreen hide not counted");
        workspace.ChangeVisibility([last.Id], true);
        Require(inspector.Text == groupInfo, "restoring a block changed group statistics");
        workspace.SelectNode(last);
        workspace.ChangeVisibility([last.Id], false);
        scroll.ScrollToEnd();
        await Idle();
        var row = group.ItemContainerGenerator.ContainerFromIndex(group.Items.Count - 1) as TreeViewItem;
        Require(row?.Tag == last && TreeRow.GetIsHighlighted(row) && ((TreeRow)row.Header).Opacity < 1,
            "offscreen selection or visibility lost on scroll");
        var presenter = (ModelPresenter)typeof(MainWindow).GetField("models", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!;
        presenter.SelectTreeNode((ModelNode)group.Items[0], ModifierKeys.Shift);
        Require(workspace.Selected.Count == balls.Length && workspace.Selected.Contains(last.Id),
            "Shift skipped unrealized rows");
        if (side >= 50)
        {
            Wheel();
            Require(Count(view) < balls.Length / 2, "highlighting a range disabled navigation optimization");
        }
        workspace.ClearSelection();
        workspace.ChangeVisibility([last.Id], true);
        scroll.ScrollToTop();
        await Idle();
        Require(RealizedRows(tree) < 200 && WorkspaceChecks.Descendants(tree).OfType<TreeViewItem>()
            .Where(r => r.Tag is ModelNode).All(r => !TreeRow.GetIsHighlighted(r) && ((TreeRow)r.Header).Opacity == 1),
            "recycled item retained stale state");

        var target = balls[balls.Length / 2 + side / 2];
        var p = target.Origin;
        double x = p.X + target.Size.X / 2, y = p.Y + target.Size.Y / 2;
        var pick = typeof(ModelPresenter).GetMethod("SelectViewportBlock", BindingFlags.NonPublic | BindingFlags.Instance)!;
        void PickCenter() => pick.Invoke(presenter, [new Point(view.Viewport.ActualWidth / 2, view.Viewport.ActualHeight / 2)]);
        if (side >= 50)
        {
            view.Camera = new OrthographicCamera(new(x, y, p.Z - 12), new(0, 0, 12), new(0, 1, 0), 100);
            await Idle();
            Wheel();
            Wheel();
            Require(Count(view) < balls.Length / 2, "repeated wheel inputs broke navigation mode");
            PickCenter();
            Require(Count(view) == model.Blocks.Count && workspace.Selected.SetEquals([target.Id]),
                "immediate click picked a temporary strip instead of an exact block");
            workspace.ClearSelection();
        }
        var original = Surfaces(view).Select(b => b.Geometry).ToArray();
        int distantEdges = Outlined(view);
        view.Camera = new OrthographicCamera(new(x, y, p.Z - 12), new(0, 0, 12), new(0, 1, 0), 4);
        await Idle();
        if (side >= 50)
            Require(Outlined(view) > distantEdges && Outlined(view) < model.Blocks.Count, "zoom did not restore local outlines");
        int inFrame = Count(view);
        if (side >= 50) Require(inFrame < model.Blocks.Count, "offscreen geometry still submitted");
        if (side >= 50)
        {
            workspace.DisplayMode = ModelDisplayMode.SolidWithEdges;
            Require(Outlined(view) > 0 && Outlined(view) <= inFrame, "manual outlines were not clipped to the viewport");
            workspace.DisplayMode = ModelDisplayMode.Automatic;
        }
        timer.Restart();
        bitmap.Render(view);
        Console.WriteLine($"Offscreen detail={timer.Elapsed.TotalMilliseconds:F0} ms, outlined={Outlined(view)}, in frame={inFrame}");
        timer.Restart();
        PickCenter();
        Require(workspace.Selected.SetEquals([target.Id]), "ray hit the wrong block");
        PickCenter();
        Require(workspace.Selected.SetEquals([target.Id]), "highlight cannot be picked");
        double pickTime = timer.Elapsed.TotalMilliseconds;
        workspace.ChangeVisibility([target.Id], false);
        Require(Count(view) == inFrame - 1, "hiding one block changed its neighbors");
        PickCenter();
        Require(!workspace.Selected.Contains(target.Id), "hidden block remained pickable");
        workspace.ChangeVisibility([target.Id], true);
        PickCenter();
        Require(workspace.Selected.SetEquals([target.Id]), "restored block lost its hit mapping");
        await Idle();
        NewPackageChecks.Capture(window, $"discrete-{side}-detail.png");
        if (side >= 50)
        {
            var camera = (OrthographicCamera)view.Camera;
            var center = camera.Position;
            var corner = balls[^1];
            camera.Position = new(corner.Origin.X + corner.Size.X / 2, corner.Origin.Y + corner.Size.Y / 2, center.Z);
            await Idle();
            PickCenter();
            Require(workspace.Selected.SetEquals([corner.Id]), "pan failed to bring a culled corner back into view");
            workspace.ChangeVisibility([target.Id], false);
            camera.Position = center;
            await Idle();
            PickCenter();
            Require(!workspace.Selected.Contains(target.Id), "pan overrode the visibility of a culled block");
            workspace.ChangeVisibility([target.Id], true);
            PickCenter();
            Require(workspace.Selected.SetEquals([target.Id]), "pan lost a restored block");
        }
        workspace.ClearSelection();
        view.ZoomExtents(0);
        await Idle();
        Require(Surfaces(view).Select(b => b.Geometry).SequenceEqual(original), "clearing selection did not restore the original meshes");
        workspace.ChangeVisibility([target.Id], true, only: true);
        Require(Count(view) == 1 && workspace.Hidden.Count == model.Blocks.Count - 1, "isolation lost target");
        workspace.ShowAllCommand.Execute(null);
        Require(Count(view) == model.Blocks.Count && workspace.Model == model && workspace.CanExport, "restore changed model");
        Console.WriteLine($"PASS virtual tree, detail, picking (two hits={pickTime:F1} ms), visibility and mesh reuse");
    }

    static int RealizedRows(TreeView tree) => WorkspaceChecks.Descendants(tree).OfType<TreeViewItem>().Count();
}
