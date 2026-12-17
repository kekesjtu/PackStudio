using System.Collections.ObjectModel;

namespace PackStudio.Core;

public record Vector(double X, double Y, double Z)
{
    public static Vector Isotropic(double k) => new(k, k, k);
    public static Vector operator +(Vector a, Vector b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    [Newtonsoft.Json.JsonIgnore]
    public double Volume => X * Y * Z;
    [Newtonsoft.Json.JsonIgnore]
    public IEnumerable<double> Components => [X, Y, Z];
}

public record Block(string Id, string Name, string StructureType, Vector Origin, Vector Size, string MaterialId, string GroupId, string GroupName)
{
    public Vector Maximum => Origin + Size;
    internal bool HasValidGeometry => ValidAxis(Origin.X, Size.X) && ValidAxis(Origin.Y, Size.Y) && ValidAxis(Origin.Z, Size.Z);
    static bool ValidAxis(double start, double length) =>
        double.IsFinite(start) && length > 0 && double.IsFinite(start + length) && start + length > start;
}

public record HeatSource(string BlockId, double Power);

public sealed class PackageModel(string templateId, string name, ModelMetadata metadata,
    IReadOnlyDictionary<string, ModelGroup> groups, IEnumerable<Block> blocks,
    IReadOnlyDictionary<string, Material> materials, IEnumerable<HeatSource> sources)
{
    public string TemplateId { get; } = templateId;
    public string Name { get; } = name;
    public IReadOnlyList<Block> Blocks { get; } = Array.AsReadOnly(blocks.ToArray());
    public IReadOnlyDictionary<string, Material> Materials { get; } = new ReadOnlyDictionary<string, Material>(new Dictionary<string, Material>(materials));
    public IReadOnlyList<HeatSource> Sources { get; } = Array.AsReadOnly(sources.ToArray());
    public ModelMetadata Metadata { get; } = metadata;
    public IReadOnlyDictionary<string, ModelGroup> Groups { get; } = new ReadOnlyDictionary<string, ModelGroup>(new Dictionary<string, ModelGroup>(groups));
    public PackageGeometry Geometry => Metadata.Geometry;
}
