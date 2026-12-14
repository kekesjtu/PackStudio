using System.Windows;
using System.Windows.Media;

namespace PackStudio.Desktop;

internal sealed partial class SchematicDrawing
{
    const double QfnLeadTop = SectionY - 7, QfnLeadStep = SectionY, QfnLeadBottom = SectionY + 5;
    const double QfnLeadEtch = 12, QfnExposedPadLeft = 300, QfnExposedPadWidth = 100;
    const double QfnViaHeight = 30;
    const double BgaBoardLeft = 150, BgaBoardWidth = 400, SectionMetalThickness = 3;

    void Section(double y, bool drawMold = true, double wireEnd = 226, bool removeCentralBalls = false, bool staggered = false)
    {
        if (Bare)
        {
            Rect(Die, BoardLeft, y - 20, BoardWidth, 34);
            double activeY = y + (BumpedDie ? 14 : -20);
            if (BumpedDie)
            {
                Rect(Attach, BoardLeft, y + 14, BoardWidth, 23);
                for (int i = 0; i < 8; i++) Ellipse(Bump, Centered(i, 8, SectionPitch), y + 25.5, 11.5, 11.5);
            }
            Line(BoardLeft, activeY, BoardRight, activeY, Accent, 3);
            return;
        }
        if (Bga)
        {
            if (!Flip && drawMold) Rect(Mold, ChipArray ? 150 : 195, y - 67, ChipArray ? 400 : 310, 67);
            Rect(Board, BgaBoardLeft, y, BgaBoardWidth, 30);
            if (!CeramicBoard)
            {
                for (int layer = 0; layer < IllustratedLayers; layer++)
                {
                    double layerTop = ChipArray && layer == 0 ? y : y + 2 + layer * 22.0 / (IllustratedLayers - 1);
                    Rect(Metal, BgaBoardLeft, layerTop, BgaBoardWidth, SectionMetalThickness, false);
                }
            }
            if (step == "thermal_vias") ViaSection(y + 5, 19);
            if (HasSolderMask)
            {
                if (ChipArray) Rect(SolderMask, 285, y - 4, 130, 4);
                else
                {
                    Rect(SolderMask, 150, y - 4, 115, 4);
                    Rect(SolderMask, 435, y - 4, 115, 4);
                }
            }
            for (int i = 0; i < 9; i++)
                if ((!removeCentralBalls || i is < 3 or > 5) && (!staggered || i % 2 == 0))
                    Ellipse(Solder, Centered(i, 9, SectionPitch), y + 41, 11, 11);
            if (Flip)
            {
                Rect(Die, 285, FlipDieTop(y), 130, 23);
                Rect(Attach, 285, y - 2 * FlipBumpRadius, 130, 2 * FlipBumpRadius);
                for (int i = 0; i < 6; i++) Ellipse(Bump, Centered(i, 6, 20), y - FlipBumpRadius, FlipBumpRadius, FlipBumpRadius);
            }
            else
            {
                if (!ChipArray) Rect(Metal, 265, y, 170, 3);
                Rect(Attach, 285, y - 10, 130, ChipArray ? 6 : 10);
                Rect(Die, 285, y - 33, 130, 23);
                Wire(291, y - 33, wireEnd, y, 44); Wire(409, y - 33, 700 - wireEnd, y, 44);
            }
        }
        else
        {
            if (drawMold) Rect(Mold, 185, y - 66, 330, Qfn ? 71 : 80);
            if (Qfn)
            {
                Rect(Metal, 265, y - 7, 170, 7);
                Rect(Metal, QfnExposedPadLeft, y, QfnExposedPadWidth, 5);
            }
            else
                Rect(Metal, 265, y - 7, 170, 12);
            Rect(Attach, 285, y - 12, 130, 5);
            Rect(Die, 285, y - 35, 130, 23);
            foreach (bool left in new[] { true, false })
            {
                double x = left ? 185 : 455;
                double leadTop = y - (Qfn ? 7 : 13);
                if (Qfn)
                {
                    Rect(Metal, x, leadTop, 60, 7);
                    Rect(Metal, x + (left ? 0 : QfnLeadEtch), y, 60 - QfnLeadEtch, 5);
                }
                else
                    Rect(Metal, x, leadTop, 60, 12);
                Wire(left ? 291 : 409, y - 35, left ? 230 : 470, leadTop, 38);
                if (Qfn)
                    Rect(Solder, x + (left ? 0 : QfnLeadEtch), y + 5, 60 - QfnLeadEtch, 9);
                else OuterLead(left, y);
            }
            if (Qfn && step == "thermal_vias")
            {
                Rect(Board, 185, LandTop, 330, QfnViaHeight);
                ViaSection(LandTop, QfnViaHeight);
            }
            if (Qfn || ThermalLand)
                Rect(Solder, Qfn ? QfnExposedPadLeft : 265, LandSolderTop, Qfn ? QfnExposedPadWidth : 170, LandSolderHeight);
            if (ThermalLand)
                Rect(Metal, Qfn ? QfnExposedPadLeft : 265, LandTop, Qfn ? QfnExposedPadWidth : 170, 9);
        }
    }

