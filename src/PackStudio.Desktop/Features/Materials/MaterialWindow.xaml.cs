using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PackStudio.Core;
using Vector = PackStudio.Core.Vector;

namespace PackStudio.Desktop;

public partial class MaterialWindow : Window
{
    readonly Workspace workspace;
    ProjectDocument Document => workspace.Document;
    Material? selected;
    HashSet<string>? expandedBeforeSearch;
    bool filtering;
    public event Action? MaterialApplied;

    public MaterialWindow(Workspace workspace)
    {
        this.workspace = workspace;
        InitializeComponent();
        Filter.TextChanged += (_, _) => ApplyFilter();
        Activated += (_, _) => UpdateDeletion();
        workspace.EditRestored += RestoreMaterial;
        Closed += (_, _) => workspace.EditRestored -= RestoreMaterial;
        Populate();
    }

    void RestoreMaterial(string path, string[] fields)
    {
        if (path.StartsWith("CustomMaterials.", StringComparison.Ordinal))
        {
            Populate();
            SelectMaterial(path["CustomMaterials.".Length..]);
        }
        else UpdateDeletion();
    }

    HashSet<string> ExpandedCategories() => MaterialTree.Items.Cast<TreeViewItem>()
        .Where(item => item.IsExpanded).Select(item => (string)item.Tag).ToHashSet();

    void ApplyFilter()
    {
        string query = Filter.Text.Trim();
        bool searching = query.Length > 0;
        if (searching) expandedBeforeSearch ??= ExpandedCategories();
        filtering = true;
        try
        {
            foreach (TreeViewItem category in MaterialTree.Items)
            {
                string key = (string)category.Tag;
                bool showGroup = !searching || key.Contains(query, StringComparison.OrdinalIgnoreCase);
                int count = 0;
                foreach (TreeViewItem item in category.Items)
                {
                    bool match = showGroup || ((Material)item.Tag).Name.Contains(query, StringComparison.OrdinalIgnoreCase);
                    item.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                    if (match) count++;
                }
                category.Visibility = count > 0 || key == CustomMaterials.Category ? Visibility.Visible : Visibility.Collapsed;
                if (searching) category.IsExpanded = count > 0;
                else if (expandedBeforeSearch != null) category.IsExpanded = expandedBeforeSearch.Contains(key);
                ((TreeRow)category.Header).SetCount(count.ToString());
                System.Windows.Automation.AutomationProperties.SetName(category, $"{key} ({count})");
            }
            if (!searching) expandedBeforeSearch = null;
        }
        finally { filtering = false; }
    }

    void Populate()
    {
        var expanded = ExpandedCategories();
        MaterialTree.Items.Clear();
        HideEditor();
        var items = MaterialSelection.Available(workspace.Catalog.Materials, Document).ToLookup(m => m.Category);
        var categories = items.Select(g => g.Key).Where(c => c != CustomMaterials.Category).Order();
        foreach (string key in categories.Append(CustomMaterials.Category))
        {
            var group = items[key].OrderBy(m => m.Name).ToList();
            var category = new TreeViewItem
            {
                Header = new TreeRow(key, true, group.Count.ToString()),
                Tag = key,
                Style = (Style)FindResource("ExplorerTreeItem"),
                IsExpanded = expanded.Contains(key)
            };
            foreach (var material in group)
            {
                var item = new TreeViewItem
                {
                    Header = new TreeRow(material.Name, false, swatch: MaterialPresentation.Swatch(material),
                        warning: MaterialPresentation.NeedsReview(material)),
                    Tag = material,
                    Style = (Style)FindResource("ExplorerTreeItem")
                };
                System.Windows.Automation.AutomationProperties.SetName(item, material.Name);
                category.Items.Add(item);
            }
            System.Windows.Automation.AutomationProperties.SetName(category, $"{key} ({group.Count})");
            MaterialTree.Items.Add(category);
        }
        if (Filter.Text.Length > 0) ApplyFilter();
    }

    void TreeClick(object sender, MouseButtonEventArgs e)
    {
        var element = e.OriginalSource as DependencyObject;
        while (element != null && element is not TreeViewItem)
        {
            if (element is System.Windows.Controls.Primitives.ToggleButton) return;
            element = VisualTreeHelper.GetParent(element);
        }
        if (element is TreeViewItem { Tag: string } category)
        {
            category.IsExpanded = !category.IsExpanded;
            e.Handled = true;
        }
        if (element is TreeViewItem { Tag: Material m } item && selected?.Id == m.Id)
        {
            item.IsSelected = false;
            HideEditor();
            e.Handled = true;
        }
    }

