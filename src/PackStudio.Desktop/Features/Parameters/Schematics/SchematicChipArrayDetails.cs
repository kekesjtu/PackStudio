using System.Windows.Media;

namespace PackStudio.Desktop;

internal sealed partial class SchematicDrawing
{
    void ChipArrayVias()
    {
        PackageSection();
        DetailLink(ViaX(2), 245, 16, 350, 307, "通孔与焊球局部俯视");
        Rect(Board, BoardLeft, BoardTop, BoardWidth, BoardHeight);
        componentBrushes.Add(Solder);
        const double dx = 18, dy = -14;
        var ballRing = new Pen(Solder, 2);
        var contrast = new Pen(Brushes.White, 3.5);
        for (int row = 0; row < 5; row++)
            for (int col = 0; col < 9; col++)
            {
                double x = FirstBallColumn + col * BallPitch, y = FirstBallRow + row * BallPitch;
                dc.DrawEllipse(null, contrast, new(x, y), 8, 8);
                dc.DrawEllipse(null, ballRing, new(x, y), 8, 8);
                Ellipse(Metal, x + dx, y + dy, 5, 5);
                Ellipse(Brushes.White, x + dx, y + dy, 2.5, 2.5);
            }
        // 同一对圆心作为两条偏移尺寸的基准。
        Line(FirstBallColumn, FirstBallRow + dy, FirstBallColumn, FirstBallRow + 4, Guide);
        Line(FirstBallColumn - 4, FirstBallRow, FirstBallColumn + dx, FirstBallRow, Guide);
        dc.DrawEllipse(Ink, null, new(FirstBallColumn, FirstBallRow), 1.7, 1.7);
        dc.DrawEllipse(Ink, null, new(FirstBallColumn + dx, FirstBallRow + dy), 1.4, 1.4);
        DimH(FirstBallColumn, FirstBallColumn + dx, FirstBallRow + dy, 336, "vias.offset_x");
        DimV(FirstBallRow + dy, FirstBallRow, FirstBallColumn + dx, 145, "vias.offset_y", left: true);
        DimensionCallout("vias.diameter", 565, 337, LastBallColumn + dx + 4, FirstBallRow + dy, arrow: true);
        DimensionCallout("vias.plating", 552, 589, LastBallColumn + dx + 3, LastBallRow + dy, arrow: true);
        Axes(48, 577);
        Legend((Solder, "焊球中心"), (Metal, "热通孔中心"), (Board, "基板"));
    }

    void ChipArrayMetal()
    {
        const double lengthFraction = 0.275, widthFraction = 0.25;
        const double planLeft = 412, planTop = 425, planSize = 152;
        double boardCenter = BgaBoardLeft + BgaBoardWidth / 2;
        double sectionOpeningLength = BgaBoardWidth * lengthFraction;
        var openingMaterial = Board;

        PackageSection();
        Rect(openingMaterial, boardCenter - sectionOpeningLength / 2, SectionY,
            sectionOpeningLength, SectionMetalThickness, false);
        DetailLink(206, 245, 19, 205, 326, "金属层局部剖面");
        // Offset the leader within the central region so it clears the solder ball on the centerline.
        DetailLink(boardCenter - 18, SectionY + SectionMetalThickness / 2, 9,
            planLeft + planSize / 2, 326, "顶层开孔俯视");
        MetalStack(125, 402);

        double openingLength = planSize * lengthFraction, openingWidth = planSize * widthFraction;
        double openingLeft = planLeft + (planSize - openingLength) / 2;
        double openingTop = planTop + (planSize - openingWidth) / 2;
        double openingRight = openingLeft + openingLength;
        Rect(Metal, planLeft, planTop, planSize, planSize);
        Rect(openingMaterial, openingLeft, openingTop, openingLength, openingWidth);
        DimH(openingLeft, openingRight, openingTop, 400, "metal.hole_length");
        DimV(openingTop, openingTop + openingWidth, openingRight, 588, "metal.hole_width");
        Legend((Board, "介电层 / 顶层开孔"), (Metal, "金属层"));
    }
}
