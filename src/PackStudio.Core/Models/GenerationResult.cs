namespace PackStudio.Core;

public sealed class GenerationResult
{
    public PackageModel? Model { get; }
    public IReadOnlyList<ValidationIssue> Issues { get; }
    public bool HasErrors { get; }
    public bool CanPreview { get; }
    public bool CanExport => CanPreview && !HasErrors;

    public GenerationResult(PackageModel? model, IEnumerable<ValidationIssue> issues)
    {
        Model = model;
        Issues = Array.AsReadOnly(issues.ToArray());
        HasErrors = Issues.Any(i => i.Severity == IssueSeverity.Error);
        CanPreview = model is { Blocks.Count: > 0 } && !Issues.Any(i => i.Code == "model.id") &&
            model.Blocks.All(b => b.HasValidGeometry && model.Materials.ContainsKey(b.MaterialId) && model.Groups.ContainsKey(b.GroupId));
    }
}