    public void SelectMaterial(string id)
    {
        Filter.Clear();
        foreach (TreeViewItem category in MaterialTree.Items)
            foreach (TreeViewItem item in category.Items)
                if (item.Tag is Material m && m.Id == id)
                {
                    category.IsExpanded = true;
                    item.IsSelected = true;
                    item.BringIntoView();
                    return;
                }
    }

    void SelectionChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (filtering) return;
        if (e.NewValue is TreeViewItem { Tag: Material m }) Edit(m);
        else HideEditor();
    }

    void HideEditor()
    {
        selected = null;
        Editor.Visibility = Visibility.Collapsed;
        Hint.Visibility = Visibility.Visible;
    }

    void Edit(Material m, bool draft = false)
    {
        if (draft && MaterialTree.SelectedItem is TreeViewItem current) current.IsSelected = false;
        selected = m;
        bool custom = CustomMaterials.IsCustomId(m.Id);
        Editor.Visibility = Visibility.Visible;
        Hint.Visibility = Visibility.Collapsed;
        Heading.Text = draft ? "新建自定义材料" : custom ? "方案自定义材料" : "内置材料 · 只读";
        Actions.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        CopyButton.Visibility = draft ? Visibility.Collapsed : Visibility.Visible;
        DeleteButton.Visibility = draft ? Visibility.Collapsed : Visibility.Visible;
        ConductType.IsEnabled = custom;
        ConductType.SelectedIndex = m.ConductType is >= 0 and <= 2 ? m.ConductType : -1;
        MaterialName.Text = m.Name;
        var k = m.EffectiveConductivity;
        Kx.Text = Format(k.X);
        Ky.Text = Format(k.Y);
        Kz.Text = Format(k.Z);
        Density.Text = Format(m.Density);
        SpecificHeat.Text = Format(m.SpecificHeat);
        foreach (var input in new[] { MaterialName, Kx, Ky, Kz, Density, SpecificHeat }) input.IsReadOnly = !custom;
        Feedback.Text = MaterialPresentation.NeedsReview(m) ? "物性待核实，请核对密度与比热。" : "";
        UpdateDeletion();
        if (draft)
        {
            MaterialName.Focus();
            MaterialName.SelectAll();
        }
    }

    static string Format(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    void TypeChanged(object sender, SelectionChangedEventArgs e)
    {
        Directions.Visibility = ConductType.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
        KLabel.Text = ConductType.SelectedIndex switch
        {
            2 => "X 导热率 W/(m·K)",
            1 => "参考导热率 W/(m·K)",
            _ => "导热率 W/(m·K)"
        };
    }

    void New_Click(object sender, RoutedEventArgs e) => Edit(CustomMaterials.Create(), true);

    void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (selected != null) Edit(CustomMaterials.Copy(workspace.Catalog.Materials, Document, selected.Id), true);
    }

    void UpdateDeletion()
    {
        bool used = selected != null && Document.MaterialAssignments.ContainsValue(selected.Id);
        DeleteButton.IsEnabled = !used;
        DeleteButton.ToolTip = used ? "请先为使用此材料的组件更换选材。" : null;
        ToolTipService.SetShowOnDisabled(DeleteButton, true);
    }

    void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (selected == null) return;
        try
        {
            string id = selected.Id;
            workspace.EditMaterial(id, "删除自定义材料", project => CustomMaterials.Delete(project, id));
            Populate();
            MaterialApplied?.Invoke();
        }
        catch (InvalidOperationException ex) { Feedback.Text = ex.Message; }
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        if (selected == null) return;
        try
        {
            static double Number(TextBox box) => double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                ? value : throw new ArgumentException("请填写有效数值。");
            int type = ConductType.SelectedIndex;
            var k = type == 2 ? new Vector(Number(Kx), Number(Ky), Number(Kz)) : Vector.Isotropic(Number(Kx));
            var material = selected with
            {
                Name = MaterialName.Text.Trim(), ConductType = type, Conductivity = k,
                Density = Number(Density), SpecificHeat = Number(SpecificHeat)
            };
            workspace.EditMaterial(material.Id, "保存自定义材料", project => CustomMaterials.Save(project, material));
            Populate();
            SelectMaterial(material.Id);
            MaterialApplied?.Invoke();
        }
        catch (ArgumentException ex) { Feedback.Text = ex.Message; }
    }
}
