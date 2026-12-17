using System.Windows.Media;
using System.Windows.Media.Media3D;
using HelixToolkit.Wpf;
using Block = PackStudio.Core.Block;

namespace PackStudio.Desktop;

// 同一批按可见性与选择状态拆成普通、高亮两部分。完整批次始终复用后台冻结的网格。
internal sealed class BlockBatch : ModelVisual3D
{
    readonly BlockMesh full;
    readonly Model3DGroup surfaces;
    bool onScreen = true;
    readonly GeometryModel3D body = new(), highlight = new();
    BlockMesh? normal, selected;
    LinesVisual3D? outlines;
    PreviewProjection? outlineView;
    bool useStrips;
    bool ShowEdges => !full.Dense || outlineView != null;
    readonly double size;

    public Block Representative => full.Blocks[0];
    public int VisibleCount => (normal?.Blocks.Length ?? 0) + (selected?.Blocks.Length ?? 0);
    public bool Visible => VisibleCount > 0;

    public BlockBatch(BlockMesh mesh, DiffuseMaterial material, Material accent)
    {
        full = normal = mesh;
        size = mesh.Blocks.Max(b => Math.Max(b.Size.X, b.Size.Y));
        body.Geometry = mesh.Geometry;
        SetMaterial(material);
        highlight.Material = accent;
        if (!full.Dense) highlight.BackMaterial = accent;
        Content = surfaces = new Model3DGroup { Children = { body, highlight } };
        if (ShowEdges) DrawEdges();
    }

    public void SetMaterial(DiffuseMaterial material)
    {
        body.Material = material;
        if (!full.Dense) body.BackMaterial = material;
    }

    void UpdateContent()
    {
        if (onScreen || !Visible)
        {
            Content = surfaces;
            return;
        }

        // 保留整个可见区域的范围，适应窗口时仍能纳入屏幕外的批次。
        var b = surfaces.Bounds;
        Content = new GeometryModel3D
        {
            Geometry = new MeshGeometry3D
            {
                Positions = [b.Location, new Point3D(b.X + b.SizeX, b.Y + b.SizeY, b.Z + b.SizeZ)]
            }
        };
    }

    public Block? Hit(RayMeshGeometry3DHitTestResult hit)
    {
        var mesh = hit.ModelHit == body ? normal : hit.ModelHit == highlight ? selected : null;
        return mesh?.Blocks[hit.VertexIndex1 / BlockMesh.VerticesPerBlock];
    }

    public void Update(IReadOnlySet<string> hidden, IReadOnlySet<string> selection)
    {
        int visible = 0, marked = 0;
        foreach (var block in full.Blocks)
        {
            if (hidden.Contains(block.Id)) continue;
            visible++;
            if (selection.Contains(block.Id)) marked++;
        }

        BlockMesh? Part(int count, bool active)
        {
            if (count == 0) return null;
            if (count == full.Blocks.Length) return full;
            return new(full.Blocks.Where(b => !hidden.Contains(b.Id) && selection.Contains(b.Id) == active).ToArray(), full.Dense);
        }

        var next = Part(visible - marked, false);
        var nextSelection = Part(marked, true);
        if (normal == next && selected == nextSelection) return;
        int oldCount = VisibleCount;
        normal = next;
        selected = nextSelection;
        ApplyGeometry();
        if (!onScreen) UpdateContent();
        if (!ShowEdges || oldCount != visible || visible < full.Blocks.Length) DrawEdges();
    }

    void ApplyGeometry()
    {
        body.Geometry = useStrips && normal == full ? full.MotionGeometry : normal?.Geometry;
        highlight.Geometry = useStrips && selected == full ? full.MotionGeometry : selected?.Geometry;
    }

    public void UpdateDetail(PreviewProjection view, bool navigating)
    {
        if (!full.Dense) return;
        bool inside = view.Intersects(full.Geometry.Bounds);
        bool legible = size * view.PixelsPerMillimeter >= 8;
        bool strips = navigating && inside && !legible && full.MotionGeometry != null &&
            full.MaxGap * view.PixelsPerMillimeter < 0.8;
        if (useStrips != strips)
        {
            useStrips = strips;
            ApplyGeometry();
        }
        bool moved = inside != onScreen;
        if (moved)
        {
            onScreen = inside;
            UpdateContent();
        }

        // 远景下的 1 px 轮廓会遮住填色。近景只为投影与视口相交的实体绘制屏幕线。
        var next = inside && legible && !navigating ? view : null;
        if (outlineView == next && !(moved && selected?.Blocks.Length == 1)) return;
        outlineView = next;
        DrawEdges();
    }

    public void ClearOutlines()
    {
        if (outlines == null) return;
        outlines.IsRendering = false;
        Children.Remove(outlines);
        outlines = null;
    }

    void DrawEdges()
    {
        Block[] blocks;
        if (!ShowEdges)
            blocks = onScreen && selected?.Blocks.Length == 1 ? selected.Blocks : [];
        else if (VisibleCount == full.Blocks.Length) blocks = full.Blocks;
        else blocks = [.. normal?.Blocks ?? [], .. selected?.Blocks ?? []];
        if (outlineView != null) blocks = blocks.Where(outlineView.Intersects).ToArray();
        if (blocks.Length == 0)
        {
            ClearOutlines();
            return;
        }

        if (outlines == null)
        {
            outlines = new LinesVisual3D { Color = Color.FromRgb(51, 65, 85), Thickness = 1, DepthOffset = 0.00001 };
            Children.Add(outlines);
        }
        outlines.Points = BlockMesh.WirePoints(blocks);
    }
}
