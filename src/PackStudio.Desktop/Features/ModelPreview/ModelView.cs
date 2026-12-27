using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using HelixToolkit.Wpf;
using PackStudio.Core;

namespace PackStudio.Desktop;

public sealed partial class ModelPresenter
{
    static readonly MaterialGroup Selection = CreateSelection();

    static MaterialGroup CreateSelection()
    {
        // 先绘制有明暗的蓝色表面，再补一层蓝光，避免单独自发光叠在浅色背景上发白。
        var blue = new SolidColorBrush(Color.FromRgb(31, 79, 127));
        var material = new MaterialGroup { Children = { new DiffuseMaterial(blue), new EmissiveMaterial(blue) } };
        material.Freeze();
        return material;
    }

    readonly Workspace workspace;
    readonly TreeView ModelTree;
    readonly HelixViewport3D Viewport;
    readonly TextBlock Inspector;
    readonly List<BlockBatch> batches = [];
    readonly Dictionary<Color, DiffuseMaterial> fills = [];
    readonly Dictionary<string, Color> materialColors = [];

    public ModelPresenter(Workspace workspace, TreeView tree, HelixViewport3D viewport, TextBlock inspector)
    {
        this.workspace = workspace;
        ModelTree = tree; Viewport = viewport; Inspector = inspector;
        tree.PreviewMouseLeftButtonDown += Tree_MouseDown;
        tree.SelectedItemChanged += ModelTree_SelectionChanged;
        tree.ContextMenu = new ContextMenu();
        tree.ContextMenuOpening += OpenTreeMenu;
        viewport.PreviewMouseLeftButtonDown += Viewport_PointerDown;
        viewport.PreviewMouseMove += Viewport_PointerMove;
        viewport.PreviewMouseLeftButtonUp += Viewport_PointerUp;
        viewport.PreviewMouseRightButtonUp += (_, _) => EndNavigation();
        viewport.PreviewMouseWheel += (_, _) => BeginNavigation();
        navigationIdle.Tick += (_, _) => EndNavigation();
        workspace.ModelChanged += RefreshModel;
        workspace.SelectionChanged += RefreshSelection;
        workspace.VisibilityChanged += RefreshVisibility;
    }

    void RefreshModel()
    {
        navigationIdle.Stop();
        hasDenseBatches = false;
        currentScale = 0;
        highlighted.Clear();
        items.Clear();
        groups.Clear();
        groupDetails.Clear();
        ModelTree.Items.Clear();
        ModelTree.ContextMenu.Items.Clear();
        foreach (var batch in batches) batch.ClearOutlines();
        batches.Clear();
        fills.Clear();
        materialColors.Clear();
        Viewport.Children.Clear();
        Viewport.Children.Add(new DefaultLights());
        if (workspace.Preview is not { } scene)
        {
            Inspector.Text = workspace.IsCurrent ? "请修正问题列表中的参数后重新生成。" : "生成模型后可查看组件和实体属性。";
            return;
        }

        BuildTree(scene);
        var moldAccent = Fill(Color.FromArgb(65, 61, 158, 255));
        foreach (var mesh in scene.Meshes)
        {
            hasDenseBatches |= mesh.Dense;
            var block = mesh.Blocks[0];
            var batch = new BlockBatch(mesh, MaterialFor(block), block.StructureType == "encapsulant" ? moldAccent : Selection, workspace.DisplayMode);
            batches.Add(batch);
            Viewport.Children.Add(batch);
        }
        RefreshGroupCounts();
        UpdateInspector();
        // 先适配新模型，避免按上一模型的局部放大比例生成整屏轮廓。
        void FitNewModel()
        {
            if (!ReferenceEquals(workspace.Preview, scene)) return;
            FitView(0);
            foreach (var batch in batches) batch.AttachOutlines();
        }
        if (Viewport.ActualWidth > 0 && Viewport.ActualHeight > 0) FitNewModel();
        else Viewport.Dispatcher.BeginInvoke(FitNewModel);
    }

    internal void FitView() => FitView(hasDenseBatches ? 0 : 300);

    void FitView(double milliseconds)
    {
        var bounds = Rect3D.Empty;
        foreach (var batch in batches)
            if (batch.Visible) bounds.Union(batch.Content.Bounds);
        if (bounds.IsEmpty) return;
        const double margin = 0.07, scale = 1 + 2 * margin;
        var padding = new Vector3D(bounds.SizeX, bounds.SizeY, bounds.SizeZ) * margin;
        Viewport.ZoomExtents(new Rect3D(bounds.Location - padding,
            new Size3D(bounds.SizeX * scale, bounds.SizeY * scale, bounds.SizeZ * scale)), milliseconds);
    }

