using Newtonsoft.Json.Linq;

namespace PackStudio.Core;

public sealed record MaterialChoices(string SelectedId, IReadOnlyList<Material> Items);

public static class MaterialSelection
{
    public static bool Allows(MaterialCatalog catalog, ProjectDocument document, JToken selection, string id)
    {
        if (id.Length > 0 && !catalog.Items.ContainsKey(id) &&
            !(CustomMaterials.IsCustomId(id) && document.CustomMaterials.Any(m => m.Id == id))) return false;
        return selection["options"] is JArray options
            ? options.Any(o => o["value"].Text() == id || id.Length > 0 && o["value"].Text() == "*")
            : id.Length > 0;
    }

    static IEnumerable<Material> Representatives(IEnumerable<Material> items, ProjectDocument document, string? selected = null)
    {
        var assigned = document.MaterialAssignments.Values.ToHashSet();
        return items.GroupBy(m => m.Name).Select(g => g.OrderByDescending(m => m.Id == selected)
            .ThenByDescending(m => assigned.Contains(m.Id))
            .ThenBy(m => m.Id.Length).ThenBy(m => m.Id, StringComparer.Ordinal).First());
    }

    public static IEnumerable<Material> Available(MaterialCatalog catalog, ProjectDocument document) =>
        Representatives(catalog.Items.Values, document).Concat(document.CustomMaterials);

    public static MaterialChoices Choices(MaterialCatalog catalog, ProjectDocument document, JToken selection)
    {
        string id = document.MaterialAssignments.GetValueOrDefault(selection["key"].Text(), "");
        bool Eligible(Material m) => Allows(catalog, document, selection, m.Id);
        var choices = Representatives(catalog.Items.Values.Where(Eligible), document, id)
            .Concat(document.CustomMaterials.Where(Eligible)).ToList();
        return new(id, choices);
    }
}
