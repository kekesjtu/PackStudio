using System.Windows;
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

        workspace.Select("qfn");
        Check(!workspace.CanRedo && !workspace.CanUndo, "更换方案后仍能使用上一方案的历史");
        Console.WriteLine("PASS project undo/redo, linked edits and Chip Array layer switching");
    }
}
