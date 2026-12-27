using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Newtonsoft.Json.Linq;

namespace PackStudio.Desktop;

public sealed class RemovalMatrix : Grid
{
    internal int CellSize { get; }
    static readonly Geometry Tick = Geometry.Parse("M0 4 L3.5 7.5 L10.5 0");
    static readonly SolidColorBrush Line = new(Color.FromRgb(0xB2, 0xC3, 0xD3));
    static readonly SolidColorBrush Taken = new(Color.FromRgb(0x6F, 0x7F, 0x8E));
    static readonly SolidColorBrush AddPreview = new(Color.FromRgb(0x9E, 0xC2, 0xE8));
    static readonly SolidColorBrush RemovePreview = new(Color.FromRgb(0xD5, 0xD9, 0xDD));

    readonly ScrollViewer scroll;
    readonly int rows, columns;
    // 批量操作切换默认状态，只保存与默认状态不同的格子。
    readonly HashSet<(int Row, int Column)> exceptions = [];
    bool omitByDefault;
    readonly List<JToken> invalid = [];
    readonly List<TextBlock> headers = [];
    readonly List<Border> body = [];
    readonly TranslateTransform cursor = new();
    readonly System.Windows.Shapes.Rectangle outline = new()
    {
        IsHitTestVisible = false, StrokeThickness = 2, Visibility = Visibility.Hidden
    };
    JArray? currentCells;
    (int Row, int Column) anchor, corner;
    bool adding, dragging, bottomView;

    internal int OmittedCount => omitByDefault ? rows * columns - exceptions.Count : exceptions.Count;
    internal int InvalidCount => invalid.Count;
    internal event Action? Changed;