    internal void UpdateDetail(double pixelsPerMillimeter)
    {
        if (!hasDenseBatches) return;
        currentScale = pixelsPerMillimeter;
        var view = Viewport.Viewport;
        if (view.ActualWidth <= 0 || view.ActualHeight <= 0) return;
        var projection = new PreviewProjection(view.GetTotalTransform(), view.ActualWidth, view.ActualHeight, pixelsPerMillimeter);
        foreach (var batch in batches)
            if (batch.Visible) batch.UpdateDetail(projection, navigationIdle.IsEnabled);
    }

    void UpdateBatches(IReadOnlyCollection<string>? changed)
    {
        if (changed == null || changed.Count >= workspace.Model!.Blocks.Count / 2)
        {
            foreach (var batch in batches) batch.Update(workspace.Hidden, workspace.Selected);
            return;
        }

        HashSet<int> affected = [];
        foreach (string id in changed)
            if (Nodes.TryGetValue(id, out var node) && node.Block != null) affected.Add(node.BatchIndex);
        foreach (int index in affected) batches[index].Update(workspace.Hidden, workspace.Selected);
    }

    void RefreshVisibility(IReadOnlyCollection<string>? changed)
    {
        UpdateBatches(changed);
        // 只撤下完全隐藏的批次。恢复显示时按原顺序插入，保证透明塑封最后绘制。
        for (int i = Viewport.Children.Count - 1; i > 0; i--)
            if (Viewport.Children[i] is BlockBatch { Visible: false }) Viewport.Children.RemoveAt(i);
        int index = 1;
        foreach (var batch in batches)
        {
            if (!batch.Visible) continue;
            if (index >= Viewport.Children.Count || Viewport.Children[index] != batch)
            {
                Viewport.Children.Insert(index, batch);
                batch.AttachOutlines();
            }
            index++;
        }
        foreach (var item in items.Values)
            if (item.Tag is ModelNode { Block: not null } node)
                SetRowVisibility(node, !workspace.Hidden.Contains(node.Id));
        RefreshGroupCounts();
        if (workspace.InspectedGroup != null) UpdateInspector();
    }

    void SetRowVisibility(ModelNode node, bool visible)
    {
        var item = items[node.Id];
        ((TreeRow)item.Header).Opacity = visible ? 1 : 0.45;
        AutomationProperties.SetName(item, visible ? node.Name : node.Name + "（隐藏）");
    }

    void RefreshGroupCounts()
    {
        var model = workspace.Model!;
        var root = workspace.Preview!.Root;
        foreach (var group in groups) group.VisibleCount = 0;
        foreach (var batch in batches)
        {
            root.VisibleCount += batch.VisibleCount;
            for (string? id = batch.Representative.GroupId; id != null; id = model.Groups[id].Parent)
                Nodes[id].VisibleCount += batch.VisibleCount;
        }
        foreach (var group in groups)
        {
            var row = (TreeRow)items[group.Id].Header;
            int visible = group.VisibleCount;
            row.SetCount($"{visible}/{group.Blocks.Count}");
            row.Opacity = visible == 0 ? 0.45 : 1;
        }
    }

    public void RefreshAppearance()
    {
        foreach (var batch in batches) batch.SetAppearance(MaterialFor(batch.Representative), workspace.DisplayMode);
        if (currentScale > 0) UpdateDetail(currentScale);
    }

    DiffuseMaterial MaterialFor(Block block)
    {
        Color color;
        if (!workspace.MaterialColors)
            color = workspace.Palette.ForGroup(block.GroupId, workspace.Template.Info.Schematic.Ceramic);
        else if (!materialColors.TryGetValue(block.MaterialId, out color))
            materialColors[block.MaterialId] = color = MaterialPresentation.Swatch(workspace.Model!.Materials[block.MaterialId]);
        color.A = block.StructureType == "encapsulant" ? (byte)65 : byte.MaxValue;

        return Fill(color);
    }

    DiffuseMaterial Fill(Color color)
    {
        if (!fills.TryGetValue(color, out var fill))
        {
            fill = new DiffuseMaterial(new SolidColorBrush(color));
            fill.Freeze();
            fills.Add(color, fill);
        }
        return fill;
    }
}
