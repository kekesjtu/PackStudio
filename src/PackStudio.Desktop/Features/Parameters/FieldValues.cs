using System.Globalization;
using Newtonsoft.Json.Linq;

using PackStudio.Core;

namespace PackStudio.Desktop;

public static class FieldValues
{
    public static JToken Parse(JToken field, string text, double scale = 1) => field["type"].Text() switch
    {
        "number" => ParseNumber(text, scale: scale),
        "integer" => ParseNumber(text, integer: true),
        _ => string.IsNullOrWhiteSpace(text) ? JValue.CreateNull() : new JValue(text)
    };

    internal static JToken ParseNumber(string text, bool integer = false, double scale = 1)
    {
        if (string.IsNullOrWhiteSpace(text)) return JValue.CreateNull();
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && double.IsFinite(n * scale))
        {
            if (scale != 1)
            {
                // 十进制图纸尺寸在边界值处不应因两次浮点舍入越界。
                n = Math.Abs(n) is >= 1e-12 and <= 1e20 &&
                    decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal length)
                    ? (double)(length * (decimal)scale) : n * scale;
            }
            return integer && n == Math.Truncate(n) && n >= long.MinValue && n < 9223372036854775808d ? new JValue((long)n) : new JValue(n);
        }
        return new JValue(text);
    }

}
