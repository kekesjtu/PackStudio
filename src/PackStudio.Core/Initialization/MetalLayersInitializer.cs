using Newtonsoft.Json.Linq;

namespace PackStudio.Core;

public static class MetalLayersInitializer
{
    public static void Apply(PackageDefinition definition, JObject values, JObject? overrides = null)
    {
        if (definition.Info.Id is not ("chip_array" or "pbga_wb")) return;
        const string tableKey = "metal.layers";
        if (overrides?.Property(tableKey) != null)
            return;
        if (values[tableKey] is JArray { Count: >= 2 } surfaceRows && surfaceRows.All(r => r is JObject))
        {
            surfaceRows[0]!["thickness"] = Value(values, "trace.top_thickness");
            surfaceRows[surfaceRows.Count - 1]!["thickness"] = Value(values, "trace.bottom_thickness");
        }
        if (values["substrate.layers"] is not { Type: JTokenType.String } layers || layers.Value<string>() != "4-Layer") return;
        if (values[tableKey] is not JArray { Count: 4 } rows || rows.Any(r => r is not JObject)) return;
        double? height = Number(values, "substrate.thickness"), top = Number(values, "trace.top_thickness"),
            bottom = Number(values, "trace.bottom_thickness"), solid = Number(values, "trace.solid_thickness");
        SetInnerLayers(rows, height, top, bottom, solid);
        rows[0]!["thickness"] = Token(top);
        rows[3]!["depth"] = Token(height - bottom);
        rows[3]!["thickness"] = Token(bottom);
    }

    // 编辑已有 Chip Array 时只调整层表，不套用新建封装的基板厚度或其他分支配置。
    public static JArray ChipArrayLayers(JObject values, int count, JArray? retainedInner)
    {
        if (count is not (2 or 4) || values["metal.layers"] is not JArray { Count: 2 or 4 } current ||
            current.Any(r => r is not JObject))
            throw new ArgumentException("请使用完整的两层或四层金属层表。");
        if (current.Count == count) return (JArray)current.DeepClone();
        var bottom = (JObject)current[current.Count - 1];
        var rows = new JArray(current[0], bottom);
        if (count == 2) return rows;
        if (retainedInner is { Count: 2 })
        {
            rows.Insert(1, retainedInner[0]);
            rows.Insert(2, retainedInner[1]);
            return rows;
        }
        for (int i = 1; i <= 2; i++)
            rows.Insert(i, new JObject { ["coverage"] = 90, ["disconnect"] = false });
        SetInnerLayers(rows, Number(values, "substrate.thickness"), Number((JObject)current[0], "thickness"),
            Number(bottom, "thickness"), Number(values, "trace.solid_thickness"));
        return rows;
    }

    static void SetInnerLayers(JArray rows, double? height, double? top, double? bottom, double? solid)
    {
        double? gap = (height - top - bottom - 2 * solid) / 3;
        rows[1]!["depth"] = Token(top + gap);
        rows[2]!["depth"] = Token(top + 2 * gap);
        rows[1]!["thickness"] = Token(solid);
        rows[2]!["thickness"] = Token(solid);
    }

    static JToken Value(JObject values, string key) => values[key]?.DeepClone() ?? JValue.CreateNull();
    static double? Number(JObject values, string key) => values[key]?.Type is JTokenType.Integer or JTokenType.Float &&
        double.IsFinite(values[key]!.Number()) ? values[key]!.Number() : null;
    static JToken Token(double? value) => value is double number && double.IsFinite(number) ? new JValue(number) : JValue.CreateNull();
}
