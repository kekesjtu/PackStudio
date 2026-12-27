using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using PackStudio.Core;

namespace PackStudio.Desktop;

public sealed class NumericEditor : TextBox
{
    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(
        nameof(Unit), typeof(string), typeof(NumericEditor), new PropertyMetadata(""));
    public static readonly DependencyProperty IsIntegerProperty = DependencyProperty.Register(
        nameof(IsInteger), typeof(bool), typeof(NumericEditor));
    public static readonly DependencyProperty IsLengthProperty = DependencyProperty.Register(
        nameof(IsLength), typeof(bool), typeof(NumericEditor));
    public static readonly DependencyProperty HasInputErrorProperty = DependencyProperty.Register(
        nameof(HasInputError), typeof(bool), typeof(NumericEditor));

    public string Unit { get => (string)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public bool IsInteger { get => (bool)GetValue(IsIntegerProperty); set => SetValue(IsIntegerProperty, value); }
    public bool IsLength { get => (bool)GetValue(IsLengthProperty); set => SetValue(IsLengthProperty, value); }
    public bool HasInputError { get => (bool)GetValue(HasInputErrorProperty); set => SetValue(HasInputErrorProperty, value); }
    internal Action<int>? StepRequested { get; set; }

    public NumericEditor()
    {
        DataObject.AddPastingHandler(this, (_, e) =>
        {
            if (e.DataObject.GetData(DataFormats.UnicodeText) is not string input || !NumericText(input))
                e.CancelCommand();
        });
        AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if (e.OriginalSource is Button { Name: "UnitMenu" } selector)
            {
                OpenUnits(selector);
                e.Handled = true;
                return;
            }
            if (e.OriginalSource is not RepeatButton button) return;
            Step(button.Name == "Increase" ? 1 : -1);
            e.Handled = true;
        }));
    }

    public NumericEditor(ParameterField field) : this()
    {
        DataContext = field;
        IsInteger = field.Type == "integer";
        IsLength = field.IsLength;
        SetBinding(UnitProperty, new Binding(nameof(ParameterField.Unit)) { Source = field });
        AutomationProperties.SetName(this, field.Label);
        SetBinding(AutomationProperties.HelpTextProperty, new Binding(nameof(ParameterField.InputHelp)) { Source = field });
        SetBinding(TextProperty, new Binding(nameof(ParameterField.TextValue)) { Source = field, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        SetBinding(HasInputErrorProperty, new Binding(nameof(ParameterField.HasError)) { Source = field });
        SetBinding(ToolTipProperty, new Binding(nameof(ParameterField.Error)) { Source = field });
    }

    void OpenUnits(Button selector)
    {
        if (IsLength && DataContext is ParameterField field)
            LengthUnits.Open(selector, field.Unit, symbol =>
            {
                field.Unit = symbol;
                Focus();
                SelectAll();
            });
    }

    static bool NumericText(string text) => text.All(c => char.IsAsciiDigit(c) || c is '-' or '+' or '.' or 'e' or 'E');

    protected override void OnPreviewTextInput(TextCompositionEventArgs e)
    {
        if (!NumericText(e.Text)) e.Handled = true;
        else base.OnPreviewTextInput(e);
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (IsKeyboardFocused) SelectAll();
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        // 首次单击时，避免 TextBox 的默认光标定位取消全选。调节按钮保留自己的鼠标捕获。
        bool stepping = GetTemplateChild("Stepper") is UIElement { IsMouseOver: true };
        if (stepping && DataContext is ParameterField field) field.FinishTyping();
        if (!IsKeyboardFocusWithin && !stepping &&
            GetTemplateChild("UnitMenu") is not UIElement { IsMouseOver: true } && Focus())
            e.Handled = true;
        else base.OnPreviewMouseLeftButtonDown(e);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        if (e.OriginalSource is RepeatButton && DataContext is ParameterField field) field.FinishTyping();
        base.OnLostMouseCapture(e);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (IsLength && e.KeyboardDevice.Modifiers == ModifierKeys.Alt && e.SystemKey == Key.Down &&
            GetTemplateChild("UnitMenu") is Button selector)
        {
            OpenUnits(selector);
            e.Handled = true;
        }
        else if (IsInteger && !IsReadOnly && e.KeyboardDevice.Modifiers == ModifierKeys.None && e.Key is Key.Up or Key.Down)
        {
            if (!e.IsRepeat && DataContext is ParameterField field) field.FinishTyping();
            Step(e.Key == Key.Up ? 1 : -1);
            e.Handled = true;
        }
        else base.OnPreviewKeyDown(e);
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        if ((e.Key == Key.Enter || IsInteger && e.Key is Key.Up or Key.Down) && DataContext is ParameterField field)
            field.FinishTyping();
        base.OnPreviewKeyUp(e);
    }

    void Step(int delta)
    {
        if (IsReadOnly || !IsInteger || !IsEnabled) return;
        if (StepRequested != null) StepRequested(delta);
        else if (double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value))
            SetCurrentValue(TextProperty, (Math.Truncate(value) + delta).ToString(CultureInfo.InvariantCulture));
        if (IsKeyboardFocused) SelectAll();
    }
}
