using System.Windows;
using System.Windows.Media;
using PackStudio.Core;

namespace PackStudio.Desktop;

internal sealed partial class SchematicDrawing
{
    const double BallPitch = 36;
    const double FirstBallRow = PlanCenterY - 2 * BallPitch, LastBallRow = PlanCenterY + 2 * BallPitch;
    const double FirstBallColumn = 350 - 4 * BallPitch, LastBallColumn = 350 + 4 * BallPitch;

    void BallArray()
    {
        bool removed = step == "solder_removal", central = step == "central_solder_balls";
        bool staggered = step == "solder_balls" && document.Values["bga.staggered"].Flag();
        PackageSection(removeCentralBalls: removed, staggered: staggered);
        Rect(Board, BoardLeft, BoardTop, BoardWidth, BoardHeight);
        for (int row = 0; row < 5; row++)
            for (int col = 0; col < 9; col++)
            {
                bool middle = row is >= 1 and <= 3 && col is >= 3 and <= 5;
                if ((!removed || !middle) && (!staggered || (row + col) % 2 == 0))
                    Ellipse(Solder, FirstBallColumn + col * BallPitch, FirstBallRow + row * BallPitch, 9.5, 9.5);
            }
        if (central)
        {
            double firstRow = PlanCenterY - BallPitch / 2, lastRow = PlanCenterY + BallPitch / 2;
            bool centerStaggered = document.Values["bga.center_staggered"].Flag();
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 2; col++)
                    if (!centerStaggered || row == col)
                        Ellipse(Metal, Centered(col, 2, BallPitch), Centered(row, 2, BallPitch, PlanCenterY), 9, 9);
            // Keep the extension lines in the gaps between the primary rows and columns.
            DimH(350 - BallPitch / 2, 350 + BallPitch / 2, firstRow - 9, 336, "bga.center_solder_columns");
            DimV(firstRow, lastRow, 350 + BallPitch / 2 + 9, 557, "bga.center_solder_rows");
        }
        if (removed)
        {
            DashedRect(350 - 1.5 * BallPitch, PlanCenterY - 1.5 * BallPitch, 3 * BallPitch, 3 * BallPitch);
            PopulatedBandDimensions();
        }
        double firstBall = Centered(0, 9, SectionPitch);
        DimV(260, 282, 700 - firstBall + 11, 573, "bga.height");
        DimH(firstBall - 11, firstBall + 11, 271, 310, "bga.diameter");
        BracketH(FirstBallColumn - 10, LastBallColumn + 10, 599, "bga.columns");
        BracketV(550, FirstBallRow - 10, LastBallRow + 10, "bga.rows", 460, left: false);
        // Pitch is the spacing of adjacent columns, including alternating rows.
        if (staggered)
            Line(350 + BallPitch, FirstBallRow - 10, 350 + BallPitch, FirstBallRow + BallPitch - 11, Guide, 0.9);
        DimH(350, 350 + BallPitch, FirstBallRow - 10, 336, "bga.pitch");
        Axes(48, 577);
        if (central) Legend((Board, CeramicBoard ? "陶瓷基板" : "基板"), (Solder, "主阵列焊球"), (Metal, "中央焊球"));
        else Legend((Board, CeramicBoard ? "陶瓷基板" : "基板"), (Solder, "BGA 焊球"));
    }

    void PopulatedBandDimensions()
    {
        const double outer = FirstBallColumn - BallPitch / 2, inner = outer + 3 * BallPitch;
        foreach (var (left, right) in new[] { (outer, inner), (700 - inner, 700 - outer) })
        {
            Line(left, FirstBallRow - 14, left, 342, Guide); Line(right, FirstBallRow - 14, right, 342, Guide);
            Line(left, 347, right, 347); Arrow(left, 347, 1, 0); Arrow(right, 347, -1, 0);
            Line((left + right) / 2, 347, (left + right) / 2, 324);
        }
        Line((outer + inner) / 2, 324, 700 - (outer + inner) / 2, 324);
        DimensionText("bga.populated_columns", 350, 299, TextAlignment.Center);
        foreach (double y in new[] { FirstBallRow, LastBallRow })
        {
            double top = y - BallPitch / 2, bottom = y + BallPitch / 2;
            Line(FirstBallColumn - 14, top, 150, top, Guide); Line(FirstBallColumn - 14, bottom, 150, bottom, Guide);
            Line(155, top, 155, bottom); Arrow(155, top, 0, 1); Arrow(155, bottom, 0, -1);
            Line(155, y, 136, y);
        }
        Line(136, FirstBallRow, 136, LastBallRow);
        DimensionText("bga.populated_rows", 126, PlanCenterY - 10, TextAlignment.Right);
    }

    void SubstrateDetail()
    {
        PackageSection();
        switch (step)
        {
            case "thermal_vias":
                ViaDetails();
                break;
            case "metal_layers":
                DetailLink(330, 245, 19, 350, 337, "金属层局部剖面");
                MetalStack(270, 391);
                Legend((Board, "介电层"), (Metal, "金属层"));
                break;
            case "upper_built_up":
                BuiltUp("upper", 230);
                break;
            case "lower_built_up":
                BuiltUp("lower", 254);
                break;

        }
    }

    void ViaDetails()
    {
        DetailLink(ViaX(2), Qfn ? LandTop + QfnViaHeight / 2 : 245, 17, 270, 337, "通孔阵列局部俯视");
        Rect(Board, 150, 384, 240, 176);
        for (int row = 0; row < 5; row++)
            for (int col = 0; col < 7; col++)
            {
                double x = Centered(col, 7, 32, 270), y = Centered(row, 5, 32, 472);
                Ellipse(Metal, x, y, 6, 6);
                Ellipse(Brushes.White, x, y, 3, 3);
            }
        DimV(472, 504, 167, 114, "vias.pitch", left: true);
        BracketH(167, 373, 580, "vias.columns");
        BracketV(135, 401, 543, "vias.rows", 400);
        Ellipse(null, 366, 408, 12, 12);
        Line(378, 408, 465, 448, Muted);
        ViaInset(523, 472, "vias");
        if (Qfn)
        {
            DimV(LandTop, LandTop + QfnViaHeight, 515, 565, "vias.length");
        }
        Axes(38, 577);
        Legend((Board, "基材"), (Metal, "通孔镀层"));
    }

    void BuiltUp(string prefix, double top)
    {
        Rect(Board, 150, top, 400, 6);
        // Keep the microvias in the die region and route both leaders between the solder balls.
        const double viaPitch = SectionPitch / 2, lastVia = 350 + 3 * viaPitch;
        for (int i = 0; i < 6; i++)
            Rect(Metal, lastVia - i * viaPitch - 2, top, 4, 6);
        DimV(top, top + 6, 550, 564, prefix + ".thickness");
        Line(lastVia, top + 3, lastVia, 292);
        Arrow(lastVia, top + 3, 0, 1);
        Line(lastVia, 292, 501, 292);
        DimensionText(prefix + ".count", 510, 282);
        DetailLink(248, top + 3, 14, 220, 337, "增层金属局部剖面");
        DetailLink(350 + viaPitch, top + 3, 13, 472, 337, "微通孔局部俯视");
        MetalStack(140, 391, lowerBuiltUp: prefix == "lower");
        ViaInset(472, 478, prefix);
        Legend((Board, "介电层"), (Metal, "金属层 / 镀层"));
    }

    void ViaInset(double x, double y, string prefix)
    {
        Rect(Board, x - 58, y - 58, 116, 116);
        Ellipse(Metal, x, y, 27, 27);
        Ellipse(Brushes.White, x, y, 17, 17);
        bool microvia = prefix is "upper" or "lower";
        DimH(x - 27, x + 27, y, y + (microvia ? 80 : -82), prefix + ".diameter");
        if (microvia)
            DimensionCallout(prefix + ".plating", x + 68, y - 10, x + 22, y, arrow: true);
        else
            DimH(x + 17, x + 27, y, y + 82, prefix + ".plating");
    }

    void MetalStack(double x, double y, bool lowerBuiltUp = false)
    {
        const double width = 160, height = 176, layerThickness = 9;
        double pitch = lowerBuiltUp ? 23 : (height - layerThickness) / (IllustratedLayers - 1);
        double firstLayerTop = y + height - layerThickness - (IllustratedLayers - 1) * pitch;
        Rect(Board, x, y, width, height);
        for (int i = 0; i < IllustratedLayers; i++)
            Rect(Metal, x, firstLayerTop + i * pitch, width, layerThickness, false);

        double measuredLayerTop = firstLayerTop + pitch;
        DrawDimV(y, measuredLayerTop, x, x - 30, "层深  zn", left: true);
        DrawDimV(measuredLayerTop, measuredLayerTop + layerThickness, x + width, x + width + 25, "层厚  tzn");
        if (lowerBuiltUp)
            Callout("基板顶面", x + width + 21, y - 10, x + width, y);
    }

    void DashedRect(double x, double y, double width, double height) =>
        dc.DrawRectangle(null, new Pen(Ink, 1) { DashStyle = DashStyles.Dash }, new(x, y, width, height));
}
