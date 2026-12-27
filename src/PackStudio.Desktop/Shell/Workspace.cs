using CommunityToolkit.Mvvm.ComponentModel;
using PackStudio.Core;

namespace PackStudio.Desktop;

public enum ModelDisplayMode { Automatic, Wireframe, Solid, SolidWithEdges }

public sealed partial class Workspace : ObservableObject
{
    public RuntimeDataCatalog Catalog { get; } = new(App.DataRoot);
    public ProjectDocument Document { get; private set; } = new();
    public PackageDefinition Template { get; private set; } = null!;

    [ObservableProperty]
    string status = "选择封装，编辑参数，然后生成模型。";
    [ObservableProperty]
    bool isBusy;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanExport))]
    bool isExporting;
    [ObservableProperty]
    bool isCurrent;
    [ObservableProperty]
    Palette palette = Palettes.Default;
    [ObservableProperty]
    bool materialColors;
    [ObservableProperty]
    ModelDisplayMode displayMode;
    public GenerationResult? Result { get; private set; }
    internal PreviewScene? Preview { get; private set; }
    public PackageModel? Model => Result is { CanPreview: true } ? Result.Model : null;
    public bool CanExport => !IsExporting && IsCurrent && Result is { CanExport: true };
    public IReadOnlyList<ValidationIssue> Issues => IsCurrent ? Result?.Issues ?? [] : [];
    public long Revision { get; private set; }
    CancellationTokenSource? generation;
    public HashSet<string> Hidden { get; } = [];
    public HashSet<string> Selected { get; } = [];

    public string DesignName { get => Document.Name; set => Rename(value, true); }

    public event Action? ModelChanged;
    public event Action? SelectionChanged;
    // “只显示”会同时改变目标以外的实体，使用 null 表示重新计算全部批次。
    internal event Action<IReadOnlyCollection<string>?>? VisibilityChanged;
    public event Action? DocumentChanged;
    public event Action? IssuesChanged;
    public event Action? AppearanceChanged;
    public event Action<ValidationIssue>? IssueLocated;
    public Workspace() => Select(Catalog.DefaultFamily.Id, null);
    public void Select(string id, string? presetId = null) =>
        Load(Catalog.Create(Catalog.Load(id), presetId));

    public void Load(ProjectDocument document)
    {
        Template = Catalog.Load(document.TemplateId);
        Document = document;
        ResetHistory();
        OnPropertyChanged(nameof(DesignName));
        generation?.Cancel();
        generation = null;
        IsBusy = false;
        Result = null;
        Preview = null;
        ResetInspection();
        Dirty();
        DocumentChanged?.Invoke();
        ModelChanged?.Invoke();
    }

    public void Dirty()
    {
        generation?.Cancel();
        Revision++;
        if (IsCurrent)
        {
            IsCurrent = false;
            OnPropertyChanged(nameof(CanExport));
            OnPropertyChanged(nameof(Issues));
            IssuesChanged?.Invoke();
        }
        Status = "参数有修改，请生成模型。";
    }

    partial void OnPaletteChanged(Palette value) => AppearanceChanged?.Invoke();
    partial void OnMaterialColorsChanged(bool value) => AppearanceChanged?.Invoke();
    partial void OnDisplayModeChanged(ModelDisplayMode value) => AppearanceChanged?.Invoke();
    public async Task GenerateAsync()
    {
        FinishTyping();
        var snapshot = Document.Clone();
        generation?.Cancel();
        using var request = new CancellationTokenSource();
        generation = request;
        IsBusy = true;
        Status = "正在生成模型…";
        try
        {
            var definition = Template;
            var (result, scene) = await Task.Run(() =>
            {
                var built = ModelBuilder.Generate(snapshot, definition, Catalog.Materials, Catalog.Groups);
                request.Token.ThrowIfCancellationRequested();
                var preview = built.CanPreview ? PreviewScene.Prepare(built.Model!, request.Token) : null;
                return (built, preview);
            }, request.Token);
            request.Token.ThrowIfCancellationRequested();

            Result = result;
            Preview = scene;
            IsCurrent = true;
            OnPropertyChanged(nameof(CanExport));
            OnPropertyChanged(nameof(Issues));
            ResetInspection();
            Status = result.HasErrors ? $"生成检查发现 {result.Issues.Count(i => i.Severity == IssueSeverity.Error)} 个错误，请在问题列表中定位。"
                : result.Model is { } model ? $"{model.Name} · {model.Blocks.Count} 个矩形块 · {model.Materials.Count} 种材料 · {model.Sources.Sum(s => s.Power):G6} W" : "模型未生成。";
            IssuesChanged?.Invoke();
            ModelChanged?.Invoke();
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            if (generation == request) Status = "生成期间参数有修改，请重新生成。";
        }
        catch (Exception ex)
        {
            NLog.LogManager.GetCurrentClassLogger().Warn(ex, "生成失败");
            if (request != generation || request.IsCancellationRequested) return;
            IsCurrent = false;
            OnPropertyChanged(nameof(CanExport));
            OnPropertyChanged(nameof(Issues));
            IssuesChanged?.Invoke();
            Status = ex.Message;
        }
        finally
        {
            if (request == generation)
            {
                generation = null;
                IsBusy = false;
            }
        }
    }

    public async Task ExportAsync(string path, bool pta)
    {
        if (!CanExport || Result is not { } result) return;
        long revision = Revision;
        string label = pta ? "PTA 工程" : "模型 XML";
        IsExporting = true;
        Status = $"正在导出{label}…";
        try
        {
            await Task.Run(() =>
            {
                if (pta) PtaProjectExporter.Save(result, path);
                else ModelXmlExporter.Save(result, path);
            });
            if (Revision == revision && Result == result && !IsBusy) Status = $"{label}已导出：{path}";
        }
        finally
        {
            IsExporting = false;
        }
    }

    void ResetInspection()
    {
        Hidden.Clear();
        Selected.Clear();
        InspectedGroup = null;
        RangeAnchor = null;
    }

    public void LocateIssue(ValidationIssue issue)
    {
        Selected.Clear();
        Selected.UnionWith(issue.EntityIds);
        InspectedGroup = null;
        RangeAnchor = null;
        if (Hidden.Overlaps(issue.EntityIds))
        {
            Hidden.ExceptWith(issue.EntityIds);
            VisibilityChanged?.Invoke(issue.EntityIds);
        }
        SelectionChanged?.Invoke();
        IssueLocated?.Invoke(issue);
        Status = issue.Message;
    }

    public void ChangeVisibility(IEnumerable<string> ids, bool visible, bool only = false)
    {
        if (Model == null) return;
        var targets = ids as string[] ?? ids.ToArray();
        if (only)
        {
            Hidden.Clear();
            Hidden.UnionWith(Model.Blocks.Select(b => b.Id));
        }

        bool changed = only;
        foreach (string id in targets)
            changed |= visible ? Hidden.Remove(id) : Hidden.Add(id);
        if (changed) VisibilityChanged?.Invoke(only ? null : targets);
    }
}
