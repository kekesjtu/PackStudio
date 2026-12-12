using Newtonsoft.Json.Linq;

namespace PackStudio.Core;

public sealed class MaterialCatalogReader
{
    public MaterialCatalog Read(string root)
    {
        string directory = Path.Combine(root, "materials");
        var runtime = JsonData.Read(Path.Combine(directory, "runtime.json"));
        var data = JsonData.Read(Path.Combine(directory, "index.json"));
        if (data["schema_version"].Text() != "packstudio.material-index/v1" || data["materials"] is not JObject index ||
            data["material_count"]?.Type != JTokenType.Integer || data["material_count"]!.Value<int>() != index.Count)
            throw new InvalidDataException("材料索引版本、结构或数量无效。");
        if (runtime["schema_version"].Text() != "packstudio.runtime-materials/v1" ||
            runtime["aliases"] is not JObject aliases || runtime["project_materials"] is not JArray supplements)
            throw new InvalidDataException("运行材料配置版本或结构无效。");
        var items = new Dictionary<string, Material>();
        void Add(Material material)
        {
            if (!items.TryAdd(material.Id, material))
                throw new InvalidDataException($"重复材料标识：{material.Id}。");
        }
        foreach (var entry in index.Properties())
        {
            if (entry.Value is not JObject record || record["file"]?.Type != JTokenType.String ||
                string.IsNullOrWhiteSpace(record["file"].Text()) || string.IsNullOrWhiteSpace(record["category"].Text()))
                throw new InvalidDataException($"材料 {entry.Name} 的索引缺少路径或分类。");
            var material = ParseRecord(Path.GetFileNameWithoutExtension(record["file"].Text()), JsonData.CatalogEntry(directory, record));
            if (material.Name != entry.Name || material.Category != entry.Value["category"].Text())
                throw new InvalidDataException($"材料索引与记录不匹配：{entry.Name}。");
            Add(material);
        }
        var byName = items.Values.ToDictionary(m => m.Name);
        foreach (var alias in aliases.Properties())
        {
            var original = byName.GetValueOrDefault(alias.Value["name"].Text())
                ?? throw new InvalidDataException($"材料别名 {alias.Name} 引用未知材料。");
            Add(original with { Id = alias.Name, Color = alias.Value["color"].Text("#AEB7BF") });
        }
        foreach (var item in supplements)
            Add(Parse(item, item["category"].Text("Others")));
        return new(items.Values);
    }

    public static Material Parse(JToken value, string category)
    {
        double Number(string key) => value[key]?.Type is JTokenType.Integer or JTokenType.Float
            ? value[key]!.Value<double>() : throw new InvalidDataException($"材料字段 {key} 需要数值。");
        int type = ConductType(value);
        var conductivity = value["conductivity"] as JObject ?? throw new InvalidDataException("内部材料记录缺少导热率对象。");
        double x = Optional(conductivity, "x") ?? throw new InvalidDataException("内部材料记录缺少导热率 x。");
        double Axis(string key) => Optional(conductivity, key) ?? throw new InvalidDataException($"材料缺少导热率 {key}。");
        var vector = type == 2 ? new Vector(x, Axis("y"), Axis("z")) : Vector.Isotropic(x);
        return new(value["id"].Text(), value["name"].Text(), vector, Number("density"), Number("specific_heat"),
            type, value["color"].Text("#AEB7BF"), category);
    }

    static Material ParseRecord(string id, JObject record)
    {
        double Required(string key) => Optional(record, key) ?? throw new InvalidDataException($"材料 {id} 缺少数值字段 {key}。");
        int type = ConductType(record);
        var active = type switch
        {
            0 or 1 => Vector.Isotropic(Required("conductivity_w_m_k")),
            2 => new Vector(Required("kx_w_m_k"), Required("ky_w_m_k"), Required("kz_w_m_k")),
            _ => throw new InvalidDataException($"材料 {id} 的导热类型 {type} 不受支持。")
        };
        return new(id, record["name"].Text(), active, Required("density_kg_m3"), Required("specific_heat_j_kg_k"),
            type, Category: record["group"].Text());
    }

    static double? Optional(JToken value, string key) => value[key]?.Type switch
    {
        null or JTokenType.Null => null,
        JTokenType.Integer or JTokenType.Float => value[key]!.Value<double>(),
        _ => throw new InvalidDataException($"材料字段 {key} 需要数值。")
    };

    static int ConductType(JToken value) => value["conduct_type"] is { Type: JTokenType.Integer } type
        ? type.Value<int>() : throw new InvalidDataException("材料 conduct_type 必须为整数。");
}
