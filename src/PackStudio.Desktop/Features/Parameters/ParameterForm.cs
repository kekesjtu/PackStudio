using Newtonsoft.Json.Linq;
using PackStudio.Core;
using System.ComponentModel;
using System.Windows;

namespace PackStudio.Desktop;

public sealed class ParameterForm
{
    const string DiscreteNotice = "显式去球或焊球坐标表需要离散建模，BGA 焊球建模方式已自动切换为 Discrete Cuboids（discrete）。";
    readonly Workspace? workspace;
    readonly NewPackageViewModel? draft;
    JArray? retainedInner;
    Dictionary<string, string> errors = [];
    readonly Dictionary<string, HashSet<(ParameterField Field, string Property)>> dependencies = [];
    public IReadOnlyList<ParameterField> Fields { get; }
    public IReadOnlyList<ParameterField> Materials { get; }
    public PackageDefinition Template { get; }
    public JObject Values { get; }
    internal event Action<IReadOnlyList<(ParameterField Field, string Property)>>? Changed;

    public ParameterForm(Workspace workspace) : this(workspace.Template, workspace.Document.Values)
    {
        this.workspace = workspace;
        RefreshIssues(workspace.Issues);
        PropertyChangedEventManager.AddHandler(workspace, OnIssuesChanged, nameof(Workspace.Issues));
        if (SolderBalls.RequiresDiscrete(Values) && Values["bga.representation"] is not JValue { Value: "discrete" })
        {
            Values["bga.representation"] = "discrete";
            workspace.Dirty();
            workspace.Status = DiscreteNotice;
        }
    }

    public ParameterForm(NewPackageViewModel draft) : this(draft.Template, draft.Values, forCreation: true) =>
        this.draft = draft;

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
    internal void FinishTyping() => workspace?.FinishTyping();

    ParameterForm(PackageDefinition template, JObject values, bool forCreation = false)
    {
        Template = template;
        Values = values;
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
        Materials = forCreation ? [] : template.MaterialSelections.Select(s =>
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
            if (field.Type == "removal_matrix")
            {
                string enabled = field.Definition["enabled_key"].Text();
                Watch(field, nameof(ParameterField.MatrixEnabled), [enabled]);
                Watch(field, nameof(ParameterField.Notice), [field.Key, enabled]);
            }
            if (field.Key is "bga.ball_map_enabled" or "bga.representation")
                Watch(field, nameof(ParameterField.Notice), ["bga.explicit_removal_enabled", "bga.ball_map_enabled"]);
        }
    }

    void Watch(ParameterField field, string property, IEnumerable<string> keys)
    {
        foreach (string key in keys)
        {
            if (key.Length == 0) continue;
            if (!dependencies.TryGetValue(key, out var targets)) dependencies[key] = targets = [];
            targets.Add((field, property));
        }
    }

    public void Set(string key, JToken value, bool typing = false)
    {
        if (draft != null)
        {
            Notify(draft.Set(key, value));
            return;
        }
        if (workspace?.Document.Values != Values) return;
        if (key == "substrate.layers" && Template.Info.Id == "chip_array" && value is JValue { Value: "2-Layer" or "4-Layer" })
        {
            int count = value.Text() == "4-Layer" ? 4 : 2;
            if (Values["metal.layers"] is not JArray { Count: 2 or 4 } rows || rows.Count == count || rows.Any(r => r is not JObject))
                return;
            if (rows.Count == 4) retainedInner = new JArray(rows[1], rows[2]);
            var layers = MetalLayersInitializer.ChipArrayLayers(Values, count, retainedInner);
            Notify(workspace.SetParameters(key, new() { [key] = value, ["metal.layers"] = layers }, label: $"切换为{count}层基板"));
            return;
        }
        if (key == "bga.representation" && value is not JValue { Value: "discrete" } && SolderBalls.RequiresDiscrete(Values))
        {
            workspace.Status = "请先关闭显式去球和焊球坐标表，再选择其他 BGA 焊球建模方式。";
            Fields.First(f => f.Key == key).Notify(nameof(ParameterField.Value));
            return;
        }

        Dictionary<string, JToken> changes = new() { [key] = value };
        if (key == "metal.layers" && Template.Info.Id == "chip_array" && value is JArray { Count: 2 or 4 } table)
            changes["substrate.layers"] = table.Count == 4 ? "4-Layer" : "2-Layer";
        if (key == "cover.type" && Values[key] is JValue { Value: "encapsulant" } &&
            value is not JValue { Value: "encapsulant" } && Values["slug.enabled"].Flag())
            changes["slug.enabled"] = false;
        bool forceDiscrete = key is "bga.explicit_removal_enabled" or "bga.ball_map_enabled" &&
            value.Flag() && Values["bga.representation"] is not JValue { Value: "discrete" };
        if (forceDiscrete) changes["bga.representation"] = "discrete";
        var changed = workspace.SetParameters(key, changes, typing);
        if (forceDiscrete) workspace.Status = DiscreteNotice;
        if (changed.Length == 0)
        {
            Fields.FirstOrDefault(field => field.Key == key)?.Notify(nameof(ParameterField.Value));
            return;
        }
        Notify(changed);
    }

    static readonly string[] BallImportSwitches = ["bga.ball_map_enabled", "bga.staggered", "bga.solder_removal_enabled"];
    internal IEnumerable<string> ActiveBallImportOptions => Fields
        .Where(f => BallImportSwitches.Contains(f.Key) && f.BooleanValue).Select(f => f.Label);

    internal void ImportBalls(JArray omitted)
    {
        if (workspace?.Document.Values != Values) return;
        // 空补集表示全部保留。关闭会改变主阵列的规则，同时保留原坐标表和中心去球参数。
        Dictionary<string, JToken> changes = new()
        {
            ["bga.explicit_removal_enabled"] = true,
            ["bga.omitted_cells"] = omitted,
            ["bga.representation"] = "discrete"
        };
        foreach (string key in BallImportSwitches) changes[key] = false;
        var changed = workspace.SetParameters("bga.omitted_cells", changes, label: "导入焊球保留名单");
        Notify(changed);
        workspace.Status = $"已导入主阵列保留名单，去除 {omitted.Count} 个位置。";
    }

    internal void Notify(IEnumerable<string> changed)
    {
        var affected = changed.Where(dependencies.ContainsKey).SelectMany(key => dependencies[key]).Distinct().ToList();
        foreach (var (target, property) in affected) target.Notify(property);
        Changed?.Invoke(affected);
    }
}
