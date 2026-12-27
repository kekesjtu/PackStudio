using System.Windows;
using System.Windows.Media;
using Newtonsoft.Json.Linq;
using PackStudio.Core;

namespace PackStudio.Desktop;

internal sealed partial class SchematicDrawing
{
    readonly record struct ModelingRow(string Component, string Mode, string Note, Action<bool> Draw);

    void ModelingComparison(string? activeKey)
    {
        var fields = stepFields.Values.Where(f => f["placement"].Text() != "footer" &&
            JsonData.Matches(f["visible_when"] as JObject, document.Values)).ToArray();
        if (fields.Length == 0)
        {
            Text("当前未启用凸点", 350, 286, 17, Outline, TextAlignment.Center, bold: true);
            Text("在「凸点芯片」中勾选「包含凸点与底填充」可查看建模对照", 350, 320, 14, Muted, TextAlignment.Center);
            return;
        }

        double height = Math.Min(260, 558.0 / fields.Length);
        double top = (Height - height * fields.Length + 36) / 2;
        Text("实际结构", 160, top - 39, 16, Symbol, TextAlignment.Center, bold: true);
        Text("热模型", 540, top - 39, 16, Symbol, TextAlignment.Center, bold: true);
        Line(0, top - 5, 700, top - 5, Rule, 1.5);
        for (int i = 0; i < fields.Length; i++)
        {
            var field = fields[i];
            double y = top + i * height;
            Targets.Add((field["key"].Text(), new Rect(MarginX, y, 700, height)));
            if (i > 0) Line(0, y, 700, y, Rule);
            if (field["key"].Text() == activeKey)
            {
                dc.PushOpacity(0.11);
                Rect(Accent, 0, y + 1, 700, height - 2, false);
                dc.Pop();
                Rect(Accent, 0, y + 1, 3, height - 2, false);
            }
            DrawModelingRow(DescribeModeling(field), y + height / 2, height < 200 ? 1.05 : 1.3);
        }
    }

    void DrawModelingRow(ModelingRow row, double center, double scale)
    {
        const double left = 160, right = 540;
        double y = center - 24, caption = y + 61 * scale;
        void Draw(double x, bool model)
        {
            dc.PushTransform(new TranslateTransform(x, y));
            dc.PushTransform(new ScaleTransform(scale, scale));
            row.Draw(model);
            dc.Pop();
            dc.Pop();
        }
        Draw(left, false);
        Text(row.Component, left, caption + 10, 16, Outline, TextAlignment.Center, bold: true);
        Line(330, y, 370, y, Accent, 2);
        Arrow(370, y, -1, 0, Accent, 10);
        if (row.Mode.Length == 0)
        {
            Text("请填写有效的建模参数", right, y - 10, 15, Muted, TextAlignment.Center);
            return;
        }
        Draw(right, true);
        Text(row.Mode, right, caption, 16, Outline, TextAlignment.Center, bold: true);
        Text(row.Note, right, caption + 24, 14, Muted, TextAlignment.Center);
    }

    ModelingRow DescribeModeling(JToken field)
    {
        string key = field["key"].Text();
        var value = document.Values[key];
        if (key == "bond_wire.include")
        {
            bool include = value.Flag();
            return new("键合线", include ? "包含键合线" : "不包含键合线",
                include ? "沿线与横向分别取值" : "省略键合线等效块", model => ModelingWires(model, include));
        }
        if (key == "bond_wire.steps")
        {
            double n = value?.Type is JTokenType.Integer or JTokenType.Float ? value.Number() : 0;
            int count = n >= 1 && n <= field["maximum"].Number() && n == Math.Truncate(n) ? (int)n : 0;
            return new("键合线", count > 0 ? $"水平方向分为 {count} 段" : "", "竖向连接单独建块",
                model => ModelingWires(model, steps: count));
        }

        var option = template.OptionsFor(field).FirstOrDefault(o => JToken.DeepEquals(o["value"], value));
        string mode = option?["value"].Text() ?? "";
        string label = option?["label"].Text(mode) ?? "";
        bool discrete = mode is "discrete" or "discreteCuboids" or "discreteLeads";
        const string isotropic = "三向导热率相同";
        string conductivity = mode is "isotropic" or "isotropicCuboid" ? isotropic :
            key is "bond_wire.modeling" or "leads.modeling" ? "沿线与横向分别取值" : "面内与厚向分别取值";
        return key switch
        {
            "bumps.modeling" => new("凸点", label, isotropic, model => ModelingArray(model, ArrayComponent.Bumps)),
            "bga.representation" => new("焊球", label, discrete ? "每颗焊球独立建块" : conductivity,
                model => ModelingArray(model, ArrayComponent.Balls, discrete)),
            "vias.modeling" when ChipArray => new("通孔", label,
                mode == "approximate" ? "按焊球直径建块，与焊球对中" : "按孔径建块，保留通孔偏移",
                model => ModelingChipVias(model, mode == "approximate")),
            "vias.modeling" => new(Flip ? "芯层通孔" : "通孔", label,
                discrete ? "每个通孔独立建块" : mode == "lumped" ? "通孔阵列合并为一个等效块" : conductivity,
                model => ModelingArray(model, ArrayComponent.Vias, discrete)),
            "bond_wire.modeling" => new("键合线", label, conductivity, model => ModelingWires(model)),
            "leads.modeling" when Qfn => new("引脚与焊料互连", label,
                discrete ? "按引脚分别建块" : "按边等效引脚与焊料", model => ModelingPins(model && !discrete)),
            "leads.modeling" => new("引线框", label, conductivity, ModelingLeadFrame),
            _ => throw new InvalidOperationException($"未定义建模示意图：{key}")
        };
    }
}
