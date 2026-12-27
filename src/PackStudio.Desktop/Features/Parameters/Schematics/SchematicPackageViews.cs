namespace PackStudio.Desktop;

internal sealed partial class SchematicDrawing
{
    void SectionLabels()
    {
        if (Bare)
        {
            Callout("有源面", 89, BumpedDie ? 272 : 142, 198, BumpedDie ? 244 : 210);
            Callout("芯片", 336, 129, 350, 227);
        }
        else if (Flip) FlipLabels();
        else
        {
            Callout("芯片", 336, 111, 350, Bga ? 208 : 206);
            double wireX = Bga ? 441.5 : 439.5;
            double wireY = Bga ? 182 : Qfn ? 180.5 : 177.5;
            if (Field("bond_wire.diameter") == null) Callout("键合线", 490, 111, wireX, wireY);
            else DimensionCallout("bond_wire.diameter", 474, 111, wireX, wireY);
            Callout("塑封", 167, 111, 210, 179);
        }
    }

    void Package()
    {
        if (Flip && (step != "top_cover" || CoverType is not ("lid" or "plate" or "encapsulant"))) FlipDiePlan();
        switch (step)
        {
            case "overall_package" or "package_substrate":
                PackageOutline();
                break;
            case "die":
                DieDimensions();
                break;
            case "encapsulant":
                EncapsulantDimensions();
                break;
            case "die_flag_solder_mask" or "die_flag_tie_bars" or "dap":
                FlagDimensions();
                break;
            case "thermal_land" or "thermal_land_solder":
                Callout("焊料", 459, 294, Qfn ? QfnExposedPadLeft + QfnExposedPadWidth - 5 : 430, LandSolderTop + LandSolderHeight / 2);
                Callout("散热焊盘", 320, 306, 350, LandTop + 4.5);
                double x = Qfn ? 260 : 235;
                DrawDimV(LandSolderTop, LandTop, Qfn ? QfnExposedPadLeft : 265, x,
                    "焊料高度 = 塑封离板高度  A1", left: true, labelOffsetY: 49);
                Line(x, LandTop + (Qfn ? 13 : 0), x, (LandSolderTop + LandTop) / 2 + 49, Guide);
                DimV(LandTop, LandTop + 9, Qfn ? QfnExposedPadLeft + QfnExposedPadWidth : 435,
                    Qfn ? 559 : 515, "thermal_land.thickness", labelOffsetY: Qfn ? 0 : 15);
                break;
            case "bond_wires": Wires(); break;
            case "leadframe" or "lead_solder_interconnect": Leads(); break;
            case "flip_chip_bumps" or "bumped_die": Bumps(); break;
            case "top_cover": TopCover(); break;
            case "backside_spreader": Spreader(); break;
        }
    }

    void PackageOutline()
    {
        double left = Bga ? BoardLeft : Qfn || Sop ? 200 : 200 - PlanLeadOuter;
        double top = Bga ? BoardTop : Qfn ? PlanTop : PlanTop - PlanLeadOuter;
        double bottom = 2 * PlanCenterY - top;
        string prefix = Flip ? "substrate" : "package";
        DimH(left, 700 - left, Sop ? PlanBottom : bottom, PlanLengthDimensionY + (bottom > BoardBottom ? 6 : 0), prefix + ".length");
        DimV(top, bottom, Sop ? Centered(0, SopLeadCount, PlanLeadSpacing) - 5 : left, 142, prefix + ".width", left: true);
        DimV(SectionY, SectionY + 30, 550, 580, "substrate.thickness");
        if (Qfn) DimV(164, QfnLeadBottom, 515, 555, "encapsulant.thickness");
        DimV(Qfn ? QfnLeadBottom : 244, Qfn ? LandTop : 264,
            Qfn ? 515 : 523, Qfn ? 577 : 603, "package.standoff", labelOffsetY: Qfn ? 7 : 0);
    }

