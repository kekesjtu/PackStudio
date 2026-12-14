using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using PackStudio.Core;

namespace PackStudio.Desktop;

public sealed partial class ParameterPanel
{
    readonly Workspace workspace;
    readonly StackPanel FieldsPanel;
    ParameterForm form = null!;
    public string? ActiveModelingKey { get; private set; }
    public event Action? Changed;
    public ParameterPanel(Workspace workspace, StackPanel panel)
    {
        this.workspace = workspace; FieldsPanel = panel;
        Grid.SetIsSharedSizeScope(panel, true);
    }
    void FormChanged() => Changed?.Invoke();
    public void Reset()
    {
        if (form != null) form.Changed -= FormChanged;
        form = new(workspace);
        form.Changed += FormChanged;
    }
    public void Show(string step)
    {
        ActiveModelingKey = null;
        FieldsPanel.Children.Clear();
        if (step == "summary") { AddSummary(); return; }
        var fields = form.Fields.Where(f => f.Step == step && f.Type != "footprint").ToList();
        var materials = form.Materials.Where(f => f.Step == step).ToList();
        bool Footer(ParameterField f) => f.Definition["placement"].Text() == "footer";
        var byMaterial = fields.Where(f => !Footer(f)).ToLookup(f => f.Definition["after_material"].Text());
        foreach (var field in byMaterial[""])
        {
            if (field.Key == "bga.ball_map") continue;
            var row = field.Key == "bga.ball_map_enabled"
                ? FieldView.BallMapRow(field, fields.Single(f => f.Key == "bga.ball_map"))
                : FieldView.Create(field);
            if (step == "modeling")
            {
                row.GotKeyboardFocus += (_, _) => HighlightModelingRow(field.Key);
                row.PreviewMouseDown += (_, _) => HighlightModelingRow(field.Key);
            }
            FieldsPanel.Children.Add(row);
        }
        foreach (var material in materials)
        {
            AddMaterial(material);
            foreach (var field in byMaterial[material.Key["$material:".Length..]])
                FieldsPanel.Children.Add(FieldView.Create(field));
        }
        foreach (var field in fields.Where(Footer)) FieldsPanel.Children.Add(FieldView.Create(field));
        var empty = new TextBlock { Text = "当前封装配置未启用此组件。", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.SlateGray, Margin = new(0, 8, 0, 14) };
        var visibility = new MultiBinding { Converter = new EmptySectionVisibility() };
        foreach (var field in fields.Concat(materials)) visibility.Bindings.Add(new Binding(nameof(ParameterField.Visible)) { Source = field });
        empty.SetBinding(UIElement.VisibilityProperty, visibility);
        FieldsPanel.Children.Add(empty);
    }

    void HighlightModelingRow(string key)
    {
        if (ActiveModelingKey == key) return;
        ActiveModelingKey = key;
        Changed?.Invoke();
    }

    ParameterField? Find(string path) => path.StartsWith("MaterialAssignments.")
        ? form.Materials.FirstOrDefault(f => f.Key == "$material:" + path["MaterialAssignments.".Length..])
        : form.Fields.FirstOrDefault(f => f.ContainsPath(path));
    public string? StepFor(string path) => path == "Name" ? "summary" : Find(path)?.Step;

    public bool CommitTableEdits() => Descendants(FieldsPanel).OfType<DataGrid>().Where(table => table.IsVisible)
        .All(table => table.CommitEdit(DataGridEditingUnit.Cell, true) && table.CommitEdit(DataGridEditingUnit.Row, true));

    public void Focus(string path)
    {
        static void FocusEditor(Control? editor)
        {
            editor?.Focus();
            if (editor is TextBox text) text.SelectAll();
        }

        if (path == "Name")
        {
            FocusEditor(Descendants(FieldsPanel).OfType<TextBox>().FirstOrDefault());
            return;
        }
        if (Find(path) is not { } field) return;
        if (field.Key == "bga.ball_map" && field.Visible)
        {
            SolderBallMapDialog.Edit(Window.GetWindow(FieldsPanel), field, path);
            return;
        }
        var views = FieldsPanel.Children.OfType<FrameworkElement>().Where(v => v.DataContext == field);
        var view = path.StartsWith("MaterialAssignments.") ? views.LastOrDefault() : views.FirstOrDefault();
        if (view == null) return;
        view.BringIntoView();
        var children = Descendants(view).ToList();
        if (children.OfType<DataGrid>().FirstOrDefault() is { } table)
        {
            LocateCell(table, path[field.Key.Length..]);
            table.Focus();
        }
        else FocusEditor(children.OfType<Control>().FirstOrDefault(c => c.Focusable));
    }

    internal static void LocateCell(DataGrid table, string suffix)
    {
        var parts = suffix.Split(['[', ']', '.'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !int.TryParse(parts[0], out int index) || index < 0 || index >= table.Items.Count) return;
        table.SelectedIndex = index;
        var column = parts.Length > 1 ? table.Columns.FirstOrDefault(c => c.SortMemberPath == parts[1]) : table.Columns.FirstOrDefault();
        table.ScrollIntoView(table.SelectedItem, column);
        if (column != null) table.CurrentCell = new(table.SelectedItem, column);
    }

    static IEnumerable<DependencyObject> Descendants(DependencyObject view)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(view); i++)
        {
            var child = VisualTreeHelper.GetChild(view, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
}
