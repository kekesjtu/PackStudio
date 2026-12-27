namespace PackStudio.Core;

public static class OverlapDetector
{
    public static IEnumerable<(Block First, Block Second)> Find(IReadOnlyList<Block> blocks)
    {
        var bounds = new Bounds3<double>[blocks.Count];
        for (int i = 0; i < bounds.Length; i++)
        {
            var b = blocks[i];
            var p = b.Origin;
            bounds[i] = new(p.X, p.Y, p.Z, p.X + b.Size.X, p.Y + b.Size.Y, p.Z + b.Size.Z);
        }
        var index = new BoxIndex<double>(bounds, 1e-9);
        var hits = new List<int>();
        for (int i = 0; i < blocks.Count; i++)
        {
            index.Query(i, i + 1, blocks.Count, hits);
            foreach (int j in hits) yield return (blocks[i], blocks[j]);
        }
    }
}