    void OuterLead(bool left, double y)
    {
        // Continuous gull-wing with the same gauge through the shoulder, bend and foot.
        double X(double x) => left ? x : 700 - x;
        var path = new StreamGeometry();
        using (var p = path.Open())
        {
            p.BeginFigure(new(X(185), y - 7), false, false);
            p.LineTo(new(X(166), y - 7), true, false);
            p.QuadraticBezierTo(new(X(156), y - 7), new(X(154), y + 3), true, false);
            p.LineTo(new(X(149), y + 23), true, false);
            p.QuadraticBezierTo(new(X(147), y + 28), new(X(140), y + 28), true, false);
            p.LineTo(new(X(117), y + 28), true, false);
        }
        dc.DrawGeometry(null, new Pen(Outline, 13), path);
        dc.DrawGeometry(null, new Pen(Metal, 11), path);
    }

    double ViaX(int index) => ChipArray ? Centered(1 + index * 2, 9, SectionPitch) + SectionPitch / 2
        : Centered(index, 4, Qfn ? 26 : 32);

    void ViaSection(double top, double height)
    {
        for (int i = 0; i < 4; i++)
        {
            double x = ViaX(i);
            Rect(Metal, x - 3, top, 6, height);
            Rect(Brushes.White, x - 1, top, 2, height, false);
        }
    }

    const int SopLeadCount = 8;
    const double SectionPitch = 41;
    void Plan()
    {
        if (Bare)
        {
            Rect(Die, BoardLeft, BoardTop, BoardWidth, BoardHeight);
            if (BumpedDie)
                for (int row = 0; row < 5; row++)
                    for (int col = 0; col < 8; col++)
                        Ellipse(Bump, Centered(col, 8, 41), Centered(row, 5, 41, PlanCenterY), 9, 9);
            return;
        }
        if (SpreaderSection)
        {
            Rect(Metal, BoardLeft, BoardTop, BoardWidth, BoardHeight);
            Rect(Board, 240, 402, 220, 136);
            Rect(Metal, 270, 422, 160, 96);
            return;
        }
        if (Bga)
        {
            Rect(Board, BoardLeft, BoardTop, BoardWidth, BoardHeight);
            if (!Flip)
            {
                if (ChipArray) Rect(Mold, BoardLeft, BoardTop, BoardWidth, BoardHeight);
                else Rect(Mold, CapPlanLeft, CapPlanTop, 700 - 2 * CapPlanLeft, 2 * (PlanCenterY - CapPlanTop));
            }
        }
        else
        {
            Rect(Mold, 200, PlanTop, 300, PlanBottom - PlanTop);
            if (!Sop) LeadPlan();
        }
        if (QfnBottomView || ThermalLand)
        {
            // The full DAP is embedded. Only the smaller, etched footprint is exposed underneath.
            if (Qfn) DashedRect(265, 408, 170, 124);
            if (Sop) SopFeet();
            if (Qfn) Rect(Metal, QfnExposedPadLeft, 432, QfnExposedPadWidth, 76);
            else Rect(Metal, 265, 408, 170, 124);
            return;
        }
        PlanAccessories();
        if (!Flip)
        {
            if (ChipArray) Rect(SolderMask, 280, 420, 140, 100);
            else Rect(Metal, 265, 408, 170, 124);
            if (Sop)
            {
                Rect(Metal, 200, 466, 65, 8);
                Rect(Metal, 435, 466, 65, 8);
            }
            else if (!Qfn && !Bga)
                foreach (var (x, y) in new[] { (200d, PlanTop), (500d, PlanTop), (200d, PlanBottom), (500d, PlanBottom) })
                    Line(x, y, x < 350 ? 265 : 435, y < PlanCenterY ? 408 : 532, Metal, 6);
            Rect(Die, 285, 426, 130, 88);
            if (Sop) SopConnections();
            else WirePlan();
        }
    }

