using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Newtonsoft.Json.Linq;

namespace PackStudio.Desktop;

public sealed class RemovalMatrixEditor : ContentControl
{
    public static readonly DependencyProperty RowsProperty = DependencyProperty.Register(nameof(Rows), typeof(int), typeof(RemovalMatrixEditor), new PropertyMetadata(0, Refresh));
    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(nameof(Columns), typeof(int), typeof(RemovalMatrixEditor), new PropertyMetadata(0, Refresh));
    public static readonly DependencyProperty CellsProperty = DependencyProperty.Register(nameof(Cells), typeof(JToken), typeof(RemovalMatrixEditor), new PropertyMetadata(null, Refresh));
    public int Rows { get => (int)GetValue(RowsProperty); set => SetValue(RowsProperty, value); }
    public int Columns { get => (int)GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }
    public JToken? Cells { get => (JToken?)GetValue(CellsProperty); set => SetValue(CellsProperty, value); }
    readonly ParameterField field;
    int builtRows = -1, builtColumns = -1;
    public RemovalMatrixEditor(ParameterField field)
    {
        this.field = field;
        IsVisibleChanged += (_, _) => Rebuild();
        SetBinding(RowsProperty, new Binding(nameof(ParameterField.MatrixRows)) { Source = field });
        SetBinding(ColumnsProperty, new Binding(nameof(ParameterField.MatrixColumns)) { Source = field });
        SetBinding(CellsProperty, new Binding(nameof(ParameterField.Value)) { Source = field });
    }
    static void Refresh(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var editor = (RemovalMatrixEditor)d;
        editor.Rebuild();
    }
    void Rebuild()
    {
        if (!IsVisible) return;
        if (Cells is not JArray cells)
        {
            var reset = new Button { Content = "重置为空", Padding = new(8, 3, 8, 3), Margin = new(8, 0, 0, 0) };
            reset.Click += (_, _) => field.Set(new JArray());
            DockPanel.SetDock(reset, Dock.Right);
            Content = new DockPanel { Children = { reset, new TextBlock
            {
                Text = "去除名单应为数组，请重置后重新选择。", TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center
            } } };
            return;
        }
        if (Content is RemovalMatrixView view && Rows == builtRows && Columns == builtColumns) view.UpdateCells(cells);
        else
        {
            Content = RemovalMatrix.Build(cells, Rows, Columns, field.Set);
            builtRows = Rows; builtColumns = Columns;
        }
    }
}
