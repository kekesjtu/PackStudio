using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using static PackStudio.Core.XmlExport;

namespace PackStudio.Core;

public static class PtaProjectExporter
{
    static readonly XNamespace Model = "http://schemas.datacontract.org/2004/07/ThermalSim.Models";
    static readonly XNamespace Arrays = "http://schemas.microsoft.com/2003/10/Serialization/Arrays";
    static readonly XNamespace Media = "http://schemas.datacontract.org/2004/07/System.Windows.Media";
    static readonly XNamespace Instance = "http://www.w3.org/2001/XMLSchema-instance";

    public static void Save(GenerationResult result, string path) => XmlExport.Save(path, writer => Write(result, writer));
    public static XDocument Export(GenerationResult result) => Document(writer => Write(result, writer));

    static void Write(GenerationResult result, XmlWriter writer)
    {
        if (!result.CanExport) throw new ArgumentException("生成结果包含阻断问题，不能导出。");
        var model = result.Model!;
        var slices = PtaGeometry.Partition(model).ToLookup(s => s.Owner.Id);
        var materials = new XElement(Model + "Materials");
        var materialNames = new Dictionary<string, string>();
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in model.Blocks.Where(b => slices.Contains(b.Id)).Select(b => b.MaterialId).Distinct().Order(StringComparer.Ordinal))
        {
            var material = model.Materials[id];
            string name = string.IsNullOrWhiteSpace(material.Name) ? id : material.Name;
            string key = name;
            for (int suffix = 2; !usedNames.Add(key); suffix++)
                key = FormattableString.Invariant($"{name} ({suffix})");
            materialNames.Add(id, key);
            materials.Add(new XElement(Arrays + "KeyValueOfstringMaterialGyu7GfTz",
                new XElement(Arrays + "Key", key),
                new XElement(Arrays + "Value",
                    new XElement(Model + "Density", Format(material.Density)),
                    new XElement(Model + "FluidMaterial", false),
                    new XElement(Model + "SpecificHeatCapacity", Format(material.SpecificHeat)),
                    new XElement(Model + "ThermalConductivity", Conductivity(material)))));
        }

        writer.WriteStartElement("Structure", Model.NamespaceName);
        writer.WriteAttributeString("xmlns", "a", null, Arrays.NamespaceName);
        writer.WriteAttributeString("xmlns", "i", null, Instance.NamespaceName);
        writer.WriteAttributeString("xmlns", "w", null, Media.NamespaceName);
        void Field(string name, string? text = null) => writer.WriteElementString(name, Model.NamespaceName, text);
        Field("AmbientTemperature", "300");
        Field("BasicGeometries");
        writer.WriteStartElement("Blocks", Model.NamespaceName);
        var sources = new XElement(Model + "HeatSources");
        var powerByBlock = model.Sources.GroupBy(s => s.BlockId).ToDictionary(g => g.Key, g => g.Sum(s => s.Power));
        var candidates = new List<PtaSlice>(model.Blocks.Count);
        HashSet<string>? allocated = null;
        foreach (var block in model.Blocks)
        {
            var parts = slices[block.Id];
            int count = parts.Count();
            if (count == 0)
            {
                if (powerByBlock.GetValueOrDefault(block.Id) > 0)
                    throw new ArgumentException($"热源块 {block.Id} 被完全覆盖，无法保留其功率。");
                continue;
            }
            string? sourceId = null;
            if (powerByBlock.TryGetValue(block.Id, out double power))
            {
                sourceId = "heat-" + block.Id;
                double volumeM3 = parts.Sum(p => p.Volume) * 1e-9;
                sources.Add(new XElement(Model + "HeatSource",
                    new XElement(Model + "Id", sourceId),
                    new XElement(Model + "Name", block.Name),
                    new XElement(Model + "PowerDensity", Format(power / volumeM3))));
            }
            var first = parts.First();
            if (sourceId == null && count == 1 && first.Holes.Length == 0)
                candidates.Add(first);
            else
            {
                int suffix = 2;
                foreach (var part in parts)
                {
                    string id = block.Id;
                    if (!ReferenceEquals(part, first))
                    {
                        allocated ??= model.Blocks.Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
                        do { id = FormattableString.Invariant($"{block.Id}-pta-{suffix++}"); } while (!allocated.Add(id));
                    }
                    WriteBlock(part, id, sourceId);
                }
            }
        }
        foreach (var array in PtaArrays.Layout(candidates))
        {
            var seed = array.Members[0];
            WriteBlock(seed, seed.Owner.Id, null, array.Members.Length > 1 ? array : null);
        }
        writer.WriteEndElement();

