using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Newtonsoft.Json.Linq;
using PackStudio.Core;
using static PackStudio.Desktop.FieldLayout;

namespace PackStudio.Desktop;

public enum CheckBoxPlacement { FullRow, EditorColumn }

public static partial class FieldView
{
    static readonly BooleanToVisibilityConverter VisibilityConverter = new();
    public static FrameworkElement Create(ParameterField field, CheckBoxPlacement checkBoxPlacement = CheckBoxPlacement.FullRow)
    {
        var f = field.Definition;
        string control = field.Type;
        FrameworkElement view;
        if (control == "removal_matrix")
        {
            view = ToggleEditorRow(field, nameof(ParameterField.MatrixEnabled), field, nameof(ParameterField.MatrixEnabled),
                field.IsBallMatrix ? "编辑去球矩阵…" : "编辑去孔矩阵…", owner => RemovalMatrixDialog.Edit(owner, field));
        }
        else if (control == "checkbox")
        {
            bool inEditor = checkBoxPlacement == CheckBoxPlacement.EditorColumn;
            var editors = new StackPanel();
            editors.Children.Add(BooleanEditor(field, nameof(ParameterField.BooleanValue), inEditor ? null : field.Label));
            AddHelp(editors, field);
            view = inEditor ? FieldRow(field.Label, editors) : FullWidthRow(editors);
        }
        else if (control == "table")
        {
            var columns = ((JArray)f["columns"]!).Select(c => (c["key"].Text(), c["label"].Text(), c["type"].Text() switch { "checkbox" => typeof(bool), "text" => typeof(string), _ => typeof(double) }, ParameterField.Bounds(c))).ToArray();
            view = Table(field, field.Value as JArray ?? [], columns);
        }
        else
        {
            var editors = new StackPanel();
            var host = FieldRow(field.Label, editors, new Binding(nameof(ParameterField.Symbol)) { Source = field });
            view = host;
            if (field.Options is { Count: > 0 } options)
            {
                var box = new ComboBox { ItemsSource = options.Select(o => new { Value = o["value"]!.DeepClone(), Label = o["label"].Text(o["value"]!.ToString()) }).ToList(), DisplayMemberPath = "Label", SelectedValuePath = "Value" };
                Bind(box, ComboBox.SelectedValueProperty, field, nameof(ParameterField.ChoiceValue));
                editors.Children.Add(box);
            }
            else if (control is "number" or "integer")
            {
                editors.Children.Add(new NumericEditor(field));
                var hint = new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new(7, 0, 0, 0), TextWrapping = TextWrapping.Wrap };
                Bind(hint, FrameworkElement.ToolTipProperty, field, nameof(ParameterField.InputHelp), BindingMode.OneWay);
                hint.SetResourceReference(TextBlock.ForegroundProperty, "MutedInk");
                Bind(hint, TextBlock.TextProperty, field, nameof(ParameterField.Range), BindingMode.OneWay);
                Grid.SetColumn(hint, 2); host.Children.Add(hint);
            }
            else
            {
                var text = new TextBox();
                Bind(text, TextBox.TextProperty, field, nameof(ParameterField.TextValue), BindingMode.TwoWay);
                editors.Children.Add(text);
            }
            AddHelp(editors, field);
        }
        view.DataContext = field;
        Bind(view, UIElement.IsEnabledProperty, field, nameof(ParameterField.Enabled), BindingMode.OneWay);
        VisibilityBinding(view, field);
        return view;
    }

    internal static Grid BallMapRow(ParameterField toggle, ParameterField map) =>
        ToggleEditorRow(toggle, nameof(ParameterField.BooleanValue), map, nameof(ParameterField.Visible),
            "编辑焊球坐标…", owner => SolderBallMapDialog.Edit(owner, map));

    static Grid ToggleEditorRow(ParameterField toggle, string checkProperty, ParameterField field, string enabledProperty,
        string buttonLabel, Action<Window> open)
    {
        var line = new DockPanel();
        var box = BooleanEditor(toggle, checkProperty, toggle.Label);
        box.Margin = new(0, 0, 12, 0);
        line.Children.Add(box);
        var edit = new Button { Content = buttonLabel, DataContext = field, Margin = new(0), Padding = new(8, 2, 8, 2) };
        edit.SetResourceReference(FrameworkElement.HeightProperty, "FieldLineHeight");
        Bind(edit, UIElement.IsEnabledProperty, field, enabledProperty, BindingMode.OneWay);
        edit.Click += (_, _) => open(Window.GetWindow(edit));
        line.Children.Add(edit);
        var editors = new StackPanel();
        editors.Children.Add(line);
        AddHelp(editors, toggle);
        var row = FullWidthRow(editors);
        row.DataContext = toggle;
        return row;
    }

    static CheckBox BooleanEditor(ParameterField field, string property, string? label)
    {
        var box = new CheckBox { Content = label, ToolTip = field.Label };
        box.SetResourceReference(FrameworkElement.StyleProperty, "FormCheckBox");
        Bind(box, CheckBox.IsCheckedProperty, field, property);
        return box;
    }

    static void AddHelp(StackPanel editors, ParameterField field)
    {
        if (field.Definition["help_text"].Text() is string help && help.Length > 0)
            editors.Children.Add(new TextBlock { Text = help, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.SlateGray, FontSize = 11 });
        if (field.Type != "removal_matrix" && field.Key is not ("bga.ball_map_enabled" or "bga.representation")) return;
        var notice = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        notice.SetResourceReference(TextBlock.ForegroundProperty, "AccentInk");
        Bind(notice, TextBlock.TextProperty, field, nameof(ParameterField.Notice), BindingMode.OneWay);
        var style = new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty, Application.Current.FindResource("FieldBodySpacing")));
        style.Triggers.Add(new DataTrigger { Binding = new Binding(nameof(ParameterField.Notice)) { Source = field }, Value = "",
            Setters = { new Setter(UIElement.VisibilityProperty, Visibility.Collapsed) } });
        notice.Style = style;
        editors.Children.Add(notice);
    }

    public static void VisibilityBinding(FrameworkElement view, ParameterField field) =>
        view.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(ParameterField.Visible)) { Source = field, Converter = VisibilityConverter });
    static void Bind(FrameworkElement view, DependencyProperty property, ParameterField field, string name, BindingMode mode = BindingMode.TwoWay) =>
        view.SetBinding(property, new Binding(name) { Source = field, Mode = mode, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
}
