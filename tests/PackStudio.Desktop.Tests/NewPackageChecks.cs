using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Newtonsoft.Json.Linq;
using PackStudio.Core;
using PackStudio.Desktop;

namespace PackStudio.Desktop.Tests;
static class NewPackageChecks
{
    static readonly string PreviewDirectory = Environment.GetEnvironmentVariable("PACKSTUDIO_TEST_DIRECTORY") ?? Path.GetFullPath("tmp/" + DateTime.Now.ToString("yyyy-MM-dd") + "-desktop-tests");
    static T Control<T>(FrameworkElement window, string name)
        where T : FrameworkElement => (T)window.FindName(name);
    static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    internal static async Task OpenCustomize(NewPackageWindow dialog)
    {
        Click(Control<Button>(dialog, "NextButton"));
        long deadline = Environment.TickCount64 + 15000;
        while (Control<FrameworkElement>(dialog, "CustomizePage").Visibility != Visibility.Visible)
        {
            if (Control<FrameworkElement>(dialog, "TemplateError").Visibility == Visibility.Visible)
                throw new Exception(Control<TextBlock>(dialog, "TemplateError").Text);
            if (Environment.TickCount64 > deadline) throw new TimeoutException("template initialization timed out");
            await Task.Delay(10);
        }
    }

    public static async Task<ProjectDocument> CreateDraft(RuntimeDataCatalog catalog, string family)
    {
        var dialog = new NewPackageWindow(catalog, family)
        {
            ShowInTaskbar = false,
            ShowActivated = false,
            Opacity = 0
        };
        dialog.Show();
        try
        {
            if (family == "qfn")
                Capture(dialog, "new-package-templates.png");
            await OpenCustomize(dialog);
            if (Control<FrameworkElement>(dialog, "CustomizePage").Visibility != Visibility.Visible)
                throw new Exception("customization page did not open");
            if (family is "pbga_fc" or "cbga_fc" or "pbga_wb") CheckSlugCreation(dialog, family);
            var name = Control<TextBox>(dialog, "DesignNameBox");
            name.Text = " ";
            if (!dialog.TryCreate() || dialog.CreatedDocument?.Name != " ")
                throw new Exception("creation rejected or changed submitted name");
            name.Text = "测试方案 " + family;
            var variants = Control<ComboBox>(dialog, "VariantBox");
            if (variants.Items.Count > 1)
                variants.SelectedIndex = variants.Items.Count - 1;
            var presets = Control<ComboBox>(dialog, "FootprintBox");
            if (family is "sop" or "pqfp" && (variants.SelectedValue is not string variant ||
                variants.Text != variant.ToUpperInvariant() || presets.Items.Count == 0 ||
                presets.Items.Cast<PackagePreset>().Any(p => p.Variant != variant)))
                throw new Exception(family + " subtype display or footprint filter is incorrect");
            if (family == "bare_die" && (presets.Visibility != Visibility.Collapsed || presets.SelectedValue is not string))
                throw new Exception("Bare Die must select its single preset without a footprint control");
            if (presets.Items.Count > 1)
                presets.SelectedIndex = presets.Items.Count - 1;
            string expectedPreset = presets.SelectedValue as string ?? "";
            if (family is "sop" or "pqfp")
            {
                var options = Control<StackPanel>(dialog, "CreationOptions");
                var exposedPad = Descendants<CheckBox>(options).Single(c => c.DataContext is ParameterField { Key: "package.exposed_pad" });
                exposedPad.IsChecked = true;
            }
            if (family == "chip_array")
            {
                var options = Control<StackPanel>(dialog, "CreationOptions");
                var layerChoice = Descendants<ComboBox>(options).Single(c => c.DataContext is ParameterField { Key: "substrate.layers" });
                layerChoice.SelectedValue = new JValue("4-Layer");
                await Task.Delay(30);
                var solid = Descendants<NumericEditor>(options).Single(c => c.DataContext is ParameterField { Key: "trace.solid_thickness" });
                solid.Text = "0.05";
            }

            var values = dialog.Draft!.Values.DeepClone();
            Click(Control<Button>(dialog, "BackButton"));
            await OpenCustomize(dialog);
            if (!JToken.DeepEquals(values, dialog.Draft!.Values) || name.Text != "测试方案 " + family)
                throw new Exception("back/next discarded draft inputs");
            dialog.UpdateLayout();
            CheckAlignment(dialog, Control<TextBox>(dialog, "DesignNameBox"));
            FieldLayoutChecks.CheckBoxes(dialog);
            if (!dialog.TryCreate() || dialog.CreatedDocument is not ProjectDocument result)
                throw new Exception(family + " could not finish: " + Control<TextBlock>(dialog, "CreationError").Text);
            if (result.TemplateId != family || dialog.Draft.PresetId != expectedPreset || result.Name != name.Text)
                throw new Exception("created project differs from selection");
            if (result.Values.Property("footprint.size") != null)
                throw new Exception("creation preset leaked into project values");
            if (family is "sop" or "pqfp" && (!result.Values["thermal_land.enabled"].Flag() ||
                Math.Abs(result.Values["flag.downset"].Number() - result.Values["leads.height"].Number()) > 1e-10))
                throw new Exception("exposed pad creation configuration was not applied");
            if (family == "chip_array" && result.Values["substrate.layers"].Text() != "4-Layer")
                throw new Exception("substrate initialization was discarded");
            if (family == "chip_array")
            {
                var layers = (JArray)result.Values["metal.layers"]!;
                if (Math.Abs(layers[1]!["thickness"].Number() - 0.05) > 1e-10 || Math.Abs(layers[2]!["thickness"].Number() - 0.05) > 1e-10)
                    throw new Exception("solid plane thickness was not applied to both inner layers");
            }
            if (family is "qfn" or "sop" or "chip_array")
                Capture(dialog, family switch
                {
                    "qfn" => "new-package-customize.png",
                    "sop" => "new-package-exposed-pad.png",
                    _ => "new-package-four-layer.png"
                });
            return result;
        }
        finally
        {
            dialog.Close();
        }
    }

