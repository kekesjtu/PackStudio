using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Newtonsoft.Json.Linq;

namespace PackStudio.Desktop;
public static partial class FieldView
{
    static FrameworkElement Table(ParameterField field, JArray rows, (string Key, string Label, Type Type, string Bounds)[] columns)
    {
        var table = new DataTable();
        foreach (var col in columns)
            table.Columns.Add(col.Key, typeof(object));
        foreach (var record in rows)
        {
            var row = table.NewRow();
            foreach (var col in columns)
            {
                var value = (record as JObject)?[col.Key];
                row[col.Key] = value is JValue scalar ? scalar.Value ?? DBNull.Value : value?.DeepClone() ?? (object)DBNull.Value;
            }
            table.Rows.Add(row);
        }

        var grid = new DataGrid
        {
            ItemsSource = table.DefaultView,
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            CanUserDeleteRows = true,
            MinHeight = 115,
            MaxHeight = 280,
            FontSize = 12,
            RowHeaderWidth = 16
        };
        foreach (var col in columns)
        {
            DataGridColumn column;
            if (col.Type == typeof(bool))
            {
                var checkbox = new FrameworkElementFactory(typeof(CheckBox));
                checkbox.SetValue(CheckBox.HorizontalAlignmentProperty, HorizontalAlignment.Center);
                checkbox.SetValue(CheckBox.VerticalAlignmentProperty, VerticalAlignment.Center);
                checkbox.SetBinding(CheckBox.IsCheckedProperty, new Binding(col.Key) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
                var template = new DataTemplate { VisualTree = checkbox };
                column = new DataGridTemplateColumn { CellTemplate = template };
            }
            else if (col.Type == typeof(double)) column = new NumberColumn(col.Key);
            else column = new DataGridTextColumn { Binding = new Binding(col.Key) };
            column.Header = col.Bounds.Length == 0 ? col.Label : col.Label + "\n" + col.Bounds;
            column.SortMemberPath = col.Key;
            // 星号列会在首次布局后才分配剩余宽度。先给表头和单位留出完整一行。
            column.MinWidth = col.Type == typeof(bool) ? 62 : 84;
            column.Width = col.Type == typeof(bool) ? new DataGridLength(68) : new DataGridLength(1, DataGridLengthUnitType.Star);
            grid.Columns.Add(column);
        }

        void WriteRows()
        {
            var array = new JArray();
            foreach (DataRow row in table.Rows)
            {
                if (row.RowState == DataRowState.Deleted)
                    continue;
                var o = new JObject();
                foreach (var col in columns)
                {
                    object value = row[col.Key];
                    o[col.Key] = value is DBNull ? JValue.CreateNull() : col.Type == typeof(double) && value is string text
                        ? FieldValues.ParseNumber(text) : JToken.FromObject(value);
                }
                array.Add(o);
            }

            field.Set(array);
        }

        // DataView 提交行后同步写回。取消编辑不会把临时值写入方案。
        bool deleting = false;
        table.RowChanged += (_, _) => { if (!deleting) WriteRows(); };
        void Units(string unit)
        {
            if (!grid.CommitEdit(DataGridEditingUnit.Row, true)) return;
            field.Unit = unit;
            foreach (var number in grid.Columns.OfType<NumberColumn>())
            {
                if (number.SortMemberPath is not ("depth" or "thickness")) continue;
                var col = columns.Single(c => c.Key == number.SortMemberPath);
                number.Header = col.Label.Replace("(mm)", $"({unit})") + "\n" + col.Bounds;
                number.SetScale(LengthUnits.Scale(unit));
            }
        }
        if (field.Unit != "mm") Units(field.Unit);
        var panel = new StackPanel();
        panel.Children.Add(grid);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 6, 0, 0) };
        var add = new Button { Content = "+ 添加一行", Padding = new(10, 3, 10, 3), Margin = new(0) };
        var remove = new Button { Content = "删除选中行", Padding = new(10, 3, 10, 3), Margin = new(8, 0, 0, 0), IsEnabled = false };
        add.Click += (_, _) =>
        {
            if (!grid.CommitEdit(DataGridEditingUnit.Row, true)) return;
            var row = table.NewRow();
            foreach (var col in columns)
                row[col.Key] = col.Type == typeof(bool) ? false : col.Type == typeof(string) ? "" : 0;
            table.Rows.Add(row);
            grid.SelectedItem = table.DefaultView.Cast<DataRowView>().Single(view => view.Row == row);
            grid.ScrollIntoView(grid.SelectedItem);
        };
        void DeleteSelection()
        {
            if (!grid.CommitEdit(DataGridEditingUnit.Row, true) || grid.SelectedItems.Count == 0) return;
            deleting = true;
            try
            {
                foreach (var selected in grid.SelectedItems.Cast<DataRowView>().ToList())
                    table.Rows.Remove(selected.Row);
            }
            finally { deleting = false; }
            WriteRows();
        }
        remove.Click += (_, _) => DeleteSelection();
        grid.CommandBindings.Add(new CommandBinding(DataGrid.DeleteCommand, (_, e) =>
        {
            DeleteSelection();
            e.Handled = true;
        }));
        grid.SelectionChanged += (_, _) => remove.IsEnabled = grid.SelectedItems.Count > 0;
        buttons.Children.Add(add);
        buttons.Children.Add(remove);
        var rowRange = new TextBlock { FontSize = 11, Foreground = Brushes.SlateGray, VerticalAlignment = VerticalAlignment.Center, Margin = new(10, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        rowRange.SetBinding(TextBlock.TextProperty, new Binding(nameof(ParameterField.RowsRange)) { Source = field });
        buttons.Children.Add(rowRange);
        panel.Children.Add(buttons);
        var header = new DockPanel();
        var picker = LengthUnits.Picker(field.Unit, Units);
        DockPanel.SetDock(picker, Dock.Right);
        header.Children.Add(picker);
        header.Children.Add(FieldLayout.Label(field.Label));
        AddHelp(panel, field);
        return FieldLayout.HeaderBodyRow(header, panel);
    }
}
