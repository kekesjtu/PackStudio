using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Newtonsoft.Json.Linq;
using PackStudio.Core;

namespace PackStudio.Desktop;

public partial class RemovalMatrixDialog : Window
{
    readonly int rows, columns;
    readonly bool balls;
    readonly RemovalMatrix? matrix;
    bool imported;

    internal static void Edit(Window owner, ParameterField field)
    {
        if (!field.MatrixEnabled || !field.Visible || !field.Enabled) return;
        var dialog = new RemovalMatrixDialog(field) { Owner = owner };
        if (dialog.ShowDialog() != true || dialog.matrix == null) return;
        var cells = dialog.matrix.Cells;
        if (dialog.imported) field.ImportBalls(cells);
        else if (!ReferenceEquals(field.Value, cells)) field.Set(cells);
    }

    RemovalMatrixDialog(ParameterField field)
    {
        InitializeComponent();
        rows = field.MatrixRows;
        columns = field.MatrixColumns;
        balls = field.IsBallMatrix;
        Title = balls ? "显式去球 — 编辑主阵列" : "通孔去除 — 编辑通孔阵列";
        MatrixTitle.Text = balls ? "主焊球阵列" : "通孔阵列";
        MatrixSize.Text = $"{rows} 行 × {columns} 列";
        ImportButton.Visibility = balls ? Visibility.Visible : Visibility.Collapsed;
        if (balls)
        {
            var options = string.Join("、", field.ActiveBallImportOptions);
            if (options.Length > 0) ImportSummary.Text = $"确认导入后将关闭{options}。";
        }
        int limit = field.MatrixLimit;
        if (rows < 1 || rows > limit || columns < 1 || columns > limit)
        {
            ImportButton.IsEnabled = OkButton.IsEnabled = ViewSide.IsEnabled = false;
            KeepAllButton.IsEnabled = RemoveAllButton.IsEnabled = false;
            Plot.Visibility = Visibility.Collapsed;
            ShowError($"请先将{MatrixTitle.Text}的行数和列数设为 1 到 {limit} 之间的整数。");
            return;
        }

        MatrixFrame.Child = matrix = new RemovalMatrix(MatrixScroll, rows, columns);
        Width = Math.Clamp((columns + 1) * matrix.CellSize + 120, 534, 960);
        Height = Math.Clamp((rows + 1) * matrix.CellSize + (balls ? 248 : 220), 334, 720);
        matrix.Changed += RefreshActions;
        BottomView.Checked += ChangeView;
        BottomView.Unchecked += ChangeView;
        if (field.Value is JArray cells) matrix.ReadCells(cells);
        else
        {
            OkButton.IsEnabled = ViewSide.IsEnabled = false;
            Plot.Visibility = Visibility.Collapsed;
            ShowError("去除名单格式有误。请选择“全部保留”或“全部去除”后重新编辑。");
        }
    }

    void ChangeView(object sender, RoutedEventArgs e)
    {
        bool bottom = BottomView.IsChecked == true;
        YDirection.ScaleY = bottom ? -1 : 1;
        DockPanel.SetDock(YLabel, bottom ? Dock.Top : Dock.Bottom);
        matrix!.SetBottomView(bottom);
    }

    void RefreshActions()
    {
        int invalid = matrix!.InvalidCount;
        KeepAllButton.IsEnabled = matrix.OmittedCount > 0 || invalid > 0;
        RemoveAllButton.IsEnabled = matrix.OmittedCount < rows * columns || invalid > 0;
        InvalidItems.Visibility = invalid > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (invalid > 0) InvalidText.Text = $"名单中有 {invalid} 项越界、重复或格式无效。";
    }

    void ShowMatrix()
    {
        Plot.Visibility = Visibility.Visible;
        OkButton.IsEnabled = ViewSide.IsEnabled = true;
        ErrorText.Visibility = Visibility.Collapsed;
    }

    void KeepAll(object sender, RoutedEventArgs e)
    {
        matrix!.SetAll(omit: false);
        ShowMatrix();
    }

    void RemoveAll(object sender, RoutedEventArgs e)
    {
        matrix!.SetAll(omit: true);
        ShowMatrix();
    }
    void ClearInvalid(object sender, RoutedEventArgs e) => matrix!.ClearInvalid();

    void ChooseFile(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Title = "导入 PACK 焊球保留名单",
            Filter = "PACK 焊球保留名单 (*.txt;*.csv)|*.txt;*.csv|文本文件 (*.txt)|*.txt|CSV 文件 (*.csv)|*.csv"
        };
        if (picker.ShowDialog(this) == true) ImportFile(picker.FileName);
    }

    public void ImportFile(string path)
    {
        if (!balls || matrix == null) return;
        try
        {
            var omitted = PackBallList.Parse(File.ReadAllText(path), rows, columns);
            matrix.ReadCells(omitted);
            ShowMatrix();
            imported = true;
            ImportSummary.ToolTip = Path.GetFileName(path);
            if (ImportSummary.Text.Length > 0) ImportSummary.Visibility = Visibility.Visible;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException)
        {
            ShowError("导入失败，" + error.Message);
        }
    }

    void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    void Accept(object sender, RoutedEventArgs e) => DialogResult = true;
}
