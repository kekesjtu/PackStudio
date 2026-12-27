using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using static PackStudio.Core.XmlExport;

namespace PackStudio.Core;

public static class ModelXmlExporter
{
    public static XDocument Export(GenerationResult result) => Document(writer => Write(result, writer));
    public static void Save(GenerationResult result, string path) => XmlExport.Save(path, writer => Write(result, writer));

    static void Write(GenerationResult result, XmlWriter writer)
    {
        if (!result.CanExport) throw new ArgumentException("生成结果包含阻断问题，不能导出。");
        var model = result.Model!;
        var used = model.Blocks.Select(b => b.MaterialId).ToHashSet(StringComparer.Ordinal);
        var references = new Dictionary<string, string>(StringComparer.Ordinal);
        writer.WriteStartElement("model");
        writer.WriteAttributeString("version", "1");
        writer.WriteAttributeString("name", model.Name);
        writer.WriteStartElement("materials");
        foreach (var material in model.Materials.Values.Where(m => used.Contains(m.Id)).OrderBy(m => m.Id, StringComparer.Ordinal))
        {
            var k = material.EffectiveConductivity;
            string id = "m" + (references.Count + 1).ToString(CultureInfo.InvariantCulture);
            references.Add(material.Id, id);
            writer.WriteStartElement("material");
            writer.WriteAttributeString("id", id);
            writer.WriteAttributeString("name", material.Name);
            writer.WriteAttributeString("type", material.ConductType switch
            {
                0 or 1 => "isotropic", 2 => "orthotropic", _ => throw new ArgumentException("未知导热类型。")
            });
            writer.WriteElementString("density", Format(material.Density));
            writer.WriteElementString("specific_heat", Format(material.SpecificHeat));
            writer.WriteStartElement("conductivity");
            writer.WriteAttributeString("x", Format(k.X));
            writer.WriteAttributeString("y", Format(k.Y));
            writer.WriteAttributeString("z", Format(k.Z));
            writer.WriteEndElement();
            writer.WriteEndElement();
        }
        writer.WriteEndElement();

        writer.WriteStartElement("sources");
        foreach (var source in model.Sources.GroupBy(s => s.BlockId))
        {
            writer.WriteStartElement("source");
            writer.WriteAttributeString("block", source.Key);
            writer.WriteAttributeString("power", Format(source.Sum(s => s.Power)));
            writer.WriteEndElement();
        }
        writer.WriteEndElement();

        // 规则阵列的各轴坐标和边长高度重复。对任意坐标表限定缓存大小。
        var lengths = new Dictionary<double, string>();
        string Meters(double mm)
        {
            if (lengths.TryGetValue(mm, out string? text)) return text;
            text = Format(mm * 0.001);
            if (lengths.Count < 4096) lengths.Add(mm, text);
            return text;
        }

        int groupNumber = 0;
        foreach (var group in model.Blocks.GroupBy(b => (b.GroupId, b.MaterialId)))
        {
            writer.WriteStartElement("group");
            writer.WriteAttributeString("id", "g" + (++groupNumber).ToString(CultureInfo.InvariantCulture));
            writer.WriteAttributeString("name", group.First().GroupName);
            foreach (var block in group)
            {
                writer.WriteStartElement("block");
                writer.WriteAttributeString("id", block.Id);
                writer.WriteAttributeString("name", block.Name);
                writer.WriteAttributeString("x", Meters(block.Origin.X));
                writer.WriteAttributeString("y", Meters(block.Origin.Y));
                writer.WriteAttributeString("z", Meters(block.Origin.Z));
                writer.WriteAttributeString("dx", Meters(block.Size.X));
                writer.WriteAttributeString("dy", Meters(block.Size.Y));
                writer.WriteAttributeString("dz", Meters(block.Size.Z));
                writer.WriteEndElement();
            }
            writer.WriteElementString("material", references[group.Key.MaterialId]);
            writer.WriteEndElement();
        }
        writer.WriteEndElement();
    }
}
