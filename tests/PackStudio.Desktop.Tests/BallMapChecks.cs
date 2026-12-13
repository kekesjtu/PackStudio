using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Newtonsoft.Json.Linq;
using PackStudio.Core;
using PackStudio.Desktop;

namespace PackStudio.Desktop.Tests;

static class BallMapChecks
{
    public static void Run(Button edit, Workspace workspace)
    {
        var map = (ParameterField)edit.DataContext;
        var original = map.Value!.DeepClone();
        long revision = workspace.Revision;
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "A1,-0.25,0.35\n\"B,2\",0.2,-0.1");
            Open(edit, dialog =>
            {
                dialog.ImportFile(file);
                var grid = (DataGrid)dialog.FindName("Points");
                if (grid.Items.Count != 2 || ((TextBox)dialog.FindName("RowCountBox")).Text != "2")
                    throw new Exception("CSV import did not populate the table and row count");
                if (workspace.Document.TemplateId == "pbga_fc") NewPackageChecks.Capture(dialog, "solder-ball-map.png");
                dialog.Close();
            });
            if (!JToken.DeepEquals(original, map.Value) || workspace.Revision != revision)
                throw new Exception("cancelled ball map edits changed the document");

            Open(edit, dialog =>
            {
                File.WriteAllText(file, "ID,X,Y\nA1,-0.25,0.35\n\"B,2\",0.2,-0.1");
                dialog.ImportFile(file);
                File.WriteAllText(file, "A3,0,0\nA4,NaN,1");
                dialog.ImportFile(file);
                var grid = (DataGrid)dialog.FindName("Points");
                if (!((TextBlock)dialog.FindName("ErrorText")).Text.Contains("第 2 行") || grid.Items.Count != 2)
                    throw new Exception("invalid import was not rejected atomically");
                var count = (TextBox)dialog.FindName("RowCountBox");
                count.Text = "3";
                Click((Button)dialog.FindName("OkButton"));
                if (!dialog.IsVisible || grid.Items.Count != 3) throw new Exception("incomplete ball map was committed");
                count.Text = "2";
                Click((Button)dialog.FindName("OkButton"));
            });
            if (workspace.Revision != revision + 1 || map.Value is not JArray { Count: 2 } rows ||
                rows[0]["id"].Text() != "A1" || rows[0]["x"].Number() != -0.25 ||
                rows[1]["id"].Text() != "B,2" || rows[1]["y"].Number() != -0.1)
                throw new Exception("ball map was not committed once with the imported values");
            Open(edit, dialog =>
            {
                var grid = (DataGrid)dialog.FindName("Points");
                grid.UpdateLayout();
                grid.CurrentCell = new(grid.Items[0], grid.Columns[1]);
                if (!grid.BeginEdit() || grid.Columns[1].GetCellContent(grid.Items[0]) is not TextBox input)
                    throw new Exception("ball coordinates cannot be edited");
                input.Text = "-0.125";
                Click((Button)dialog.FindName("OkButton"));
            });
            if (map.Value![0]!["x"].Number() != -0.125)
                throw new Exception("OK did not commit the active coordinate cell");
        }
        finally { File.Delete(file); }
    }

    static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    static void Open(Button edit, Action<SolderBallMapDialog> check)
    {
        Exception? failure = null;
        edit.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            var dialog = Application.Current.Windows.OfType<SolderBallMapDialog>().Single();
            try
            {
                dialog.Opacity = 0;
                check(dialog);
                if (dialog.IsVisible) throw new Exception("ball map dialog did not close");
            }
            catch (Exception ex) { failure = ex; }
            finally { if (dialog.IsVisible) dialog.Close(); }
        });
        Click(edit);
        if (failure != null) throw new Exception("ball map dialog check failed", failure);
    }
}
