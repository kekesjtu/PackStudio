namespace PackStudio.Desktop;

internal sealed partial class SchematicDrawing
{
    void FlipLabels()
    {
        if (CoverType is "plate" or "lid")
        {
            if (Top.Stiffener) Callout("加强环", 163, 111, 203, 208);
            if (Top.Mold) Callout("模塑填充", 132, 108, 215, 211);
            if (Top.Adhesive) Callout("散热板粘接层", 220, 111, 250, 186);
            if (!Top.Mold && !Top.Stiffener) Callout("倒装凸点", 73, 185, 300, SectionY - FlipBumpRadius);
            if (CoverType == "lid" && !Top.Stiffener)
                Callout("顶盖", 224, 111, 242, 166);
            else
                Callout(CoverType == "lid" ? "顶盖" : "散热板", 442, 111, 461, 166);
        }
        else
        {
            Callout("倒装凸点", 87, 190, 300, SectionY - FlipBumpRadius);
            if (CoverType == "encapsulant") Callout("塑封", 182, 92, 227, 165);
        }
        Callout("芯片", 336, CoverType == "encapsulant" ? 93 : 111, 350, FlipDieTop(SectionY) + 11);
    }

    void TopCover()
    {
        if (CoverType is not ("lid" or "plate" or "encapsulant")) return;
        bool encapsulant = CoverType == "encapsulant";
        string prefix = encapsulant ? "cover" : CoverType;
        DimV(encapsulant ? EncapsulantTop : CapTop, encapsulant ? SectionY : CapBottom,
            CapRight, 557, prefix + ".thickness");
        DimH(CapPlanLeft, 700 - CapPlanLeft, CapPlanTop, Top.Stiffener ? 316 : 333, prefix + ".length");
        DimV(CapPlanTop, 2 * PlanCenterY - CapPlanTop, Top.Stiffener ? CapPlanLeft : 700 - CapPlanLeft, Top.Stiffener ? 156 : 553,
            prefix + ".width", left: Top.Stiffener);
        if (encapsulant) return;
        DimV(CapBottom, FlipDieTop(SectionY), 415, 535, prefix + ".die_attach", name: "芯片连接层厚度", labelOffsetY: 9);
        if (CoverType != "lid") return;
        if (Top.Stiffener)
        {
            DimH(RingPlanLeft, 700 - RingPlanLeft, 2 * PlanCenterY - RingPlanTop, 601, "stiffener.length");
            DimV(RingPlanTop, 2 * PlanCenterY - RingPlanTop, 700 - RingPlanLeft, 558, "stiffener.width");
            DimH(CavityPlanLeft, 700 - CavityPlanLeft, CavityPlanTop, 352, "stiffener.cavity_length");
            DimV(CavityPlanTop, 2 * PlanCenterY - CavityPlanTop, 700 - CavityPlanLeft, 405, "stiffener.cavity_width", left: true);
            DimV(CapBottom, CapBottom + 7, CapLeft, 130, "lid.adhesive", left: true, name: "顶盖胶厚");
            DimV(SectionY - 7, SectionY, 700 - StiffenerLeft, 557, "stiffener.adhesive", name: "加强环胶厚");
        }
        else
        {
            DimH(CapRight - 22, CapRight, CapTop, 130, "lid.base_thickness");
            DimV(SectionY - 7, SectionY, CapLeft, 139, "lid.adhesive", left: true, name: "顶盖胶厚", labelOffsetY: 11);
        }
    }

    void Spreader()
    {
        DimV(SectionY + 21, SectionY + 30, 430, 570, "spreader.thickness");
        DimH(270, 430, 422, 345, "spreader.length");
        DimV(422, 518, 430, 548, "spreader.width", name: "扩散片宽度");
        DimH(240, 460, 538, PlanLengthDimensionY, "spreader.hole_length");
        DimV(402, 538, 240, 165, "spreader.hole_width", left: true);
    }
}
