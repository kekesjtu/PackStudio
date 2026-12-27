using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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

        workspace.Select("qfn");
        Check(!workspace.CanRedo && !workspace.CanUndo, "更换方案后仍能使用上一方案的历史");
        Console.WriteLine("PASS project undo/redo, linked edits");
    }
}
