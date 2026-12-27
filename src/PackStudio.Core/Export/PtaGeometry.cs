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
        double extent = 0;
        foreach (var block in model.Blocks)
        {
            var p = block.Origin;
            var s = block.Size;
            extent = Math.Max(extent, Math.Max(Math.Abs(p.X), Math.Abs(p.X + s.X)));
            extent = Math.Max(extent, Math.Max(Math.Abs(p.Y), Math.Abs(p.Y + s.Y)));
            extent = Math.Max(extent, Math.Max(Math.Abs(p.Z), Math.Abs(p.Z + s.Z)));
        }
        int places = Math.Clamp(13 - (int)Math.Floor(Math.Log10(extent)), 0, 28);
        var faces = new Dictionary<double, decimal>();
        decimal Face(double value)
        {
            if (faces.TryGetValue(value, out decimal face)) return face;
            face = Math.Round((decimal)value, places);
            if (faces.Count < 4096) faces.Add(value, face);
            return face;
        }
        var ordered = model.Blocks.OrderBy(Priority).ThenBy(b => b.Size.Volume).ThenBy(b => b.Id, StringComparer.Ordinal).ToArray();
        var boxes = ordered.Select(b =>
        {
            var p = b.Origin;
            return new Bounds3<decimal>(Face(p.X), Face(p.Y), Face(p.Z), Face(p.X + b.Size.X), Face(p.Y + b.Size.Y), Face(p.Z + b.Size.Z));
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

    // 沿 X 扫描每个扣除矩形的左右边界。区间覆盖计数让交叠部分只扣一次，
    // 每次增删只需更新对应的 Y 区间，避免为每一条带遍历并排序全部孔位。
    static double RemainingArea(PtaRect face, PtaRect[] holes)
    {
        if (holes.Length == 0) return (double)face.Width * (double)face.Height;
        if (holes.Length == 1)
            return (double)(face.Width - holes[0].Width) * (double)face.Height +
                (double)holes[0].Width * (double)(face.Height - holes[0].Height);

        var levels = new HashSet<decimal>();
        foreach (var h in holes)
        {
            levels.Add(h.Bottom);
            levels.Add(h.Top);
        }
        var ys = levels.Order().ToArray();
        var indices = ys.Select((y, i) => (y, i)).ToDictionary(p => p.y, p => p.i);
        var edges = new (decimal X, int Bottom, int Top, int Delta)[2 * holes.Length];
        for (int i = 0; i < holes.Length; i++)
        {
            var h = holes[i];
            int bottom = indices[h.Bottom], top = indices[h.Top];
            edges[2 * i] = (h.Left, bottom, top, 1);
            edges[2 * i + 1] = (h.Right, bottom, top, -1);
        }
        Array.Sort(edges, (a, b) => a.X.CompareTo(b.X));
        int[] count = new int[4 * ys.Length];
        decimal[] covered = new decimal[count.Length];
        void Update(int node, int low, int high, int bottom, int top, int delta)
        {
            if (bottom <= low && top >= high) count[node] += delta;
            else
            {
                int mid = (low + high) / 2;
                if (bottom < mid) Update(2 * node, low, mid, bottom, top, delta);
                if (top > mid) Update(2 * node + 1, mid, high, bottom, top, delta);
            }
            covered[node] = count[node] > 0 ? ys[high] - ys[low] :
                high == low + 1 ? 0 : covered[2 * node] + covered[2 * node + 1];
        }

        double area = 0;
        decimal previous = face.Left;
        foreach (var edge in edges)
        {
            if (edge.X != previous)
                area += (double)(edge.X - previous) * (double)(face.Height - covered[1]);
            Update(1, 0, ys.Length - 1, edge.Bottom, edge.Top, edge.Delta);
            previous = edge.X;
        }
        return area + (double)(face.Right - previous) * (double)face.Height;
    }
}
