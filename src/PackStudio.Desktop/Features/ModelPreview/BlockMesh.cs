using System.Windows.Media;
using System.Windows.Media.Media3D;
using PackStudio.Core;

namespace PackStudio.Desktop;

// 每个面独占四个顶点，保持直角棱边。顶点序号同时标识其所属实体。
internal sealed class BlockMesh
{
    public Block[] Blocks { get; }
    public bool Dense { get; }
    public MeshGeometry3D Geometry { get; }
    public MeshGeometry3D? MotionGeometry { get; private set; }
    public Block[]? MotionBlocks { get; private set; }
    public double MaxGap { get; private set; }
    internal const int VerticesPerBlock = 24;
    const int BatchSize = 256;
    const int DetailLimit = 2048;
    static readonly int[] Faces =
    [
        0, 2, 3, 1, 4, 5, 7, 6,
        0, 4, 6, 2, 1, 3, 7, 5,
        0, 1, 5, 4, 2, 6, 7, 3
    ];
    static readonly int[] Edges =
    [
        0, 1, 1, 3, 3, 2, 2, 0,
        4, 5, 5, 7, 7, 6, 6, 4,
        0, 4, 1, 5, 2, 6, 3, 7
    ];
    static readonly Vector3D[] Normals =
    [
        new(0, 0, -1), new(0, 0, 1), new(-1, 0, 0), new(1, 0, 0), new(0, -1, 0), new(0, 1, 0)
    ];

    static readonly (Int32Collection Indices, Vector3DCollection Normals) FullBatch = Topology(BatchSize);

    public BlockMesh(Block[] blocks, bool dense, Point3D[]? buffer = null)
    {
        Blocks = blocks;
        Dense = dense;
        Geometry = CreateGeometry(blocks, buffer);
    }

    public static BlockMesh[] Prepare(PackageModel model, CancellationToken cancellation)
    {
        var meshes = new List<BlockMesh>();
        Point3D[]? buffer = null;
        // 透明塑封最后绘制。每批的组件色、材料色、透明度均一致。
        var groups = model.Blocks.GroupBy(b => (b.GroupId, b.MaterialId, Mold: b.StructureType == "encapsulant"))
            .OrderBy(group => group.Key.Mold);
        foreach (var group in groups)
        {
            cancellation.ThrowIfCancellationRequested();
            bool dense = group.Count() > DetailLimit;
            foreach (var blocks in SpatialOrder(group).Chunk(BatchSize))
            {
                cancellation.ThrowIfCancellationRequested();
                if (blocks.Length == BatchSize) buffer ??= new Point3D[BatchSize * VerticesPerBlock];
                var mesh = new BlockMesh(blocks, dense, buffer);
                if (dense) mesh.PrepareMotionGeometry();
                meshes.Add(mesh);
            }
        }
        return meshes.ToArray();
    }

    static IEnumerable<Block> SpatialOrder(IGrouping<(string, string, bool), Block> group)
    {
        if (group.Count() <= BatchSize) return group;
        // X 方向的分带对齐批次边界，避免一批同时跨越两条带的首尾。
        int bandSize = (int)Math.Ceiling(Math.Sqrt((double)group.Count() / BatchSize)) * BatchSize;
        return group.OrderBy(b => b.Origin.X).Chunk(bandSize).SelectMany(band => band.OrderBy(b => b.Origin.Y));
    }

    // 同一分带内已按 Y、X 排序。先合并行内相邻块，再合并左右边界对齐的相邻行。
    // 跳过缺球形成的宽间隙。两个方向的最大间隙都小于屏幕阈值时才启用移动简图。
    void PrepareMotionGeometry()
    {
        List<Block> strips = [];
        for (int i = 0; i < Blocks.Length;)
        {
            var first = Blocks[i++];
            double end = first.Origin.X + first.Size.X;
            while (i < Blocks.Length)
            {
                var next = Blocks[i];
                double gap = next.Origin.X - end;
                if (first.Origin.Y != next.Origin.Y || first.Origin.Z != next.Origin.Z ||
                    first.Size != next.Size || gap < 0 || gap >= first.Size.X) break;
                MaxGap = Math.Max(MaxGap, gap);
                end = next.Origin.X + next.Size.X;
                i++;
            }
            double width = end - first.Origin.X;
            if (strips.Count > 0)
            {
                var last = strips[^1];
                double gap = first.Origin.Y - (last.Origin.Y + last.Size.Y);
                if (gap >= 0 && gap < first.Size.Y && last.Origin.X == first.Origin.X &&
                    last.Size.X == width && last.Origin.Z == first.Origin.Z && last.Size.Z == first.Size.Z)
                {
                    MaxGap = Math.Max(MaxGap, gap);
                    double height = first.Origin.Y + first.Size.Y - last.Origin.Y;
                    strips[^1] = last with { Size = last.Size with { Y = height } };
                    continue;
                }
            }
            strips.Add(first with { Size = first.Size with { X = width } });
        }
        if (strips.Count < Blocks.Length / 2)
        {
            MotionBlocks = strips.ToArray();
            MotionGeometry = CreateGeometry(MotionBlocks);
        }
    }

    static MeshGeometry3D CreateGeometry(Block[] blocks, Point3D[]? buffer = null)
    {
        var topology = blocks.Length == BatchSize ? FullBatch : Topology(blocks.Length);
        var mesh = new MeshGeometry3D
        {
            Positions = Points(blocks, Faces, buffer),
            TriangleIndices = topology.Indices,
            Normals = topology.Normals
        };
        mesh.Freeze();
        return mesh;
    }

    public static Point3DCollection WirePoints(Block[] blocks) => Points(blocks, Edges);

    static Point3DCollection Points(Block[] blocks, int[] order, Point3D[]? buffer = null)
    {
        // 集合构造时一次复制整批顶点。复用工作数组，避免每个顶点都通知 WPF。
        int count = blocks.Length * order.Length;
        var data = buffer?.Length == count ? buffer : new Point3D[count];
        int current = 0;
        Span<Point3D> corners = stackalloc Point3D[8];
        foreach (var block in blocks)
        {
            var p = block.Origin;
            var s = block.Size;
            for (int i = 0; i < 8; i++)
                corners[i] = new(p.X + (i & 1) * s.X, p.Y + ((i >> 1) & 1) * s.Y, p.Z + (i >> 2) * s.Z);
            foreach (int index in order) data[current++] = corners[index];
        }
        var points = new Point3DCollection(data);
        points.Freeze();
        return points;
    }

    static (Int32Collection Indices, Vector3DCollection Normals) Topology(int count)
    {
        var indices = new Int32Collection(count * 36);
        var normals = new Vector3DCollection(count * VerticesPerBlock);
        for (int i = 0; i < count; i++)
            foreach (var normal in Normals)
            {
                int first = normals.Count;
                for (int j = 0; j < 4; j++) normals.Add(normal);
                indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
                indices.Add(first); indices.Add(first + 2); indices.Add(first + 3);
            }
        indices.Freeze();
        normals.Freeze();
        return (indices, normals);
    }
}