    void DieDimensions()
    {
        if (Bare)
        {
            DimV(210, 244, BoardRight, 564, "die.thickness");
            DimH(BoardLeft, BoardRight, BoardTop, 329, "die.length");
            DimV(BoardTop, BoardBottom, BoardRight, 560, "die.width");
            return;
        }
        double top = Flip ? FlipDieTop(SectionY) : Bga ? 197 : 195;
        DimV(top, top + 23, 415, 555, "die.thickness");
        DimV(top + 23, ChipArray ? SectionY - 4 : Bga ? SectionY : top + 28, 285, 129, "die.attach", left: true);
        DimH(285, 415, 426, 331, "die.length");
        DimV(426, 514, 415, 548, "die.width");
        if (Bga && !Flip && !ChipArray) Wires(showCount: false);
    }

    void EncapsulantDimensions()
    {
        DimV(Bga ? 163 : 164, Bga ? 230 : Qfn ? 235 : 244, Bga ? ChipArray ? 550 : 505 : 515, 579, Bga || Qfn ? "encapsulant.thickness" : "body.thickness");
        double left = Bga ? CapPlanLeft : 200, top = Bga ? CapPlanTop : PlanTop, bottom = 2 * PlanCenterY - top;
        string prefix = Bga ? "encapsulant" : "body";
        DimH(left, 700 - left, bottom, Bga || Qfn ? PlanLengthDimensionY : 605, prefix + ".length");
        DimV(top, bottom, 700 - left, 548, prefix + ".width");
        SolderMaskDimension();
    }

    void FlagDimensions()
    {
        Callout(Qfn ? "芯片承载焊盘 / DAP" : "承载台 / Die Flag", 420, 290, Qfn ? 420 : 374,
            Qfn ? QfnLeadTop + 3 : Bga ? SectionY + 1.5 : 228);
        string prefix = Qfn ? "pad" : "flag";
        DimH(265, 435, 408, 333, prefix + ".length");
        DimV(408, 532, 435, 548, prefix + ".width");
        DimensionText("flag.coverage", 350, 605, System.Windows.TextAlignment.Center);
        DimV(223, 235, 435, 594, "flag.thickness");
        DimV(217, 223, 265, 129, "flag.downset", left: true);
        if (Sop) DimensionCallout("tie_bar.width", 68, 451, 228, 470);
        else DimensionCallout("tie_bar.width", 84, 328, 229, 387);
        SolderMaskDimension();
        if (Qfn)
        {
            Callout("露出焊盘 / Exposed Pad", 115, 285, 320, QfnLeadStep + 2.5);
            DimH(QfnExposedPadLeft, QfnExposedPadLeft + QfnExposedPadWidth, 508, PlanLengthDimensionY, "pad.exposed_length");
            DimV(432, 508, QfnExposedPadLeft, 153, "pad.exposed_width", left: true);
        }
    }

    void SolderMaskDimension()
    {
        if (Field("solder_mask.thickness") == null) return;
        DimV(SectionY - 4, SectionY, ChipArray ? 285 : 150, 125, "solder_mask.thickness", left: true);
    }

    void Wires(bool showCount = true)
    {
        double left = Bga ? 235 : Sop ? 247 : 200 + PlanLeadInner, right = 700 - left;
        double top = Bga ? 395 : PlanTop + PlanLeadInner, bottom = 2 * PlanCenterY - top;
        if (showCount && Dimension(Bga ? "bond_wire.total" : "bond_wire.count") is { } count)
        {
            DashedRect(left - 6, top - 6, right - left + 12, bottom - top + 12);
            Callout(count, 305, 301, 350, top - 6, arrow: true);
        }
        string length = Bga ? "bond_wire.extent_length" : "bond_wire.length_x";
        string width = Bga ? "bond_wire.extent_width" : "bond_wire.length_y";
        DimH(left, right, bottom, PlanLengthDimensionY + (Bga ? 0 : 5), length);
        if (Bga && !ChipArray)
            DimV(top, bottom, left, 142, width, left: true);
        else
            DimV(top, bottom, right, 557, width);
    }

    void PairedCount(string label, double right, double top, double bottom)
    {
        foreach (double y in new[] { top, bottom })
        {
            Line(right, y, 547, y);
            Arrow(right, y, 1, 0);
        }
        Line(547, top, 547, bottom);
        Text(label, 558, (top + bottom) / 2 - 10);
    }

