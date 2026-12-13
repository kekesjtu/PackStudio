namespace PackStudio.Core;

internal static class BumpInputRules
{
    public static void Validate(InputChecks c)
    {
        bool regular = c.T("bumps.array_type") == "regular";
        if (regular)
        {
            foreach (var (axis, dimension) in new[] { ("bumps.columns", "die.length"), ("bumps.rows", "die.width") })
                c.Check(c.N(axis) * c.N("bumps.diameter") > c.N(dimension) + 1e-10,
                    "input.bumps.span", "该方向的凸点直径之和不能超过芯片尺寸。", axis, "bumps.diameter", dimension);
        }
        double count = regular ? c.N("bumps.columns") * c.N("bumps.rows") : c.N("bumps.total");
        double fraction = count * Math.PI * Math.Pow(c.N("bumps.diameter"), 2) / (4 * c.N("die.length") * c.N("die.width"));
        c.Check(fraction > 1, "input.bumps.fraction", "凸点总体积比例不能超过芯片覆盖区域。",
            regular ? ["bumps.diameter", "bumps.columns", "bumps.rows", "die.length", "die.width"]
                    : ["bumps.diameter", "bumps.total", "die.length", "die.width"]);
    }
}
