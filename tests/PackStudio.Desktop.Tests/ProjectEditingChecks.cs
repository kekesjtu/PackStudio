using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Newtonsoft.Json.Linq;
using PackStudio.Core;

namespace PackStudio.Desktop.Tests;

static class ProjectEditingChecks
{
    static void Check(bool result, string message)
    {
        if (!result) throw new Exception(message);
    }

    public static async Task Run(MainWindow window, Workspace workspace)
    {
        var fields = (StackPanel)window.FindName("FieldsPanel");
        var steps = (ListBox)window.FindName("StepList");
        var undo = (Fluent.Button)window.FindName("UndoButton");
        var redo = (Fluent.Button)window.FindName("RedoButton");
        void Select(string step)
        {
            steps.SelectedValue = step;
            window.UpdateLayout();
        }
        IEnumerable<T> Children<T>() where T : FrameworkElement =>
            WorkspaceChecks.Descendants(fields).OfType<T>().Where(v => v.IsVisible);
        NumericEditor Input(string key) => Children<NumericEditor>().Single(e => e.DataContext is ParameterField f && f.Key == key);
        static void Click(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        workspace.Select("bare_die");
        await workspace.GenerateAsync();
        Check(!workspace.CanUndo && !workspace.CanRedo && workspace.CanExport, "新工程应当有干净的操作历史");
        string initial = workspace.DesignName;
        workspace.DesignName = "新";
        workspace.DesignName = "新芯片";
        Select("die");
        var length = Input("die.length");
        double original = workspace.Document.Values["die.length"].Number();
        length.Text = "4";
        length.Text = "4.";
        length.Text = "4.41";
        Select("modeling");
        window.UpdateLayout();
        Check(undo.IsEnabled && !redo.IsEnabled && !workspace.CanExport, "编辑状态未更新功能区");
        Click(undo);
        Check(workspace.Document.Values["die.length"].Number() == original &&
              workspace.DesignName == "新芯片" && steps.SelectedValue?.ToString() == "die" &&
              Input("die.length").Text == original.ToString(System.Globalization.CultureInfo.InvariantCulture), "撤销未合并连续输入或未刷新编辑框");
        Click(undo);
        Check(workspace.DesignName == initial && !workspace.CanUndo && workspace.CanRedo, "设计名称未恢复");
        Click(redo);
        Click(redo);
        Check(workspace.DesignName == "新芯片" && workspace.Document.Values["die.length"].Number() == 4.41, "不能跨栏目重做");
        await workspace.GenerateAsync();
        Click(undo);
        Check(!workspace.CanExport && !workspace.IsCurrent && workspace.CanRedo, "撤销后允许导出过期模型");
        Input("die.length").Text = "3.3";
        Check(!workspace.CanRedo, "新分支保留了作废的重做记录");

        workspace.Select("pbga_fc");
        var f = new ParameterForm(workspace);
        f.Set("cover.type", "encapsulant");
        f.Set("slug.enabled", true);
        f.Set("cover.type", "lid");
        var values = workspace.Document.Values;
        Check(!values["slug.enabled"].Flag(), "顶盖切换未关闭 Slug");
        workspace.Undo();
        Check(values["slug.enabled"].Flag() && values["cover.type"].Text() == "encapsulant", "未原子恢复顶盖与 Slug");
        workspace.Redo();
        Check(!values["slug.enabled"].Flag() && values["cover.type"].Text() == "lid", "未同时重做顶盖与 Slug");

        workspace.Select("chip_array", "ChipArray_100_11X11mm_1");
        values = workspace.Document.Values;
        Select("metal_layers");
        ComboBox Picker() => Children<ComboBox>().Single(b => b.DataContext is ParameterField { Key: "substrate.layers" });
        DataGrid Table() => Children<DataGrid>().Single();
        double thickness = values["substrate.thickness"].Number();
        var before = values.DeepClone();
        Picker().SelectedItem = "4-Layer";
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ContextIdle);
        Check(values["substrate.layers"].Text() == "4-Layer" && Table().Items.Count == 4 && values["substrate.thickness"].Number() == thickness,
            "切换四层时丢失原基板或未刷新层表");
        var stack = (JArray)values["metal.layers"]!;
        Check(JToken.DeepEquals(stack[0], before["metal.layers"]![0]) && JToken.DeepEquals(stack[3], before["metal.layers"]![1]),
            "切换四层改写表面铜层");
        workspace.Undo();
        Check(JToken.DeepEquals(before, values) && Table().Items.Count == 2 && !workspace.CanUndo, "层表和层数没有作为一步撤销");
        workspace.Redo();
        var table = Table();
        var coverage = table.Columns.Single(c => c.SortMemberPath == "coverage");
        table.CurrentCell = new(table.Items[1], coverage);
        table.UpdateLayout();
        Check(table.BeginEdit(), "内层覆盖率不可编辑");
        ((TextBox)coverage.GetCellContent(table.Items[1])!).Text = "73";
        table.CommitEdit(DataGridEditingUnit.Row, true);
        Picker().SelectedItem = "2-Layer";
        window.UpdateLayout();
        Picker().SelectedItem = "4-Layer";
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ContextIdle);
        Check(values["metal.layers"]![1]!["coverage"].Number() == 73, "切换层数丢失内层自定义数据");
        await workspace.GenerateAsync();
        Check(workspace.CanExport && workspace.Model!.Blocks.Count(b => b.Id.StartsWith("trace-") && b.GroupId == "group-traces") == 4,
            "编辑期切换未生成四层铜 " + workspace.Status);
        NewPackageChecks.Capture(window, "chip-array-layers.png");
        Click(Children<Button>().Single(b => Equals(b.Content, "+ 添加一行")));
        window.UpdateLayout();
        Check(!Picker().IsEnabled && Table().Items.Count == 5, "自定义层表被快捷切换覆盖");
        workspace.Undo();
        window.UpdateLayout();
        Check(Picker().IsEnabled && Table().Items.Count == 4, "添加层撤销后界面未恢复");
        var customStack = values["metal.layers"]!.DeepClone();
        var active = Table();
        active.SelectedItems.Clear();
        active.SelectedItems.Add(active.Items[1]);
        active.SelectedItems.Add(active.Items[2]);
        Click(Children<Button>().Single(b => Equals(b.Content, "删除选中行")));
        Check(active.Items.Count == 2, "未删除选中的两层");
        workspace.Undo();
        Check(JToken.DeepEquals(values["metal.layers"], customStack), "删除多层未能一步撤销");

