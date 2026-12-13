namespace PackStudio.Desktop;

internal sealed partial class SchematicDrawing
{
    void SlugDiagram()
    {
        SlugCrossSection();
        SlugPlan();
        Axes(48, 577);
        Legend((Mold, "塑封体"), (Metal, "散热块 / Slug"), (Board, CeramicBoard ? "陶瓷基板" : "基板"),
            (SolderMask, "阻焊层"), (Attach, "支脚粘接层"));
    }

    void SlugCrossSection()
    {
        Rect(Mold, 190, SlugSectionTop, 320, SectionY - SlugSectionTop);
        Section(SectionY, drawMold: false, wireEnd: 265);
        SlugSection();
        Callout("散热块 / Slug", 50, 176, 245, 182);
        Callout("支脚粘接层", 66, 203, 225, SlugSupport - 3.5);
        DimV(SlugSectionTop, SlugShoulderTop, 300, 167, "slug.offset", left: true);
        DimV(SlugShoulderTop, SlugWallTop, 235, 190, "slug.thickness", left: true, name: "台肩厚度", labelOffsetY: 5);
        DimV(SlugSectionTop, SlugSectionTop + SlugDrawnThickness, 400, 555, "slug.thickness", name: "顶部厚度");
        if (Dimension("slug.thickness", "侧壁厚度") is { } wallThickness)
        {
            const double wallDimensionY = 177;
            Line(SlugRightWallLeft, wallDimensionY, 555, wallDimensionY);
            Arrow(SlugRightWallLeft, wallDimensionY, 1, 0);
            Arrow(SlugShoulderRight, wallDimensionY, -1, 0);
            Text(wallThickness, 567, wallDimensionY - 9);
        }
        DimV(SlugFootTop, SlugFootBottom, 490, 539, "slug.thickness", name: "支脚厚度", labelOffsetY: -5);
        DimV(SlugFootBottom, SlugSupport, 490, 569, "slug.clearance", labelOffsetY: 10);
    }

    void SlugPlan()
    {
        const double slugLength = 202, slugWidth = 146;
        const double footLength = 22, footWidth = 15;
        double slugLeft = 350 - slugLength / 2, slugTop = PlanCenterY - slugWidth / 2;
        double slugRight = slugLeft + slugLength, slugBottom = slugTop + slugWidth;
        double outerLeft = slugLeft - footLength, outerRight = slugRight + footLength;
        double outerTop = slugTop - footWidth, outerBottom = slugBottom + footWidth;
        Rect(Board, BoardLeft, BoardTop, BoardWidth, BoardHeight);
        Rect(Mold, 209, 372, 282, 196);
        foreach (var (x, y, w, h) in new[]
        {
            (outerLeft, slugTop, footLength, slugWidth),
            (slugRight, slugTop, footLength, slugWidth),
            (slugLeft, outerTop, slugLength, footWidth),
            (slugLeft, slugBottom, slugLength, footWidth)
        })
            Rect(Metal, x, y, w, h);
        Rect(Metal, slugLeft, slugTop, slugLength, slugWidth);
        Ellipse(Metal, 350, PlanCenterY, 44, 44);
        DimH(outerLeft, outerRight, outerTop, 318, "slug.foot_length");
        DimH(306, 394, PlanCenterY, 352, "slug.diameter");
        DimV(outerTop, outerBottom, outerLeft, 145, "slug.foot_width", left: true);
        DimH(slugLeft, slugRight, slugBottom, PlanLengthDimensionY, "slug.length");
        DimV(slugTop, slugBottom, slugRight, 555, "slug.width");
    }
}
