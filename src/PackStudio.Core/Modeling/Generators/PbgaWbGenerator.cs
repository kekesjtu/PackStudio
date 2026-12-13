namespace PackStudio.Core;

public static class PbgaWbGenerator
{
    internal static double MaskOpening(double extent) => extent + 0.1;
    internal static double DisconnectSpan(double count, double pitch, double diameter) => (count - 1) * pitch + 3 * diameter;

    public static PackageGeometry Generate(BuildContext c)
    {
        double l = c.N("package.length"), w = c.N("package.width"), baseZ = c.N("bga.height"), height = c.N("substrate.thickness"), top = baseZ + height;
        var rows = MetalLayerStack.Read(c.Values, "metal.layers", height, surfaceLayers: true);
        double dl = c.N("die.length"), dw = c.N("die.width"), dh = c.N("die.thickness"), attach = c.N("die.attach"), dz = top + attach;
        double ml = c.N("encapsulant.length"), mw = c.N("encapsulant.width");
        c.Center("encapsulant", "encapsulant", ml, mw, c.N("encapsulant.thickness"), top, "epoxy-mold", "encapsulant");
        c.Center("die", "die", dl, dw, dh, dz, "silicon", "die");
        c.Center("dielectric", "substrate", l, w, height, baseZ, "bt", "substrate");
        c.Center("die-attach", "die_attach", dl, dw, attach, top, "ablestik-8510aa", "die-attach");
        double extentX = c.N("bond_wire.extent_length"), extentY = c.N("bond_wire.extent_width"), d = c.N("bond_wire.diameter");
        Wires.FourSides(c, dl, dw, extentX / 2, extentY / 2, extentX / 2 - d, extentY / 2 - d, dz + dh - d, top, dz + dh - top - d, "wirebond-bondwire-x", "wirebond-bondwire-y");
        WirebondDetails(c, rows, l, w, baseZ, height, extentX, extentY, d);
        Wires.Equivalent(c, "wirebond", c.I("bond_wire.total"), c.T("bond_wire.modeling") == "isotropicCuboid");
        SolderBalls.Build(c);
        c.DistributeDiePower();
        var outline = new Footprint(l, w);
        var grid = new Footprint(Math.Max(l, w), Math.Max(l, w));
        var cover = new Footprint(ml, mw);
        return new(outline, grid, SolderBalls.Footprint(c, outline), cover, c.Blocks.Max(b => b.Maximum.Z), false);
    }

    static void WirebondDetails(BuildContext c, List<MetalLayer> rows, double l, double w, double baseZ, double height, double extentX, double extentY, double d)
    {
        double top = baseZ + height, tt = rows[0].Thickness, bt = rows[^1].Thickness, fl = c.N("flag.length"), fw = c.N("flag.width"), mask = c.N("solder_mask.thickness");
        var metal = c.Component("group-traces", "copper");
        var matrix = c.Component("group-substrate", "bt");
        void Mix(string id, double coverage) => c.Derived(MaterialMixer.Mix(id, metal, matrix, coverage / 100));
        Mix("wirebond-trace-top", rows[0].Row["coverage"].Number());
        Mix("wirebond-trace-bottom", rows[^1].Row["coverage"].Number());
        Mix("wirebond-die-flag", c.N("flag.coverage"));
        c.Ring("top-trace", "trace", l, w, extentX - 2 * d, extentY - 2 * d, top - tt, tt, "wirebond-trace-top", "traces", true);
        if (!c.B("spreader.enabled"))
            c.Center("bottom-trace", "trace", l, w, bt, baseZ, "wirebond-trace-bottom", "traces", derived: true);
        else
        {
            c.Ring("bottom-trace", "trace", l, w, c.N("spreader.hole_length"), c.N("spreader.hole_width"), baseZ, bt, "wirebond-trace-bottom", "traces", true);
            c.Center("backside-spreader", "heat_slug", c.N("spreader.length"), c.N("spreader.width"), c.N("spreader.thickness"), baseZ, "copper", "backside-spreader");
        }

        for (int i = 1; i < rows.Count - 1; i++)
        {
            string id = $"wirebond-trace-{i}";
            Mix(id, rows[i].Row["coverage"].Number());
            c.Center($"trace-{i}", "trace", l, w, rows[i].Thickness, top - rows[i].End, id, "traces", derived: true);
        }

        if (c.B("vias.enabled"))
        {
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].Row["disconnect"].Flag())
                {
                    double lx = DisconnectSpan(c.I("vias.columns"), c.N("vias.pitch"), c.N("vias.diameter"));
                    double ly = DisconnectSpan(c.I("vias.rows"), c.N("vias.pitch"), c.N("vias.diameter"));
                    c.Center($"disconnect-{i}", "substrate", lx, ly, rows[i].Thickness, top - rows[i].End, matrix.Id, "via-disconnect");
                }

            Vias.Build(c, metal, matrix, "wirebond-via", baseZ + bt, height - tt - bt);
        }

        c.Center("die-flag", "lead_frame", fl, fw, tt, top - tt, "wirebond-die-flag", "die-flag", derived: true);
        c.Ring("solder-mask-outer", "solder_mask", l, w, MaskOpening(extentX), MaskOpening(extentY), top, mask, "solder-mask", "solder-mask");
        Covers.Slug(c, top, true);
    }
}