        var doc = workspace.Catalog.Create(workspace.Catalog.Load("pbga_fc"));
        values = doc.Values;
        values["bga.rows"] = values["bga.columns"] = 5;
        values["bga.pitch"] = 0.8;
        values["bga.ball_map_enabled"] = values["bga.center_solder_enabled"] = values["bga.explicit_removal_enabled"] = false;
        values["bga.representation"] = "equivalent";
        values["bga.staggered"] = values["bga.solder_removal_enabled"] = true;
        workspace.Load(doc);
        Select("solder_removal");
        var toggle = Children<CheckBox>().Single(c => c.DataContext is ParameterField { Key: "bga.omitted_cells" });
        toggle.IsChecked = true;
        workspace.Undo();
        Check(values["bga.representation"].Text() == "equivalent" && !values["bga.explicit_removal_enabled"].Flag(),
            "开启去球的联动设置未同时撤销");
        workspace.Redo();
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ContextIdle);
        var saved = values.DeepClone();
        long revision = workspace.Revision;
        var dir = Directory.CreateDirectory(Program.OutputDirectory);
        string file = Path.Combine(dir.FullName, "retained.txt");
        RemovalMatrixChecks.Open(fields, dialog =>
        {
            File.WriteAllText(file, "0x0:0x0");
            dialog.ImportFile(file);
            Check(((TextBlock)dialog.FindName("ErrorText")).Text.Contains("重复") && JToken.DeepEquals(saved, values),
                "错误名单影响原矩阵或未提示原因");
            File.WriteAllText(file, "0x0:1x0:4x1:2x3:0x4");
            dialog.ImportFile(file);
            var cancel = new ButtonAutomationPeer((Button)dialog.FindName("CancelButton"));
            ((IInvokeProvider)cancel.GetPattern(PatternInterface.Invoke)).Invoke();
            dialog.Dispatcher.Invoke(() => { }, DispatcherPriority.Background);
        });
        Check(workspace.Revision == revision && JToken.DeepEquals(saved, values), "取消导入改变了方案");
        RemovalMatrixChecks.Open(fields, dialog =>
        {
            dialog.ImportFile(file);
            dialog.UpdateLayout();
            Check(((TextBlock)dialog.FindName("ImportSummary")).IsVisible, "未提示将被关闭的主阵列选项");
            var checkedCells = WorkspaceChecks.Descendants(dialog).OfType<Border>()
                .Where(c => c.Tag is ValueTuple<int, int> && c.Child.Visibility == Visibility.Visible)
                .Select(c => ((int, int))c.Tag).ToHashSet();
            Check(checkedCells.SetEquals([(0, 0), (0, 1), (1, 4), (3, 2), (4, 0)]), "保留名单的勾选位置或行列方向有误");
            var grid = WorkspaceChecks.Descendants(dialog).OfType<RemovalMatrix>().Single();
            RemovalMatrixChecks.CheckHeaders(grid, 5, 5);
            RemovalMatrixChecks.CheckAxes(dialog, bottom: false);
            RemovalMatrixChecks.Hover(RemovalMatrixChecks.Cell(grid, 1, 4));
            NewPackageChecks.Capture(dialog, "retained-preview.png");
            RemovalMatrixChecks.SetView(dialog, bottom: true);
            RemovalMatrixChecks.CheckHeaders(grid, 5, 5, bottom: true);
            foreach (var (row, column) in checkedCells)
            {
                var cell = RemovalMatrixChecks.Cell(grid, row, column);
                Check(Grid.GetColumn(cell) == column + 1 && Grid.GetRow(cell) == 5 - row &&
                    cell.Child.Visibility == Visibility.Visible, "底视图焊球与俯视图位置不符");
            }
            RemovalMatrixChecks.Hover(RemovalMatrixChecks.Cell(grid, 1, 4));
            NewPackageChecks.Capture(dialog, "retained-bottom.png");
            RemovalMatrixChecks.Accept(dialog);
        });
        Check(workspace.Revision == revision + 1 && values["bga.omitted_cells"] is JArray { Count: 20 } &&
            !values["bga.solder_removal_enabled"].Flag() && !values["bga.staggered"].Flag(), "导入保留名单没有一次写回全部相关设置");
        workspace.Undo();
        Check(JToken.DeepEquals(saved, values), "撤销名单未恢复原开关");
        workspace.Redo();
        await workspace.GenerateAsync();
        Check(workspace.CanExport && workspace.Model!.Metadata.SolderBallCount == 5, "应用名单后焊球数量不正确");
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ContextIdle);
        NewPackageChecks.Capture(window, "retained-balls.png");
        string csv = Path.Combine(dir.FullName, "retained.csv");
        File.WriteAllText(csv, "0x1:1x0:3x2");
        RemovalMatrixChecks.Open(fields, dialog =>
        {
            NewPackageChecks.Capture(dialog, "ball-top.png");
            RemovalMatrixChecks.SetView(dialog, bottom: true);
            NewPackageChecks.Capture(dialog, "ball-bottom.png");
            dialog.ImportFile(csv);
            Check(!((TextBlock)dialog.FindName("ImportSummary")).IsVisible, "未更改主阵列选项时不应显示提示");
            RemovalMatrixChecks.Accept(dialog);
        });
        Check(values["bga.omitted_cells"] is JArray { Count: 22 }, "CSV 扩展名保留名单解析错误");
        workspace.Select("qfn");
        Check(!workspace.CanRedo && !workspace.CanUndo, "更换方案后仍能使用上一方案的历史");
        Console.WriteLine("PASS project undo/redo, linked edits, Chip Array layer switching and PACK retained lists");
    }
}
