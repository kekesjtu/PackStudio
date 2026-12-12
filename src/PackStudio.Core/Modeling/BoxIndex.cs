using System.Numerics;

namespace PackStudio.Core;

// Keep the validation tolerance and the decimal PTA lattice in their own coordinate types.
internal readonly record struct Bounds3<T>(T X, T Y, T Z, T Right, T Back, T Top) where T : INumber<T>
{
    public Bounds3<T> Union(in Bounds3<T> b) => new(T.Min(X, b.X), T.Min(Y, b.Y), T.Min(Z, b.Z),
        T.Max(Right, b.Right), T.Max(Back, b.Back), T.Max(Top, b.Top));

    public bool Intersects(in Bounds3<T> b, T tolerance) =>
        T.Min(Right, b.Right) - T.Max(X, b.X) > tolerance &&
        T.Min(Back, b.Back) - T.Max(Y, b.Y) > tolerance &&
        T.Min(Top, b.Top) - T.Max(Z, b.Z) > tolerance;
}

internal sealed class BoxIndex<T> where T : INumber<T>
{
    sealed record Node(Bounds3<T> Bounds, int Start, int End, Node? Left = null, Node? Right = null);

    readonly Bounds3<T>[] boxes;
    readonly int[] order;
    readonly Node? root;
    readonly T tolerance;

    public BoxIndex(Bounds3<T>[] boxes, T tolerance)
    {
        this.boxes = boxes;
        this.tolerance = tolerance;
        order = Enumerable.Range(0, boxes.Length).ToArray();
        if (order.Length > 0) root = Build(0, order.Length);
    }

    Node Build(int start, int end)
    {
        var bounds = boxes[order[start]];
        for (int i = start + 1; i < end; i++) bounds = bounds.Union(boxes[order[i]]);
        if (end - start <= 8) return new(bounds, start, end);

        var dx = bounds.Right - bounds.X;
        var dy = bounds.Back - bounds.Y;
        var dz = bounds.Top - bounds.Z;
        int axis = dz > T.Max(dx, dy) ? 2 : dy > dx ? 1 : 0;
        T Position(int i) => axis switch { 0 => boxes[i].X, 1 => boxes[i].Y, _ => boxes[i].Z };
        order.AsSpan(start, end - start).Sort((a, b) => Position(a).CompareTo(Position(b)));
        int middle = start + (end - start) / 2;
        return new(bounds, start, end, Build(start, middle), Build(middle, end));
    }

    // Return original indices in input order, so diagnostics and PTA priorities stay deterministic.
    public void Query(int index, int start, int end, List<int> hits)
    {
        hits.Clear();
        if (root != null) Search(root, boxes[index], start, end, hits);
        hits.Sort();
    }

    void Search(Node node, in Bounds3<T> target, int start, int end, List<int> hits)
    {
        if (!node.Bounds.Intersects(target, tolerance)) return;
        if (node.Left != null)
        {
            Search(node.Left, target, start, end, hits);
            Search(node.Right!, target, start, end, hits);
            return;
        }
        for (int i = node.Start; i < node.End; i++)
        {
            int j = order[i];
            if (j >= start && j < end && boxes[j].Intersects(target, tolerance)) hits.Add(j);
        }
    }
}
