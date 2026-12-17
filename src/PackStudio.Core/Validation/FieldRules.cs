using System.Xml;

namespace PackStudio.Core;

public static class FieldRules
{
    public static bool NonNegative(double value) => double.IsFinite(value) && value >= 0;

    internal static bool IsXmlText(string value)
    {
        try
        {
            XmlConvert.VerifyXmlChars(value);
            return true;
        }
        catch (XmlException) { return false; }
    }

    public static IEnumerable<string> MaterialErrors(Material material)
    {
        if (!IsXmlText(material.Name)) yield return "材料名称含有 XML 不支持的字符。";
        if (material.ConductType is < 0 or > 2) yield return "导热类型必须为 0、1 或 2。";
        var conductivity = material.ConductType == 2 ? material.Conductivity.Components : [material.Conductivity.X];
        if (conductivity.Any(v => !NonNegative(v))) yield return "生效导热率必须为有限非负数。";
        if (!NonNegative(material.Density)) yield return "密度必须为有限非负数。";
        if (!NonNegative(material.SpecificHeat)) yield return "比热必须为有限非负数。";
    }
}