        // PTA 的数据契约要求按声明顺序读取字段，包括字典条目。
        Field("Boundaries");
        Field("Dimension", "Dimension3D");
        Field("EnabledPhysics", "HeatTransfer");
        Field("Functions");
        sources.WriteTo(writer);
        Field("InitialTemperature", "300");
        Field("Layers");
        Field("LengthUnit", "Mm");
        materials.WriteTo(writer);
        Field("MeshSettings");
        Field("ObservePoints2D");
        Field("ObservePoints3D");
        Field("SoftwareMode", "PTA");
        Field("SolverType", "FDM");
        Field("StudyType", "Steady");
        Field("TopoGeometries");
        Field("TopoLayers");
        Field("TransientStudyTimeStep", "1");
        Field("TransientTimeUnit", "S");
        Field("UseBlockBuildMode", "true");
        Field("Variables");
        writer.WriteEndElement();

        void WriteBlock(PtaSlice slice, string id, string? sourceId, PtaArray? array = null)
        {
            var block = slice.Owner;
            string name = id == block.Id ? block.Name : id;
            writer.WriteStartElement("Block", Model.NamespaceName);
            writer.WriteStartElement("AllRects", Model.NamespaceName);
            WriteRect(slice.Face, slice.Face, block.Name, add: true, seed: array != null);
            foreach (var hole in slice.Holes)
                WriteRect(hole, slice.Face, "扣除矩形", add: false);
            if (array != null)
            {
                writer.WriteStartElement("Rect", Model.NamespaceName);
                Field("ArrayDisguise", "true");
                Field("Name", "阵列");
                Field("NotOccupiedByArray", "true");
                Field("XIntervalExpression", XmlConvert.ToString(array.PitchX));
                Field("XSizeExpression", XmlConvert.ToString(array.Columns));
                Field("YIntervalExpression", XmlConvert.ToString(array.PitchY));
                Field("YSizeExpression", XmlConvert.ToString(array.Rows));
                writer.WriteEndElement();
                for (int i = 1; i < array.Members.Length; i++)
                {
                    var member = array.Members[i];
                    WriteRect(member.Face, slice.Face, member.Owner.Name, add: true, arrayMember: true);
                }
            }
            writer.WriteEndElement();
            Field("CanCreateArray", "true");
            BlockColor(model.Materials[block.MaterialId].Color).WriteTo(writer);
            if (sourceId != null) Field("HeatSourceId", sourceId);
            Field("Id", id);
            Field("InitialName", name);
            Field("IsVisible", "true");
            Field("MaterialName", materialNames[block.MaterialId]);
            Field("Name", name);
            Field("ThicknessExpression", XmlConvert.ToString(slice.Top - slice.Bottom));
            Field("XOffsetExpression", XmlConvert.ToString(slice.Face.Left));
            Field("YOffsetExpression", XmlConvert.ToString(slice.Face.Bottom));
            Field("ZOffsetExpression", XmlConvert.ToString(slice.Bottom));
            writer.WriteEndElement();
        }

        void WriteRect(PtaRect face, PtaRect origin, string name, bool add, bool seed = false, bool arrayMember = false)
        {
            writer.WriteStartElement("Rect", Model.NamespaceName);
            Field("Add_sub", XmlConvert.ToString(add));
            if (arrayMember) Field("CreatedByArray", "true");
            Field("HeightExpression", XmlConvert.ToString(face.Height));
            Field("Name", name);
            Field("NotOccupiedByArray", XmlConvert.ToString(!seed));
            Field("WidthExpression", XmlConvert.ToString(face.Width));
            Field("XExpression", XmlConvert.ToString(face.Left - origin.Left));
            Field("YExpression", XmlConvert.ToString(face.Bottom - origin.Bottom));
            writer.WriteEndElement();
        }
    }

    static string Conductivity(Material material) => material.ConductType == 2
        ? string.Join(",", material.Conductivity.Components.Select(Format))
        : Format(material.Conductivity.X);

    static XElement BlockColor(string color)
    {
        if (color is not { Length: 7 } || color[0] != '#' ||
            !int.TryParse(color.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb))
            rgb = 0xAEB7BF;
        return new XElement(Model + "Color", new XElement(Media + "A", 255),
            new XElement(Media + "B", rgb & 255), new XElement(Media + "G", rgb >> 8 & 255),
            new XElement(Media + "R", rgb >> 16));
    }
}
