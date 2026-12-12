using System.Collections.ObjectModel;

namespace PackStudio.Core;

public sealed class MaterialCatalog
{
    public IReadOnlyDictionary<string, Material> Items { get; }

    public MaterialCatalog(IEnumerable<Material> materials)
    {
        var items = materials.ToDictionary(m => m.Id);
        foreach (var material in items.Values)
        {
            if (string.IsNullOrWhiteSpace(material.Id) || string.IsNullOrWhiteSpace(material.Name) ||
                CustomMaterials.IsCustomId(material.Id) || material.Category == CustomMaterials.Category)
                throw new InvalidDataException($"内置材料标识、名称或分类无效：{material.Id}。");
            string[] errors = FieldRules.MaterialErrors(material).ToArray();
            if (errors.Length > 0) throw new InvalidDataException($"材料 {material.Name}：{string.Join(" ", errors)}");
        }
        Items = new ReadOnlyDictionary<string, Material>(items);
    }
}
