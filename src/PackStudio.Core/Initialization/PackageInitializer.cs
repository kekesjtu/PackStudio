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
        foreach (var property in overrides?.Properties() ?? [])
            values[property.Name] = property.Value.DeepClone();
        MetalLayersInitializer.Apply(definition, values, overrides);
        return document;
    }
}
