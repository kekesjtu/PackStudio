namespace PackStudio.Core;

internal static class LeadframeInputRules
{
    public static void OuterLead(InputChecks c, string dimension)
    {
        string package = "package." + dimension, body = "body." + dimension;
        c.Check(OuterLeadGeometry.HorizontalLength(c.N(package), c.N(body), c.N("leads.foot_length"), c.N("leads.thickness")) <= 1e-10,
            "input.leadframe.outer", "外引脚水平段必须有正长度。", package, body, "leads.foot_length", "leads.thickness");
    }

    public static void Validate(InputChecks c, string flagThickness, string gapX, string gapY)
    {
        c.DieSupport("flag");
        c.Fits("body.width", "package.width");
        c.Fits("body.length", "package.length");
        foreach (string dimension in new[] { "length", "width" })
        { c.Fits("flag." + dimension, "body." + dimension); c.Fits("die." + dimension, "body." + dimension); }
        double flagHeight = c.N(flagThickness);
        double bottom = c.N("leads.height") - c.N("flag.downset");
        c.Check(bottom < -1e-10, "input.leadframe.downset", "承载台下沉量不能超过引脚高度。", "flag.downset", "leads.height");
        c.Check(c.N("leads.height") + c.N("leads.thickness") > c.N("body.thickness") + 1e-10,
            "input.leadframe.height", "引线框顶面不能高于塑封体顶面。", "leads.height", "leads.thickness", "body.thickness");
        c.Check(bottom + flagHeight + c.N("die.attach") + c.N("die.thickness") > c.N("body.thickness") + 1e-10,
            "input.leadframe.stack", "芯片堆叠必须位于塑封内。", "leads.height", "flag.downset", flagThickness, "die.attach", "die.thickness", "body.thickness");
        if (c.B("thermal_land.enabled"))
        {
            c.Check(c.N("package.standoff") <= 0, "input.thermal_land", "散热焊盘焊料需要正的离地高度。", "package.standoff");
            c.Check(bottom > 1e-10, "input.thermal_land.contact", "承载台下沉量须等于引脚高度，才能贴合散热焊料。",
                "flag.downset", "leads.height", "thermal_land.enabled");
        }
        c.Check(c.N("leads.width") > c.N("leads.pitch"), "input.leadframe.pitch", "引脚宽度不能大于节距。", "leads.width", "leads.pitch");
        foreach (var (dimension, axis) in new[] { ("length", "x"), ("width", "y") })
        {
            string gap = axis == "x" ? gapX : gapY;
            c.Check(c.N("flag." + dimension) + 2 * c.N(gap) <= c.N("die." + dimension),
                "input.wire.endpoint", "键合线端点必须位于芯片外。", "flag." + dimension, gap, "die." + dimension);
            c.Check(c.N("body." + dimension) - c.N("flag." + dimension) - 2 * c.N(gap) <= 0,
                "input.leadframe.gap", "引脚内端必须位于塑封体内。", "body." + dimension, "flag." + dimension, gap);
        }
    }

    public static void Span(InputChecks c, string count, string body, double pins)
    {
        double span = (pins - 1) * c.N("leads.pitch") + c.N("leads.width");
        c.Check(span > c.N(body) + 1e-10, "input.leadframe.span", "单排引脚跨度不能超过塑封体尺寸。",
            count, "leads.pitch", "leads.width", body);
    }
}