    void Leads()
    {
        if (Qfn)
        {
            DimV(QfnLeadTop, QfnLeadBottom, 185, 143, "leads.thickness", left: true);
            DimV(QfnLeadStep, QfnLeadBottom, 515, 553, "leads.exposed_thickness");
            DimH(455 + QfnLeadEtch, 515, QfnLeadBottom, 277, "leads.length");
            DimH(245 - QfnLeadEtch, 245, QfnLeadStep, 268, "leads.etch");
        }
        else
        {
            DimV(229, 264, 544, 600, "leads.height");
            DimV(217, 229, 175, 125, "leads.thickness", left: true);
            DimH(560, 583, 264, 289, "leads.foot_length");
            if (Sop)
            {
                double first = Centered(0, SopLeadCount, PlanLeadSpacing);
                DimH(first, first + PlanLeadSpacing, 350, 326, "leads.pitch");
                double pin = Centered(SopLeadCount - 2, SopLeadCount, PlanLeadSpacing);
                DimH(pin - 5, pin + 5, 350, 326, "leads.width");
                DimV(PlanTop + PlanLeadInner, 408, 305, 157, "leads.gap", left: true);
                if (Dimension("leads.total") is { } total)
                {
                    foreach (double y in new[] { 344d, 565d }) DashedRect(first - 11, y, 722 - 2 * first, 31);
                    PairedCount(total, 711 - first, 360, 580);
                }
                return;
            }
            DimH(200 + PlanLeadInner, 265, 395, 322, "leads.gap_x");
            DimV(PlanTop + PlanLeadInner, 408, 425, 552, "leads.gap_y");
        }
        double firstLead = Centered(0, 6, PlanLeadSpacing, PlanCenterY);
        double pitchStart = Qfn ? firstLead : firstLead + 2 * PlanLeadSpacing;
        double widthCenter = Centered(Qfn ? 2 : 4, 6, PlanLeadSpacing, PlanCenterY);
        double leadEdge = Qfn ? 500 : 520;
        DimV(pitchStart, pitchStart + PlanLeadSpacing, leadEdge, 552, Qfn ? "leads.pitch_y" : "leads.pitch");
        DimV(widthCenter - 5, widthCenter + 5, leadEdge, 552, "leads.width", labelOffsetY: 4);
        DimH(Centered(0, 6, PlanLeadSpacing), Centered(1, 6, PlanLeadSpacing), PlanTop, 338, "leads.pitch_x");
        double lastLead = Centered(5, 6, PlanLeadSpacing, PlanCenterY);
        BracketV(151, firstLead - 5, lastLead + 5, "leads.count_y", 460);
        BracketH(Centered(0, 6, PlanLeadSpacing) - 5, Centered(5, 6, PlanLeadSpacing) + 5, 603, "leads.count_x");
    }

    void Bumps()
    {
        if (Bare)
        {
            DimV(244, 267, BoardRight, 564, "bumps.height");
            double first = Centered(0, 8, SectionPitch);
            DimH(first - 11.5, first + 11.5, 255.5, 302, "bumps.diameter");
            DimensionCallout("bumps.total", 545, 301, 501, 262, arrow: true);
            return;
        }
        DimV(215, 230, 415, 555, "bumps.height");
        // 第三个凸点的两条延长线从下方焊球之间穿过。
        DimH(330 - FlipBumpRadius, 330 + FlipBumpRadius, 222.5, 313, "bumps.diameter");
        Line(300, PlanCenterY + 25, 300, PlanBottom + 20);
        Line(400, PlanCenterY + 25, 400, PlanBottom + 20);
        BracketH(300, 400, PlanBottom + 15, "bumps.columns");
        Line(293, PlanCenterY - 20, 148, PlanCenterY - 20, Guide);
        Line(293, PlanCenterY + 20, 148, PlanCenterY + 20, Guide);
        BracketV(153, PlanCenterY - 20, PlanCenterY + 20, "bumps.rows", 460);
        DashedRect(290, PlanCenterY - 30, 120, 60);
        DimensionCallout("bumps.total", 545, 485, 410, PlanCenterY + 18, arrow: true);
    }
}
