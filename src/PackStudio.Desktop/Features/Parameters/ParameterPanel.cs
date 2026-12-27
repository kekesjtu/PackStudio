using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Newtonsoft.Json.Linq;
using PackStudio.Core;

namespace PackStudio.Desktop;

public sealed partial class ParameterPanel
{
    readonly Workspace workspace;
    readonly StackPanel FieldsPanel;
    readonly Dictionary<string, UIElement[]> pages = [];
    ParameterForm form = null!;
    public IReadOnlyList<WizardStep> Steps { get; private set; } = [];
    string shownStep = "";
    public string? ActiveParameterKey { get; private set; }
    public event Action? Changed;
    public ParameterPanel(Workspace workspace, StackPanel panel)
    {
        this.workspace = workspace; FieldsPanel = panel;
        Grid.SetIsSharedSizeScope(panel, true);
        workspace.IssuesChanged += () => SelectIssue(null);
        panel.LostKeyboardFocus += (_, _) => workspace.FinishTyping();
    }
    void FormChanged(IReadOnlyList<(ParameterField Field, string Property)> affected)
    {
        if (shownStep == "metal_layers" && workspace.Template.Info.Id == "chip_array" &&
            affected.Any(change => change.Field.Key == "metal.layers"))
            UpdateLayerChoice();
        // 尺寸图使用固定比例。仅选项、标注和建模示意随参数变化。
        bool clearSelection = ActiveParameterKey != null && !CanLocate(ActiveParameterKey);
        if (clearSelection) ActiveParameterKey = null;
        if (clearSelection || shownStep == "modeling" || affected.Any(change =>
            change.Property == nameof(ParameterField.Symbol) ||
            change.Property == nameof(ParameterField.Value) && change.Field.Key is
                "cover.type" or "stiffener.enabled" or "plate.underfill_mold" or "plate.adhesive_enabled"
                or "bga.staggered" or "bga.center_staggered"))
            Changed?.Invoke();
    }
    public void Reset()
    {
        pages.Clear();
        if (form != null) form.Changed -= FormChanged;
        form = new(workspace);
        form.Changed += FormChanged;
        Steps = workspace.Template.Steps.Select(s => new WizardStep(s["key"].Text(), s["label"].Text())).ToArray();
    }
    public void Show(string step)
    {
        shownStep = step;
        ActiveParameterKey = null;
        FieldsPanel.Children.Clear();
        if (pages.TryGetValue(step, out var page))
        {
            foreach (var row in page) FieldsPanel.Children.Add(row);
        }
        else
        {
            if (step == "summary") AddSummary();
            else AddFields(step);
            // 层表有独立的编辑副本。其他栏目只缓存绑定方案的控件，矩阵草稿由弹窗持有。
            if (!FieldsPanel.Children.OfType<Grid>().Any(g => g.DataContext is ParameterField { Type: "table" }))
                pages.Add(step, FieldsPanel.Children.Cast<UIElement>().ToArray());
        }
        if (activeIssue != null || page != null) HighlightIssue();
    }

    internal void InvalidateMaterialChoices() => pages.Clear();

    internal void RestoreEdit(string path, string[] changed)
    {
        form.Notify(changed);
        bool materials = path.StartsWith("MaterialAssignments.", StringComparison.Ordinal) ||
            path.StartsWith("CustomMaterials.", StringComparison.Ordinal);
        if (materials) InvalidateMaterialChoices();
        if (materials || form.Fields.Any(f => f.Step == shownStep && f.Type == "table" && changed.Contains(f.Key)))
            Show(shownStep);
    }

