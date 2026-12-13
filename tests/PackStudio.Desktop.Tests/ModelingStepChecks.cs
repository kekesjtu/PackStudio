using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Newtonsoft.Json.Linq;
using PackStudio.Core;
using PackStudio.Desktop;

namespace PackStudio.Desktop.Tests;
static class ModelingStepChecks
{
    // 建模与局部网格栏目：几何建模控件在前，局部网格开关与网格密度排在最后。
    public static void Run(MainWindow window, ListBox steps, StackPanel fields, Workspace workspace)
    {
        string family = workspace.Document.TemplateId;
        var template = workspace.Template;
        var modeling = Labels(fields, steps, "modeling", window);
        if (modeling.Count == 0)
            throw new Exception(family + ": 建模栏目为空");

        int grid = modeling.IndexOf("局部网格");
        if (grid < 0)
            throw new Exception(family + ": 建模栏目缺少局部网格开关");
        if (modeling.Skip(grid).Any(text => text is not ("局部网格" or "网格密度")))
            throw new Exception(family + ": 局部网格未排在建模栏目末尾");

        foreach (var combo in Descendants<ComboBox>(fields))
        {
            if (combo.DataContext is not ParameterField field) continue;
            if (combo.Text != ComboLabel(combo) || combo.Items.Cast<object>().Any(item =>
                item.GetType().GetProperty("Label")?.GetValue(item) is not string label || !char.IsUpper(label[0])))
                throw new Exception($"{family}/{field.Key}: 建模下拉框显示了内部值");
        }
        if (family is "pbga_fc" or "cbga_fc")
        {
            Labels(fields, steps, "flip_chip_bumps", window);
            var array = Descendants<ComboBox>(fields).Single(c => c.DataContext is ParameterField { Key: "bumps.array_type" });
            var old = array.SelectedIndex;
            array.SelectedIndex = 0;
            if (ComboLabel(array) != "Regular Array" || workspace.Document.Values["bumps.array_type"].Text() != "regular")
                throw new Exception("Regular Array label or stored value is incorrect");
            array.SelectedIndex = 1;
            if (ComboLabel(array) != "Non-Regular Array" || workspace.Document.Values["bumps.array_type"].Text() != "non_regular")
                throw new Exception("Non-Regular Array label or stored value is incorrect");
            array.SelectedIndex = old;
            Labels(fields, steps, "modeling", window);
        }

        var bumpModeling = template.DisplayFields.FirstOrDefault(f => f["key"].Text() == "bumps.modeling");
        if (bumpModeling != null && JsonData.Matches(bumpModeling["visible_when"] as JObject, workspace.Document.Values))
        {
            bool declared = Descendants<ComboBox>(fields).Any(combo => ComboLabel(combo) == "Isotropic Cuboid" && combo.Items.Count == 1);
            if (!declared)
                throw new Exception(family + ": 建模栏目缺少固定为 Isotropic Cuboid 的凸点建模下拉");
        }

        if (!template.DisplayFields.Any(f => f["step"].Text() == "solder_balls"))
            return;
        if (!modeling.Contains("焊球建模方式"))
            throw new Exception(family + ": 焊球建模方式不在建模栏目");
        if (!Descendants<ComboBox>(fields).Any(combo => ComboLabel(combo) is "Discrete Cuboids" or "Orthotropic Cuboid" or "Isotropic Cuboid"))
            throw new Exception(family + ": 焊球建模方式缺少英文选项");
        if (Labels(fields, steps, "solder_balls", window).Contains("焊球建模方式"))
            throw new Exception(family + ": 焊球建模方式仍留在焊球栏目");
    }

    static string? ComboLabel(ComboBox combo) => combo.SelectedItem?.GetType().GetProperty("Label")?.GetValue(combo.SelectedItem)?.ToString();

    static List<string> Labels(StackPanel fields, ListBox steps, string step, MainWindow window)
    {
        if (steps.Items.Cast<WizardStep>().All(s => s.Key != step))
            return [];
        steps.SelectedValue = step;
        window.UpdateLayout();
        return fields.Children.OfType<FrameworkElement>().Where(c => c.Visibility == Visibility.Visible).Select(Label).Where(text => text != null).Select(text => text!).ToList();
    }

    static string? Label(object child)
    {
        if (child is not Grid row || row.Children.Count == 0)
            return null;
        object first = row.Children[0];
        if (first is StackPanel editors)
            return editors.Children.OfType<CheckBox>().FirstOrDefault() is CheckBox box ? box.Content?.ToString() : null;
        if (first is TextBlock text)
            return text.Text;
        if (first is DockPanel panel)
            return string.Join(" ", panel.Children.OfType<TextBlock>().Select(t => t.Text.Trim()).Where(t => t.Length > 0));
        return null;
    }

    static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        if (root is UIElement { Visibility: not Visibility.Visible }) yield break;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is UIElement { Visibility: not Visibility.Visible }) continue;
            if (child is T match)
                yield return match;
            foreach (var nested in Descendants<T>(child))
                yield return nested;
        }
    }
}
