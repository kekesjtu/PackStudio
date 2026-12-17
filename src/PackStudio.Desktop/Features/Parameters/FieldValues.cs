using System.Globalization;
using Newtonsoft.Json.Linq;

using PackStudio.Core;

namespace PackStudio.Desktop;

public static class FieldValues
{
    public static JToken Parse(JToken field, string text) => field["type"].Text() switch
    {
        "number" => ParseNumber(text),
        "integer" => ParseNumber(text, integer: true),
        _ => string.IsNullOrWhiteSpace(text) ? JValue.CreateNull() : new JValue(text)
    };

    internal static JToken ParseNumber(string text, bool integer = false)
    {
        if (string.IsNullOrWhiteSpace(text)) return JValue.CreateNull();
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && double.IsFinite(n))
            return integer && n == Math.Truncate(n) && n >= long.MinValue && n < 9223372036854775808d ? new JValue((long)n) : new JValue(n);
        return new JValue(text);
    }

}
