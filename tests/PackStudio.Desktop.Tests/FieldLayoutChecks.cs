using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Newtonsoft.Json.Linq;
using PackStudio.Core;
using PackStudio.Desktop;

namespace PackStudio.Desktop.Tests;
static class FieldLayoutChecks
{
    static int hinted;
    static int matrices;
    static int checkboxes;
    static int switches;
    // 数值输入框（含整数上下调节按钮）与下拉框高度一致，避免同列控件参差不齐。
    public static void Run(MainWindow window, ListBox steps, StackPanel fields, Workspace workspace)
    {
        string family = workspace.Document.TemplateId;
        bool compared = false;
        foreach (var step in steps.Items.Cast<WizardStep>())
        {
            steps.SelectedValue = step.Key;
            window.UpdateLayout();
            CheckRows(fields, family + "/" + step.Key);
            CheckBoxes(fields);
            CheckSwitchPositions(window, fields, family, step.Key);
            CheckMatrices(window, fields, workspace);
            if (family == "pbga_fc" && step.Key is "central_solder_balls" or "solder_removal")
                NewPackageChecks.Capture(window, "field-layout-" + step.Key + ".png");
            var numeric = Descendants<NumericEditor>(fields).ToList();
            foreach (var editor in numeric)
            {
                var field = (ParameterField)editor.DataContext;
                var arrows = Descendants<RepeatButton>(editor).Where(b => b.Name is "Increase" or "Decrease").ToList();
                if (arrows.Count != (field.Type == "integer" ? 2 : 0) || editor.Unit != field.Definition["unit"].Text())
                    throw new Exception($"{family}/{field.Key}: 单位或整数调节按钮与定义不一致");
                if (family == "cbga_fc" && field.Key == "bga.columns")
                {
                    double value = field.Value.Number();
                    arrows.Single(b => b.Name == "Decrease").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    if (field.Value.Number() != value - 1) throw new Exception("整数框未减少 1");
                    arrows.Single(b => b.Name == "Increase").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    if (field.Value.Number() != value) throw new Exception("整数框未恢复原值");
                }
            }
            var numbers = numeric.Select(b => b.ActualHeight).ToList();
            var combos = Descendants<ComboBox>(fields).Select(c => c.ActualHeight).ToList();
            if (numbers.Count == 0 || combos.Count == 0)
                continue;
            double expected = combos[0];
            if (numbers.Any(height => Math.Abs(height - expected) > 0.6))
                throw new Exception($"{family}/{step.Key}: 数值输入框高度 {string.Join("、", numbers.Select(h => h.ToString("F1")))} 与下拉框 {expected:F1} 不一致");
            compared = true;
        }

        if (!compared)
            throw new Exception(family + ": 未找到同时包含数值输入框与下拉框的栏目");

        // 定义中的取值范围显示在输入框右侧；整数框以箭头区分类型，不再重复标注“整数”。
        foreach (var step in steps.Items.Cast<WizardStep>())
        {
            steps.SelectedValue = step.Key;
            window.UpdateLayout();
            foreach (var row in fields.Children.OfType<Grid>().Where(row => row.Visibility == Visibility.Visible))
            {
                if (row.DataContext is not ParameterField { Type: "number" or "integer" } field) continue;
                var hint = row.Children.OfType<TextBlock>().SingleOrDefault(text => Grid.GetColumn(text) == 2)
                    ?? throw new Exception($"{family}/{field.Key}: 数值框右侧缺少范围提示");
                if (hint.Text != field.Range)
                    throw new Exception($"{family}/{field.Key}: 范围提示“{hint.Text}”与定义“{field.Range}”不一致");
                if (hint.Text.Contains("整数"))
                    throw new Exception($"{family}/{field.Key}: 整数框不再标注整数");
                if (hint.Text.Length > 0) hinted++;
            }
        }
    }

    public static void Verify()
    {
        if (hinted == 0)
            throw new Exception("没有任何字段显示定义中的取值范围");
        if (matrices == 0 || checkboxes == 0)
            throw new Exception("没有覆盖矩阵头部或正方形勾选框");
        Console.WriteLine($"PASS field spacing, square checkboxes, {switches} stable switches and matrix expansion with discrete switching");
    }

