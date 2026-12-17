namespace PackStudio.Core;

internal static class PbgaWbInputRules
{
    public static void Validate(InputChecks c)
    {
        SolderBallInputRules.Validate(c, "package");
        ViaInputRules.Validate(c, board: "package");
        MetalLayerInputRules.Validate(c, checkSurfaces: true);
        SlugInputRules.Validate(c, wirebond: true);
        c.DieSupport("flag");
        c.Fits("die.length", "encapsulant.length");
        c.Fits("die.width", "encapsulant.width");
        c.Fits("encapsulant.length", "package.length");
        c.Fits("encapsulant.width", "package.width");
        c.Fits("flag.length", "encapsulant.length");
        c.Fits("flag.width", "encapsulant.width");
        c.Fits("bond_wire.extent_length", "encapsulant.length");
        c.Fits("bond_wire.extent_width", "encapsulant.width");
        double stack = c.N("die.attach") + c.N("die.thickness");
        c.Check(stack > c.N("encapsulant.thickness") + 1e-10, "input.encapsulant.stack",
            "塑封厚度必须覆盖粘接层和芯片。", "encapsulant.thickness", "die.attach", "die.thickness");
        if (c.B("spreader.enabled"))
        {
            c.Fits("spreader.length", "package.length");
            c.Fits("spreader.width", "package.width");
            c.Fits("spreader.thickness", "substrate.thickness");
            c.Ring("package.length", "package.width", "spreader.hole_length", "spreader.hole_width");
        }
        WireInputRules.ValidateExtent(c);
        WireInputRules.Equivalent(c, c.N("bond_wire.total"), "bond_wire.total");
        c.Check(stack - c.N("bond_wire.diameter") <= 0,
            "input.wire.height", "键合线纵向高度必须为正。", "die.attach", "die.thickness", "bond_wire.diameter");
        foreach (var (dimension, count) in new[] { ("length", "vias.columns"), ("width", "vias.rows") })
        {
            string extent = "bond_wire.extent_" + dimension, flag = "flag." + dimension, board = "package." + dimension;
            double mask = PbgaWbGenerator.MaskOpening(c.N(extent));
            c.Check(mask >= c.N(board) - 1e-10, "input.wire.mask", "阻焊层开口必须位于封装内。", extent, board);
            if (c.N(flag) > mask + 1e-10)
                c.Check(true, "input.flag.mask", "阻焊层开口必须容纳承载台。", flag, extent);
            else
                c.Check(c.N(flag) > c.N(extent) - 2 * c.N("bond_wire.diameter") + 1e-10, "input.flag.trace",
                    "顶层铜开口必须容纳承载台。", flag, extent, "bond_wire.diameter");
            if (c.B("spreader.enabled"))
                c.Warn(Math.Abs(c.N("spreader." + dimension) - c.N("spreader.hole_" + dimension)) > 1e-10,
                    "input.spreader.opening", "背面散热片与底铜开孔尺寸不一致。", "spreader." + dimension, "spreader.hole_" + dimension);
            if (!c.B("vias.enabled") || c.HasFieldError("metal.layers")) continue;
            double span = PbgaWbGenerator.DisconnectSpan(c.N(count), c.N("vias.pitch"), c.N("vias.diameter"));
            if (span > c.N(board) + 1e-10)
                foreach (var layer in MetalLayerStack.Read(c.Values, "metal.layers", c.N("substrate.thickness"), true))
                    c.Check(layer.Row["disconnect"].Flag(), "input.via.disconnect", "通孔断开区必须位于基板内。",
                        layer.Path + ".disconnect", count, "vias.pitch", "vias.diameter", board);
        }
    }
}
