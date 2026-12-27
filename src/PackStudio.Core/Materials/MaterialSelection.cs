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
        var byName = new Dictionary<string, Material>(StringComparer.Ordinal);
        int Rank(Material m) => m.Id == selected ? 0 : assigned.Contains(m.Id) ? 1 : 2;
        bool Preferred(Material candidate, Material current)
        {
            int preference = Rank(candidate).CompareTo(Rank(current));
            if (preference != 0) return preference < 0;
            if (candidate.Id.Length != current.Id.Length) return candidate.Id.Length < current.Id.Length;
            return string.CompareOrdinal(candidate.Id, current.Id) < 0;
        }
        foreach (var material in items)
            if (!byName.TryGetValue(material.Name, out var current) || Preferred(material, current))
                byName[material.Name] = material;
        return byName.Values;
    }

    public static IEnumerable<Material> Available(MaterialCatalog catalog, ProjectDocument document) =>
        Representatives(catalog.Items.Values, document).Concat(document.CustomMaterials);

    public static MaterialChoices Choices(MaterialCatalog catalog, ProjectDocument document, JToken selection)
    {
        string id = document.MaterialAssignments.GetValueOrDefault(selection["key"].Text(), "");
        bool Eligible(Material m) => Allows(catalog, document, selection, m.Id);
        var builtIn = selection["options"] == null ? catalog.Items.Values : catalog.Items.Values.Where(Eligible);
        var choices = Representatives(builtIn, document, id)
            .Concat(document.CustomMaterials.Where(Eligible)).ToList();
        return new(id, choices);
    }
}