    static void CheckSlugCreation(NewPackageWindow dialog, string family)
    {
        var options = Control<StackPanel>(dialog, "CreationOptions");
        CheckBox? Slug() => Descendants<CheckBox>(options).SingleOrDefault(c => c.DataContext is ParameterField { Key: "slug.enabled" });
        void CreateWithSlug()
        {
            var slug = Slug() ?? throw new Exception(family + " missing Include Slug on creation");
            slug.IsChecked = true;
            if (!dialog.TryCreate() || dialog.CreatedDocument is not { } doc || !doc.Values["slug.enabled"].Flag() ||
                !(doc.Values["slug.length"].Number() > 0))
                throw new Exception(family + " did not initialize slug dimensions");
        }
        if (family == "pbga_wb")
        {
            var layers = Descendants<ComboBox>(options).Single(c => c.DataContext is ParameterField { Key: "substrate.layers" });
            int original = layers.SelectedIndex;
            CreateWithSlug();
            layers.SelectedValue = new JValue("4-Layer");
            CreateWithSlug();
            Slug()!.IsChecked = false;
            layers.SelectedIndex = original;
            return;
        }
        var cover = Descendants<ComboBox>(options).Single(c => c.DataContext is ParameterField { Key: "cover.type" });
        int start = cover.SelectedIndex;
        if (Slug() != null) throw new Exception("Include Slug shown without an encapsulant");
        cover.SelectedValue = new JValue("encapsulant");
        CreateWithSlug();
        cover.SelectedValue = new JValue("plate");
        if (Slug() != null || !dialog.TryCreate() || dialog.CreatedDocument!.Values["slug.enabled"].Flag())
            throw new Exception(family + " retained Include Slug on a plate");
        cover.SelectedValue = new JValue("encapsulant");
        if (Slug()?.IsChecked != false) throw new Exception("Include Slug re-enabled on cover change");
        cover.SelectedIndex = start;
    }

