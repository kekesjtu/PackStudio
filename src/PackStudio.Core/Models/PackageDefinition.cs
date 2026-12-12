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

    public string ParameterDisplayName(string path, JObject values) => ResolveDisplayName(Fields, path, values);

    static string ResolveDisplayName(IEnumerable<JToken> fields, string path, JObject values)
    {
        // Parameter keys can contain dots; match the complete key before resolving table columns.
        var field = fields.OrderByDescending(f => f["key"].Text().Length).FirstOrDefault(f =>
        {
            string key = f["key"].Text();
            return path == key || path.StartsWith(key + "[");
        });
        if (field == null) return "参数";
        string label = TemplateSymbols.Resolve(field, values);
        if (string.IsNullOrWhiteSpace(label)) label = field["label"].Text();
        if (string.IsNullOrWhiteSpace(label)) label = "参数";
        string remaining = path[field["key"].Text().Length..];
        if (remaining.StartsWith('['))
        {
            int end = remaining.IndexOf(']');
            if (end < 0 || !int.TryParse(remaining[1..end], out int row) || row < 0) return label;
            label += $"第 {row + 1} 行";
            remaining = remaining[(end + 1)..];
            if (field["columns"] is JArray columns && remaining.StartsWith('.') && remaining.Length > 1)
                label += " · " + ResolveDisplayName(columns, remaining[1..], values);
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
