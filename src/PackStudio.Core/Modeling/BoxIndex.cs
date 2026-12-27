using System.Numerics;

namespace PackStudio.Core;

// Keep the validation tolerance and the decimal PTA lattice in their own coordinate types.
internal readonly record struct Bounds3<T>(T X, T Y, T Z, T Right, T Back, T Top) where T : INumber<T>
{
    public Bounds3<T> Union(in Bounds3<T> b) => new(T.Min(X, b.X), T.Min(Y, b.Y), T.Min(Z, b.Z),
        T.Max(Right, b.Right), T.Max(Back, b.Back), T.Max(Top, b.Top));

    public bool Intersects(in Bounds3<T> b, T tolerance)
    {
        if (T.IsZero(tolerance))
            return X < b.Right && Right > b.X && Y < b.Back && Back > b.Y && Z < b.Top && Top > b.Z;
        return T.Min(Right, b.Right) - T.Max(X, b.X) > tolerance &&
            T.Min(Back, b.Back) - T.Max(Y, b.Y) > tolerance &&
            T.Min(Top, b.Top) - T.Max(Z, b.Z) > tolerance;
    }
}

internal sealed class BoxIndex<T> where T : INumber<T>
{
    const int LeafSize = 8;
    static readonly T Two = T.CreateChecked(2);
    sealed record Node(Bounds3<T> Bounds, int Start, int End, int MinIndex, int MaxIndex,
        Node? Left = null, Node? Right = null);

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
        int min = order[start], max = min;
        var bounds = boxes[min];
        for (int i = start + 1; i < end; i++)
        {
            int index = order[i];
            min = Math.Min(min, index);
            max = Math.Max(max, index);
            bounds = bounds.Union(boxes[index]);
        }
        int count = end - start;
        if (count <= LeafSize) return new(bounds, start, end, min, max);

        // 只需要空间分区，不必对每一层重新排序。极偏分布、共用原点或舍入重合时
        // 按数量平分，限制树深。查询结果仍按输入序号返回。
        T dx = bounds.Right - bounds.X, dy = bounds.Back - bounds.Y, dz = bounds.Top - bounds.Z;
        int axis = dz > T.Max(dx, dy) ? 2 : dy > dx ? 1 : 0;
        T split = axis switch { 0 => bounds.X + dx / Two, 1 => bounds.Y + dy / Two, _ => bounds.Z + dz / Two };
        int middle = start;
        for (int i = start; i < end; i++)
        {
            ref readonly var box = ref boxes[order[i]];
            T position = axis switch { 0 => box.X, 1 => box.Y, _ => box.Z };
            if (position >= split) continue;
            (order[i], order[middle]) = (order[middle], order[i]);
            middle++;
        }
        if (Math.Min(middle - start, end - middle) < count / 8) middle = start + count / 2;
        return new(bounds, start, end, min, max, Build(start, middle), Build(middle, end));
    }

    // Return original indices in input order, so diagnostics and PTA priorities stay deterministic.
    public void Query(int index, int start, int end, List<int> hits)
    {
        hits.Clear();
        if (root != null && start < end) Search(root, boxes[index], start, end, hits);
        if (hits.Count > 1) hits.Sort();
    }

    void Search(Node node, in Bounds3<T> target, int start, int end, List<int> hits)
    {
        if (node.MaxIndex < start || node.MinIndex >= end || !node.Bounds.Intersects(target, tolerance)) return;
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