    public static void CancelPreservesProject(MainWindow window, Workspace workspace)
    {
        var document = workspace.Document;
        var model = workspace.Model;
        _ = window.Dispatcher.BeginInvoke(async () =>
        {
            var dialog = window.OwnedWindows.OfType<NewPackageWindow>().Single();
            dialog.Opacity = 0;
            Control<ListBox>(dialog, "TemplateList").SelectedValue = "pqfp";
            await OpenCustomize(dialog);
            Control<TextBox>(dialog, "DesignNameBox").Text = "不应覆盖当前方案";
            dialog.Close();
        });
        Control<Fluent.Button>(window, "NewPackageButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (!ReferenceEquals(document, workspace.Document) || !ReferenceEquals(model, workspace.Model))
            throw new Exception("canceling New Package modified current project");
        Console.WriteLine("PASS cancel New Package preserves current project");
    }

    public static async Task FinishCreatesProject(MainWindow window, Workspace workspace)
    {
        _ = window.Dispatcher.BeginInvoke(async () =>
        {
            var dialog = window.OwnedWindows.OfType<NewPackageWindow>().Single();
            dialog.Opacity = 0;
            Control<ListBox>(dialog, "TemplateList").SelectedValue = "qfn";
            await OpenCustomize(dialog);
            Control<TextBox>(dialog, "DesignNameBox").Text = "QFN — 布局验证";
            Click(Control<Button>(dialog, "NextButton"));
        });
        Control<Fluent.Button>(window, "NewPackageButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        while (workspace.IsBusy)
            await Task.Delay(20);
        if (workspace.Document.TemplateId != "qfn" || workspace.Document.Name != "QFN — 布局验证" || !workspace.IsCurrent)
            throw new Exception("finishing New Package did not generate the created project");
        if (!workspace.CanExport) throw new Exception("created project could not generate after creation");
        var steps = Control<ListBox>(window, "StepList");
        Control<HelixToolkit.Wpf.HelixViewport3D>(window, "Viewport").ZoomExtents(0);
        steps.SelectedValue = "overall_package";
        Capture(window, "sidebar-overall-package.png");
        steps.SelectedValue = "summary";
        Capture(window, "sidebar-summary.png");
        Console.WriteLine("PASS finish New Package and visible sidebar navigation");
    }

    // 创建选项与表单字段共用同一列网格，编辑框左边缘必须一致。
    static void CheckAlignment(NewPackageWindow dialog, FrameworkElement reference)
    {
        var options = Control<StackPanel>(dialog, "CreationOptions");
        if (options.Children.Count == 0) return;
        double expected = reference.TransformToAncestor(dialog).Transform(new Point()).X;
        foreach (var row in options.Children.OfType<Grid>().Where(r => r.IsVisible))
        {
            if (row.Children.OfType<FrameworkElement>().FirstOrDefault(c => Grid.GetColumn(c) == 1) is not { } editor) continue;
            double actual = editor.TransformToAncestor(dialog).Transform(new Point()).X;
            if (Math.Abs(actual - expected) > 0.5)
                throw new Exception($"creation option editor starts at {actual}, form fields start at {expected}");
        }
    }

    internal static void Capture(Window window, string name)
    {
        window.UpdateLayout();
        var content = (FrameworkElement)window.Content;
        var margin = content.Margin;
        double width = content.ActualWidth + margin.Left + margin.Right;
        double height = content.ActualHeight + margin.Top + margin.Bottom;
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
        var background = new DrawingVisual();
        using (var dc = background.RenderOpen())
        {
            dc.DrawRectangle(window.Background, null, new Rect(0, 0, width, height));
            dc.DrawRectangle(new VisualBrush(content), null, new Rect(margin.Left, margin.Top, content.ActualWidth, content.ActualHeight));
        }
        bitmap.Render(background);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(PreviewDirectory);
        using var output = File.Create(Path.Combine(PreviewDirectory, name));
        encoder.Save(output);
    }
    static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is UIElement { Visibility: not Visibility.Visible }) yield break;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is UIElement { Visibility: not Visibility.Visible }) continue;
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

}
