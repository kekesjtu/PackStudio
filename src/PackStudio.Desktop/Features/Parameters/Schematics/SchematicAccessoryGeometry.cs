namespace PackStudio.Desktop;

internal sealed partial class SchematicDrawing
{
    const double SlugSectionTop = SectionY - 112;
    const double SlugShoulderTop = SlugSectionTop + 20;
    const double SlugDrawnThickness = 24;
    const double SlugWallTop = SlugShoulderTop + SlugDrawnThickness;
    double SlugSupport => SectionY - (HasSolderMask ? 4 : 0);
    double SlugFootBottom => SlugSupport - 7;
    double SlugFootTop => SlugFootBottom - SlugDrawnThickness;
    const double SlugShoulderRight = 465;
    const double SlugRightWallLeft = SlugShoulderRight - SlugDrawnThickness;

    const double EncapsulantTop = SectionY - 100;
    const double CapLeft = 195, CapRight = 505, CapPlanLeft = 214, CapPlanTop = 386;
    const double StiffenerLeft = 172, StiffenerInnerLeft = 238;
    const double RingPlanLeft = 193, RingPlanTop = 372, CavityPlanLeft = 252, CavityPlanTop = 410;
    double CapBottom => FlipDieTop(SectionY) - 12;
    double CapTop => CapBottom - 25;

    void CoverSection()
    {
        if (CoverType is not ("lid" or "plate")) return;
        double dieTop = FlipDieTop(SectionY);
        Rect(Cover, CapLeft, CapTop, CapRight - CapLeft, CapBottom - CapTop);
        Rect(Attach, 285, CapBottom, 130, dieTop - CapBottom);
        if (Top.Mold)
        {
            // Plate mold surrounds the chip stack. The bump underfill stays inside the die footprint.
            foreach (double x in new[] { CapLeft, 415 })
            {
                Rect(Mold, x, dieTop, 285 - CapLeft, SectionY - dieTop);
                if (Top.Adhesive) Rect(Attach, x, CapBottom, 285 - CapLeft, dieTop - CapBottom);
            }
        }
        if (CoverType != "lid") return;
        const double glue = 7;
        double left = Top.Stiffener ? StiffenerLeft : CapLeft;
        double width = Top.Stiffener ? StiffenerInnerLeft - left : 22;
        foreach (double x in new[] { left, 700 - left - width })
        {
            double top = CapBottom;
            if (Top.Stiffener)
            {
                // Only the overlapping faces of the lid and the ring are bonded.
                Rect(Attach, Math.Max(x, CapLeft), CapBottom, StiffenerInnerLeft - CapLeft, glue);
                top += glue;
            }
            Rect(Top.Stiffener ? Metal : Cover, x, top, width, SectionY - glue - top);
            Rect(Attach, x, SectionY - glue, width, glue);
        }
    }

    void SlugSection()
    {
        Rect(Metal, 300, SlugSectionTop, 100, SlugDrawnThickness);
        Rect(Metal, 235, SlugShoulderTop, 65, SlugDrawnThickness);
        Rect(Metal, 400, SlugShoulderTop, SlugShoulderRight - 400, SlugDrawnThickness);
        Rect(Metal, 235, SlugWallTop, SlugDrawnThickness, SlugFootTop - SlugWallTop);
        Rect(Metal, SlugRightWallLeft, SlugWallTop, SlugDrawnThickness, SlugFootTop - SlugWallTop);
        double footWidth = 490 - SlugRightWallLeft;
        Rect(Metal, 210, SlugFootTop, footWidth, SlugDrawnThickness);
        Rect(Metal, SlugRightWallLeft, SlugFootTop, footWidth, SlugDrawnThickness);
        Rect(Attach, 210, SlugFootBottom, footWidth, SlugSupport - SlugFootBottom);
        Rect(Attach, SlugRightWallLeft, SlugFootBottom, footWidth, SlugSupport - SlugFootBottom);
    }

    void PlanAccessories()
    {
        if (Top.Stiffener)
        {
            Rect(Metal, RingPlanLeft, RingPlanTop, 700 - 2 * RingPlanLeft, 2 * (PlanCenterY - RingPlanTop));
        }
        if (CoverType is "lid" or "plate" or "encapsulant")
        {
            double width = 700 - 2 * CapPlanLeft, height = 2 * (PlanCenterY - CapPlanTop);
            Rect(CoverType == "encapsulant" ? Mold : Cover, CapPlanLeft, CapPlanTop, width, height);
            if (Top.Stiffener)
                DashedRect(CavityPlanLeft, CavityPlanTop, 700 - 2 * CavityPlanLeft, 2 * (PlanCenterY - CavityPlanTop));
            else if (CoverType == "lid")
                DashedRect(CapPlanLeft + 19, CapPlanTop + 19, width - 38, height - 38);
        }
    }
}
