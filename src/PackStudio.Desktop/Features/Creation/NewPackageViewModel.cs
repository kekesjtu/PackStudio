using Newtonsoft.Json.Linq;
using PackStudio.Core;

namespace PackStudio.Desktop;

/// <summary>The selections and submitted values in the New Package dialog.</summary>
public sealed class NewPackageViewModel
{
    public PackageDefinition Template { get; }
    public string PresetId { get; }
    public string Name { get; set; }
    public JObject Values { get; }
    public JObject Overrides { get; } = new();

    public NewPackageViewModel(PackageDefinition template, string presetId)
    {
        Template = template;
        PresetId = presetId;
        Name = template.Info.Name;
        Values = template.CreationDefaults(presetId);
    }

    public IReadOnlySet<string> Set(string path, JToken value)
    {
        if (JToken.DeepEquals(Values[path], value) && Overrides.Property(path) != null) return new HashSet<string>();
        Values[path] = value.DeepClone();
        Overrides[path] = value.DeepClone();
        if (path == "cover.type" && value.Text() != "encapsulant" && Values["slug.enabled"].Flag())
        {
            Values["slug.enabled"] = Overrides["slug.enabled"] = false;
            return new HashSet<string> { path, "slug.enabled" };
        }
        return new HashSet<string> { path };
    }
}
