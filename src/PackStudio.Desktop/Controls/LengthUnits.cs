using System.Globalization;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace PackStudio.Desktop;

// 单位是编辑器的显示状态。只有用户真正输入数值才将它换算为方案中的毫米。
internal static class LengthUnits
{
    static readonly (string Symbol, string Name, double Millimeters)[] Units =
    [
        ("mm", "毫米", 1), ("µm", "微米", 0.001), ("mil", "密耳", 0.0254),
        ("in", "英寸", 25.4), ("cm", "厘米", 10), ("m", "米", 1000), ("ft", "英尺", 304.8)
    ];

    internal static double Scale(string symbol) => Units.First(u => u.Symbol == symbol).Millimeters;
    internal static string Display(double mm, double scale, string format = "G12") =>
        (mm / scale).ToString(format, CultureInfo.InvariantCulture);

    internal static void Open(Button button, string symbol, Action<string> select)
    {
        var menu = new ContextMenu { PlacementTarget = button, Placement = PlacementMode.Bottom };
        foreach (var unit in Units)
        {
            var item = new MenuItem
            {
                Header = $"{unit.Symbol}    {unit.Name}", Tag = unit.Symbol,
                IsCheckable = true, IsChecked = unit.Symbol == symbol
            };
            item.Click += (_, _) => select(unit.Symbol);
            menu.Items.Add(item);
        }
        button.ContextMenu = menu;
        menu.IsOpen = true;
    }

    internal static ComboBox Picker(string current, Action<string> select)
    {
        var picker = new ComboBox
        {
            Width = 73, ItemsSource = Units.Select(u => u.Symbol).ToArray(),
            SelectedItem = current, ToolTip = "切换长度单位，方案仍以毫米保存"
        };
        System.Windows.Automation.AutomationProperties.SetName(picker, "长度单位");
        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedItem is string symbol) select(symbol);
        };
        return picker;
    }

    // 两种表格都保留源数据的毫米值，只在显示和用户提交时经过单位换算。
    internal sealed class Cell(double scale, bool editing) : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is null or DBNull) return "";
            if (value is string text)
            {
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)) return text;
                value = parsed;
            }
            if (value is not (double or float or int or long or decimal)) return value;
            return Display(System.Convert.ToDouble(value, CultureInfo.InvariantCulture), scale, editing ? "R" : "G12");
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not string text || scale == 1) return value;
            var token = FieldValues.ParseNumber(text, scale: scale);
            return token is Newtonsoft.Json.Linq.JValue scalar
                ? scalar.ToString(CultureInfo.InvariantCulture) : text;
        }
    }
}
