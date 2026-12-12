namespace PackStudio.Core;

internal readonly record struct PtaRect(decimal Left, decimal Bottom, decimal Right, decimal Top)
{
    public decimal Width => Right - Left;
    public decimal Height => Top - Bottom;
    public bool Contains(PtaRect r) => Left <= r.Left && Bottom <= r.Bottom && Right >= r.Right && Top >= r.Top;
}

internal sealed record PtaSlice(Block Owner, PtaRect Face, decimal Bottom, decimal Top, PtaRect[] Holes, double Area)
{
    public double Volume => Area * (double)(Top - Bottom);
}

internal static class PtaGeometry
{
    sealed record Box(PtaRect Rect, decimal Bottom, decimal Top);

    static int Priority(Block b) => b.GroupId == "group-backside-spreader" ? 10 :
        b.StructureType == "encapsulant" || b.Id == "dielectric-part-1" ? 100 : 20;

    public static IEnumerable<PtaSlice> Partition(PackageModel model)
    {
        // Round every absolute face on the same decimal lattice, so writing a local offset
        // and a width reconstructs the exact shared face, even across different blocks.
        double extent = model.Blocks.SelectMany(b => b.Origin.Components.Concat(b.Maximum.Components)).Max(Math.Abs);
        int places = Math.Clamp(13 - (int)Math.Floor(Math.Log10(extent)), 0, 28);
        decimal Face(double value) => Math.Round((decimal)value, places);
        var ordered = model.Blocks.OrderBy(Priority).ThenBy(b => b.Size.Volume).ThenBy(b => b.Id, StringComparer.Ordinal).ToArray();
        var boxes = ordered.Select(b =>
        {
            var end = b.Maximum;
            return new Bounds3<decimal>(Face(b.Origin.X), Face(b.Origin.Y), Face(b.Origin.Z), Face(end.X), Face(end.Y), Face(end.Z));
        }).ToArray();
        var index = new BoxIndex<decimal>(boxes, 0);
        var hits = new List<int>();
        for (int n = 0; n < boxes.Length; n++)
        {
            var b = ordered[n];
            var box = boxes[n];
            var face = new PtaRect(box.X, box.Y, box.Right, box.Back);
            if (face.Width <= 0 || face.Height <= 0 || box.Z >= box.Top)
                throw new ArgumentException($"块 {b.Id} 的尺寸小于 PTA 导出精度。");
            index.Query(n, 0, n, hits);
            if (hits.Count == 0)
            {
                yield return new(b, face, box.Z, box.Top, [], (double)face.Width * (double)face.Height);
                continue;
            }
            var cuts = new List<Box>(hits.Count);
            foreach (int j in hits)
            {
                var other = boxes[j];
                var clip = new PtaRect(Math.Max(box.X, other.X), Math.Max(box.Y, other.Y),
                    Math.Min(box.Right, other.Right), Math.Min(box.Back, other.Back));
                cuts.Add(new(clip, Math.Max(box.Z, other.Z), Math.Min(box.Top, other.Top)));
            }
            var levels = cuts.SelectMany(c => new[] { c.Bottom, c.Top }).Append(box.Z).Append(box.Top).Distinct().Order().ToArray();
            PtaSlice? pending = null;
            for (int i = 1; i < levels.Length; i++)
            {
                decimal low = levels[i - 1], high = levels[i];
                var holes = cuts.Where(c => c.Bottom <= low && c.Top >= high).Select(c => c.Rect).Distinct().ToArray();
                if (holes.Contains(face)) continue;
                holes = RemoveContained(holes);
                double area = RemainingArea(face, holes);
                if (area <= 0) continue;
                if (pending != null && pending.Top == low && pending.Holes.SequenceEqual(holes))
                    pending = pending with { Top = high };
                else
                {
                    if (pending != null) yield return pending;
                    pending = new(b, face, low, high, holes, area);
                }
            }
            if (pending != null) yield return pending;
        }
    }

    static PtaRect[] RemoveContained(PtaRect[] holes)
    {
        if (holes.Length < 2 || holes.All(h => h.Width == holes[0].Width && h.Height == holes[0].Height)) return holes;
        var index = new BoxIndex<decimal>(holes.Select(h => new Bounds3<decimal>(h.Left, h.Bottom, 0, h.Right, h.Top, 1)).ToArray(), 0);
        var hits = new List<int>();
        return holes.Where((r, i) =>
        {
            index.Query(i, 0, holes.Length, hits);
            return !hits.Any(j => j != i && holes[j].Contains(r));
        }).ToArray();
    }

    // Sum uncovered strips, so intersecting cutters never remove volume twice.
    static double RemainingArea(PtaRect face, PtaRect[] holes)
    {
        if (holes.Length == 0) return (double)face.Width * (double)face.Height;
        var edges = holes.SelectMany(h => new[] { h.Left, h.Right }).Append(face.Left).Append(face.Right).Distinct().Order().ToArray();
        double area = 0;
        for (int i = 1; i < edges.Length; i++)
        {
            decimal y = face.Bottom;
            double width = (double)(edges[i] - edges[i - 1]);
            foreach (var h in holes.Where(h => h.Left < edges[i] && h.Right > edges[i - 1]).OrderBy(h => h.Bottom))
            {
                area += width * (double)Math.Max(0, h.Bottom - y);
                y = Math.Max(y, h.Top);
            }
            area += width * (double)(face.Top - y);
        }
        return area;
    }
}
