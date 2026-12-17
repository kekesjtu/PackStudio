using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Newtonsoft.Json.Linq;

namespace PackStudio.Desktop;

public static class RemovalMatrix
{
    const double CellSize = 17;
    static readonly SolidColorBrush Line = new(Color.FromRgb(0x9A, 0xA3, 0xAE));
    static readonly SolidColorBrush Taken = new(Color.FromRgb(0x6F, 0x7F, 0x8E));
    static readonly SolidColorBrush AddPreview = new(Color.FromRgb(0x9E, 0xC2, 0xE8));
    static readonly SolidColorBrush RemovePreview = new(Color.FromRgb(0xD5, 0xD9, 0xDD));

    public static FrameworkElement Build(JArray cells, int rows, int columns, Action<JArray> apply)
    {
        if (rows <= 0 || columns <= 0)
            return new TextBlock { Text = "先填写阵列行列数。", Foreground = Brushes.SlateGray, TextWrapping = TextWrapping.Wrap };

        var taken = new HashSet<(int Row, int Column)>();
        var invalid = new List<JToken>();
        var anchor = (Row: 0, Column: 0);
        var corner = anchor;
        bool adding = true, dragging = false;
        var caption = new TextBlock { Foreground = Brushes.DimGray, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        var reset = new Button { Content = "重置为空", Padding = new(8, 3, 8, 3), Margin = new(8, 0, 0, 6) };
        var clearInvalid = new Button { Content = "清除无效项", Padding = new(8, 3, 8, 3), Margin = new(8, 0, 0, 6) };
        var head = new DockPanel { Margin = new(0, 0, 0, 5) };
        DockPanel.SetDock(reset, Dock.Right);
        DockPanel.SetDock(clearInvalid, Dock.Right);
        head.Children.Add(reset);
        head.Children.Add(clearInvalid);
        head.Children.Add(caption);

        var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Left, Background = Brushes.Transparent };
        var body = new List<Border>();
        for (int column = 0; column <= columns; column++)
            grid.ColumnDefinitions.Add(new() { Width = new GridLength(CellSize) });
        for (int row = 0; row <= rows; row++)
            grid.RowDefinitions.Add(new() { Height = new GridLength(CellSize) });
        var scroll = new ScrollViewer
        {
            Content = new Border { BorderBrush = Line, BorderThickness = new(1), HorizontalAlignment = HorizontalAlignment.Left, Child = grid },
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = 240,
            ToolTip = "单击切换单个格子，按住左键拖动可框选整块。"
        };

        void Report()
        {
            caption.Text = $"已去除 {taken.Count} / {rows * columns} 格" +
                (invalid.Count > 0 ? $"（{invalid.Count} 项超出范围、重复或无效）" : "");
            reset.IsEnabled = taken.Count > 0 || invalid.Count > 0;
            clearInvalid.Visibility = invalid.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void ReadCells(JArray source)
        {
            taken.Clear();
            invalid.Clear();
            foreach (var cell in source)
            {
                if (cell is not JObject coordinate || !Index(coordinate["row"], rows, out int row) ||
                    !Index(coordinate["column"], columns, out int column) || !taken.Add((row, column)))
                    invalid.Add(cell);
            }
            Report();
            Repaint();
        }

        void Save()
        {
            Report();
            Repaint();
            var values = ToJson(taken);
            // 临时缩小阵列后，编辑其他位置仍保留超出范围的原始输入。
            foreach (var cell in invalid) values.Add(cell);
            apply(values);
        }

        void Repaint()
        {
            foreach (var cell in body)
            {
                var key = ((int Row, int Column))cell.Tag;
                bool preview = dragging && key.Row >= Math.Min(anchor.Row, corner.Row) && key.Row <= Math.Max(anchor.Row, corner.Row)
                    && key.Column >= Math.Min(anchor.Column, corner.Column) && key.Column <= Math.Max(anchor.Column, corner.Column);
                cell.Background = preview ? adding ? AddPreview : RemovePreview : taken.Contains(key) ? Taken : Brushes.White;
            }
        }

        // 只为视口和边缘的单元分配控件，滚动时复用；行列标题固定在视口上方和左侧。
        var headers = new List<TextBlock>();
        void LayoutCells()
        {
            if (scroll.ViewportWidth <= 0 || scroll.ViewportHeight <= 0) return;
            int firstRow = (int)(scroll.VerticalOffset / CellSize);
            int firstColumn = (int)(scroll.HorizontalOffset / CellSize);
            int endRow = Math.Min(rows, firstRow + (int)Math.Ceiling(scroll.ViewportHeight / CellSize));
            int endColumn = Math.Min(columns, firstColumn + (int)Math.Ceiling(scroll.ViewportWidth / CellSize));
            int headerCount = 0, cellCount = 0;

            void Header(int row, int column, string text)
            {
                if (headerCount == headers.Count)
                {
                    var label = new TextBlock
                    {
                        FontSize = 8, Foreground = Brushes.DimGray, Background = Brushes.White,
                        TextAlignment = TextAlignment.Center, Padding = new(0, 2, 0, 0)
                    };
                    Panel.SetZIndex(label, 1);
                    grid.Children.Add(label);
                    headers.Add(label);
                }
                var header = headers[headerCount++];
                header.Text = text;
                Grid.SetRow(header, row);
                Grid.SetColumn(header, column);
                header.RenderTransform = new TranslateTransform(column == firstColumn ? scroll.HorizontalOffset % CellSize : 0,
                    row == firstRow ? scroll.VerticalOffset % CellSize : 0);
            }
            for (int col = firstColumn; col < endColumn; col++)
                Header(firstRow, col + 1, (col + 1).ToString());
            for (int row = firstRow; row < endRow; row++)
            {
                Header(row + 1, firstColumn, (row + 1).ToString());
                for (int col = firstColumn; col < endColumn; col++)
                {
                    if (cellCount == body.Count)
                    {
                        var border = new Border { BorderBrush = Line, BorderThickness = new(0, 0, 1, 1) };
                        border.MouseLeftButtonDown += Begin;
                        border.MouseLeftButtonUp += End;
                        grid.Children.Add(border);
                        body.Add(border);
                    }
                    var cell = body[cellCount++];
                    Grid.SetRow(cell, row + 1);
                    Grid.SetColumn(cell, col + 1);
                    cell.Tag = (row, col);
                    cell.ToolTip = $"第 {row + 1} 行 第 {col + 1} 列";
                }
            }
            Header(firstRow, firstColumn, "");
            Trim(headers, headerCount);
            Trim(body, cellCount);
            Repaint();
        }

        void Trim<T>(List<T> elements, int count) where T : UIElement
        {
            while (elements.Count > count)
            {
                grid.Children.Remove(elements[^1]);
                elements.RemoveAt(elements.Count - 1);
            }
        }

        void Commit()
        {
            if (!dragging) return;
            dragging = false;
            taken = Merge(taken, Rectangle(anchor, corner), adding);
            Save();
        }

        void Begin(object sender, MouseButtonEventArgs e)
        {
            var cell = (Border)sender;
            anchor = corner = ((int, int))cell.Tag;
            adding = !taken.Contains(anchor);
            dragging = true;
            cell.CaptureMouse();
            Repaint();
        }
        void End(object sender, MouseButtonEventArgs e)
        {
            Commit();
            ((Border)sender).ReleaseMouseCapture();
        }

        scroll.ScrollChanged += (_, _) => LayoutCells();
        grid.MouseMove += (_, e) =>
        {
            if (!dragging || e.LeftButton != MouseButtonState.Pressed) return;
            if (grid.InputHitTest(e.GetPosition(grid)) is Border { Tag: ValueTuple<int, int> key } && key != corner)
            {
                corner = key;
                Repaint();
            }
        };
        grid.LostMouseCapture += (_, _) => Commit();
        reset.Click += (_, _) => { taken.Clear(); invalid.Clear(); Save(); };
        clearInvalid.Click += (_, _) => { invalid.Clear(); Save(); };
        ReadCells(cells);
        return new RemovalMatrixView(ReadCells) { Children = { head, scroll } };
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

    public static HashSet<(int Row, int Column)> Merge(IEnumerable<(int Row, int Column)> taken, IEnumerable<(int Row, int Column)> region, bool adding)
    {
        var result = new HashSet<(int Row, int Column)>(taken);
        if (adding)
            result.UnionWith(region);
        else
            result.ExceptWith(region);
        return result;
    }

    public static JArray ToJson(IEnumerable<(int Row, int Column)> taken) =>
        new(taken.OrderBy(c => c.Row).ThenBy(c => c.Column).Select(c => (JToken)new JObject { ["row"] = c.Row, ["column"] = c.Column }));
}
