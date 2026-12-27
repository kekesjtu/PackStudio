using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using PackStudio.Core;

namespace PackStudio.Desktop;

public sealed partial class ParameterPanel
{
    ValidationIssue? activeIssue;
    string[] focusPaths = [];
    int nextFocus;

    ParameterField? Find(string path) => path.StartsWith("MaterialAssignments.")
        ? form.Materials.FirstOrDefault(f => f.Key == "$material:" + path["MaterialAssignments.".Length..])
        : form.Fields.FirstOrDefault(f => f.ContainsPath(path));
    public string? StepFor(string path) => path == "Name" ? "summary" : Find(path)?.Step;

    internal string? SelectIssue(ValidationIssue? issue)
    {
        if (!ReferenceEquals(issue, activeIssue))
        {
            activeIssue = issue;
            nextFocus = 0;
            var paths = issue?.ParameterPaths ?? [];
            // 同一矩阵的行列共用一个编辑器，层表和坐标表则按单元格依次定位。
            focusPaths = paths.Where(p => p == "Name" || p.StartsWith("CustomMaterials.") ||
                    Find(p) is { Visible: true, Enabled: true })
                .DistinctBy(p => Find(p) is { Type: "removal_matrix" } field ? field.Key : p).ToArray();
            var related = paths.Select(StepFor).ToHashSet();
            foreach (var step in Steps) step.IsIssueRelated = related.Contains(step.Key);
            HighlightIssue();
        }
        if (focusPaths.Length == 0) return null;
        string path = focusPaths[nextFocus];
        nextFocus = (nextFocus + 1) % focusPaths.Length;
        return path;
    }

    Grid? RowFor(string path)
    {
        var rows = FieldsPanel.Children.OfType<Grid>();
        if (path == "Name") return shownStep == "summary" ? rows.FirstOrDefault() : null;
        var field = Find(path);
        if (field?.Key == "bga.ball_map") field = Find("bga.ball_map_enabled");
        return field == null ? null : rows.LastOrDefault(row => row.DataContext == field);
    }

    void HighlightIssue()
    {
        var paths = activeIssue?.ParameterPaths ?? [];
        var rows = paths.Select(RowFor).ToHashSet();
        foreach (var row in FieldsPanel.Children.OfType<Grid>())
        {
            if (rows.Contains(row)) row.SetResourceReference(Panel.BackgroundProperty, "RelatedParameterBrush");
            else row.ClearValue(Panel.BackgroundProperty);
            if (row.DataContext is ParameterField { Type: "table" } field &&
                Descendants(row).OfType<DataGrid>().FirstOrDefault() is { } table)
                HighlightCells(table, field.Key, paths);
        }
    }

    public void Focus(string path)
    {
        if (RowFor(path) is not { } row) return;
        FieldsPanel.UpdateLayout();
        row.BringIntoView();
        if (Find(path) is { Key: "bga.ball_map" } map)
        {
            SolderBallMapDialog.Edit(Window.GetWindow(FieldsPanel), map, path, activeIssue?.ParameterPaths);
            return;
        }
        if (row.DataContext is ParameterField { Type: "removal_matrix", MatrixEnabled: true } removal &&
            path.StartsWith(removal.Key + "[", StringComparison.Ordinal))
        {
            RemovalMatrixDialog.Edit(Window.GetWindow(FieldsPanel), removal);
            return;
        }
        if (row.DataContext is ParameterField { Type: "table" } field &&
            Descendants(row).OfType<DataGrid>().FirstOrDefault() is { } table)
        {
            LocateCell(table, path[field.Key.Length..]);
            return;
        }
        var editor = Descendants(row).OfType<Control>().FirstOrDefault(c => c.Focusable && c.IsEnabled && c.IsVisible);
        editor?.Focus();
        if (editor is TextBox text) text.SelectAll();
    }

    static (object? Item, DataGridColumn? Column) CellAt(DataGrid table, string suffix)
    {
        var parts = suffix.Split(['[', ']', '.'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !int.TryParse(parts[0], out int index) || index < 0 || index >= table.Items.Count) return default;
        var column = parts.Length > 1 ? table.Columns.FirstOrDefault(c => c.SortMemberPath == parts[1]) : table.Columns.FirstOrDefault();
        // 校验路径中的行号来自原始层表，列排序只改变视图顺序。
        var item = table.ItemsSource is DataView { Table: { } data, Sort.Length: > 0 } view
            ? view.Cast<DataRowView>().FirstOrDefault(row => row.Row == data.Rows[index])
            : table.Items[index];
        return (item, column);
    }

    internal static void HighlightCells(DataGrid table, string key, IReadOnlyList<string> paths)
    {
        var cells = paths.Where(p => p.StartsWith(key + "[")).Select(p => CellAt(table, p[key.Length..])).ToLookup(c => c.Column);
        foreach (var column in table.Columns)
        {
            if (!cells.Contains(column))
            {
                column.ClearValue(DataGridColumn.CellStyleProperty);
                continue;
            }
            // 按数据项绑定，滚动回收单元格后高亮仍跟随原行。
            var style = new Style(typeof(DataGridCell), table.CellStyle);
            foreach (var cell in cells[column])
            {
                var trigger = new DataTrigger { Binding = new Binding(), Value = cell.Item };
                trigger.Setters.Add(new Setter(Control.BackgroundProperty, table.FindResource("RelatedParameterBrush")));
                trigger.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.Black));
                style.Triggers.Add(trigger);
            }
            column.CellStyle = style;
        }
    }

    internal static void LocateCell(DataGrid table, string suffix)
    {
        var (item, column) = CellAt(table, suffix);
        table.Focus();
        if (item == null) return;
        table.SelectedItem = item;
        table.ScrollIntoView(item, column);
        if (column != null) table.CurrentCell = new(item, column);
    }
}