    // Keep the cover footprint unobstructed when its dimensions are being edited.
    void FlipDiePlan()
    {
        Rect(Die, 285, 426, 130, 88);
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 6; col++)
                Ellipse(Bump, Centered(col, 6, 20), Centered(row, 3, 20, PlanCenterY), 5, 5);
    }

    void SopFeet()
    {
        for (int i = 0; i < SopLeadCount; i++)
        {
            double pin = Centered(i, SopLeadCount, PlanLeadSpacing) - 5;
            Rect(Metal, pin, PlanTop - PlanLeadOuter, 10, PlanLeadOuter);
            Rect(Metal, pin, PlanBottom, 10, PlanLeadOuter);
        }
    }

    // The two outer leads at each corner fan out to the sides of the flag.
    // Mirror one quadrant so both the copper fingers and the wires end on the same pads.
    void SopConnections()
    {
        foreach (int sx in new[] { -1, 1 })
        foreach (int sy in new[] { -1, 1 })
        {
            Point P(double x, double y) => new(350 + sx * x, PlanCenterY + sy * y);
            for (int i = 0; i < SopLeadCount / 2; i++)
            {
                double pin = (i + 0.5) * PlanLeadSpacing;
                bool straight = i < 2;
                double reach = i == 2 ? 45 : 20;
                var end = straight ? P(pin, 80) : P(103, reach);
                var wire = straight ? P((i + 0.5) * 22, 44) : P(65, i == 2 ? 31 : 14);
                var path = new StreamGeometry();
                using (var p = path.Open())
                {
                    p.BeginFigure(P(pin, 100 + PlanLeadOuter), false, false);
                    if (!straight)
                    {
                        double bend = i == 2 ? 115 : 132;
                        p.LineTo(P(pin, i == 2 ? 86 : 94), true, false);
                        p.LineTo(P(bend, i == 2 ? 73 : 82), true, false);
                        p.LineTo(P(bend, reach), true, false);
                    }
                    p.LineTo(end, true, false);
                }
                dc.DrawGeometry(null, new Pen(Outline, 11) { LineJoin = PenLineJoin.Round }, path);
                dc.DrawGeometry(null, new Pen(Metal, 9) { LineJoin = PenLineJoin.Round }, path);
                Line(wire.X, wire.Y, end.X, end.Y, WireColor, 1.8);
            }
        }
    }

    void LeadPlan()
    {
        // PQFP 底视图中，塑封遮住内引线。QFN 的焊端在底面露出。
        double outside = Qfn ? 0 : PlanLeadOuter;
        double inside = ThermalLand ? 0 : PlanLeadInner;
        double insideX = Qfn ? 30 : inside, insideY = Qfn ? 25 : inside;
        for (int i = 0; i < 6; i++)
        {
            double row = Centered(i, 6, PlanLeadSpacing, PlanCenterY) - 5;
            Rect(Metal, 200 - outside, row, insideX + outside, 10);
            Rect(Metal, 500 - insideX, row, insideX + outside, 10);
            double pin = Centered(i, 6, PlanLeadSpacing) - 5;
            Rect(Metal, pin, PlanTop - outside, 10, insideY + outside);
            Rect(Metal, pin, PlanBottom - insideY, 10, insideY + outside);
        }
    }

    void WirePlan()
    {
        for (int i = 0; i < 6; i++)
        {
            double dieY = Centered(i, 6, 12, PlanCenterY);
            double row = Centered(i, 6, Bga ? 21 : PlanLeadSpacing, PlanCenterY);
            Line(285, dieY, Bga ? 235 : 200 + PlanLeadInner, row, WireColor, 1.8);
            Line(415, dieY, Bga ? 465 : 500 - PlanLeadInner, row, WireColor, 1.8);
            double source = Centered(i, 6, 13);
            double pin = Centered(i, 6, Bga ? 24 : PlanLeadSpacing);
            Line(source, 426, pin, Bga ? 395 : PlanTop + PlanLeadInner, WireColor, 1.8);
            Line(source, 514, pin, Bga ? 545 : PlanBottom - PlanLeadInner, WireColor, 1.8);
        }
    }

    void PackageSection(bool removeCentralBalls = false, bool staggered = false)
    {
        if (CoverType == "encapsulant") Rect(Mold, 195, EncapsulantTop, 310, SectionY - EncapsulantTop);
        Section(SectionY, removeCentralBalls: removeCentralBalls, staggered: staggered);
        CoverSection();
        if (SpreaderSection)
        {
            Rect(Board, 240, SectionY + 24, 220, 6, false);
            Rect(Metal, 270, SectionY + 21, 160, 9);
        }
    }

    void PackageLegend()
    {
        if (Bare)
        {
            if (BumpedDie) Legend((Die, "芯片"), (Accent, "有源面"), (Bump, "凸点"), (Attach, "底填充"));
            else Legend((Die, "芯片"), (Accent, "有源面"));
            return;
        }
        Legend(
            (Die, "芯片"), (Board, CeramicBoard ? "陶瓷基板" : "基板"),
            (Cover, CoverType == "plate" ? "散热板" : "顶盖"), (Mold, Top.Mold ? "模塑填充" : "塑封体"),
            (Metal, Top.Stiffener ? CeramicBoard ? "加强环" : "加强环 / 金属层" :
                SpreaderSection ? "扩散片 / 走线" : Bga ? "金属层" : ThermalLand ? "焊盘 / 引脚" : "承载台 / 引脚"),
            (Attach, Flip ? CoverType is "lid" or "plate" ? "胶层 / 底填充" : "底填充" : "芯片粘接层"),
            (SolderMask, "阻焊层"), (WireColor, "键合线"), (Bump, "倒装凸点"), (Solder, Bga ? "焊球" : "焊料"));
    }
}
