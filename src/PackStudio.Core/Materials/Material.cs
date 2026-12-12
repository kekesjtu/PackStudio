namespace PackStudio.Core;

public record Material(string Id, string Name, Vector Conductivity, double Density, double SpecificHeat,
    int ConductType, string Color = "#AEB7BF", string Category = "Others")
{
    [Newtonsoft.Json.JsonIgnore]
    public Vector EffectiveConductivity => ConductType == 2 ? Conductivity : Vector.Isotropic(Conductivity.X);
}
