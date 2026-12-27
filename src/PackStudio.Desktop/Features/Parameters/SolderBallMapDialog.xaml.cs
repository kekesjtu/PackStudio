using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;
using Newtonsoft.Json.Linq;

namespace PackStudio.Desktop;

public partial class SolderBallMapDialog : Window
{
    const int MaxRows = 1_000_000;
    sealed class PointRow
    {
        public string Id { get; set; } = "";
        public string X { get; set; } = "";
        public string Y { get; set; } = "";
    }

    List<PointRow> rows;
    JArray result = [];

    internal static void Edit(Window owner, ParameterField map, string? path = null, IReadOnlyList<string>? related = null)
    {
        var dialog = new SolderBallMapDialog(map) { Owner = owner };
        if (path != null) dialog.Loaded += (_, _) =>
        {
            ParameterPanel.HighlightCells(dialog.Points, map.Key, related ?? []);
            ParameterPanel.LocateCell(dialog.Points, path[map.Key.Length..]);
        };
        if (dialog.ShowDialog() == true) map.Set(dialog.result);
    }

    SolderBallMapDialog(ParameterField map)
    {
        InitializeComponent();
        foreach (string axis in new[] { "X", "Y" })
            Points.Columns.Add(new NumberColumn(axis) { SortMemberPath = axis.ToLowerInvariant(), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        void Units(string unit)
        {
            if (!CommitEdits()) return;
            map.Unit = unit;
            foreach (var column in Points.Columns.OfType<NumberColumn>())
            {
                column.Header = $"{column.SortMemberPath.ToUpperInvariant()} 坐标 ({unit})";
                column.SetScale(LengthUnits.Scale(unit));
            }
        }
        UnitHost.Content = LengthUnits.Picker(map.Unit, Units);
        Units(map.Unit);
        RowCountBox.StepRequested = delta => ResizeRows(delta);
        static string Cell(JToken? token) => token is JValue value ? value.ToString(CultureInfo.InvariantCulture) : "";
        rows = (map.Value as JArray ?? []).Select(item => item is JObject point
            ? new PointRow { Id = Cell(point["id"]), X = Cell(point["x"]), Y = Cell(point["y"]) }
            : new PointRow()).ToList();
        ShowRows();
    }

    void ShowRows()
    {
        ErrorText.Text = "";
        RowCountBox.Text = rows.Count.ToString(CultureInfo.InvariantCulture);
        Points.ItemsSource = rows;
    }

    bool ResizeRows(int delta = 0)
    {
        if (!int.TryParse(RowCountBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int count) ||
            count > MaxRows || count + delta > MaxRows)
        {
            ErrorText.Text = $"行数应为 0 到 {MaxRows} 之间的整数。";
            return false;
        }
        count = Math.Max(0, count + delta);
        if (count != rows.Count)
        {
            if (!CommitEdits()) return false;
            if (count < rows.Count) rows.RemoveRange(count, rows.Count - count);
            while (rows.Count < count) rows.Add(new PointRow());
            Points.Items.Refresh();
        }
        ErrorText.Text = "";
        RowCountBox.Text = count.ToString(CultureInfo.InvariantCulture);
        return true;
    }

    bool CommitEdits() => Points.CommitEdit(DataGridEditingUnit.Cell, true) && Points.CommitEdit(DataGridEditingUnit.Row, true);
    void CountLostFocus(object sender, KeyboardFocusChangedEventArgs e) => ResizeRows();
    void CountKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        ResizeRows();
    }

    static bool Coordinate(string text, out double number) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);

    static string? Validate(PointRow row, HashSet<string> ids, out double x, out double y)
    {
        x = y = 0;
        if (string.IsNullOrWhiteSpace(row.Id) || !ids.Add(row.Id)) return "ID 不能为空或重复。";
        if (!Coordinate(row.X, out x)) return "X 坐标必须为有限数值。";
        if (!Coordinate(row.Y, out y)) return "Y 坐标必须为有限数值。";
        return null;
    }

    void Accept(object sender, RoutedEventArgs e)
    {
        if (!CommitEdits() || !ResizeRows()) return;
        var ids = new HashSet<string>();
        var points = new JArray();
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (Validate(row, ids, out double x, out double y) is string error)
            {
                ErrorText.Text = $"第 {i + 1} 行，{error}";
                Points.SelectedIndex = i;
                Points.ScrollIntoView(row);
                return;
            }
            points.Add(new JObject { ["id"] = row.Id, ["x"] = x, ["y"] = y });
        }
        result = points;
        DialogResult = true;
    }

    void ImportClick(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "导入焊球坐标", Filter = "CSV (*.csv)|*.csv|所有文件 (*.*)|*.*" };
        if (picker.ShowDialog(this) == true) ImportFile(picker.FileName);
    }

    public void ImportFile(string fileName)
    {
        try
        {
            using var csv = new TextFieldParser(fileName);
            csv.SetDelimiters(",");
            var imported = new List<PointRow>();
            var ids = new HashSet<string>();
            bool first = true;
            while (!csv.EndOfData)
            {
                long line = csv.LineNumber;
                if (csv.ReadFields() is not { Length: 3 } cells)
                    throw new FormatException($"第 {line} 行应有 ID、X、Y 三列。");
                if (first && (cells.SequenceEqual(["ID", "X", "Y"], StringComparer.OrdinalIgnoreCase) ||
                              cells.SequenceEqual(["ID", "X Coord (mm)", "Y Coord (mm)"], StringComparer.OrdinalIgnoreCase)))
                {
                    first = false;
                    continue;
                }
                first = false;
                if (imported.Count == MaxRows) throw new FormatException($"最多可导入 {MaxRows} 行。");
                var row = new PointRow { Id = cells[0], X = cells[1], Y = cells[2] };
                if (Validate(row, ids, out _, out _) is string error) throw new FormatException($"第 {line} 行，{error}");
                imported.Add(row);
            }
            if (imported.Count == 0) throw new FormatException("文件中没有焊球坐标。");
            rows = imported;
            ShowRows();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or MalformedLineException or FormatException)
        {
            ErrorText.Text = "导入失败，" + ex.Message;
        }
    }
}
