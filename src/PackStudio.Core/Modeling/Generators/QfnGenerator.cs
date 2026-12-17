namespace PackStudio.Core;
public static class QfnGenerator
{
    public static PackageGeometry Generate(BuildContext c)
    {
        double l = c.N("package.length"), w = c.N("package.width"), s = c.N("package.standoff"), h = c.N("leads.thickness"), eh = c.N("leads.exposed_thickness");
        double pl = c.N("pad.length"), pw = c.N("pad.width"), el = c.N("pad.exposed_length"), ew = c.N("pad.exposed_width");
        double dl = c.N("die.length"), dw = c.N("die.width"), attach = c.N("die.attach"), dh = c.N("die.thickness");
        var rows = QfnLeadLayout.Rows(key => c.N(key, double.NaN)).ToArray();
        c.Center("encapsulant", "encapsulant", l, w, c.N("encapsulant.thickness"), s, "eme-7730lf", "encapsulant");
        c.Center("dap-upper", "exposed_pad", pl, pw, h - eh, s + eh, "leadframe-c194", "exposed-pad");
        c.Center("dap-exposed", "exposed_pad", el, ew, eh, s, "leadframe-c194", "exposed-pad");
        c.Center("center-solder", "solder", el, ew, s, 0, "solder-sn63", "solder");
        c.Center("die-attach", "die_attach", dl, dw, attach, s + h, "dieattach-2600bt", "die-attach");
        c.Center("die", "die", dl, dw, dh, s + h + attach, "silicon", "die");
        BondWires(c, rows, s + h + attach + dh, s + h);
        Leads(c, rows, s, h, eh);
        if (c.B("thermal_land.enabled"))
        {
            double th = c.N("thermal_land.thickness");
            c.Center("thermal-land", "exposed_pad", el, ew, th, -th, "leadframe-c194", "thermal-land");
        }

        ThermalVias(c);
        c.DistributeDiePower();
        var outline = new Footprint(l, w);
        var grid = new Footprint(Math.Max(l, w), Math.Max(l, w));
        return new(outline, grid, outline, outline, c.Blocks.Max(b => b.Maximum.Z), false);
    }

    static void Leads(BuildContext c, QfnLeadLayout[] rows, double standoff, double thickness, double exposed)
    {
        bool discrete = c.T("leads.modeling") == "discreteLeads";
        double width = c.N("leads.width"), length = c.N("leads.length"), upperLength = length + c.N("leads.etch");
        foreach (var row in discrete ? rows : rows.Reverse())
        {
            bool x = row.RadialAxis == "x";
            void Add(string level, bool positive, double radial, double z, double height, string material, int? pin = null)
            {
                string side = x ? (positive ? "right" : "left") : (positive ? "upper" : "lower");
                string id = pin.HasValue ? $"{level}-{side}-{pin + 1}" : $"{level}-{side}";
                double span = pin.HasValue ? width : row.Extent;
                double along = pin is int index ? (index - (row.Count - 1) / 2.0) * row.Pitch - width / 2 : -row.Extent / 2;
                double across = positive ? row.Body / 2 - radial : -row.Body / 2;
                bool solder = level == "solder";
                c.Add(id, solder ? "solder" : "lead_frame", x ? across : along, x ? along : across, z,
                    x ? radial : span, x ? span : radial, height, material, solder ? "solder" : "lead-frame", derived: !discrete);
            }

            if (discrete)
            {
                for (int i = 0; i < row.Count; i++)
                    foreach (bool positive in (ReadOnlySpan<bool>)[false, true])
                    {
                        Add("solder", positive, length, 0, standoff, "solder-sn63", i);
                        Add("lead-lower", positive, length, standoff, exposed, "leadframe-c194", i);
                        Add("lead-upper", positive, upperLength, standoff + exposed, thickness - exposed, "leadframe-c194", i);
                    }
                continue;
            }

            // 等效块的横向跨度就是整排引脚的外缘距离。
            double fraction = row.Count * width / row.Extent;
            string lead = $"qfn-lead-{row.RadialAxis}", solder = $"qfn-solder-{row.RadialAxis}";
            c.Derived(MaterialMixer.Mix(lead, c.Component("group-lead-frame", "leadframe-c194"),
                c.Component("group-encapsulant", "eme-7730lf"), fraction, row.RadialAxis + "z"));
            c.Derived(MaterialMixer.Mix(solder, c.Component("group-solder", "solder-sn63"),
                c.M("static-air"), fraction, row.RadialAxis + "z"));
            void Pair(string level, double radial, double z, double height, string material)
            {
                Add(level, false, radial, z, height, material);
                Add(level, true, radial, z, height, material);
            }
            Pair("lead-lower", length, standoff, exposed, lead);
            Pair("lead-upper", upperLength, standoff + exposed, thickness - exposed, lead);
            Pair("solder", length, 0, standoff, solder);
        }
    }

    static void BondWires(BuildContext c, QfnLeadLayout[] rows, double dieTop, double leadTop)
    {
        double d = c.N("bond_wire.diameter");
        int steps = c.I("bond_wire.steps");
        var wire = c.Component("group-bond-wires", "gold");
        var matrix = c.Component("group-encapsulant", "eme-7730lf");
        foreach (var row in rows.Reverse())
        {
            string axis = row.RadialAxis;
            int count = row.Count;
            double die = row.Die, dt = row.TransverseDie, extent = row.Extent, end = row.End, span = row.WireSpan;
            void Pair(string id, double start, double radial, double transverse, double z, double height, string mat)
            {
                foreach (int sign in new[] { -1, 1 })
                {
                    double p = sign == 1 ? start : -start - radial;
                    c.Add($"{id}-{sign}", "bond_wire", axis == "x" ? p : -transverse / 2, axis == "x" ? -transverse / 2 : p, z, axis == "x" ? radial : transverse, axis == "x" ? transverse : radial, height, mat, "bond-wires", derived: true);
                }
            }

            for (int i = 0; i < steps; i++)
            {
                double transverse = steps == 1 ? extent : dt + i * (extent - dt) / (steps - 1);
                string id = $"qfn-bondwire-{axis}" + (i < steps - 1 ? $"-{i}" : "");
                double fraction = count * Math.PI * d * c.N("bond_wire.length_" + axis) / (4 * span * transverse);
                c.Derived(MaterialMixer.Mix(id, wire, matrix, fraction, axis + "z"));
                Pair(id, die / 2 + i * span / steps, span / steps, transverse, dieTop - d, d, id);
            }

            if (dieTop > leadTop)
                Pair($"qfn-bondwire-{axis}-v", end, d, extent, leadTop, dieTop - leadTop, $"qfn-bondwire-{axis}");
        }
    }

    static void ThermalVias(BuildContext c)
    {
        if (!c.B("vias.enabled"))
            return;
        var matrix = c.M("static-air") with
        {
            Conductivity = new(0.32, 0.32, 0.32),
            Density = 1200,
            SpecificHeat = 880
        };
        double height = c.N("vias.length");
        Vias.Build(c, c.M("copper"), matrix, "qfn-via", -height, height);
    }
}
