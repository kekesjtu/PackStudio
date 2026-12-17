using System.Windows.Media;
using System.Windows.Media.Media3D;
using PackStudio.Core;

namespace PackStudio.Desktop;

// 每个面独占四个顶点，保持直角棱边。顶点序号同时标识其所属实体。
internal sealed class BlockMesh(Block[] blocks, bool dense)
{
    public Block[] Blocks { get; } = blocks;
    public bool Dense { get; } = dense;
    public MeshGeometry3D Geometry { get; } = CreateGeometry(blocks);
    public MeshGeometry3D? MotionGeometry { get; private set; }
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

    public static BlockMesh[] Prepare(PackageModel model, CancellationToken cancellation)
    {
        var meshes = new List<BlockMesh>();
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
                var mesh = new BlockMesh(blocks, dense);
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

    // 同一分带内已按 Y、X 排序。只跨越小于一个实体宽度的间隙，保留缺球和行间空隙。
    // 临时条带仅用于相机移动，选择和静止画面始终使用独立实体。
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
            strips.Add(first with { Size = first.Size with { X = end - first.Origin.X } });
        }
        if (strips.Count < Blocks.Length / 2) MotionGeometry = CreateGeometry(strips.ToArray());
    }

    static MeshGeometry3D CreateGeometry(Block[] blocks)
    {
        var topology = blocks.Length == BatchSize ? FullBatch : Topology(blocks.Length);
        var mesh = new MeshGeometry3D
        {
            Positions = Points(blocks, Faces),
            TriangleIndices = topology.Indices,
            Normals = topology.Normals
        };
        mesh.Freeze();
        return mesh;
    }

    public static Point3DCollection WirePoints(Block[] blocks) => Points(blocks, Edges);

    static Point3DCollection Points(Block[] blocks, int[] order)
    {
        var points = new Point3DCollection(blocks.Length * order.Length);
        Span<Point3D> corners = stackalloc Point3D[8];
        foreach (var block in blocks)
        {
            var p = block.Origin;
            var s = block.Size;
            for (int i = 0; i < 8; i++)
                corners[i] = new(p.X + (i & 1) * s.X, p.Y + ((i >> 1) & 1) * s.Y, p.Z + (i >> 2) * s.Z);
            foreach (int index in order) points.Add(corners[index]);
        }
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
