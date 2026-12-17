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
        var allowed = choices.Items;
        var groups = new ComboBox
        {
            ItemsSource = allowed.Select(m => m.Category).Distinct().Order().ToList(),
        };
        var box = new ComboBox
        {
            ItemTemplate = MaterialPresentation.Template(),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            ItemContainerStyle = new Style(typeof(ComboBoxItem)) { Setters = { new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch) } },
            SelectedValuePath = "Id"
        };
        void Filter(bool select)
        {
            var candidates = allowed.Where(m => m.Category == groups.SelectedItem?.ToString()).OrderBy(m => m.Name).ToList();
            box.ItemsSource = candidates.Select(m => new MaterialPresentation.Option(m)).ToList();
            box.SelectedValue = select ? candidates.FirstOrDefault()?.Id : id;
        }

        groups.SelectedItem = allowed.FirstOrDefault(m => m.Id == id)?.Category ?? allowed.FirstOrDefault()?.Category;
        Filter(false);
        groups.SelectionChanged += (_, _) => Filter(true);
        box.SelectionChanged += (_, _) =>
        {
            if (workspace.Document == document && box.SelectedValue is string value && document.MaterialAssignments.GetValueOrDefault(group) != value)
            {
                document.MaterialAssignments[group] = value;
                workspace.Dirty();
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