    internal RemovalMatrix(ScrollViewer scroll, int rows, int columns)
    {
        this.scroll = scroll;
        this.rows = rows;
        this.columns = columns;
        CellSize = Math.Max(rows, columns) <= 10 ? 34 : 26;
        Background = Brushes.Transparent;
        for (int column = 0; column <= columns; column++)
            ColumnDefinitions.Add(new() { Width = new GridLength(CellSize) });
        for (int row = 0; row <= rows; row++)
            RowDefinitions.Add(new() { Height = new GridLength(CellSize) });
        outline.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "AccentInk");
        outline.RenderTransform = cursor;
        SetZIndex(outline, 1);
        Children.Add(outline);
        scroll.ScrollChanged += (_, _) => LayoutCells();
        Loaded += (_, _) => LayoutCells();
        MouseMove += Drag;
        LostMouseCapture += (_, _) => Commit();
    }

    internal void SetBottomView(bool fromBottom)
    {
        if (bottomView == fromBottom) return;
        bottomView = fromBottom;
        // 绕 X 轴翻转视图。列号、原始行号和存储的去除位置不变。
        scroll.ScrollToVerticalOffset(scroll.ScrollableHeight - scroll.VerticalOffset);
        LayoutCells();
    }

    internal void ReadCells(JArray source)
    {
        currentCells = source;
        omitByDefault = false;
        exceptions.Clear();
        invalid.Clear();
        foreach (var cell in source)
        {
            if (cell is not JObject coordinate || !Index(coordinate["row"], rows, out int row) ||
                !Index(coordinate["column"], columns, out int column) || !exceptions.Add((row, column)))
                invalid.Add(cell);
        }
        Repaint();
        Changed?.Invoke();
    }

    // 弹窗只编辑选择集合，确认时才构造一次完整名单。缩小阵列后保留越界项，直到用户主动清除。
    internal JArray Cells
    {
        get
        {
            if (currentCells != null) return currentCells;
            currentCells = omitByDefault
                ? WriteCells(Rectangle((0, 0), (rows - 1, columns - 1)).Where(IsOmitted))
                : ToJson(exceptions);
            foreach (var cell in invalid) currentCells.Add(cell);
            return currentCells;
        }
    }

    bool IsOmitted((int Row, int Column) cell) => omitByDefault != exceptions.Contains(cell);

    internal void SetAll(bool omit)
    {
        omitByDefault = omit;
        exceptions.Clear();
        invalid.Clear();
        SelectionChanged();
    }

    internal void ClearInvalid()
    {
        invalid.Clear();
        SelectionChanged();
    }

    void SelectionChanged()
    {
        currentCells = null;
        Repaint();
        Changed?.Invoke();
    }

    void Repaint()
    {
        int top = Math.Min(anchor.Row, corner.Row), bottom = Math.Max(anchor.Row, corner.Row);
        int left = Math.Min(anchor.Column, corner.Column), right = Math.Max(anchor.Column, corner.Column);
        foreach (var cell in body)
        {
            var key = ((int Row, int Column))cell.Tag;
            bool preview = dragging && key.Row >= top && key.Row <= bottom && key.Column >= left && key.Column <= right;
            bool omitted = preview ? adding : IsOmitted(key);
            var fill = preview ? adding ? AddPreview : RemovePreview : omitted ? Taken : Brushes.White;
            cell.Child.Visibility = omitted ? Visibility.Hidden : Visibility.Visible;
            if (cell.Background != fill) cell.Background = fill;
        }
    }

    // 只实例化视口和边缘的格子。网格中的第 0 行和第 0 列留给固定表头。
    void LayoutCells()
    {
        if (scroll.ViewportWidth <= 0 || scroll.ViewportHeight <= 0) return;
        int firstRow = (int)(scroll.VerticalOffset / CellSize);
        int firstColumn = (int)(scroll.HorizontalOffset / CellSize);
        int endRow = Math.Min(rows, firstRow + (int)Math.Ceiling(scroll.ViewportHeight / CellSize));
        int endColumn = Math.Min(columns, firstColumn + (int)Math.Ceiling(scroll.ViewportWidth / CellSize));
        int headerCount = 0, cellCount = 0;
        Border? hovered = null;

        void Header(int row, int column, string text)
        {
            if (headerCount == headers.Count)
            {
                var label = new TextBlock
                {
                    FontFamily = new("Segoe UI"), FontSize = 13, TextAlignment = TextAlignment.Center,
                    RenderTransform = new TranslateTransform()
                };
                label.SetResourceReference(TextBlock.ForegroundProperty, "MutedInk");
                label.SetResourceReference(TextBlock.BackgroundProperty, "SubtleSurface");
                SetZIndex(label, 2);
                Children.Add(label);
                headers.Add(label);
            }
            var header = headers[headerCount++];
            // 滚动边缘的行列号在可见部分内居中，空间不足时隐藏，避免将残缺的尾数误读为另一列。
            bool across = row == firstRow;
            double start = across ? column * CellSize - scroll.HorizontalOffset : row * CellSize - scroll.VerticalOffset;
            double viewport = across ? scroll.ViewportWidth : scroll.ViewportHeight;
            double leading = Math.Max(0, CellSize - start);
            double trailing = Math.Max(0, start + CellSize - viewport + 1);
            const double lineHeight = 18;
            if (CellSize - leading - trailing < (across ? text.Length * 8 : lineHeight)) text = "";
            header.Padding = text.Length == 0 ? new Thickness() : across
                ? new(leading, (CellSize - lineHeight) / 2, trailing, 0)
                : new(0, Math.Max(0, (CellSize - lineHeight + leading - trailing) / 2), 0, 0);
            header.Text = text;
            SetRow(header, row);
            SetColumn(header, column);
            var position = (TranslateTransform)header.RenderTransform;
            position.X = column == firstColumn ? scroll.HorizontalOffset % CellSize : 0;
            position.Y = row == firstRow ? scroll.VerticalOffset % CellSize : 0;
        }

        for (int col = firstColumn; col < endColumn; col++)
            Header(firstRow, col + 1, col.ToString());
        for (int line = firstRow; line < endRow; line++)
        {
            int row = bottomView ? rows - 1 - line : line;
            Header(line + 1, firstColumn, row.ToString());
            for (int col = firstColumn; col < endColumn; col++)
            {
                if (cellCount == body.Count) AddCell();
                var cell = body[cellCount++];
                if (cell.IsMouseOver) hovered = cell;
                if (GetRow(cell) != line + 1) SetRow(cell, line + 1);
                if (GetColumn(cell) != col + 1) SetColumn(cell, col + 1);
                if (cell.Tag is not ValueTuple<int, int> current || current != (row, col))
                    cell.Tag = (row, col);
            }
        }
        Header(firstRow, firstColumn, "");
        Trim(headers, headerCount);
        Trim(body, cellCount);
        PointAt(hovered);
        Repaint();
    }

    void AddCell()
    {
        var tick = new System.Windows.Shapes.Path
        {
            Data = Tick, IsHitTestVisible = false, StrokeThickness = 1.8,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        tick.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "AccentInk");
        var cell = new Border
        {
            BorderBrush = Line, BorderThickness = new(0, 0, 1, 1),
            Cursor = Cursors.Hand, Child = tick
        };
        cell.MouseLeftButtonDown += Begin;
        cell.MouseLeftButtonUp += End;
        cell.MouseEnter += EnterCell;
        cell.MouseLeave += LeaveCell;
        Children.Add(cell);
        body.Add(cell);
    }

    void EnterCell(object sender, MouseEventArgs e) => PointAt((Border)sender);
    void LeaveCell(object sender, MouseEventArgs e) => PointAt(null);

    void PointAt(Border? cell)
    {
        int line = cell == null ? -1 : GetRow(cell);
        int column = cell == null ? -1 : GetColumn(cell);
        foreach (var label in headers)
        {
            bool active = GetRow(label) == line || GetColumn(label) == column;
            if (active == (label.Tag is true)) continue;
            label.Tag = active;
            label.SetResourceReference(TextBlock.BackgroundProperty, active ? "SelectedSurface" : "SubtleSurface");
            label.SetResourceReference(TextBlock.ForegroundProperty, active ? "AccentInk" : "MutedInk");
        }
        if (cell == null)
        {
            outline.Visibility = Visibility.Hidden;
            return;
        }
        // 移动描边不改变单元格的边框宽度，也不触发矩阵重新排版。
        cursor.X = column * CellSize;
        cursor.Y = line * CellSize;
        outline.Visibility = Visibility.Visible;
    }

    void Trim<T>(List<T> elements, int count) where T : UIElement
    {
        while (elements.Count > count)
        {
            Children.Remove(elements[^1]);
            elements.RemoveAt(elements.Count - 1);
        }
    }

    void Commit()
    {
        if (!dragging) return;
        dragging = false;
        ApplyRegion(exceptions, Rectangle(anchor, corner), adding != omitByDefault);
        SelectionChanged();
    }

    void Begin(object sender, MouseButtonEventArgs e)
    {
        var cell = (Border)sender;
        anchor = corner = ((int, int))cell.Tag;
        adding = !IsOmitted(anchor);
        dragging = true;
        if (cell.CaptureMouse()) Repaint();
        else Commit();
    }

    void Drag(object sender, MouseEventArgs e)
    {
        if (!dragging || e.LeftButton != MouseButtonState.Pressed) return;
        if (InputHitTest(e.GetPosition(this)) is Border { Tag: ValueTuple<int, int> key } cell && key != corner)
        {
            corner = key;
            PointAt(cell);
            Repaint();
        }
    }

    void End(object sender, MouseButtonEventArgs e)
    {
        Commit();
        ((Border)sender).ReleaseMouseCapture();
    }

    static bool Index(JToken? value, int limit, out int index)
    {
        index = 0;
        if (value?.Type is not (JTokenType.Integer or JTokenType.Float)) return false;
        double number = (double)value;
        if (!(number >= 0 && number < limit) || number != Math.Truncate(number)) return false;
        index = (int)number;
        return true;
    }

    public static IEnumerable<(int Row, int Column)> Rectangle((int Row, int Column) anchor, (int Row, int Column) corner)
    {
        for (int row = Math.Min(anchor.Row, corner.Row); row <= Math.Max(anchor.Row, corner.Row); row++)
            for (int column = Math.Min(anchor.Column, corner.Column); column <= Math.Max(anchor.Column, corner.Column); column++)
                yield return (row, column);
    }

    public static void ApplyRegion(HashSet<(int Row, int Column)> taken, IEnumerable<(int Row, int Column)> region, bool adding)
    {
        if (adding)
            taken.UnionWith(region);
        else
            taken.ExceptWith(region);
    }

    public static JArray ToJson(IEnumerable<(int Row, int Column)> taken) =>
        WriteCells(taken.OrderBy(c => c.Row).ThenBy(c => c.Column));

    static JArray WriteCells(IEnumerable<(int Row, int Column)> ordered) =>
        new(ordered.Select(c => new JObject { ["row"] = c.Row, ["column"] = c.Column }));
}
