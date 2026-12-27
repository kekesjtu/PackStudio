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
    readonly Material accent;
    BatchOutlines? outlines, markedOutlines;
    ModelDisplayMode mode;
    Color wireColor;
    PreviewProjection? outlineView;
    bool useStrips;
    bool Wireframe => mode == ModelDisplayMode.Wireframe;
    bool ShowEdges => mode != ModelDisplayMode.Solid && (!full.Dense || outlineView != null || Wireframe && onScreen);
    readonly double size;

    public Block Representative => full.Blocks[0];
    public int VisibleCount => (normal?.Blocks.Length ?? 0) + (selected?.Blocks.Length ?? 0);
    public bool Visible => VisibleCount > 0;

    public BlockBatch(BlockMesh mesh, DiffuseMaterial material, Material accent, ModelDisplayMode displayMode)
    {
        full = normal = mesh;
        size = mesh.Blocks.Max(b => Math.Max(b.Size.X, b.Size.Y));
        body.Geometry = mesh.Geometry;
        this.accent = accent;
        SetAppearance(material, displayMode);
        Content = surfaces = new Model3DGroup { Children = { body, highlight } };
    }

    // Helix 首帧尚未取得相机矩阵时，会把屏幕线宽当成模型尺寸。
    // 先挂到视口并适配实体范围，再把线段转换为屏幕宽度。
    sealed class BatchOutlines : LinesVisual3D
    {
        public Block[] Members { get; private set; } = [];
        public bool Pickable { get; private set; }

        public void SetBlocks(Block[] blocks, bool pickable)
        {
            Pickable = pickable;
            if (Members == blocks) return;
            Members = blocks;
            UpdateTransforms();
            Points = BlockMesh.WirePoints(blocks);
        }
    }

    public void AttachOutlines()
    {
        if (ShowEdges || selected?.Blocks.Length == 1) DrawEdges();
    }

    public void SetAppearance(DiffuseMaterial material, ModelDisplayMode displayMode)
    {
        bool changed = mode != displayMode;
        mode = displayMode;
        body.Material = Wireframe ? null : material;
        highlight.Material = Wireframe ? null : accent;
        if (!full.Dense)
        {
            body.BackMaterial = body.Material;
            highlight.BackMaterial = highlight.Material;
        }
        if (Wireframe && material.Brush is SolidColorBrush brush)
        {
            var c = brush.Color;
            wireColor = Color.FromRgb((byte)(c.R * 0.62), (byte)(c.G * 0.62), (byte)(c.B * 0.62));
        }
        if ((changed || Wireframe) && VisualTreeHelper.GetParent(this) != null) DrawEdges();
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

    public static Block? Hit(RayMeshGeometry3DHitTestResult hit)
    {
        if (hit.VisualHit is BatchOutlines { Pickable: true, Members: var blocks })
        {
            // 屏幕线把每条棱展开成四点矩形，每个块有十二条棱。
            int index = hit.VertexIndex1 / (12 * 4);
            return index < blocks.Length ? blocks[index] : null;
        }
        if (hit.VisualHit is not BlockBatch batch || batch.Wireframe) return null;
        var mesh = hit.ModelHit == batch.body ? batch.normal : hit.ModelHit == batch.highlight ? batch.selected : null;
        return mesh?.Blocks[hit.VertexIndex1 / BlockMesh.VerticesPerBlock];
    }

    public void Update(IReadOnlySet<string> hidden, IReadOnlySet<string> selection)
    {
        int visible = full.Blocks.Length, marked = 0;
        if (hidden.Count != 0 || selection.Count != 0)
        {
            foreach (var block in full.Blocks)
            {
                if (hidden.Contains(block.Id)) visible--;
                else if (selection.Contains(block.Id)) marked++;
            }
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
        if (Wireframe || !ShowEdges || oldCount != visible || visible < full.Blocks.Length) DrawEdges();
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
        bool geometryChanged = useStrips != strips;
        if (geometryChanged)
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

        // 自动模式在远景省略边线。手动模式在静止时保留全部可见棱线。
        var next = inside && !navigating && mode != ModelDisplayMode.Solid &&
            (legible || mode != ModelDisplayMode.Automatic) ? view : null;
        if (outlineView == next && !(moved && selected?.Blocks.Length == 1) && !(Wireframe && (moved || geometryChanged))) return;
        outlineView = next;
        DrawEdges();
    }

    void Clear(ref BatchOutlines? lines)
    {
        if (lines == null) return;
        lines.IsRendering = false;
        Children.Remove(lines);
        lines = null;
    }

    public void ClearOutlines()
    {
        Clear(ref outlines);
        Clear(ref markedOutlines);
    }

    void DrawEdges()
    {
        if (!Visible || !onScreen || mode == ModelDisplayMode.Solid || VisualTreeHelper.GetParent(this) == null)
        {
            ClearOutlines();
            return;
        }
        if (Wireframe)
        {
            Block[] Edges(BlockMesh? mesh) => useStrips && mesh == full ? full.MotionBlocks! : mesh?.Blocks ?? [];
            Draw(ref outlines, Edges(normal), wireColor, 1.15);
            Draw(ref markedOutlines, Edges(selected), Color.FromRgb(0, 105, 238), 2.4);
            return;
        }
        Clear(ref markedOutlines);
        Block[] blocks;
        if (!ShowEdges)
            blocks = selected?.Blocks.Length == 1 ? selected.Blocks : [];
        else if (VisibleCount == full.Blocks.Length) blocks = full.Blocks;
        else blocks = [.. normal?.Blocks ?? [], .. selected?.Blocks ?? []];
        Draw(ref outlines, blocks, Color.FromRgb(51, 65, 85), 1);
    }

    void Draw(ref BatchOutlines? lines, Block[] blocks, Color color, double thickness)
    {
        if (blocks.Length != 0 && outlineView != null && !outlineView.Contains(full.Geometry.Bounds))
            blocks = blocks.Where(outlineView.Intersects).ToArray();
        if (blocks.Length == 0)
        {
            Clear(ref lines);
            return;
        }
        if (lines == null)
        {
            lines = new BatchOutlines { DepthOffset = 0.00001 };
            Children.Add(lines);
        }
        lines.Color = color;
        lines.Thickness = thickness;
        lines.SetBlocks(blocks, Wireframe);
    }
}
