using Newtonsoft.Json.Linq;
using PackStudio.Core;
using System.ComponentModel;
using System.Windows;

namespace PackStudio.Desktop;

public sealed class ParameterForm
{
    const string DiscreteNotice = "显式去球或焊球坐标表需要离散建模，BGA 焊球建模方式已自动切换为 Discrete Cuboids（discrete）。";
    readonly Func<string, JToken, IReadOnlySet<string>> update;
    Dictionary<string, string> errors = [];
    readonly Dictionary<string, HashSet<(ParameterField Field, string Property)>> dependencies = [];
    public IReadOnlyList<ParameterField> Fields { get; }
    public IReadOnlyList<ParameterField> Materials { get; }
    public PackageDefinition Template { get; }
    public JObject Values { get; }
    internal event Action<IReadOnlyList<(ParameterField Field, string Property)>>? Changed;

    public ParameterForm(Workspace workspace) : this(workspace, workspace.Document) { }

    ParameterForm(Workspace workspace, ProjectDocument document) : this(workspace.Template, document.Values, (path, value) =>
    {
        if (workspace.Document != document) return new HashSet<string>();
        var target = document.Values;
        if (path == "bga.representation" && value is not JValue { Value: "discrete" } && SolderBalls.RequiresDiscrete(target))
        {
            workspace.Status = "请先关闭显式去球和焊球坐标表，再选择其他 BGA 焊球建模方式。";
            return new HashSet<string>();
        }
        if (JToken.DeepEquals(target[path], value)) return new HashSet<string>();
        bool clearSlug = path == "cover.type" && target["cover.type"] is JValue { Value: "encapsulant" } &&
            value is not JValue { Value: "encapsulant" } && target["slug.enabled"].Flag();
        target[path] = value.DeepClone();
        HashSet<string> changed = [path];
        if (clearSlug)
        {
            target["slug.enabled"] = false;
            changed.Add("slug.enabled");
        }
        bool forceDiscrete = SolderBalls.RequiresDiscrete(target) && target["bga.representation"] is not JValue { Value: "discrete" };
        if (forceDiscrete)
        {
            target["bga.representation"] = "discrete";
            changed.Add("bga.representation");
        }
        workspace.Dirty();
        if (forceDiscrete) workspace.Status = DiscreteNotice;
        return changed;
    })
    {
        RefreshIssues(workspace.Issues);
        PropertyChangedEventManager.AddHandler(workspace, OnIssuesChanged, nameof(Workspace.Issues));
        if (SolderBalls.RequiresDiscrete(Values) && Values["bga.representation"] is not JValue { Value: "discrete" })
        {
            Set("bga.representation", new JValue("discrete"));
            workspace.Status = DiscreteNotice;
        }
    }

    public ParameterForm(NewPackageViewModel draft) : this(draft.Template, draft.Values, draft.Set, forCreation: true) { }

    void RefreshIssues(IReadOnlyList<ValidationIssue> issues)
    {
        var previous = errors;
        errors = [];
        foreach (var issue in issues)
        {
            if (issue.Severity != IssueSeverity.Error) continue;
            foreach (string path in issue.ParameterPaths)
            {
                int index = path.IndexOf('[');
                string key = index < 0 ? path : path[..index];
                if (key.StartsWith("MaterialAssignments.", StringComparison.Ordinal))
                    key = "$material:" + key["MaterialAssignments.".Length..];
                errors.TryAdd(key, issue.Message);
            }
        }
        if (previous.Count == 0 && errors.Count == 0) return;
        bool ChangedError(string key) => previous.GetValueOrDefault(key) != errors.GetValueOrDefault(key);
        foreach (var field in Fields.Concat(Materials))
        {
            if (!ChangedError(field.Key) && !ChangedError(field.Definition["enabled_key"].Text())) continue;
            field.Notify(nameof(ParameterField.Error));
            field.Notify(nameof(ParameterField.HasError));
        }
    }
    void OnIssuesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is Workspace workspace && workspace.Document.Values == Values) RefreshIssues(workspace.Issues);
    }

    internal string? Error(string path) => errors.GetValueOrDefault(path);

    ParameterForm(PackageDefinition template, JObject values, Func<string, JToken, IReadOnlySet<string>> update, bool forCreation = false)
    {
        Template = template;
        Values = values;
        this.update = update;
        var definitions = forCreation ? template.CreationFields : template.DisplayFields.Where(f => !f["creation_only"].Flag());
        Fields = definitions.Select(f =>
        {
            if (!forCreation || f["enabled_when"] == null) return new ParameterField(this, f);
            // Unavailable creation options are omitted. The wizard keeps them with an explanation.
            var option = (JObject)f.DeepClone();
            option["visible_when"] = option["enabled_when"];
            option.Remove("help_text");
            return new ParameterField(this, option);
        }).ToList();
        Materials = template.MaterialSelections.Select(s =>
        {
            var definition = (JObject)s.DeepClone();
            definition["key"] = "$material:" + s["key"].Text();
            definition["type"] = "combobox";
            return new ParameterField(this, definition);
        }).ToList();
        foreach (var field in Fields.Concat(Materials))
        {
            Watch(field, nameof(ParameterField.Value), [field.Key]);
            Watch(field, nameof(ParameterField.Visible), field.RuleDependencies("visible_when"));
            Watch(field, nameof(ParameterField.Enabled), field.RuleDependencies("enabled_when"));
            Watch(field, nameof(ParameterField.Symbol), TemplateSymbols.Dependencies(field.Definition));
            Watch(field, nameof(ParameterField.MatrixRows), [field.Definition["rows_key"].Text()]);
            Watch(field, nameof(ParameterField.MatrixColumns), [field.Definition["columns_key"].Text()]);
            Watch(field, nameof(ParameterField.MatrixEnabled), [field.Definition["enabled_key"].Text()]);
            if (field.Key is "bga.omitted_cells" or "bga.ball_map_enabled" or "bga.representation")
                Watch(field, nameof(ParameterField.Notice), ["bga.explicit_removal_enabled", "bga.ball_map_enabled"]);
        }
    }

    void Watch(ParameterField field, string property, IEnumerable<string> keys)
    {
        foreach (string key in keys.Where(k => k.Length > 0).Distinct())
        {
            if (!dependencies.TryGetValue(key, out var targets)) dependencies[key] = targets = [];
            targets.Add((field, property));
        }
    }

    public void Set(string key, JToken value)
    {
        var changed = update(key, value);
        if (changed.Count == 0)
        {
            Fields.FirstOrDefault(field => field.Key == key)?.Notify(nameof(ParameterField.Value));
            return;
        }
        var affected = changed.Where(dependencies.ContainsKey).SelectMany(key => dependencies[key]).Distinct().ToList();
        foreach (var (target, property) in affected) target.Notify(property);
        Changed?.Invoke(affected);
    }
}
