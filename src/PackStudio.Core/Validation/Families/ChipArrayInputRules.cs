namespace PackStudio.Core;

internal static class ChipArrayInputRules
{
    public static void Validate(InputChecks c)
    {
        bool ballPositionsValid = SolderBallInputRules.Validate(c, "package");
        c.Check(c.T("bga.representation") != "discrete", "input.bga.representation", "当前封装不支持所选焊球建模方式。", "bga.representation");
        if (c.B("vias.enabled") && c.T("vias.modeling") == "approximate")
            c.Check(c.N("vias.diameter") > c.N("bga.diameter"), "input.chip_array.via", "近似通孔直径不能大于焊球直径。", "vias.diameter", "bga.diameter", "vias.modeling");
        if (ballPositionsValid && c.B("vias.enabled")) ValidateViaBounds(c);
        ValidateTraceHole(c);
        MetalLayerInputRules.Validate(c, checkSurfaces: true);
        c.Fits("die.length", "package.length");
        c.Fits("die.width", "package.width");
        double top = c.N("solder_mask.thickness") + Math.Max(c.N("die.thickness"), c.N("die.attach"));
        c.Check(top > c.N("encapsulant.thickness") + 1e-10, "input.encapsulant.stack",
            "塑封厚度必须覆盖阻焊层上方的芯片和粘接层。", "encapsulant.thickness", "solder_mask.thickness", "die.thickness", "die.attach");
        if (c.B("bond_wire.include"))
        {
            c.Fits("bond_wire.extent_length", "package.length");
            c.Fits("bond_wire.extent_width", "package.width");
            WireInputRules.ValidateExtent(c, accountForDiameter: true);
            if (!c.B("bond_wire.auto_count"))
                WireInputRules.Equivalent(c, c.N("bond_wire.total"), "bond_wire.total");
            else if (ballPositionsValid)
            {
                int count = SolderBalls.Count(c.Values);
                WireInputRules.Equivalent(c, count, "bond_wire.auto_count");
                CheckAutomaticCount(c, count);
            }
        }
    }

    // PACK 的自动线数按主阵列计算。交错和中央阵列只影响实际球位，保留原生计数。
    static void CheckAutomaticCount(InputChecks c, int count)
    {
        bool central = c.B("bga.center_solder_enabled");
        if (c.B("bga.ball_map_enabled") || !central && !c.B("bga.staggered")) return;
        long balls = SolderBalls.MainPositions(c.Values).Count();
        if (central)
        {
            double rows = c.N("bga.center_solder_rows"), columns = c.N("bga.center_solder_columns");
            if (!(rows > 0 && columns > 0) || c.Invalid("bga.center_staggered")) return;
            long cells = (long)rows * (long)columns;
            balls += c.B("bga.center_staggered") ? (cells + 1) / 2 : cells;
        }
        c.Warn(count != balls, "input.wire.auto_count",
            $"自动线数为 {count}，实际焊球为 {balls} 个。如需一致，请手动填写线数。",
            "bond_wire.auto_count", central ? "bga.center_solder_enabled" : "bga.staggered");
    }

    static void ValidateViaBounds(InputChecks c)
    {
        if (c.Invalid("vias.modeling")) return;
        bool approximate = c.T("vias.modeling") == "approximate";
        string diameter = approximate ? "bga.diameter" : "vias.diameter";
        double length = 0, width = 0;
        foreach (var p in Vias.ChipArrayPlacements(c.Values, approximate, c.N))
        {
            length = Math.Max(length, 2 * Math.Abs(p.X) + p.Side);
            width = Math.Max(width, 2 * Math.Abs(p.Y) + p.Side);
        }
        foreach (var (extent, axis, dimension) in new[] { (length, "x", "length"), (width, "y", "width") })
        {
            string board = "package." + dimension;
            c.Check(extent > c.N(board) + 1e-10, "input.via.fit", "通孔外缘必须位于基板内。",
                approximate ? [board, diameter] : [board, diameter, "vias.offset_" + axis]);
        }
    }

    static void ValidateTraceHole(InputChecks c)
    {
        double holeLength = c.N("metal.hole_length"), holeWidth = c.N("metal.hole_width");
        c.Check(double.IsFinite(holeLength) != double.IsFinite(holeWidth), "input.metal.hole_pair",
            "顶层开孔长宽必须成对填写。", "metal.hole_length", "metal.hole_width");
        foreach (string dimension in new[] { "length", "width" })
        {
            string hole = "metal.hole_" + dimension;
            c.Check(c.N(hole) <= 0, "input.metal.hole_size", "开孔尺寸必须为正。", hole);
            c.Fits(hole, "package." + dimension);
        }
    }
}