    static void CheckRows(StackPanel fields, string context)
    {
        var visible = fields.Children.OfType<FrameworkElement>().Where(row => row.Visibility == Visibility.Visible).ToList();
        var lines = visible.OfType<Grid>().Where(row => row.DataContext is ParameterField field &&
            field.Type is not ("table" or "removal_matrix") && field.Definition["help_text"] == null && field.Notice.Length == 0).ToList();
        if (lines.Any(row => row.ActualHeight < 25.5) ||
            lines.Count > 1 && lines.Max(row => row.ActualHeight) - lines.Min(row => row.ActualHeight) > 0.6)
            throw new Exception(context + ": 单行字段高度不统一: " + string.Join(", ", lines.Select(row => $"{((ParameterField)row.DataContext).Key}={row.ActualHeight:F1}")));
        for (int i = 1; i < visible.Count; i++)
        {
            if (visible[i - 1] is not Grid { DataContext: ParameterField } previous ||
                visible[i] is not Grid { DataContext: ParameterField } next) continue;
            double bottom = previous.TranslatePoint(new Point(0, previous.ActualHeight), fields).Y;
            double gap = next.TranslatePoint(new Point(), fields).Y - bottom;
            if (Math.Abs(gap - 7) > 0.6)
                throw new Exception($"{context}: 字段间距 {gap:F1} 不等于 7 DIP");
        }
    }

    internal static IReadOnlyList<CheckBox> CheckBoxes(DependencyObject root)
    {
        var boxes = Descendants<CheckBox>(root).ToList();
        foreach (var box in boxes)
        {
            box.ApplyTemplate();
            if (box.Template.FindName("Glyph", box) is not Border glyph || glyph.ActualWidth <= 0 ||
                Math.Abs(glyph.ActualWidth - glyph.ActualHeight) > 0.1 || glyph.CornerRadius != new CornerRadius(0))
                throw new Exception("勾选框未使用正方形外观: " + box.Content);
            var mark = (UIElement)box.Template.FindName("CheckMark", box);
            var mixed = (UIElement)box.Template.FindName("MixedMark", box);
            if ((mark.Visibility == Visibility.Visible) != (box.IsChecked == true) ||
                (mixed.Visibility == Visibility.Visible) != (box.IsChecked == null))
                throw new Exception("勾选框标记与当前状态不符");
            if (box.FocusVisualStyle == null) throw new Exception("勾选框缺少键盘焦点提示");
            if (box.HasContent && box.IsEnabled)
            {
                var label = (FrameworkElement)box.Template.FindName("Label", box);
                Point Center(FrameworkElement part) => part.TranslatePoint(new Point(part.ActualWidth / 2, part.ActualHeight / 2), box);
                if (box.InputHitTest(Center(glyph)) == null || box.InputHitTest(Center(label)) != null ||
                    box.InputHitTest(new Point(box.ActualWidth - 1, box.ActualHeight / 2)) != null ||
                    box.InputHitTest(new Point(Center(glyph).X, 1)) != null)
                    throw new Exception("参数行应仅允许点击小方框切换勾选：" + box.Content);
                if (!box.Focusable || !box.IsTabStop) throw new Exception("勾选框无法使用键盘聚焦：" + box.Content);
            }
            checkboxes++;
        }
        return boxes;
    }

