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
        }
        var doc = workspace.Catalog.Create(workspace.Catalog.Load("chip_array"));
        var values = doc.Values;
        values["bga.rows"] = values["bga.columns"] = 300;
        values["bga.explicit_removal_enabled"] = true;
        values["bga.omitted_cells"] = new JArray(new JObject { ["row"] = 301, ["column"] = 1 });
        workspace.Load(doc);
        steps.SelectedValue = "solder_removal";
        Pump(window);
        var matrix = Matrix(fields, 300, 300) ?? throw new Exception("large array missing");
        var scroll = Descendants<ScrollViewer>(fields).Single(v => v.Content is Border b && b.Child == matrix);
        if (matrix.Children.Count > 1000 || scroll.ScrollableWidth <= 0 || scroll.ScrollableHeight <= 0)
            throw new Exception("matrix cells are not limited to the visible region");
        Click(matrix.Children.OfType<Border>().First());
        scroll.ScrollToEnd();
        scroll.ScrollToRightEnd();
        Pump(window);
        Click(matrix.Children.OfType<Border>().Single(cell => Grid.GetRow(cell) == 300 && Grid.GetColumn(cell) == 300));
        var result = (JArray)values["bga.omitted_cells"]!;
        if (result.Count != 3 || result[0]["row"]!.Value<int>() != 0 || result[1]["row"]!.Value<int>() != 299 ||
            result[1]["column"]!.Value<int>() != 299 || result[2]["row"]!.Value<int>() != 301)
            throw new Exception("scrolling changed the cell indices or discarded a retained out-of-range entry");
        Descendants<Button>(fields).Single(b => Equals(b.Content, "清除无效项")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (((JArray)values["bga.omitted_cells"]!).Count != 2)
            throw new Exception("clearing out-of-range cells removed valid selections");
        var malformed = workspace.Catalog.Create(workspace.Catalog.Load("pbga_fc"));
        malformed.Values["cover.type"] = new JObject();
        malformed.Values["bga.explicit_removal_enabled"] = true;
        malformed.Values["bga.omitted_cells"] = "bad array";
        workspace.Load(malformed);
        steps.SelectedValue = "solder_removal";
        Pump(window);
        var reset = Descendants<Button>(fields).Single(b => Equals(b.Content, "重置为空"));
        if (!reset.IsEnabled || malformed.Values["bga.omitted_cells"]!.Text() != "bad array")
            throw new Exception("a malformed removal list must remain editable until explicitly reset");
        reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (malformed.Values["bga.omitted_cells"] is not JArray { Count: 0 } || malformed.Values["cover.type"] is not JObject)
            throw new Exception("reset did not isolate the malformed removal list");
        malformed.Values["bga.rows"] = 2.5;
        var form = new ParameterForm(workspace);
        if (form.Fields.Single(f => f.Key == "bga.omitted_cells").MatrixRows != 0)
            throw new Exception("a fractional row count was truncated into an editable matrix");
        Console.WriteLine($"PASS matrix editing, scrolling, retained inputs and 300×300 layout ({matrix.Children.Count} controls)");
    }

    // 去球矩阵：框选矩形归一化、增删合并与写回顺序；界面按行列数生成格子并可单击切换。
    public static void Run(MainWindow window, ListBox steps, StackPanel fields, Workspace workspace)
    {
        var region = RemovalMatrix.Rectangle((2, 3), (0, 1)).ToList();
        if (region.Count != 9 || region[0] != (0, 1) || region[^1] != (2, 3))
            throw new Exception("框选矩形未按起点与终点归一化");
        if (RemovalMatrix.Merge([(1, 1)], [(1, 1), (1, 2)], false).Count != 0)
            throw new Exception("框选恢复未清除选中格子");
        if (RemovalMatrix.Merge([(1, 1)], [(1, 2), (2, 2)], true).Count != 3)
            throw new Exception("框选去除未并入选中格子");
        var ordered = RemovalMatrix.ToJson([(2, 1), (0, 3), (0, 1)]);
        var coordinates = ordered.Select(cell => (cell["row"]!.Value<int>(), cell["column"]!.Value<int>()));
        if (!coordinates.SequenceEqual(new[] { (0, 1), (0, 3), (2, 1) }))
            throw new Exception("去球单元写回顺序不稳定");
        var malformed = new JArray(new JObject { ["row"] = "invalid", ["column"] = 0 });
        JArray? correction = null;
        var malformedView = RemovalMatrix.Build(malformed, 2, 2, value => correction = value);
        if (correction != null || malformed[0]!["row"]!.Value<string>() != "invalid")
            throw new Exception("displaying invalid matrix coordinates modified their input");
        var clearMalformed = Descendants<Button>(malformedView).Single(button => button.Content?.ToString() == "重置为空");
        if (!clearMalformed.IsEnabled) throw new Exception("invalid matrix coordinates cannot be explicitly cleared");
        clearMalformed.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (correction?.Count != 0) throw new Exception("explicit matrix reset did not clear invalid coordinates");

        if (steps.Items.Cast<WizardStep>().All(step => step.Key != "solder_removal"))
            return;
        var bga = workspace.Document.Values;
        steps.SelectedValue = "solder_removal";
        window.UpdateLayout();
        int rows = (int)workspace.Document.Values["bga.rows"].Number(), columns = (int)workspace.Document.Values["bga.columns"].Number();
        var balls = Box(fields, "显式去球") ?? throw new Exception("缺少显式去球勾选框");
        balls.IsChecked = true;
        Pump(window);
        var matrix = Matrix(fields, rows, columns) ?? throw new Exception("去球单元缺少行列数对应的矩阵");
        var cells = matrix.Children.OfType<Border>().Where(cell => cell.Tag != null).ToList();
        int visibleRows = cells.Max(Grid.GetRow), visibleColumns = cells.Max(Grid.GetColumn);
        if (visibleRows > rows || visibleColumns > columns ||
            cells.Select(c => (Grid.GetRow(c), Grid.GetColumn(c))).Distinct().Count() != visibleRows * visibleColumns)
            throw new Exception($"去球矩阵可见格子缺失或超出 {rows}×{columns} 范围");
        Click(cells[0]);
        if ((bga["bga.omitted_cells"] as JArray ?? []).Count != 1)
            throw new Exception("单击矩阵格子未写入去球单元");
        Click(cells[cells.Count - 1]);
        if ((bga["bga.omitted_cells"] as JArray ?? []).Count != 2)
            throw new Exception("分散点选未保留已去除格子");
        Click(cells[0]);
        if ((bga["bga.omitted_cells"] as JArray ?? []).Count != 1)
            throw new Exception("再次单击矩阵格子未恢复焊球");
        long revision = workspace.Revision;
        var selection = bga["bga.omitted_cells"]!.DeepClone();
        balls.IsChecked = false;
        Pump(window);
        if (Reset(fields) != null || bga["bga.explicit_removal_enabled"].Flag()) throw new Exception("关闭显式去球后矩阵仍可见或开关仍生效");
        balls.IsChecked = true;
        Pump(window);
        if (Reset(fields) == null || workspace.Revision != revision + 2 || !JToken.DeepEquals(selection, bga["bga.omitted_cells"]))
            throw new Exception("显式去球启用关闭未保存开关状态或未保留去除单元");
        var reset = Descendants<Button>(fields).SingleOrDefault(button => button.Content?.ToString() == "重置为空")
            ?? throw new Exception("去球矩阵缺少重置按钮");
        reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if ((bga["bga.omitted_cells"] as JArray ?? []).Count != 0)
            throw new Exception("重置按钮未清空去球单元");

        if (steps.Items.Cast<WizardStep>().All(step => step.Key != "thermal_vias"))
            return;
        steps.SelectedValue = "thermal_vias";
        window.UpdateLayout();
        if (NumericBox(fields, "通孔 Y 方向数量") == null)
            return;
        if (workspace.Document.TemplateId == "qfn")
        {
            if (Reset(fields) != null) throw new Exception("QFN must not offer via removal");
            return;
        }
        var removal = RemovalBox(fields) ?? throw new Exception("PBGA missing via removal toggle");
        if (Reset(fields) != null) throw new Exception("disabled via matrix is visible");
        removal.IsChecked = true;
        Pump(window);
        int viaColumns = (int)workspace.Document.Values["vias.columns"].Number();
        int viaRows = (int)workspace.Document.Values["vias.rows"].Number();
        if (Matrix(fields, viaRows, viaColumns) == null || Reset(fields) == null)
            throw new Exception("PBGA via selection matrix must be directly available");
        var rowCount = NumericBox(fields, "通孔 Y 方向数量") ?? throw new Exception("去通孔单元缺少通孔行数字段");
        string original = rowCount.Text;
        rowCount.Text = "3";
        window.UpdateLayout();
        var viaMatrix = Matrix(fields, 3, viaColumns);
        if (viaMatrix == null || viaMatrix.Children.OfType<Border>().Max(Grid.GetRow) != 3)
            throw new Exception("去孔矩阵未随阵列行列数重建");
        Click(viaMatrix.Children.OfType<Border>().First(cell => cell.Tag != null));
        if ((workspace.Document.Values["vias.omitted_cells"] as JArray ?? []).Count != 1)
            throw new Exception("去孔单元未写回文档");
        Reset(fields)!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        rowCount.Text = original;
        window.UpdateLayout();
        removal.IsChecked = false;
        Pump(window);
        if (Reset(fields) != null) throw new Exception("disabled via matrix remains visible");
        var enabled = Descendants<CheckBox>(fields).Single(box => box.Content?.ToString()?.Contains("热通孔") == true);
        enabled.IsChecked = false;
        Pump(window);
        if (Descendants<CheckBox>(fields).Count() != 1 || RemovalBox(fields) != null)
            throw new Exception("未启用热通孔时仍有参数控件");
        Descendants<CheckBox>(fields).Single().IsChecked = true;
        Pump(window);
    }

    static CheckBox? RemovalBox(StackPanel fields) => Box(fields, "通孔去除");

    static CheckBox? Box(StackPanel fields, string label) => Descendants<CheckBox>(fields).SingleOrDefault(box => box.Content?.ToString() == label);

    static Button? Reset(StackPanel fields) => Descendants<Button>(fields).FirstOrDefault(button => button.Content?.ToString() == "重置为空");

    static void Pump(Window window)
    {
        window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
        window.UpdateLayout();
    }

    static Grid? Matrix(StackPanel fields, int rows, int columns) => Descendants<ScrollViewer>(fields)
        .Select(view => view.Content is Border frame ? frame.Child : view.Content).OfType<Grid>()
        .FirstOrDefault(grid => grid.RowDefinitions.Count == rows + 1 && grid.ColumnDefinitions.Count == columns + 1);

    static TextBox? NumericBox(StackPanel fields, string label) => fields.Children.OfType<Grid>()
        .Where(row => row.Children.OfType<DockPanel>().SelectMany(panel => panel.Children.OfType<TextBlock>()).Any(text => text.Text == label) ||
            row.Children.OfType<TextBlock>().Any(text => text.Text == label))
        .SelectMany(row => Descendants<TextBox>(row)).FirstOrDefault();

    static void Click(Border cell)
    {
        cell.RaiseEvent(Mouse(MouseButtonEvent.LeftDown, UIElement.MouseLeftButtonDownEvent));
        cell.RaiseEvent(Mouse(MouseButtonEvent.LeftUp, UIElement.MouseLeftButtonUpEvent));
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

    enum MouseButtonEvent { LeftDown, LeftUp }

    static MouseButtonEventArgs Mouse(MouseButtonEvent kind, RoutedEvent routed) =>
        new(System.Windows.Input.Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routed };
}
