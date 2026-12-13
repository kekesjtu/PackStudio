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
            var header = new StackPanel();
            bool toggle = f["enabled_key"] != null;
            header.Children.Add(toggle ? BooleanEditor(field, nameof(ParameterField.MatrixEnabled), field.Label) : Label(field.Label));
            AddHelp(header, field);
            var matrix = new RemovalMatrixEditor(field);
            if (toggle) VisibilityBinding(matrix, field, nameof(ParameterField.MatrixEnabled));
            view = HeaderBodyRow(header, matrix);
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
            var editors = new StackPanel();
            var columns = ((JArray)f["columns"]!).Select(c => (c["key"].Text(), c["label"].Text(), c["type"].Text() switch { "checkbox" => typeof(bool), "text" => typeof(string), _ => typeof(double) }, ParameterField.Bounds(c))).ToArray();
            editors.Children.Add(Table(field, field.Value is JArray table ? (JArray)table.DeepClone() : [], columns));
            AddHelp(editors, field);
            view = HeaderBodyRow(Label(field.Label), editors);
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
                var hint = new TextBlock { FontSize = 10, Foreground = Brushes.SlateGray, VerticalAlignment = VerticalAlignment.Center, Margin = new(6, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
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

    internal static Grid BallMapRow(ParameterField toggle, ParameterField map)
    {
        var line = new DockPanel();
        var box = BooleanEditor(toggle, nameof(ParameterField.BooleanValue), toggle.Label);
        box.Margin = new(0, 0, 12, 0);
        line.Children.Add(box);
        var edit = new Button { Content = "Click To Edit", DataContext = map, Margin = new(0), Padding = new(8, 2, 8, 2), Height = 26 };
        Bind(edit, UIElement.IsEnabledProperty, map, nameof(ParameterField.Visible), BindingMode.OneWay);
        edit.Click += (_, _) => SolderBallMapDialog.Edit(Window.GetWindow(edit), map);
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
        if (field.Key is not ("bga.omitted_cells" or "bga.ball_map_enabled" or "bga.representation")) return;
        var notice = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DarkSlateBlue, FontSize = 11 };
        Bind(notice, TextBlock.TextProperty, field, nameof(ParameterField.Notice), BindingMode.OneWay);
        var style = new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty, Application.Current.FindResource("FieldBodySpacing")));
        style.Triggers.Add(new DataTrigger { Binding = new Binding(nameof(ParameterField.Notice)) { Source = field }, Value = "",
            Setters = { new Setter(UIElement.VisibilityProperty, Visibility.Collapsed) } });
        notice.Style = style;
        editors.Children.Add(notice);
    }

    public static void VisibilityBinding(FrameworkElement view, ParameterField field, string property = nameof(ParameterField.Visible)) =>
        view.SetBinding(UIElement.VisibilityProperty, new Binding(property) { Source = field, Converter = VisibilityConverter });
    static void Bind(FrameworkElement view, DependencyProperty property, ParameterField field, string name, BindingMode mode = BindingMode.TwoWay) =>
        view.SetBinding(property, new Binding(name) { Source = field, Mode = mode, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
}
