using System.Windows;
using System.Windows.Controls;
using PackStudio.Core;
using PackStudio.Desktop;

namespace PackStudio.Desktop.Tests;

static class MaterialWindowChecks
{
    public static async Task Run(MainWindow main, Workspace workspace)
    {
        workspace.Select("cbga_fc");
        await workspace.GenerateAsync();
        var dialog = new MaterialWindow(workspace) { ShowActivated = false, ShowInTaskbar = false, Opacity = 0 };
        dialog.Show();
        try
        {
            T Find<T>(string name) where T : FrameworkElement => (T)dialog.FindName(name);
            void Click(string name) => Find<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
            var tree = Find<TreeView>("MaterialTree");
            var type = Find<ComboBox>("ConductType");
            var density = Find<TextBox>("Density");
            var name = Find<TextBox>("MaterialName");
            var folder = tree.Items.Cast<TreeViewItem>().Single(t => (string)t.Tag == CustomMaterials.Category);
            Check(folder.Items.Count == 0, "empty custom folder missing");
            Check(tree.Items.Cast<TreeViewItem>().SelectMany(t => t.Items.Cast<TreeViewItem>())
                .All(t => workspace.Catalog.Materials.Items.ContainsKey(((Material)t.Tag).Id)), "calculated material visible");
            dialog.SelectMaterial("silicon");
            Check(density.IsReadOnly && !type.IsEnabled && type.SelectedIndex == 1, "built-in must be read-only");
            dialog.UpdateLayout();
            Check(density is NumericEditor { Unit: "kg/m³" } && Find<TextBox>("Kx") is NumericEditor { Unit: "W/(m·K)" } &&
                Math.Abs(density.ActualHeight - name.ActualHeight) < 0.5 &&
                Math.Abs(density.ActualHeight - type.ActualHeight) < 0.5, "材料输入框高度或物性单位不一致");
            Click("CopyButton");
            Check(!density.IsReadOnly && type.SelectedIndex == 1, "copy changed type");
            density.Text = "1";
            name.Text = "Test silicon";
            var filter = Find<TextBox>("Filter");
            var expanded = tree.Items.Cast<TreeViewItem>().Where(t => t.IsExpanded).ToArray();
            filter.Text = "no such material 91042";
            Check(tree.Items.Cast<TreeViewItem>().Where(t => !Equals(t.Tag, CustomMaterials.Category))
                .All(t => t.Visibility == Visibility.Collapsed), "search left unrelated materials visible");
            filter.Text = "Silicon";
            Check(tree.Items.Cast<TreeViewItem>().SelectMany(t => t.Items.Cast<TreeViewItem>())
                .Any(t => ((Material)t.Tag).Id == "silicon" && t.Visibility == Visibility.Visible), "matching material hidden");
            filter.Clear();
            Check(Find<StackPanel>("Editor").IsVisible && name.Text == "Test silicon" && density.Text == "1",
                "filter discarded the unsaved material");
            Check(tree.Items.Contains(folder) && tree.Items.Cast<TreeViewItem>().Where(t => t.IsExpanded).SequenceEqual(expanded),
                "filter rebuilt the tree or changed expanded categories");
            Click("SaveButton");
            var custom = workspace.Document.CustomMaterials.Single();
            Check(custom.Id != "silicon" && custom.ConductType == 1 && custom.Density == 1 && !workspace.IsCurrent,
                "copy did not preserve an independent type and invalidate the model");
            var steps = (ListBox)main.FindName("StepList");
            var slot = workspace.Template.MaterialSelections.Single(m => m["key"].Text() == "group-substrate");
            steps.SelectedValue = slot["step"].Text();
            var panel = (StackPanel)main.FindName("FieldsPanel");
            var combos = panel.Children.OfType<Grid>()
                .Where(g => g.DataContext is ParameterField { Key: "$material:group-substrate" })
                .SelectMany(g => g.Children.OfType<ComboBox>()).ToArray();
            combos[0].SelectedItem = CustomMaterials.Category;
            Check(workspace.Document.MaterialAssignments["group-substrate"] == custom.Id, "custom assignment was not saved");
            var option = combos[1].SelectedItem!;
            Check((bool)option.GetType().GetProperty("NeedsReview")!.GetValue(option)!, "custom warning not reflected");
            workspace.Undo();
            Check(workspace.Document.MaterialAssignments["group-substrate"] != custom.Id && Find<Button>("DeleteButton").IsEnabled,
                "undo assignment did not release the custom material");
            workspace.Redo();
            Check(workspace.Document.MaterialAssignments["group-substrate"] == custom.Id && !Find<Button>("DeleteButton").IsEnabled,
                "redo assignment did not restore the component reference");
            Click("DeleteButton");
            Check(workspace.Document.CustomMaterials.Count == 1, "assigned material deleted");
            density.Text = "2310";
            Click("SaveButton");
            Check(!Find<Button>("DeleteButton").IsEnabled, "delete should be disabled for an assigned material");
            workspace.Undo();
            Check(workspace.Document.CustomMaterials.Single().Density == 1 && density.Text == "1", "undo material editor did not restore density");
            workspace.Redo();
            Check(density.Text == "2310", "redo did not refresh the visible material");
            await workspace.GenerateAsync();
            Check(workspace.Model?.Materials[custom.Id].Density == 2310, "edited material did not reach model");
            Click("CopyButton");
            type.SelectedIndex = 2;
            Check(Find<StackPanel>("Directions").Visibility == Visibility.Visible, "directional inputs missing");
            NewPackageChecks.Capture(dialog, "material-editor.png");
            Click("SaveButton");
            Check(workspace.Document.CustomMaterials.Count == 2 && workspace.Document.CustomMaterials[1].ConductType == 2,
                "explicit directional copy lost");
            Click("DeleteButton");
            Click("NewButton");
            name.Text = "Test new";
            Find<TextBox>("Kx").Text = "5";
            Click("SaveButton");
            Check(workspace.Document.CustomMaterials.Last().EffectiveConductivity == PackStudio.Core.Vector.Isotropic(5),
                "new scalar material not saved");
            Click("DeleteButton");
            Check(workspace.Document.CustomMaterials.Single().Id == custom.Id, "wrong custom material removed");
            workspace.Undo();
            Check(workspace.Document.CustomMaterials.Last().Name == "Test new", "undo did not restore a deleted material");
            workspace.Undo();
            Check(workspace.Document.CustomMaterials.Single().Id == custom.Id, "undo creation left a custom material");
            Console.WriteLine("PASS desktop materials");
        }
        finally { dialog.Close(); }
    }
}
