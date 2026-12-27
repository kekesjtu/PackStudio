using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using PackStudio.Core;

namespace PackStudio.Desktop;
public partial class MainWindow : Window
{
    readonly Workspace workspace = new();
    readonly ParameterPanel parameters;
    readonly ModelPresenter models;
    readonly Guid? ptaSessionId;
    bool loading;
    string? projectPath;
    MaterialWindow? materialWindow;
    public MainWindow() : this(null) { }

    public MainWindow(Guid? ptaSessionId)
    {
        this.ptaSessionId = ptaSessionId;
        InitializeComponent();
        PtaButton.Header = ptaSessionId.HasValue ? "传回\u00A0PTA" : "在\u00A0PTA\u00A0中打开";
        PtaButton.ToolTip = ptaSessionId.HasValue ? "传回发起会话的 PTA，在 PTA 中首次保存时选择工程位置" : "在本机 PTA 中打开当前模型的独立工程";
        models = new(workspace, ModelTree, Viewport, Inspector);
        parameters = new(workspace, FieldsPanel);
        FieldScroller.ScrollChanged += FieldLayout.KeepScrollPosition;
        Diagnostics.Connect(workspace);
        workspace.IssueLocated += issue =>
        {
            if (parameters.SelectIssue(issue) is not { } path) return;
            if (path.StartsWith("CustomMaterials."))
            {
                Materials_Click(this, new RoutedEventArgs());
                materialWindow?.SelectMaterial(path["CustomMaterials.".Length..]);
                return;
            }
            if (parameters.StepFor(path) is not { } step) return;
            StepList.SelectedValue = step;
            parameters.Focus(path);
        };
        parameters.Changed += UpdateSchematic;
        Schematic.CanLocate = parameters.CanLocate;
        Schematic.ParameterRequested += parameters.Focus;
        workspace.AppearanceChanged += RefreshAppearance;
        workspace.SelectionChanged += InspectorScroller.ScrollToTop;
        workspace.ModelChanged += InspectorScroller.ScrollToTop;
        workspace.ModelChanged += RefreshPreviewState;
        workspace.VisibilityChanged += _ => RefreshPreviewState();
        workspace.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Workspace.DesignName)) Title = workspace.DesignName + " — PackStudio";
            if (e.PropertyName is nameof(Workspace.IsCurrent) or nameof(Workspace.IsBusy)) RefreshPreviewState();
            if (e.PropertyName == nameof(Workspace.IsBusy)) GenerateCommand.NotifyCanExecuteChanged();
            if (e.PropertyName is nameof(Workspace.IsBusy) or nameof(Workspace.IsExporting))
                SendToPtaCommand.NotifyCanExecuteChanged();
        };
        InitializeViewportScale();
        BuildPaletteMenu();
        BuildDisplayMenu();
        DataContext = workspace;
        workspace.DocumentChanged += RefreshDocument;
        workspace.EditRestored += RestoreEdit;
        RefreshDocument();
        Loaded += async (_, _) => await workspace.GenerateAsync();
    }

    void RefreshPreviewState()
    {
        var model = workspace.Model;
        ModelDocument.Title = model != null && !workspace.IsCurrent ? "三维模型 · 待重新生成" : "三维模型";
        ViewportHint.Text = model switch
        {
            null when workspace.IsBusy => "正在生成模型…",
            null when workspace.IsCurrent => "请修正参数后重新生成",
            null => "点击「生成模型」查看三维预览",
            _ when workspace.Hidden.Count == model.Blocks.Count => "全部实体已隐藏，点击「显示全部」恢复预览",
            _ => ""
        };
        RefreshViewportScale();
    }

    void RefreshDocument()
    {
        materialWindow?.Close();
        FieldScroller.ScrollToTop();
        loading = true;
        parameters.Reset();
        var choice = workspace.Template.Info;
        PackageTitle.Text = choice.Name;
        PackageSubtitle.Text = choice.Description;
        PackagePreview.Profile = choice.Icon;
        Title = workspace.Document.Name + " — PackStudio";
        StepList.ItemsSource = parameters.Steps;
        StepList.SelectedIndex = 0;
        StepList.ScrollIntoView(StepList.SelectedItem);
        loading = false;
        RefreshFields();
    }

    void Step_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!loading)
        {
            workspace.FinishTyping();
            StepList.ScrollIntoView(StepList.SelectedItem);
            FieldScroller.ScrollToTop();
            RefreshFields();
        }
    }

    void RefreshFields()
    {
        if (StepList.SelectedValue is not string step) return;
        SectionTitle.Text = ((WizardStep)StepList.SelectedItem).Label;
        parameters.Show(step);
        UpdateSchematic();
    }

    void UpdateSchematic()
    {
        if (StepList.SelectedValue is string step)
        {
            Schematic.Palette = workspace.Palette;
            Schematic.Update(workspace.Template, workspace.Document, step, SectionTitle.Text, parameters.ActiveParameterKey);
        }
    }

    void RefreshAppearance()
    {
        models.RefreshAppearance();
        foreach (Fluent.MenuItem item in DisplayModeButton.Items)
        {
            item.IsChecked = Equals(item.Tag, workspace.DisplayMode);
            if (item.IsChecked) DisplayModeButton.ToolTip = $"三维显示模式 · {item.Header}";
        }
        if (Schematic.Palette != workspace.Palette) UpdateSchematic();
    }

    void BuildDisplayMenu()
    {
        void Add(ModelDisplayMode mode, string title)
        {
            var item = new Fluent.MenuItem { Header = title, Tag = mode, IsCheckable = true, IsChecked = mode == workspace.DisplayMode };
            item.Click += (_, _) =>
            {
                item.IsChecked = true;
                workspace.DisplayMode = mode;
                ModelDocument.IsSelected = true;
            };
            DisplayModeButton.Items.Add(item);
        }
        Add(ModelDisplayMode.Automatic, "自动（按缩放调整边线）");
        Add(ModelDisplayMode.Wireframe, "线框");
        Add(ModelDisplayMode.Solid, "实体");
        Add(ModelDisplayMode.SolidWithEdges, "带边线实体");
    }

    void BuildPaletteMenu()
    {
        foreach (var palette in Palettes.All)
        {
            var chips = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 8, 0) };
            foreach (var color in palette.Sample)
                chips.Children.Add(new Border { Width = 10, Height = 14, Margin = new Thickness(0, 0, 1, 0),
                    Background = new SolidColorBrush(color) });
            var header = new StackPanel { Orientation = Orientation.Horizontal };
            header.Children.Add(chips);
            header.Children.Add(new TextBlock { Text = palette.Name, VerticalAlignment = VerticalAlignment.Center });
            var item = new Fluent.MenuItem
            {
                Header = header,
                IsCheckable = true,
                IsChecked = ReferenceEquals(palette, workspace.Palette),
                Tag = palette
            };
            item.Click += (_, _) => SelectPalette(palette);
            PaletteButton.Items.Add(item);
        }
    }

    void SelectPalette(Palette palette)
    {
        foreach (Fluent.MenuItem item in PaletteButton.Items)
            item.IsChecked = ReferenceEquals(item.Tag, palette);
        workspace.Palette = palette;
    }

    void MaterialColors_Click(object sender, RoutedEventArgs e) =>
        workspace.MaterialColors = MaterialColorsButton.IsChecked == true;

    bool CommitEdits()
    {
        workspace.FinishTyping();
        if (parameters.CommitTableEdits()) return true;
        workspace.Status = "请先完成参数表格中的编辑。";
        return false;
    }

    void RestoreEdit(string path, string[] changed)
    {
        parameters.RestoreEdit(path, changed);
        if (parameters.StepFor(path) is { } step)
        {
            StepList.SelectedValue = step;
            if (path != "bga.ball_map") parameters.Focus(path);
        }
        UpdateSchematic();
    }

    void Undo_Click(object sender, RoutedEventArgs e) => ApplyHistory(redo: false);
    void Redo_Click(object sender, RoutedEventArgs e) => ApplyHistory(redo: true);

    void ApplyHistory(bool redo)
    {
        if (!CommitEdits()) return;
        if (redo) workspace.Redo();
        else workspace.Undo();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var keys = (e.KeyboardDevice.Modifiers, e.Key);
        if (keys == (ModifierKeys.Control, Key.Z)) ApplyHistory(redo: false);
        else if (keys is (ModifierKeys.Control, Key.Y) or (ModifierKeys.Control | ModifierKeys.Shift, Key.Z)) ApplyHistory(redo: true);
        else { base.OnPreviewKeyDown(e); return; }
        e.Handled = true;
    }

    bool CanGenerate() => !workspace.IsBusy;

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    async Task GenerateAsync()
    {
        if (CommitEdits()) await workspace.GenerateAsync();
    }

    async void New_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new NewPackageWindow(workspace.Catalog, workspace.Document.TemplateId, workspace.Palette)
        {
            Owner = this
        };
        if (dialog.ShowDialog() != true || dialog.CreatedDocument == null)
            return;
        workspace.Load(dialog.CreatedDocument);
        projectPath = null;
        await workspace.GenerateAsync();
    }

    void Open_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "PackStudio 方案|*.packstudio.json|JSON|*.json"
        };
        if (dialog.ShowDialog(this) != true)
            return;
        try
        {
            var doc = ProjectStore.Load(dialog.FileName, workspace.Catalog);
            workspace.Load(doc);
            projectPath = dialog.FileName;
        }
        catch (Exception ex)
        {
            Error(ex);
        }
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!CommitEdits()) return;
        var dialog = new SaveFileDialog
        {
            Filter = "PackStudio 方案|*.packstudio.json",
            FileName = projectPath ?? SafeName(workspace.Document.Name) + ".packstudio.json"
        };
        if (dialog.ShowDialog(this) != true)
            return;
        try
        {
            ProjectStore.Save(workspace.Document, dialog.FileName);
            projectPath = dialog.FileName;
            workspace.Status = "方案已保存：" + dialog.FileName;
        }
        catch (Exception ex)
        {
            Error(ex);
        }
    }

    async void Export_Click(object sender, RoutedEventArgs e) => await ExportModelAsync(pta: false);
    async void ExportPta_Click(object sender, RoutedEventArgs e) => await ExportModelAsync(pta: true);

    async Task ExportModelAsync(bool pta)
    {
        if (!CommitEdits() || !workspace.CanExport || workspace.Result is not { } result)
            return;
        var dialog = new SaveFileDialog
        {
            Filter = pta ? "PTA 工程 XML|*.xml" : "PackStudio XML|*.packstudio.xml",
            FileName = SafeName(workspace.Document.Name) + (pta ? ".pta.xml" : ".packstudio.xml")
        };
        if (dialog.ShowDialog(this) != true || !workspace.CanExport || workspace.Result != result)
            return;
        try
        {
            await workspace.ExportAsync(dialog.FileName, pta);
        }
        catch (Exception ex)
        {
            Error(ex);
        }
    }

    void Materials_Click(object sender, RoutedEventArgs e)
    {
        if (materialWindow != null)
        {
            materialWindow.Activate();
            return;
        }
        var dialog = new MaterialWindow(workspace)
        {
            Owner = this
        };
        materialWindow = dialog;
        dialog.Closed += (_, _) => materialWindow = null;
        dialog.MaterialApplied += () =>
        {
            parameters.InvalidateMaterialChoices();
            RefreshFields();
        };
        dialog.Show();
    }

    static string SafeName(string value) => string.Concat(value.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
    void Error(Exception e) => ShowError(e.Message);

    void ShowError(string message)
    {
        workspace.Status = message;
        MessageBox.Show(this, message, "PackStudio", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    void Fit_Click(object sender, RoutedEventArgs e)
    {
        if (SchematicDocument.IsSelected) Schematic.ZoomToFit();
        else models.FitView();
    }
    void Expand_Click(object sender, RoutedEventArgs e) => models.ExpandTree(true);
    void Collapse_Click(object sender, RoutedEventArgs e) => models.ExpandTree(false);
}
