using Newtonsoft.Json.Linq;

namespace PackStudio.Core;

public sealed class PackagePreset
{
    internal ProjectDocument Document { get; }
    internal PackagePreset(ProjectDocument document) => Document = document;
    public string Name => Document.Name;
    public string Variant => Document.Values["package.type"].Text();
}

public sealed class PackageDefinition
{
    public TemplateInfo Info { get; }
    readonly JObject data;
    readonly Dictionary<string, JToken> fieldsByKey;
    public JObject CopyData() => (JObject)data.DeepClone();
    public IReadOnlyList<JToken> Fields { get; }
    public IReadOnlyList<JToken> DisplayFields { get; }
    public IReadOnlyList<JToken> MaterialSelections { get; }
    public IReadOnlyList<JToken> Steps { get; }
    public IReadOnlyList<PackagePreset> Presets { get; }
    public string DefaultPreset => Fields.FirstOrDefault(f => f["type"].Text() == "footprint")?["default"].Text() ?? Presets.Single().Name;
    public bool HasFootprint => Fields.Any(f => f["type"].Text() == "footprint");
    public IEnumerable<JToken> CreationFields => Fields.Where(f => f["creation_option"].Flag());

    public PackageDefinition(TemplateInfo info, JObject data, IReadOnlyList<PackagePreset> presets)
    {
        Info = info;
        this.data = data;
        Presets = presets;
        Fields = Array.AsReadOnly(data["keys"]!.ToArray());
        fieldsByKey = Fields.ToDictionary(f => f["key"].Text(), StringComparer.Ordinal);
        DisplayFields = Array.AsReadOnly(Fields.Where(f => f["step"]?.Type == JTokenType.String).ToArray());
        MaterialSelections = Array.AsReadOnly(data["materials"]!.ToArray());
        Steps = Array.AsReadOnly(data["steps"]!.ToArray());
    }

    public JArray OptionsFor(JToken field) => field["options_source"].Text() switch
    {
        "presets" => new JArray(Presets.Select(p => new JObject { ["value"] = p.Name, ["label"] = p.Name })),
        "" => field["options"] as JArray ?? [],
        var source => throw new InvalidDataException($"未知选项来源 {source}。")
    };

    public string ParameterDisplayName(string path, JObject values)
    {
        // 点是参数键的一部分，只有方括号才开始表格行路径。
        int index = path.IndexOf('[');
        string key = index < 0 ? path : path[..index];
        return ResolveDisplayName(fieldsByKey.GetValueOrDefault(key), path[key.Length..], values);
    }

    static string ResolveDisplayName(JToken? field, string remaining, JObject values)
    {
        if (field == null) return "参数";
        string label = TemplateSymbols.Resolve(field, values);
        if (string.IsNullOrWhiteSpace(label)) label = field["label"].Text();
        if (string.IsNullOrWhiteSpace(label)) label = "参数";
        if (remaining.StartsWith('['))
        {
            int end = remaining.IndexOf(']');
            if (end < 0 || !int.TryParse(remaining[1..end], out int row) || row < 0) return label;
            label += $"第 {(long)row + 1} 行";
            remaining = remaining[(end + 1)..];
            if (field["columns"] is JArray columns && remaining.StartsWith('.') && remaining.Length > 1)
            {
                int next = remaining.IndexOf('[');
                string key = next < 0 ? remaining[1..] : remaining[1..next];
                var column = columns.FirstOrDefault(c => c["key"].Text() == key);
                label += " · " + ResolveDisplayName(column, remaining[(key.Length + 1)..], values);
            }
        }
        return label;
    }

    internal ProjectDocument GetPreset(string presetId) => Presets.FirstOrDefault(p => p.Name == presetId)?.Document
        ?? throw new ArgumentException($"未知外形预设 {presetId}");

    public JObject CreationDefaults(string presetId)
    {
        var source = GetPreset(presetId).Values;
        var values = new JObject();
        foreach (var field in CreationFields)
        {
            string key = field["key"].Text();
            values[key] = source[key]?.DeepClone() ?? JValue.CreateNull();
        }
        return values;
    }
}