    void AddFields(string step)
    {
        var fields = form.Fields.Where(f => f.Step == step && f.Type != "footprint").ToList();
        var materials = form.Materials.Where(f => f.Step == step).ToList();
        bool Footer(ParameterField f) => f.Definition["placement"].Text() == "footer";
        var byMaterial = fields.Where(f => !Footer(f)).ToLookup(f => f.Definition["after_material"].Text());
        foreach (var field in byMaterial[""])
        {
            if (field.Key == "bga.ball_map") continue;
            if (field.Key == "substrate.layers")
            {
                AddLayerChoice(field);
                continue;
            }
            var row = field.Key == "bga.ball_map_enabled"
                ? FieldView.BallMapRow(field, fields.Single(f => f.Key == "bga.ball_map"))
                : FieldView.Create(field);
            AddRow(field, row);
        }
        foreach (var material in materials)
        {
            AddMaterial(material);
            foreach (var field in byMaterial[material.Key["$material:".Length..]])
                AddRow(field, FieldView.Create(field));
        }
        foreach (var field in fields.Where(Footer)) FieldsPanel.Children.Add(FieldView.Create(field));
        if (fields.Concat(materials).Any(f => f.Definition["visible_when"] != null))
            FieldLayout.ReserveLabelWidth(FieldsPanel);
        var empty = new TextBlock { Text = "当前封装配置未启用此组件。", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.SlateGray, Margin = new(0, 8, 0, 14) };
        var visibility = new MultiBinding { Converter = new EmptySectionVisibility() };
        foreach (var field in fields.Concat(materials)) visibility.Bindings.Add(new Binding(nameof(ParameterField.Visible)) { Source = field });
        empty.SetBinding(UIElement.VisibilityProperty, visibility);
        FieldsPanel.Children.Add(empty);
    }

    void AddLayerChoice(ParameterField field)
    {
        var box = new ComboBox { ToolTip = "仅切换金属层表，保留基板总厚度和两面铜层。可撤销切换。" };
        var row = FieldLayout.FieldRow(field.Label, box);
        row.DataContext = field;
        FieldsPanel.Children.Add(row);
        UpdateLayerChoice();
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedItem is not string choice || !box.IsEnabled ||
                form.Values["metal.layers"] is not JArray rows || choice == $"{rows.Count}-Layer") return;
            if (!CommitTableEdits()) { UpdateLayerChoice(); return; }
            field.Set(new JValue(choice));
            Show(shownStep);
        };
    }

    void UpdateLayerChoice()
    {
        var row = FieldsPanel.Children.OfType<Grid>().FirstOrDefault(g => g.DataContext is ParameterField { Key: "substrate.layers" });
        if (row?.DataContext is not ParameterField field) return;
        var box = row.Children.OfType<ComboBox>().Single();
        var rows = form.Values["metal.layers"] as JArray;
        bool standard = rows is { Count: 2 or 4 } && rows.All(r => r is JObject);
        box.IsEnabled = standard;
        if (standard)
        {
            if (box.Items.Count != 2) box.ItemsSource = field.Options.Select(o => o["value"].Text()).ToArray();
            box.SelectedItem = $"{rows!.Count}-Layer";
        }
        else
        {
            box.ItemsSource = new[] { $"自定义层表（{rows?.Count ?? 0} 层）" };
            box.SelectedIndex = 0;
        }
    }

    void AddRow(ParameterField field, FrameworkElement row)
    {
        if (shownStep == "modeling" || field.Type is "integer" or "number")
        {
            row.GotKeyboardFocus += (_, _) => Highlight(field.Key);
            row.PreviewMouseDown += (_, _) => Highlight(field.Key);
        }
        FieldsPanel.Children.Add(row);
    }

    internal bool CanLocate(string key) => FieldsPanel.Children.OfType<Grid>()
        .Any(row => row.IsVisible && row.IsEnabled && row.DataContext is ParameterField field && field.Key == key);

    void Highlight(string key)
    {
        if (ActiveParameterKey == key) return;
        ActiveParameterKey = key;
        Changed?.Invoke();
    }

    public bool CommitTableEdits() => FieldsPanel.Children.OfType<Grid>()
        .Where(row => row.IsVisible && row.DataContext is ParameterField { Type: "table" })
        .SelectMany(Descendants).OfType<DataGrid>()
        .All(table => table.CommitEdit(DataGridEditingUnit.Cell, true) && table.CommitEdit(DataGridEditingUnit.Row, true));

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
