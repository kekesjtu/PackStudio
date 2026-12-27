using System.Windows;
using System.Windows.Controls;
using Newtonsoft.Json.Linq;
using PackStudio.Core;
using static PackStudio.Desktop.FieldLayout;

namespace PackStudio.Desktop;
public sealed partial class ParameterPanel
{
    void AddMaterial(ParameterField state)
    {
        string group = state.Key["$material:".Length..];
        var selection = workspace.Template.MaterialSelections.Single(s => s["key"].Text() == group);
        var document = workspace.Document;
        var choices = MaterialSelection.Choices(workspace.Catalog.Materials, document, selection);
        string id = choices.SelectedId;
        var allowed = choices.Items.ToLookup(m => m.Category);
        var groups = new ComboBox
        {
            ItemsSource = allowed.Select(g => g.Key).Order().ToList(),
        };
        var box = new ComboBox
        {
            ItemTemplate = MaterialPresentation.Template,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            SelectedValuePath = "Id"
        };
        TextSearch.SetTextPath(box, "Name");
        box.SetBinding(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding("SelectedItem.Name") { Source = box });
        groups.SetBinding(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding("SelectedItem") { Source = groups });
        void Filter(bool select)
        {
            var candidates = allowed[groups.SelectedItem as string ?? ""].OrderBy(m => m.Name)
                .Select(m => new MaterialPresentation.Option(m)).ToArray();
            box.ItemsSource = candidates;
            box.SelectedValue = select ? candidates.FirstOrDefault()?.Id : id;
        }

        groups.SelectedItem = choices.Items.FirstOrDefault(m => m.Id == id)?.Category ?? choices.Items.FirstOrDefault()?.Category;
        Filter(false);
        groups.SelectionChanged += (_, _) => Filter(true);
        box.SelectionChanged += (_, _) =>
        {
            if (workspace.Document == document && box.SelectedValue is string value && document.MaterialAssignments.GetValueOrDefault(group) != value)
            {
                workspace.AssignMaterial(group, value);
                InvalidateMaterialChoices();
            }
        };
        foreach (var view in new FrameworkElement[] { new Separator { Margin = new(0, 4, 0, 8) }, FieldRow("材料组", groups), FieldRow(selection["label"].Text(), box) })
        {
            view.DataContext = state;
            FieldView.VisibilityBinding(view, state);
            FieldsPanel.Children.Add(view);
        }
    }
}
