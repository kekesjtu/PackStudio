using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Newtonsoft.Json.Linq;
using PackStudio.Core;

namespace PackStudio.Desktop.Tests;

static class LengthUnitChecks
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    public static async Task Run(MainWindow window, Workspace workspace)
    {
        var fields = (StackPanel)window.FindName("FieldsPanel");
        var steps = (ListBox)window.FindName("StepList");
        void Select(string step)
        {
            steps.SelectedValue = step;
            window.UpdateLayout();
        }
        IEnumerable<T> Children<T>() where T : FrameworkElement =>
            WorkspaceChecks.Descendants(fields).OfType<T>().Where(e => e.IsVisible);
        NumericEditor Input(string key) => Children<NumericEditor>().Single(e => e.DataContext is ParameterField f && f.Key == key);

        workspace.Select("cbga_fc");
        await workspace.GenerateAsync();
        Select("die");
        var length = Input("die.length");
        var field = (ParameterField)length.DataContext;
        long revision = workspace.Revision;
        var original = field.Value!.DeepClone();
        var selector = (Button)length.Template.FindName("UnitMenu", length);
        Check(selector.IsVisible && !Input("die.power").IsLength, "仅长度框应当提供单位菜单");
        selector.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var menu = selector.ContextMenu!;
        var micro = menu.Items.Cast<MenuItem>().Single(i => Equals(i.Tag, "µm"));
        micro.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        menu.IsOpen = false;
        window.UpdateLayout();
        Check(length.Unit == "µm" && field.Range == "200~40000" && length.Text == "1800", "微米显示或范围换算错误");
        foreach (string unit in new[] { "mil", "in", "ft", "cm", "m", "mm", "µm" }) field.Unit = unit;
        Check(workspace.Revision == revision && workspace.CanExport && !workspace.CanUndo && JToken.DeepEquals(field.Value, original),
            "只切换显示单位改动了实际数值或模型状态");
        length.Text = "2540";
        Check(field.Value.Number() == 2.54, "微米值未换算为毫米");
        field.Unit = "mil";
        Check(length.Text == "100", "密耳换算错误");
        length.Text = "10";
        field.Unit = "in";
        Check(field.Value.Number() == 0.254 && length.Text == "0.01", "英寸换算错误");
        length.Text = "0.125";
        Check(field.Value.Number() == 3.175, "英寸输入未保存为毫米");
        workspace.Undo();
        Check(field.Value.Number() == 0.254 && length.Text == "0.01", "撤销在错误的单位中恢复了数值");
        workspace.Redo();
        ((ParameterField)Input("die.thickness").DataContext).Unit = "µm";
        Select("summary");
        Select("die");
        Check(length.Text == "0.125" && Input("die.thickness").Unit == "µm", "切换栏目后丢失显示单位");
        NewPackageChecks.Capture(window, "length-units.png");

        var template = workspace.Catalog.Load("chip_array");
        var draft = new NewPackageViewModel(template, template.DefaultPreset);
        var top = new ParameterForm(draft).Fields.Single(f => f.Key == "trace.top_thickness");
        top.Unit = "µm";
        Check(draft.Overrides.Count == 0, "创建窗口的单位选择被算作创建参数");
        top.TextValue = "35";
        var doc = workspace.Catalog.Create(template, draft.PresetId);
        Check(draft.Overrides[top.Key].Number() == 0.035, "创建长度换算错误");

        workspace.Load(doc);
        Select("metal_layers");
        var grid = Children<DataGrid>().Single();
        var picker = Children<ComboBox>().Single(e => e.DataContext is ParameterField { Key: "metal.layers" });
        var saved = workspace.Document.Values.DeepClone();
        picker.SelectedItem = "µm";
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ContextIdle);
        var thickness = grid.Columns.Single(c => c.SortMemberPath == "thickness");
        Check(thickness.Header.ToString()!.Contains("µm") && thickness.GetCellContent(grid.Items[0]) is TextBlock { Text: "18" },
            "层厚显示单位错误");
        Check(JToken.DeepEquals(saved, workspace.Document.Values) && !workspace.CanUndo, "显示单位改动了层表");
        grid.CurrentCell = new(grid.Items[0], thickness);
        Check(grid.BeginEdit(), "层厚不可编辑");
        ((TextBox)thickness.GetCellContent(grid.Items[0])!).Text = "25";
        grid.CommitEdit(DataGridEditingUnit.Row, true);
        Check(workspace.Document.Values["metal.layers"]![0]!["thickness"].Number() == 0.025, "层表提交单位错误");
        workspace.Undo();
        Check(JToken.DeepEquals(saved, workspace.Document.Values), "撤销后层表精度变化");
        Console.WriteLine("PASS length menus, conversion, undo, creation and layer table units");
    }
}
