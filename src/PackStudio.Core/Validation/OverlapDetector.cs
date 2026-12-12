namespace PackStudio.Core;

public static class OverlapDetector
{
    public static IEnumerable<(Block First, Block Second)> Find(IReadOnlyList<Block> blocks)
    {
        var bounds = blocks.Select(b =>
        {
            var end = b.Maximum;
            return new Bounds3<double>(b.Origin.X, b.Origin.Y, b.Origin.Z, end.X, end.Y, end.Z);
        }).ToArray();
        var index = new BoxIndex<double>(bounds, 1e-9);
        var hits = new List<int>();
        for (int i = 0; i < blocks.Count; i++)
        {
            index.Query(i, i + 1, blocks.Count, hits);
            foreach (int j in hits) yield return (blocks[i], blocks[j]);
        }
    }
}
