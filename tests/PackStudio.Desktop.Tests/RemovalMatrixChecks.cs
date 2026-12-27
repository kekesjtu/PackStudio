using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Newtonsoft.Json.Linq;
using PackStudio.Core;

namespace PackStudio.Desktop.Tests;
static class RemovalMatrixChecks
{
    public static void CheckScrolling(MainWindow window, Workspace workspace)
    {
        var steps = (ListBox)window.FindName("StepList");
        var fields = (StackPanel)window.FindName("FieldsPanel");
        foreach (string id in new[] { "chip_array", "cbga_fc", "pbga_fc", "pbga_wb" })
        {
            workspace.Select(id);
            Run(window, steps, fields, workspace);
            if (id == "chip_array") CheckBulkSelection(fields, workspace, "bga");
            if (id is "pbga_fc" or "pbga_wb") CheckVias(window, steps, fields, workspace, id);
        }
        var doc = workspace.Catalog.Create(workspace.Catalog.Load("chip_array"));
        var values = doc.Values;
        values["bga.rows"] = values["bga.columns"] = 300;
        values["bga.explicit_removal_enabled"] = true;
        values["bga.omitted_cells"] = new JArray(new JObject { ["row"] = 301, ["column"] = 1 });
        workspace.Load(doc);
        steps.SelectedValue = "solder_removal";
        Pump(window);
        int realized = 0;
        Open(fields, dialog =>
        {
            Pump(dialog);
            var matrix = Matrix(dialog, 300, 300) ?? throw new Exception("large array missing");
            var scroll = Descendants<ScrollViewer>(dialog).Single(v => v.Content is Border b && b.Child == matrix);
            realized = matrix.Children.Count;
            if (realized > 1100 || scroll.ScrollableWidth <= 0 || scroll.ScrollableHeight <= 0)
                throw new Exception("matrix cells are not limited to the visible region");
            Click(matrix.Children.OfType<Border>().First());
            scroll.ScrollToEnd();
            scroll.ScrollToRightEnd();
            Pump(dialog);
            var last = Cell(matrix, 299, 299);
            if (Grid.GetRow(last) != 300 || Grid.GetColumn(last) != 300)
                throw new Exception("末行末列未显示 299x299");
            Click(last);
            Hover(last);
            if (values["bga.omitted_cells"] is not JArray { Count: 1 }) throw new Exception("draft changed live cells");
            NewPackageChecks.Capture(dialog, "removal-large.png");
            dialog.Width = dialog.MinWidth;
            dialog.Height = dialog.MinHeight;
            Pump(dialog);
            CheckAxes(dialog, bottom: false);
            NewPackageChecks.Capture(dialog, "removal-compact.png");
            scroll.ScrollToEnd();
            scroll.ScrollToRightEnd();
            Pump(dialog);
            SetView(dialog, bottom: true);
            Pump(dialog);
            var mirrored = Cell(matrix, 299, 299);
            if (Grid.GetRow(mirrored) != 1 || mirrored.Child.Visibility != Visibility.Hidden ||
                scroll.VerticalOffset != 0 || scroll.HorizontalOffset != scroll.ScrollableWidth)
                throw new Exception("大阵列底视未保持同一孔位或水平滚动位置");
            SetView(dialog, bottom: false);
            Pump(dialog);
            if (Cell(matrix, 299, 299).Child.Visibility != Visibility.Hidden || scroll.VerticalOffset != scroll.ScrollableHeight)
                throw new Exception("恢复俯视后丢失去球选择或原滚动位置");
            Accept(dialog);
        });
        var result = (JArray)values["bga.omitted_cells"]!;
        if (result.Count != 3 || result[0]["row"]!.Value<int>() != 0 || result[1]["row"]!.Value<int>() != 299 ||
            result[1]["column"]!.Value<int>() != 299 || result[2]["row"]!.Value<int>() != 301)
            throw new Exception("scrolling changed the cell indices or discarded a retained out-of-range entry");
        Open(fields, dialog =>
        {
            Descendants<Button>(dialog).Single(b => Equals(b.Content, "清除无效项")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Accept(dialog);
        });
        if (((JArray)values["bga.omitted_cells"]!).Count != 2)
            throw new Exception("clearing out-of-range cells removed valid selections");
        Open(fields, dialog =>
        {
            var matrix = Matrix(dialog, 300, 300)!;
            var scroll = (ScrollViewer)dialog.FindName("MatrixScroll");
            Press(dialog, "全部去除");
            scroll.ScrollToEnd();
            scroll.ScrollToRightEnd();
            Pump(dialog);
            if (Cell(matrix, 299, 299).Child.IsVisible || matrix.Children.Count > 1100)
                throw new Exception("全部去除没有覆盖视口外的单元或破坏了虚拟滚动");
            Press(dialog, "全部保留");
            if (!Cell(matrix, 299, 299).Child.IsVisible) throw new Exception("全部保留没有恢复末尾单元");
            dialog.Close();
        });
        if (((JArray)values["bga.omitted_cells"]!).Count != 2) throw new Exception("关闭弹窗后批量操作泄漏到方案");
        var malformed = workspace.Catalog.Create(workspace.Catalog.Load("pbga_fc"));
        malformed.Values["cover.type"] = new JObject();
        malformed.Values["bga.explicit_removal_enabled"] = true;
        malformed.Values["bga.omitted_cells"] = "bad array";
        workspace.Load(malformed);
        steps.SelectedValue = "solder_removal";
        Pump(window);
        Open(fields, dialog =>
        {
            if (malformed.Values["bga.omitted_cells"]!.Text() != "bad array")
                throw new Exception("a malformed removal list must remain editable until explicitly reset");
            Press(dialog, "全部保留");
            Accept(dialog);
        });
        if (malformed.Values["bga.omitted_cells"] is not JArray { Count: 0 } || malformed.Values["cover.type"] is not JObject)
            throw new Exception("reset did not isolate the malformed removal list");
        malformed.Values["bga.rows"] = 2.5;
        var form = new ParameterForm(workspace);
        if (form.Fields.Single(f => f.Key == "bga.omitted_cells").MatrixRows != 0)
            throw new Exception("a fractional row count was truncated into an editable matrix");
        Console.WriteLine($"PASS matrix editing, scrolling, retained inputs and 300×300 layout ({realized} controls)");
    }

    // 去球矩阵：框选矩形归一化、增删合并与写回顺序；界面按行列数生成格子并可单击切换。
    public static void Run(MainWindow window, ListBox steps, StackPanel fields, Workspace workspace)
    {
        var region = RemovalMatrix.Rectangle((2, 3), (0, 1)).ToList();
        if (region.Count != 9 || region[0] != (0, 1) || region[^1] != (2, 3))
            throw new Exception("框选矩形未按起点与终点归一化");
        HashSet<(int, int)> taken = [(1, 1)];
        RemovalMatrix.ApplyRegion(taken, [(1, 1), (1, 2)], false);
        if (taken.Count != 0)
            throw new Exception("框选恢复未清除选中格子");
        taken.Add((1, 1));
        RemovalMatrix.ApplyRegion(taken, [(1, 2), (2, 2)], true);
        if (!taken.SetEquals([(1, 1), (1, 2), (2, 2)]))
            throw new Exception("框选去除未并入选中格子");
        var ordered = RemovalMatrix.ToJson([(2, 1), (0, 3), (0, 1)]);
        var coordinates = ordered.Select(cell => (cell["row"]!.Value<int>(), cell["column"]!.Value<int>()));
        if (!coordinates.SequenceEqual(new[] { (0, 1), (0, 3), (2, 1) }))
            throw new Exception("去球单元写回顺序不稳定");
        if (steps.Items.Cast<WizardStep>().All(step => step.Key != "solder_removal"))
            return;
        var bga = workspace.Document.Values;
        steps.SelectedValue = "solder_removal";
        window.UpdateLayout();
        int rows = (int)workspace.Document.Values["bga.rows"].Number(), columns = (int)workspace.Document.Values["bga.columns"].Number();
        var balls = Box(fields, "显式去球") ?? throw new Exception("缺少显式去球勾选框");
        balls.IsChecked = true;
        Pump(window);
        if (Matrix(fields, rows, columns) != null || !EditButton(fields).IsEnabled)
            throw new Exception("显式去球未使用编辑按钮和独立弹窗");
        var initial = bga["bga.omitted_cells"]!.DeepClone();
        long revision = workspace.Revision;
        Open(fields, dialog =>
        {
            Pump(dialog);
            var matrix = Matrix(dialog, rows, columns) ?? throw new Exception("去球弹窗缺少对应的矩阵");
            var cells = matrix.Children.OfType<Border>().Where(cell => cell.Tag != null).ToList();
            int visibleRows = cells.Max(Grid.GetRow), visibleColumns = cells.Max(Grid.GetColumn);
            if (visibleRows > rows || visibleColumns > columns ||
                cells.Select(c => (Grid.GetRow(c), Grid.GetColumn(c))).Distinct().Count() != visibleRows * visibleColumns)
                throw new Exception($"去球矩阵可见格子缺失或超出 {rows}×{columns} 范围");
            Click(cells[0]);
            if (cells[0].Child.Visibility == Visibility.Visible) throw new Exception("去球后格子仍为勾选");
            Click(cells[^1]);
            Click(cells[0]);
            if (cells[0].Child.Visibility != Visibility.Visible || cells[^1].Child.Visibility == Visibility.Visible)
                throw new Exception("再次点选未恢复单独的位置");
            dialog.Close();
        });
        if (!JToken.DeepEquals(initial, bga["bga.omitted_cells"]) || workspace.Revision != revision)
            throw new Exception("取消去球修改后改变了原方案");
        Open(fields, dialog =>
        {
            Pump(dialog);
            var cells = Matrix(dialog, rows, columns)!.Children.OfType<Border>().ToList();
            Click(cells[0]);
            Click(cells[^1]);
            Accept(dialog);
        });
        if (bga["bga.omitted_cells"] is not JArray { Count: 2 } || workspace.Revision != revision + 1)
            throw new Exception("去球多次编辑应在确定时一次性写入");
        if (!Descendants<TextBlock>(fields).Any(label => label.Text.Contains("去球名单共 2 项")))
            throw new Exception("确认去球后未在参数区更新名单数量");
        revision = workspace.Revision;
        var selection = bga["bga.omitted_cells"]!.DeepClone();
        balls.IsChecked = false;
        Pump(window);
        if (EditButton(fields).IsEnabled || bga["bga.explicit_removal_enabled"].Flag())
            throw new Exception("显式去球关闭后仍允许编辑");
        balls.IsChecked = true;
        Pump(window);
        if (!EditButton(fields).IsEnabled || workspace.Revision != revision + 2 || !JToken.DeepEquals(selection, bga["bga.omitted_cells"]))
            throw new Exception("显式去球启用关闭未保存开关状态或未保留去除单元");
        Open(fields, dialog =>
        {
            Press(dialog, "全部保留");
            Accept(dialog);
        });
        if (bga["bga.omitted_cells"] is not JArray { Count: 0 })
            throw new Exception("全部保留未清空去球名单");
    }

    static Button ActionButton(RemovalMatrixDialog dialog, string label) =>
        Descendants<Button>(dialog).Single(b => Equals(b.Content, label));

    static void Press(RemovalMatrixDialog dialog, string label)
    {
        var button = ActionButton(dialog, label);
        if (!button.IsEnabled) throw new Exception(label + " 应可用");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump(dialog);
    }

    static void CheckBulkSelection(StackPanel fields, Workspace workspace, string prefix)
    {
        var values = workspace.Document.Values;
        string key = prefix + ".omitted_cells";
        int rows = (int)values[prefix + ".rows"].Number(), columns = (int)values[prefix + ".columns"].Number();
        var original = values.DeepClone();
        long revision = workspace.Revision;
        Open(fields, dialog =>
        {
            var grid = Matrix(dialog, rows, columns)!;
            if (ActionButton(dialog, "全部保留").IsEnabled) throw new Exception("全保留状态仍可重复保留");
            Press(dialog, "全部去除");
            if (ActionButton(dialog, "全部去除").IsEnabled || grid.Children.OfType<Border>().Any(c => c.Child.IsVisible))
                throw new Exception("全部去除后仍有勾选单元或按钮状态错误");
            if (!JToken.DeepEquals(original, values)) throw new Exception("批量操作提前写回方案");
            Accept(dialog);
        });
        if (workspace.Revision != revision + 1 || values[key] is not JArray omitted || omitted.Count != rows * columns ||
            omitted.Where((cell, i) => cell["row"].Number() != i / columns || cell["column"].Number() != i % columns).Any())
            throw new Exception("未一次性写回完整的去除名单");
        workspace.Undo();
        if (!JToken.DeepEquals(original, values)) throw new Exception("无法一步撤销全部去除");
        workspace.Redo();
        Open(fields, dialog =>
        {
            var grid = Matrix(dialog, rows, columns)!;
            if (ActionButton(dialog, "全部去除").IsEnabled) throw new Exception("重做全部去除后再次打开状态有误");
            Press(dialog, "全部保留");
            Press(dialog, "全部去除");
            SetView(dialog, bottom: true);
            Pump(dialog);
            Click(Cell(grid, 0, 0));
            if (!Cell(grid, 0, 0).Child.IsVisible || !ActionButton(dialog, "全部去除").IsEnabled)
                throw new Exception("全部去除后不能恢复单个格子");
            NewPackageChecks.Capture(dialog, prefix + "-bulk.png");
            Accept(dialog);
        });
        if (values[key] is not JArray edited || edited.Count != rows * columns - 1 ||
            edited.Any(c => c["row"].Number() == 0 && c["column"].Number() == 0))
            throw new Exception("全去除后单独保留的位置不正确");
        Open(fields, dialog =>
        {
            Press(dialog, "全部保留");
            Accept(dialog);
        });
        if (!JToken.DeepEquals(original, values)) throw new Exception("全部保留未清空名单或改变了其他参数");
    }

    static void CheckVias(MainWindow window, ListBox steps, StackPanel fields, Workspace workspace, string family)
    {
        var document = workspace.Catalog.Create(workspace.Catalog.Load(family));
        var values = document.Values;
        values["vias.enabled"] = true;
        values["vias.removal_enabled"] = false;
        values["vias.rows"] = 4;
        values["vias.columns"] = 5;
        values["vias.pitch"] = 0.5;
        values["vias.omitted_cells"] = new JArray();
        workspace.Load(document);
        steps.SelectedValue = "thermal_vias";
        Pump(window);
        var removal = Box(fields, "通孔去除") ?? throw new Exception(family + " 缺少通孔去除开关");
        if (EditButton(fields).IsEnabled || Descendants<RemovalMatrix>(fields).Any())
            throw new Exception("未启用通孔去除时不应允许编辑");
        removal.IsChecked = true;
        Pump(window);
        if (!EditButton(fields).IsEnabled || Descendants<RemovalMatrix>(fields).Any())
            throw new Exception("通孔去除应使用编辑按钮和独立弹窗");
        long revision = workspace.Revision;
        var before = values.DeepClone();
        Open(fields, dialog =>
        {
            Pump(dialog);
            if (((Button)dialog.FindName("ImportButton")).IsVisible)
                throw new Exception("通孔不应提供 PACK 焊球文件导入");
            var grid = Matrix(dialog, 4, 5) ?? throw new Exception("通孔去除缺少对应矩阵");
            CheckHeaders(grid, 4, 5);
            var first = Cell(grid, 0, 0);
            Click(first);
            if (first.Child.Visibility == Visibility.Visible || !JToken.DeepEquals(before, values))
                throw new Exception("去孔操作没有只更新弹窗草稿");
            Hover(first);
            CheckAxes(dialog, bottom: false);
            if (family == "pbga_wb") NewPackageChecks.Capture(dialog, "via-top.png");
            dialog.Close();
        });
        if (workspace.Revision != revision || !JToken.DeepEquals(before, values))
            throw new Exception("关闭去孔弹窗改变了原方案");
        Open(fields, dialog =>
        {
            Pump(dialog);
            var grid = Matrix(dialog, 4, 5)!;
            Click(Cell(grid, 0, 0));
            SetView(dialog, bottom: true);
            Pump(dialog);
            CheckHeaders(grid, 4, 5, bottom: true);
            var first = Cell(grid, 0, 0);
            if (Grid.GetRow(first) != 4 || first.Child.Visibility == Visibility.Visible)
                throw new Exception("底视图未随孔位保留去除状态");
            var other = Cell(grid, 1, 4);
            if (Grid.GetRow(other) != 3 || Grid.GetColumn(other) != 5) throw new Exception("底视图孔位映射错误");
            Click(other);
            Hover(other);
            if (family == "pbga_wb") NewPackageChecks.Capture(dialog, "via-bottom.png");
            Accept(dialog);
        });
        var selection = RemovalMatrix.ToJson([(0, 0), (1, 4)]);
        if (workspace.Revision != revision + 1 || !JToken.DeepEquals(values["vias.omitted_cells"], selection) ||
            !Descendants<TextBlock>(fields).Any(label => label.Text.Contains("去孔名单共 2 项")))
            throw new Exception("确定后去孔名单方向、数量或写回次数不正确");
        workspace.Undo();
        if (!JToken.DeepEquals(before, values)) throw new Exception("撤销去孔未恢复原方案");
        workspace.Redo();
        Pump(window);
        if (!JToken.DeepEquals(values["vias.omitted_cells"], selection)) throw new Exception("重做去孔未恢复名单");
        if (family == "pbga_wb") NewPackageChecks.Capture(window, "via-sidebar.png");
        removal.IsChecked = false;
        if (EditButton(fields).IsEnabled || !JToken.DeepEquals(values["vias.omitted_cells"], selection))
            throw new Exception("关闭去孔未保留已选位置");
        removal.IsChecked = true;
        var rowCount = Descendants<NumericEditor>(fields).Single(box => box.DataContext is ParameterField { Key: "vias.rows" });
        rowCount.Text = "3";
        Pump(window);
        Open(fields, dialog =>
        {
            Pump(dialog);
            var grid = Matrix(dialog, 3, 5) ?? throw new Exception("重新打开矩阵未读取当前行列数");
            if (Cell(grid, 1, 4).Child.Visibility == Visibility.Visible) throw new Exception("修改阵列大小后丢失原孔位");
            Press(dialog, "全部保留");
            Accept(dialog);
        });
        if (values["vias.omitted_cells"] is not JArray { Count: 0 }) throw new Exception("全部保留未清空去孔名单");
        CheckBulkSelection(fields, workspace, "vias");
        rowCount.Text = "31";
        Pump(window);
        Open(fields, dialog =>
        {
            if (((Button)dialog.FindName("OkButton")).IsEnabled || !((TextBlock)dialog.FindName("ErrorText")).Text.Contains("30") ||
                ActionButton(dialog, "全部保留").IsEnabled || ActionButton(dialog, "全部去除").IsEnabled)
                throw new Exception("通孔矩阵未遵循孔数上限");
            dialog.Close();
        });
        rowCount.Text = "1";
        Descendants<NumericEditor>(fields).Single(box => box.DataContext is ParameterField { Key: "vias.columns" }).Text = "1";
        Pump(window);
        Open(fields, dialog =>
        {
            Pump(dialog);
            var single = Matrix(dialog, 1, 1)!;
            CheckHeaders(single, 1, 1);
            SetView(dialog, bottom: true);
            CheckHeaders(single, 1, 1, bottom: true);
            if (family == "pbga_wb") NewPackageChecks.Capture(dialog, "via-single.png");
            dialog.Close();
        });
        var enabled = Descendants<CheckBox>(fields).Single(box => box.DataContext is ParameterField { Key: "vias.enabled" });
        enabled.IsChecked = false;
        Pump(window);
        if (Box(fields, "通孔去除") != null || Descendants<Button>(fields).Any(b => b.DataContext is ParameterField { Key: "vias.omitted_cells" }))
            throw new Exception("通孔已关闭，去孔入口仍然可见");
        Console.WriteLine($"PASS {family} via dialog, model axes, cancel, resize, undo/redo and view selection");
    }

    internal static Border Cell(Grid grid, int row, int column) =>
        grid.Children.OfType<Border>().Single(b => Equals(b.Tag, (row, column)));

    internal static void Hover(Border cell)
    {
        cell.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseEnterEvent });
        var highlighted = ((Grid)cell.Parent).Children.OfType<TextBlock>().Where(t => t.Tag is true).ToArray();
        if (highlighted.Length != 2 || !highlighted.Any(t => Grid.GetColumn(t) == Grid.GetColumn(cell)) ||
            !highlighted.Any(t => Grid.GetRow(t) == Grid.GetRow(cell)))
            throw new Exception("悬停时未高亮对应的行号、列号");
    }

    internal static void SetView(RemovalMatrixDialog dialog, bool bottom)
    {
        ((RadioButton)dialog.FindName(bottom ? "BottomView" : "TopView")).IsChecked = true;
        dialog.UpdateLayout();
        CheckAxes(dialog, bottom);
    }

    internal static void CheckAxes(RemovalMatrixDialog dialog, bool bottom)
    {
        var x = (FrameworkElement)dialog.FindName("AxisX");
        var y = (FrameworkElement)dialog.FindName("AxisY");
        var frame = (FrameworkElement)dialog.FindName("MatrixScroll");
        var topLeft = frame.TranslatePoint(new Point(), dialog);
        var xStart = x.TranslatePoint(new Point(), dialog);
        var yStart = y.TranslatePoint(new Point(), dialog);
        var xEnd = x.TranslatePoint(new Point(x.ActualWidth, 0), dialog);
        var yEnd = y.TranslatePoint(new Point(0, y.ActualHeight), dialog);
        if (!x.IsVisible || !y.IsVisible || xStart.Y >= topLeft.Y || yStart.X >= topLeft.X ||
            xEnd.X <= xStart.X || (bottom ? yStart.Y <= yEnd.Y : yStart.Y >= yEnd.Y))
            throw new Exception("矩阵外侧的 X、Y 箭头位置或方向不正确");
    }

    internal static void CheckHeaders(Grid grid, int rows, int columns, bool bottom = false)
    {
        var headers = grid.Children.OfType<TextBlock>().Where(t => t.Text.Length != 0).ToArray();
        var columnText = headers.Where(t => Grid.GetRow(t) == 0).OrderBy(Grid.GetColumn).Select(t => int.Parse(t.Text));
        var rowText = headers.Where(t => Grid.GetColumn(t) == 0).OrderBy(Grid.GetRow).Select(t => int.Parse(t.Text));
        if (!columnText.SequenceEqual(Enumerable.Range(0, columns)) ||
            !rowText.SequenceEqual(bottom ? Enumerable.Range(0, rows).Reverse() : Enumerable.Range(0, rows)))
            throw new Exception("矩阵表头应使用从 0 开始的原始行列号");
    }

    static Button EditButton(StackPanel fields) => Descendants<Button>(fields)
        .Single(b => b.DataContext is ParameterField { Type: "removal_matrix" });

    internal static void Open(StackPanel fields, Action<RemovalMatrixDialog> check) =>
        Program.CheckDialog(EditButton(fields), check);

    internal static void Accept(RemovalMatrixDialog dialog) =>
        ((Button)dialog.FindName("OkButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    static CheckBox? Box(StackPanel fields, string label) => Descendants<CheckBox>(fields).SingleOrDefault(box => box.Content?.ToString() == label);

    static void Pump(Window window)
    {
        window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
        window.UpdateLayout();
    }

    static Grid? Matrix(DependencyObject fields, int rows, int columns) => Descendants<ScrollViewer>(fields)
        .Select(view => view.Content is Border frame ? frame.Child : view.Content).OfType<Grid>()
        .FirstOrDefault(grid => grid.RowDefinitions.Count == rows + 1 && grid.ColumnDefinitions.Count == columns + 1);

    static void Click(Border cell)
    {
        cell.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
        cell.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
    }

    static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        if (root is UIElement { Visibility: not Visibility.Visible }) yield break;
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is UIElement { Visibility: not Visibility.Visible }) continue;
            if (child is T match)
                yield return match;
            foreach (var nested in Descendants<T>(child))
                yield return nested;
        }
    }
}
