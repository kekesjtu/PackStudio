using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace PackStudio.Core;

public static class ProjectStore
{
    public static void CheckFileSize(long bytes)
    {
        if (bytes > 16 * 1024 * 1024)
            throw new InvalidDataException("方案文件超过 16 MB。");
    }

    public static ProjectDocument Load(string path, RuntimeDataCatalog catalog)
    {
        CheckFileSize(new FileInfo(path).Length);
        return ReadCurrent(JsonData.Read(path), catalog);
    }

    public static ProjectDocument ReadCurrent(JObject data, RuntimeDataCatalog catalog)
    {
        static bool Number(JToken? value) => value?.Type is JTokenType.Integer or JTokenType.Float;
        if (data["CustomMaterials"] is JArray records && records.Any(r => r is not JObject ||
            r["Id"]?.Type != JTokenType.String || r["Name"]?.Type != JTokenType.String ||
            r["ConductType"]?.Type != JTokenType.Integer || !Number(r["Density"]) || !Number(r["SpecificHeat"]) ||
            r["Conductivity"] is not JObject k || !Number(k["X"]) ||
            r["ConductType"]!.Value<int>() == 2 && (!Number(k["Y"]) || !Number(k["Z"]))))
            throw new InvalidDataException("自定义材料需要标识、名称、整数导热类型和生效物性。");
        var serializer = JsonSerializer.Create(new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error });
        var document = data.ToObject<ProjectDocument>(serializer) ?? throw new InvalidDataException("方案文件为空。");
        if (data["SchemaVersion"].Text() != ProjectDocument.CurrentVersion ||
            data["TemplateId"]?.Type != JTokenType.String || data["Name"]?.Type != JTokenType.String ||
            data["Values"] is not JObject || data["MaterialAssignments"] is not JObject assignments ||
            assignments.Properties().Any(p => p.Value.Type != JTokenType.String) || data["CustomMaterials"] is not JArray ||
            document.Values.Property("footprint.size") != null)
            throw new InvalidDataException("方案版本或数据结构无效。");
        if (!catalog.Families.Any(f => f.Id == document.TemplateId))
            throw new InvalidDataException("未知封装类型。");
        CheckCustomIds(document);
        for (int i = 0; i < document.CustomMaterials.Count; i++)
        {
            var m = document.CustomMaterials[i];
            document.CustomMaterials[i] = m with { Category = CustomMaterials.Category, Conductivity = m.EffectiveConductivity };
        }
        return document;
    }

    static void CheckCustomIds(ProjectDocument document)
    {
        var ids = new HashSet<string>();
        if (document.CustomMaterials.Any(m => !CustomMaterials.IsCustomId(m.Id) || !ids.Add(m.Id)))
            throw new InvalidDataException("自定义材料需要唯一的 custom- 标识。");
    }

    public static void Save(ProjectDocument document, string path)
    {
        if (document.SchemaVersion != ProjectDocument.CurrentVersion || document.Values.Property("footprint.size") != null)
            throw new InvalidDataException("方案包含无效版本或预设字段。");
        CheckCustomIds(document);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var writer = File.CreateText(temp))
                JsonSerializer.CreateDefault(new JsonSerializerSettings { Formatting = Formatting.Indented }).Serialize(writer, document);
            CheckFileSize(new FileInfo(temp).Length);
            File.Move(temp, path, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
