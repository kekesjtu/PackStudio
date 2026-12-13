namespace PackStudio.Core;

internal static class CoverInputRules
{
    public static void Validate(InputChecks c)
    {
        if (c.T("cover.type") == "plate" && c.T("plate.underfill_mold") != "yes")
        {
            c.Fits("die.length", "plate.length");
            c.Fits("die.width", "plate.width");
        }
        if (c.T("cover.type") == "encapsulant")
        {
            c.Fits("die.length", "cover.length");
            c.Fits("die.width", "cover.width");
            double stack = c.N("bumps.height") + c.N("die.thickness");
            double height = Covers.EncapsulantHeight(c.B("cover.flush"), c.N);
            c.Check(stack > height + 1e-10, "input.encapsulant.stack", "塑封必须覆盖凸点和芯片。",
                "bumps.height", "die.thickness", "cover.thickness", "cover.flush");
        }
        if (c.T("cover.type") != "lid") return;

        bool stiff = c.B("stiffener.enabled");
        if (stiff)
        {
            c.Ring("stiffener.length", "stiffener.width", "stiffener.cavity_length", "stiffener.cavity_width");
            c.Check(c.N("die.length") > c.N("stiffener.cavity_length") || c.N("die.width") > c.N("stiffener.cavity_width"),
                "input.lid.die", "加强环开口必须容纳芯片。",
                "die.length", "die.width", "stiffener.cavity_length", "stiffener.cavity_width");
            c.Fits("die.length", "lid.length");
            c.Fits("die.width", "lid.width");
            CheckContact(c, "lid", "stiffener", c.N("stiffener.cavity_length"), c.N("stiffener.cavity_width"),
                "顶盖与加强环胶层", "stiffener.cavity_length", "stiffener.cavity_width");
            CheckContact(c, "substrate", "stiffener", c.N("stiffener.cavity_length"), c.N("stiffener.cavity_width"),
                "基板与加强环胶层", "stiffener.cavity_length", "stiffener.cavity_width");
        }
        else
        {
            double walls = 2 * c.N("lid.base_thickness"), length = c.N("lid.length"), width = c.N("lid.width");
            c.Check(walls >= length || walls >= width, "input.lid.wall", "顶盖侧壁必须保留正的内部开口。",
                "lid.base_thickness", "lid.length", "lid.width");
            c.Check(walls < length && walls < width && (c.N("die.length") + walls > length || c.N("die.width") + walls > width),
                "input.lid.die", "顶盖侧壁开口必须容纳芯片。",
                "die.length", "die.width", "lid.length", "lid.width", "lid.base_thickness");
            CheckContact(c, "substrate", "lid", length - walls, width - walls, "基板与顶盖侧壁胶层", "lid.base_thickness");
        }

        double available = c.N("bumps.height") + c.N("die.thickness") + c.N("lid.die_attach");
        double adhesives = c.N("lid.adhesive") + (stiff ? c.N("stiffener.adhesive") : 0);
        string[] heightPaths = ["bumps.height", "die.thickness", "lid.die_attach", "lid.adhesive"];
        c.Check(adhesives >= available, "input.lid.height",
            stiff ? "胶层之间必须保留正的加强环高度。" : "胶层上方必须保留正的侧壁高度。",
            stiff ? [.. heightPaths, "stiffener.adhesive"] : heightPaths);
    }

    static void CheckContact(InputChecks c, string surface, string ring, double openingX, double openingY,
        string label, params string[] openingPaths)
    {
        double x = c.N(surface + ".length"), y = c.N(surface + ".width");
        double outerX = c.N(ring + ".length"), outerY = c.N(ring + ".width");
        if (!(openingX > 0 && openingY > 0 && openingX < outerX && openingY < outerY)) return;
        string[] paths = [surface + ".length", surface + ".width", ring + ".length", ring + ".width", .. openingPaths];
        // 同心矩形在两个方向都落入开口时，接触面积为零。
        if (x <= openingX + 1e-10 && y <= openingY + 1e-10)
            c.Check(true, "input.lid.contact", label + "没有接触面积。", paths);
        else
            c.Warn(x < outerX - 1e-10 || y < outerY - 1e-10, "input.lid.partial", label + "仅部分接触。", paths);
    }
}
