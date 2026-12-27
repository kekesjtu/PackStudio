using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;

namespace PackStudio.Desktop;

public static class FieldLayout
{
    // 只保留当前视口所需的高度。底部字段收起时不会把开关向下推，向上滚动时随即释放。
    internal static void KeepScrollPosition(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource != sender || e.VerticalChange == 0 && e.ViewportHeightChange == 0) return;
        var content = (FrameworkElement)((ScrollViewer)sender).Content;
        double bottom = e.VerticalOffset + e.ViewportHeight - content.Margin.Top - content.Margin.Bottom;
        content.MinHeight = e.VerticalOffset > 0 ? Math.Max(0, bottom) : 0;
    }

    // 折叠行不参与 WPF 的共享列计算。按整栏标签预留宽度，避免展开条件字段时编辑列左右移动。
    internal static void ReserveLabelWidth(Panel panel)
    {
        var rows = panel.Children.OfType<Grid>().Where(row => row.ColumnDefinitions.Count > 0 &&
            row.ColumnDefinitions[0].SharedSizeGroup == "ParameterLabels").ToArray();
        if (rows.Length == 0) return;
        var available = new Size(double.PositiveInfinity, double.PositiveInfinity);
        double width = rows[0].ColumnDefinitions[0].MinWidth;
        foreach (var row in rows)
        {
            var label = row.Children.OfType<FrameworkElement>().First(child => Grid.GetColumn(child) == 0);
            label.Measure(available);
            width = Math.Max(width, label.DesiredSize.Width);
        }
        foreach (var row in rows) row.ColumnDefinitions[0].MinWidth = width;
    }

    public static Grid FieldRow(string label, FrameworkElement editor, BindingBase? symbolBinding = null)
    {
        var row = Row();
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto, MinWidth = 64, SharedSizeGroup = "ParameterLabels" });
        row.ColumnDefinitions.Add(new());
        row.ColumnDefinitions.Add(new() { Width = new GridLength(72) });
        var text = Label(label);
        if (symbolBinding == null)
        {
            text.SetResourceReference(FrameworkElement.MarginProperty, "FieldLabelSpacing");
            row.Children.Add(text);
        }
        else
        {
            var panel = new DockPanel();
            panel.SetResourceReference(FrameworkElement.MarginProperty, "FieldLabelSpacing");
            var symbol = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new(8, 0, 0, 0),
                FontFamily = new("Segoe UI"), FontWeight = FontWeights.SemiBold };
            symbol.SetResourceReference(TextBlock.ForegroundProperty, "AccentInk");
            symbol.SetBinding(TextBlock.TextProperty, symbolBinding);
            DockPanel.SetDock(symbol, Dock.Right);
            panel.Children.Add(symbol);
            panel.Children.Add(text);
            row.Children.Add(panel);
        }
        AutomationProperties.SetLabeledBy(editor, text);
        Grid.SetColumn(editor, 1);
        editor.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(editor);
        return row;
    }

    public static TextBlock Label(string label) => new()
    {
        Text = label, ToolTip = label, TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center
    };

    public static Grid FullWidthRow(FrameworkElement content)
    {
        var row = Row();
        content.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(content);
        return row;
    }

    static Grid Row()
    {
        var row = new Grid();
        row.SetResourceReference(FrameworkElement.StyleProperty, "FieldRow");
        return row;
    }

    public static Grid HeaderBodyRow(FrameworkElement header, FrameworkElement body)
    {
        var row = FullWidthRow(header);
        var line = new RowDefinition { Height = GridLength.Auto };
        line.MinHeight = (double)row.FindResource("FieldLineHeight");
        row.RowDefinitions.Add(line);
        row.RowDefinitions.Add(new() { Height = GridLength.Auto });
        body.SetResourceReference(FrameworkElement.MarginProperty, "FieldBodySpacing");
        Grid.SetRow(body, 1);
        row.Children.Add(body);
        return row;
    }
}