    internal static void CheckSwitchPositions(Window window, StackPanel fields, string family, string step)
    {
        window.UpdateLayout();
        var rows = fields.Children.OfType<Grid>().Where(g => g.DataContext is ParameterField).ToArray();
        var parents = new HashSet<string>();
        for (int i = 0; i < rows.Length; i++)
        {
            var field = (ParameterField)rows[i].DataContext;
            if (field.Definition["visible_when"] is not JObject visible) continue;
            foreach (var rule in visible.Properties())
            {
                if (rows.Skip(i + 1).Any(r => ((ParameterField)r.DataContext).Key == rule.Name))
                    throw new Exception($"{family}/{step} 的 {rule.Name} 位于它控制的 {field.Key} 下方");
                parents.Add(rule.Name);
            }
        }
        // 切换每一种取值时，检查由它展开的下级开关。相同控件只需验证一次。
        var controllers = rows.Where(row => parents.Contains(((ParameterField)row.DataContext).Key)).ToArray();
        foreach (var row in controllers) Check(row);

        void Check(Grid row)
        {
            var field = (ParameterField)row.DataContext;
            if (!row.IsVisible || !row.IsEnabled || !parents.Remove(field.Key)) return;
            var control = Descendants<Control>(row).First(c => c is CheckBox or ComboBox);
            var previous = field.Value!.DeepClone();
            var point = control.TranslatePoint(new Point(), window);
            double width = control.ActualWidth;
            void VerifyPosition()
            {
                window.UpdateLayout();
                var moved = control.TranslatePoint(new Point(), window);
                if (!control.IsVisible || (point - moved).Length > 0.5 || Math.Abs(width - control.ActualWidth) > 0.5)
                    throw new Exception($"{family}/{step}/{field.Key} 从 {point} 跳到 {moved}，宽度 {width:F1} → {control.ActualWidth:F1}");
                if (step == "slug" && family == "pbga_wb" && field.Key == "slug.enabled")
                    NewPackageChecks.Capture(window, field.BooleanValue ? "wirebond-slug-on.png" : "wirebond-slug-off.png");
            }
            if (control is CheckBox box)
            {
                box.IsChecked = !box.IsChecked;
                VerifyPosition();
                foreach (var child in controllers) Check(child);
            }
            else if (control is ComboBox combo)
            {
                int original = combo.SelectedIndex;
                for (int index = 0; index < combo.Items.Count; index++)
                {
                    if (index == original) continue;
                    combo.SelectedIndex = index;
                    VerifyPosition();
                    foreach (var child in controllers) Check(child);
                }
            }
            if (family == "pbga_wb" && field.Key == "slug.adhesive_enabled")
            {
                var scroller = (ScrollViewer)window.FindName("FieldScroller");
                scroller.ScrollToBottom();
                window.UpdateLayout();
                point = control.TranslatePoint(new Point(), window);
                if (scroller.VerticalOffset <= 0 || control.TranslatePoint(new Point(), scroller).Y < 0)
                    throw new Exception("应在已滚动的参数区内检查支脚粘接层开关");
                field.Set(previous);
                VerifyPosition();
                scroller.ScrollToTop();
                window.UpdateLayout();
                if (scroller.VerticalOffset != 0 || scroller.ExtentHeight > fields.Children.OfType<UIElement>().Sum(row => row.DesiredSize.Height) + 1)
                    throw new Exception("向上滚动后仍有额外的空白区域");
            }
            else
            {
                field.Set(previous);
                VerifyPosition();
            }
            switches++;
        }
    }

    static void CheckMatrices(Window window, StackPanel fields, Workspace workspace)
    {
        foreach (var row in fields.Children.OfType<Grid>().Where(row => row.IsVisible && row.DataContext is ParameterField { Type: "removal_matrix" }).ToList())
        {
            var field = (ParameterField)row.DataContext;
            if (field.Definition["enabled_key"] == null)
            {
                if (!row.Children.OfType<RemovalMatrixEditor>().Single().IsVisible || Descendants<CheckBox>(row).Any())
                    throw new Exception("直接孔位矩阵不应带启用开关");
                matrices++;
                continue;
            }
            var box = Descendants<CheckBox>(row).Single();
            var editor = row.Children.OfType<RemovalMatrixEditor>().Single();
            bool original = field.MatrixEnabled;
            long revision = workspace.Revision;
            var values = workspace.Document.Values.DeepClone();
            bool switchesRepresentation = field.Key == "bga.omitted_cells" && values["bga.representation"].Text() != "discrete";
            if (switchesRepresentation) values["bga.representation"] = "discrete";
            box.IsChecked = false;
            window.UpdateLayout();
            double collapsedHeight = row.ActualHeight;
            if (field.MatrixEnabled || editor.Visibility != Visibility.Collapsed || Math.Abs(collapsedHeight - box.ActualHeight) > 0.6)
                throw new Exception("收起矩阵仍占用附属内容空间");
            box.IsChecked = true;
            window.UpdateLayout();
            var header = row.Children.OfType<FrameworkElement>().Single(child => Grid.GetRow(child) == 0);
            if (!field.MatrixEnabled || !editor.IsVisible || row.ActualHeight <= collapsedHeight ||
                Math.Abs(editor.TranslatePoint(new Point(), row).Y - header.ActualHeight - 6) > 0.6)
                throw new Exception("矩阵展开后未使用统一的头部与内容间距");
            CheckBoxes(row);
            if (workspace.Document.TemplateId == "pbga_fc" && field.Key == "bga.omitted_cells")
                NewPackageChecks.Capture(window, "field-layout-matrix-expanded.png");
            box.IsChecked = original;
            window.UpdateLayout();
            if (workspace.Revision != revision + 2 || !JToken.DeepEquals(values, workspace.Document.Values))
                throw new Exception("矩阵展开收起未按需切换离散建模，或修改了去除名单");
            matrices++;
        }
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
