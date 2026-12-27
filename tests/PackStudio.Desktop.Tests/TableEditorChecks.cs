using System.Windows;
using System.Windows.Controls;
using Newtonsoft.Json.Linq;
using PackStudio.Core;

namespace PackStudio.Desktop.Tests;
static class TableEditorChecks
{
    static int covered;
    static bool issueCovered;
    static bool checkboxCovered;

    public static async Task EditingAsync(MainWindow window, Workspace workspace)
    {
        var fields = (StackPanel)window.FindName("FieldsPanel");
        var steps = (ListBox)window.FindName("StepList");
        workspace.Select("pbga_wb");
        await Run(window, steps, fields, workspace);
        Verify();
        steps.SelectedValue = "metal_layers";
        window.UpdateLayout();
        var grid = Descendants<DataGrid>(fields).Single(table => table.IsVisible);
        CheckColumnWidths(grid);
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, System.Windows.Threading.DispatcherPriority.ContextIdle);
        CheckColumnWidths(grid);
        NewPackageChecks.Capture(window, "metal-layer-editor.png");
        var thickness = grid.Columns.Single(c => c.SortMemberPath == "thickness");
        void Edit(string text)
        {
            grid.CurrentCell = new(grid.Items[0], thickness);
            grid.ScrollIntoView(grid.Items[0], thickness);
            window.UpdateLayout();
            if (!grid.BeginEdit() || thickness.GetCellContent(grid.Items[0]) is not TextBox editor)
                throw new Exception("cannot begin editing a layer");
            editor.Text = text;
        }
        Edit("-1");
        grid.CommitEdit(DataGridEditingUnit.Row, true);
        if (workspace.Document.Values["metal.layers"]![0]!["thickness"]!.Number() != -1 || workspace.CanExport)
            throw new Exception("committed row must invalidate export and update the project synchronously");
        Edit("-2");
        grid.CancelEdit(DataGridEditingUnit.Cell);
        grid.CancelEdit(DataGridEditingUnit.Row);
        if (workspace.Document.Values["metal.layers"]![0]!["thickness"]!.Number() != -1)
            throw new Exception("cancelled cell changed layer data");
        Edit("-3");
        await window.GenerateCommand.ExecuteAsync(null);
        if (!workspace.IsCurrent || workspace.CanExport || workspace.Document.Values["metal.layers"]![0]!["thickness"]!.Number() != -3 ||
            !workspace.Issues.Any(i => i.ParameterPaths.Contains("metal.layers[0].thickness")))
            throw new Exception("generation did not validate the active editor's input");
        var field = (ParameterField)grid.DataContext;
        workspace.Select("bare_die");
        field.Set(new JArray());
        if (workspace.Document.Values.Property("metal.layers") != null)
            throw new Exception("detached form changed a different project");
        Console.WriteLine("PASS table commit, cancellation, immediate generation and project isolation");
    }

    static void CheckColumnWidths(DataGrid grid)
    {
        foreach (var column in grid.Columns)
        {
            var label = new TextBlock { Text = column.Header.ToString(), FontFamily = grid.FontFamily, FontSize = grid.FontSize };
            label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (column.ActualWidth + 0.5 < label.DesiredSize.Width)
                throw new Exception($"层表列 {column.SortMemberPath} 宽度 {column.ActualWidth:F1} 小于表头文字 {label.DesiredSize.Width:F1}");
        }
    }

    // 表格编辑器：没有选中行时删除按钮禁用，添加与删除都要写回数据。
    public static async Task Run(MainWindow window, ListBox steps, StackPanel fields, Workspace workspace)
    {
        foreach (var step in steps.Items.Cast<WizardStep>())
        {
            steps.SelectedValue = step.Key;
            window.UpdateLayout();
            var grid = Descendants<DataGrid>(fields).FirstOrDefault(table => table.IsVisible);
            if (grid == null)
                continue;
            var boxes = FieldLayoutChecks.CheckBoxes(grid);
            if (boxes.Count > 0 && grid.DataContext is ParameterField booleanTable)
            {
                var box = boxes[0];
                var column = grid.Columns.OfType<DataGridTemplateColumn>().First();
                bool originalChecked = box.IsChecked == true;
                box.IsChecked = !originalChecked;
                if (booleanTable.Value![0]![column.SortMemberPath]!.Value<bool>() != !originalChecked)
                    throw new Exception("table checkbox did not write its toggled value");
                box.IsChecked = originalChecked;
                if (booleanTable.Value![0]![column.SortMemberPath]!.Value<bool>() != originalChecked)
                    throw new Exception("table checkbox did not restore its original value");
                checkboxCovered = true;
            }
            var remove = Descendants<Button>(fields).FirstOrDefault(button => button.Content?.ToString() == "删除选中行")
                ?? throw new Exception(step.Key + ": 表格缺少删除按钮");
            var add = Descendants<Button>(fields).First(button => button.Content?.ToString() == "+ 添加一行");
            int before = grid.Items.Count, stored = StoredRows(workspace);
            if (remove.IsEnabled)
                throw new Exception(step.Key + ": 未选中行时删除按钮应禁用");
            add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();
            if (grid.Items.Count != before + 1 || StoredRows(workspace) != stored + 1)
                throw new Exception(step.Key + ": 添加一行未写回数据");
            if (!remove.IsEnabled)
                throw new Exception(step.Key + ": 选中新行后删除按钮应可用");
            remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();
            if (grid.Items.Count != before || StoredRows(workspace) != stored)
                throw new Exception(step.Key + ": 删除选中行未写回数据");
            if (!issueCovered && grid.DataContext is ParameterField { Key: "metal.layers", Value: JArray original } field && original.Count > 0)
            {
                var invalid = (JArray)original.DeepClone();
                invalid[0]!["thickness"] = -1;
                field.Set(invalid);
                await workspace.GenerateAsync();
                var issue = workspace.Issues.FirstOrDefault(i => i.ParameterPaths.Contains("metal.layers[0].thickness"));
                if (issue == null || !field.HasError || workspace.CanExport) throw new Exception("table cell did not receive a structured issue");
                ((ListBox)((IssuePanel)window.FindName("Diagnostics")).FindName("IssuesList")).SelectedValue = issue;
                window.UpdateLayout();
                var located = Descendants<DataGrid>(fields).First();
                if (located.SelectedIndex != 0 || located.CurrentColumn?.SortMemberPath != "thickness")
                    throw new Exception("table issue did not locate its row and column");
                field.Set(original);
                await workspace.GenerateAsync();
                if (!workspace.CanExport) throw new Exception("table correction did not restore export");
                issueCovered = true;
            }
            covered++;
            return;
        }
    }

    public static void Verify()
    {
        if (covered == 0)
            throw new Exception("没有任何模板覆盖表格的添加与删除");
        if (!issueCovered) throw new Exception("no metal layer cell issue was located");
        if (!checkboxCovered) throw new Exception("no table checkbox edit was checked");
    }

    // 统计方案中各层表的总行数，检查单次增删的写回结果。
    static int StoredRows(Workspace workspace) =>
        workspace.Document.Values.Properties().Sum(p => Count(p.Value));

    static int Count(JToken token) => token switch
    {
        JArray array => array.Count,
        _ => 0
    };

    // 表格可能位于栏目滚动区之外尚未实例化，按逻辑树查找。
    static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is T match)
                yield return match;
            foreach (var nested in Descendants<T>(child))
                yield return nested;
        }
    }
}
