namespace PackStudio.Core;

public static class CustomMaterials
{
    public const string Category = "Custom Materials";
    const string Prefix = "custom-";

    public static bool IsCustomId(string? id) => id != null && id.StartsWith(Prefix, StringComparison.Ordinal)
        && !string.IsNullOrWhiteSpace(id[Prefix.Length..]);

    static string NewId() => Prefix + Guid.NewGuid().ToString("N");

    public static Material Create() => new(NewId(), "", Vector.Isotropic(0), 0, 0, 0, Category: Category);

    public static Material Copy(MaterialCatalog catalog, ProjectDocument document, string id)
    {
        var source = catalog.Items.GetValueOrDefault(id) ?? document.CustomMaterials.SingleOrDefault(m => m.Id == id)
            ?? throw new ArgumentException("只能复制内置材料或当前方案的自定义材料。");
        return source with { Id = NewId(), Name = source.Name + " 副本", Category = Category };
    }

    public static void Save(ProjectDocument document, Material material)
    {
        if (!IsCustomId(material.Id) || string.IsNullOrWhiteSpace(material.Name))
            throw new ArgumentException("请填写自定义材料名称并使用独立的材料 ID。");
        if (FieldRules.MaterialErrors(material).FirstOrDefault() is string error)
            throw new ArgumentException(error);
        int index = document.CustomMaterials.FindIndex(m => m.Id == material.Id);
        var custom = material with { Category = Category, Conductivity = material.EffectiveConductivity };
        if (index < 0) document.CustomMaterials.Add(custom);
        else document.CustomMaterials[index] = custom;
    }

    public static void Delete(ProjectDocument document, string id)
    {
        if (!IsCustomId(id) || document.MaterialAssignments.ContainsValue(id))
            throw new InvalidOperationException("材料正在被组件使用或不属于当前方案，无法删除。");
        if (document.CustomMaterials.RemoveAll(m => m.Id == id) == 0)
            throw new InvalidOperationException("当前方案中不存在该自定义材料。");
    }
}
