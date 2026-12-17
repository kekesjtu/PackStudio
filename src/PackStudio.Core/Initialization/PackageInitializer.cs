using Newtonsoft.Json.Linq;

namespace PackStudio.Core;

internal static class PackageInitializer
{
    public static ProjectDocument Create(PackageDefinition definition, ProjectDocument preset, string? name,
        JObject? overrides, FourLayerConfiguration? fourLayer, JObject? exposedPad)
    {
        var document = preset.Clone();
        document.Name = name ?? preset.Name;
        var values = document.Values;
        fourLayer?.Apply(values, preset.Name);
        if (exposedPad != null)
        {
            string key = exposedPad["flag_downset_source"].Text();
            foreach (var property in ((JObject)exposedPad["values"]!).Properties())
                values[property.Name] = property.Value.DeepClone();
            values["flag.downset"] = (overrides?[key] ?? values[key])?.DeepClone() ?? JValue.CreateNull();
        }
        if (overrides?["slug.enabled"].Flag() == true &&
            (definition.Info.Id == "pbga_wb" || definition.Info.Id is "pbga_fc" or "cbga_fc" &&
                (overrides["cover.type"] ?? values["cover.type"]) is JValue { Value: "encapsulant" }))
            InitializeSlug(values, definition.Info.Id == "pbga_wb" ? "encapsulant" : "cover");
        foreach (var property in overrides?.Properties() ?? [])
            values[property.Name] = property.Value.DeepClone();
        MetalLayersInitializer.Apply(definition, values, overrides);
        return document;
    }

    // PACK sizes the square slug from the shorter encapsulant edge at creation.
    static void InitializeSlug(JObject values, string body)
    {
        double edge = Math.Min(values[body + ".length"].Number(), values[body + ".width"].Number());
        double height = values[body + ".thickness"].Number();
        values["slug.length"] = values["slug.width"] = edge * 0.784;
        values["slug.foot_length"] = values["slug.foot_width"] = edge * 0.84;
        values["slug.diameter"] = edge * 0.7;
        values["slug.thickness"] = height / 4;
        values["slug.offset"] = height / 12;
        values["slug.clearance"] = height * 0.17;
    }
}
