using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace PackStudio.Desktop;

internal sealed class NumberColumn : DataGridTextColumn
{
    readonly string path;
    Binding display = null!;

    public NumberColumn(string path)
    {
        this.path = path;
        SetScale(1);
    }

    public void SetScale(double scale)
    {
        display = new Binding(path) { Mode = BindingMode.OneWay, Converter = new LengthUnits.Cell(scale, editing: false) };
        Binding = new Binding(path)
        {
            Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus,
            Converter = new LengthUnits.Cell(scale, editing: true)
        };
    }

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var text = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center, Margin = new(5, 0, 5, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        text.SetBinding(TextBlock.TextProperty, display);
        text.SetBinding(FrameworkElement.ToolTipProperty, display);
        return text;
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem)
    {
        var editor = new NumericEditor { Height = double.NaN, Padding = new(3, 0, 3, 0) };
        editor.SetBinding(TextBox.TextProperty, Binding);
        return editor;
    }
}
