using Newtonsoft.Json.Linq;

namespace PackStudio.Core;

internal static class ViaInputRules
{
    public static void Validate(InputChecks c, string? board = null)
    {
        if (!c.B("vias.enabled")) return;
        c.Check(c.N("vias.diameter") > c.N("vias.pitch"), "input.via.pitch", "通孔直径不能大于节距。", "vias.diameter", "vias.pitch");
        c.Check(c.N("vias.plating") > c.N("vias.diameter") / 2,
            "input.via.plating", "通孔镀层厚度不超过孔半径。", "vias.plating", "vias.diameter");
        if (board == null) return;
        double rows = c.N("vias.rows"), columns = c.N("vias.columns"), pitch = c.N("vias.pitch"), diameter = c.N("vias.diameter");
        bool removal = c.B("vias.removal_enabled");
        var cells = c.Values["vias.omitted_cells"] as JArray;
        if (removal && !ArrayInputRules.ValidateCells(c, "vias.omitted_cells", cells, rows, columns)) return;
        if (!double.IsFinite(rows) || !double.IsFinite(columns)) return;
        bool discrete = c.T("vias.modeling") is "discrete" or "discreteCuboids";
        double side = discrete ? SolderBalls.BlockSide(diameter) : diameter;
        var (length, width) = Vias.ArrayFootprint((int)rows, (int)columns, pitch, side);
        double limitX = c.N(board + ".length") + 1e-10, limitY = c.N(board + ".width") + 1e-10;
        // 只有整阵越界且已去孔的离散模型，才需按实际保留位置重算外缘。
        if (discrete && removal && cells is { Count: > 0 } && (length > limitX || width > limitY))
        {
            length = width = 0;
            foreach (var p in Vias.DiscretePositions((int)rows, (int)columns, pitch, Vias.Omissions(c.Values)))
            {
                length = Math.Max(length, 2 * Math.Abs(p.X) + side);
                width = Math.Max(width, 2 * Math.Abs(p.Y) + side);
            }
        }
        c.Check(length > limitX, "input.via.fit", "通孔外缘必须位于基板内。",
            "vias.columns", "vias.pitch", "vias.diameter", board + ".length");
        c.Check(width > limitY, "input.via.fit", "通孔外缘必须位于基板内。",
            "vias.rows", "vias.pitch", "vias.diameter", board + ".width");
    }
}
