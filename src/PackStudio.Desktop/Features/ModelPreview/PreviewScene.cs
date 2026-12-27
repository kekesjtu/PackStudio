using PackStudio.Core;

namespace PackStudio.Desktop;

// 模型树只保存实体数据。视口和折叠状态不会影响查找、范围选择或显隐操作。
public sealed class ModelNode
{
    readonly IReadOnlyList<Block>? members;

    internal ModelNode(string id, string name, IReadOnlyList<Block> blocks) => (Id, Name, members) = (id, name, blocks);
    internal ModelNode(Block block) => (Id, Name, Block) = (block.Id, block.Name, block);

    public string Id { get; }
    public string Name { get; }
    public IReadOnlyList<Block> Blocks => members ?? [Block!];
    public Block? Block { get; }
    internal int BatchIndex { get; set; }
    internal int VisibleCount { get; set; }
    internal double CenterZ => Block is { } b ? b.Origin.Z + b.Size.Z / 2 :
        (Blocks.Min(b => b.Origin.Z) + Blocks.Max(b => b.Origin.Z + b.Size.Z)) / 2;
}

// 后台完成分批、索引与排序。只有冻结后的网格和普通数据跨线程交给界面。
internal sealed record PreviewScene(ModelNode Root, IReadOnlyDictionary<string, ModelNode> Nodes,
    IReadOnlyDictionary<string, ModelNode[]> Children, IReadOnlyList<BlockMesh> Meshes)
{
    public static PreviewScene Prepare(PackageModel model, CancellationToken cancellation)
    {
        var meshes = BlockMesh.Prepare(model, cancellation);
        var root = new ModelNode("package", model.Name, model.Blocks);
        var nodes = new Dictionary<string, ModelNode>(model.Blocks.Count + model.Groups.Count + 1) { [root.Id] = root };
        var children = new Dictionary<string, List<ModelNode>> { [root.Id] = [] };
        var descendants = new Dictionary<string, List<Block>>();

        ModelNode Group(string id)
        {
            if (nodes.TryGetValue(id, out var existing)) return existing;
            var info = model.Groups[id];
            var parent = info.Parent == null ? root : Group(info.Parent);
            var blocks = new List<Block>();
            descendants.Add(id, blocks);
            var group = new ModelNode(id, info.Name, blocks);
            nodes.Add(id, group);
            children.Add(id, []);
            children[parent.Id].Add(group);
            return group;
        }

        // 先按原始模型顺序建立树，避免空间分批打乱同高实体的顺序。
        foreach (var block in model.Blocks)
        {
            cancellation.ThrowIfCancellationRequested();
            var group = Group(block.GroupId);
            var leaf = new ModelNode(block);
            nodes.Add(leaf.Id, leaf);
            children[group.Id].Add(leaf);
            for (string? id = group.Id; id != null; id = model.Groups[id].Parent)
                descendants[id].Add(block);
        }

        for (int i = 0; i < meshes.Length; i++)
            foreach (var block in meshes[i].Blocks) nodes[block.Id].BatchIndex = i;
        var sorted = children.ToDictionary(pair => pair.Key, pair => OrderNodes(pair.Value));
        return new(root, nodes, sorted, meshes);
    }

    static ModelNode[] OrderNodes(List<ModelNode> nodes)
    {
        // 大型焊球和通孔阵列通常已经同高，保留原顺序并跳过排序所需的键和索引数组。
        if (nodes.Count > 1)
        {
            double previous = double.PositiveInfinity;
            foreach (var node in nodes)
            {
                double z = node.CenterZ;
                if (z > previous) return nodes.OrderByDescending(n => n.CenterZ).ToArray();
                previous = z;
            }
        }
        return nodes.ToArray();
    }
}
