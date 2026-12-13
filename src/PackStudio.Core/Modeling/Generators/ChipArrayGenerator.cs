using Newtonsoft.Json.Linq;

namespace PackStudio.Core;

public static class ChipArrayGenerator
{
    public static PackageGeometry Generate(BuildContext c)
    {
        double l = c.N("package.length"), w = c.N("package.width"), baseZ = c.N("bga.height"), height = c.N("substrate.thickness"), top = baseZ + height;
        var rows = MetalLayerStack.Read(c.Values, "metal.layers", height, surfaceLayers: true);
        double mask = c.N("solder_mask.thickness"), dl = c.N("die.length"), dw = c.N("die.width"), dh = c.N("die.thickness"), attach = c.N("die.attach"), dz = top + mask;
        double ml = l, mw = w;
        c.Center("encapsulant", "encapsulant", ml, mw, c.N("encapsulant.thickness"), top, "epoxy-mold", "encapsulant");
        c.Center("die", "die", dl, dw, dh, dz, "silicon", "die");
        c.Center("dielectric", "substrate", l, w, height, baseZ, "bt", "substrate");
        c.Center("die-attach", "die_attach", dl, dw, attach, dz, "qmi-595", "die-attach");
        if (c.B("bond_wire.include"))
        {
            double extentX = c.N("bond_wire.extent_length"), extentY = c.N("bond_wire.extent_width"), d = c.N("bond_wire.diameter");
            Wires.FourSides(c, dl, dw, extentX / 2 - d, extentY / 2 - d, extentX / 2 - d, extentY / 2 - d, dz + dh - d, top, dz + dh - top, "chip-array-bondwire-x", "chip-array-bondwire-y");
            int wires = c.B("bond_wire.auto_count") ? SolderBalls.WireCount(c) : c.I("bond_wire.total");
            Wires.Equivalent(c, "chip-array", wires, false);
        }
        c.Center("solder-mask", "solder_mask", dl, dw, mask, top, "solder-mask", "solder-mask");
        ChipDetails(c, rows, l, w, baseZ, height);
        SolderBalls.Build(c);
        c.DistributeDiePower();
        var outline = new Footprint(l, w);
        return new(outline, outline, SolderBalls.Footprint(c, outline), outline, c.Blocks.Max(b => b.Maximum.Z), false);
    }

    static void ChipDetails(BuildContext c, List<MetalLayer> rows, double l, double w, double baseZ, double height)
    {
        var metal = c.Component("group-metal", "copper");
        var matrix = c.Component("group-substrate", "bt");
        double tt = rows[0].Thickness, bt = rows[^1].Thickness;
        MetalLayers.Append(c, rows, l, w, baseZ + height, metal, matrix);
        if (c.Values["metal.hole_length"]?.Type is JTokenType.Integer or JTokenType.Float && c.Values["metal.hole_width"]?.Type is JTokenType.Integer or JTokenType.Float)
            c.Center("trace-hole", "trace", c.N("metal.hole_length"), c.N("metal.hole_width"), tt, baseZ + height - tt, c.Component("group-trace-hole", "bt").Id, "traces", derived: true);
        if (!c.B("vias.enabled"))
            return;
        double diameter = c.N("vias.diameter");
        double inner = c.B("vias.filled") ? 0 : Math.Max(0, diameter - 2 * c.N("vias.plating"));
        double shell = 1 - Math.Pow(inner / diameter, 2);
        var single = MaterialMixer.Mix("chip-array-via", metal, c.M("static-air"), shell);
        bool approximate = c.T("vias.modeling") == "approximate";
        double b = approximate ? c.N("bga.diameter") : diameter;
        if (approximate)
            single = MaterialMixer.Mix(single.Id, single, matrix, diameter * diameter / (b * b));
        c.Derived(single);
        foreach (var p in Vias.ChipArrayPlacements(c.Values, approximate, c.N))
            c.Center(p.Id, "via", p.Side, p.Side, height - tt - bt, baseZ + bt, single.Id, "vias", derived: true, cx: p.X, cy: p.Y);
    }

}
