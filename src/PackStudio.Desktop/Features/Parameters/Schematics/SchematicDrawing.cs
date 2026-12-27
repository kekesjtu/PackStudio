using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Newtonsoft.Json.Linq;
using PackStudio.Core;

namespace PackStudio.Desktop;

internal sealed partial class SchematicDrawing(PackageDefinition template, ProjectDocument document, string step,
    Palette palette)
{
    // The drawing uses a 700-unit wide field centered at x=350, with a 20-unit print margin.
    internal const double Width = 740, Height = 630;
    const double SectionY = 230;
    const double PlanTop = 370, PlanBottom = 570, PlanCenterY = (PlanTop + PlanBottom) / 2;
    const double PlanLengthDimensionY = 600;
    const double BoardLeft = 174, BoardTop = 360, BoardWidth = 352, BoardHeight = 220;
    const double BoardRight = BoardLeft + BoardWidth, BoardBottom = BoardTop + BoardHeight;
    const double PlanLeadSpacing = 30, PlanLeadInner = 20, PlanLeadOuter = 20;
    const double FlipBumpRadius = 7.5;
    const double LabelSize = 15;
    internal const double MarginX = 20, DrawingOffsetY = -72;
    static readonly Brush Ink = Brushes.Black, Outline = Brush(Color.FromRgb(38, 51, 64));
    static readonly Brush Muted = Brush(Color.FromRgb(73, 92, 111)), Symbol = Brush(Color.FromRgb(17, 65, 98));
    static readonly Brush Guide = Brush(Color.FromRgb(103, 119, 133)), Rule = Brush(Color.FromRgb(208, 219, 227));
    static readonly Typeface LabelFace = new("Microsoft YaHei UI");
    static readonly Typeface SymbolFace = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    readonly Brush Die = Brush(palette.Die), Substrate = Brush(palette.Substrate), Metal = Brush(palette.Metal);
    readonly Brush Mold = Brush(palette.Mold), Solder = Brush(palette.Solder), Attach = Brush(palette.Attach);
    readonly Brush Bump = Brush(palette.Bump), Ceramic = Brush(palette.Ceramic);
    readonly Brush WireColor = Brush(palette.Wire);
    readonly Brush SolderMask = Brush(palette.SolderMask);
    readonly Brush Cover = Brush(palette.Cover), Accent = Brush(palette.Accent);
    DrawingContext dc = null!;
    readonly HashSet<Brush> componentBrushes = [];
    readonly Dictionary<string, string> dimensions = [];
    internal readonly List<(string Key, Rect Bounds)> Targets = [];
    readonly Dictionary<string, JToken> stepFields = template.DisplayFields
        .Where(f => f["step"].Text() == step && !f["creation_only"].Flag())
        .ToDictionary(f => f["key"].Text());
    SchematicProfile Profile => template.Info.Schematic;
    bool Bga => Profile.Bga;
    bool Flip => Profile.Flip;
    bool Bare => Profile.Bare;
    bool Qfn => Profile.Qfn;
    bool Sop => Profile.Sop;
    bool ChipArray => Profile.ChipArray;

    bool CeramicBoard => Profile.Ceramic;
    bool HasSolderMask => Bga && !Flip;
    const int IllustratedLayers = 3;
    Brush Board => CeramicBoard ? Ceramic : Substrate;
    static double FlipDieTop(double substrateTop) => substrateTop - 2 * FlipBumpRadius - 23;
    static double Centered(int index, int count, double pitch, double center = 350) =>
        center + (index - (count - 1) / 2.0) * pitch;
    bool BumpedDie => step == "bumped_die";
    bool ThermalLand => step is "thermal_land" or "thermal_land_solder";
    double LandSolderTop => SectionY + (Qfn ? 5 : 14);
    double LandSolderHeight => Qfn ? 9 : 20;
    double LandTop => LandSolderTop + LandSolderHeight;
    bool SpreaderSection => step == "backside_spreader";
    bool QfnBottomView => Qfn && step == "dap";
    internal readonly record struct CoverState(string Type, bool Stiffener, bool Mold, bool Adhesive)
    {
        public static CoverState Read(ProjectDocument project)
        {
            var values = project.Values;
            string type = project.TemplateId is "cbga_fc" or "pbga_fc" && values["cover.type"] is JValue { Value: string cover }
                ? cover : "";
            bool mold = type == "plate" && project.TemplateId == "pbga_fc" && values["plate.underfill_mold"] is JValue { Value: "yes" };
            return new(type, type == "lid" && values["stiffener.enabled"].Flag(), mold, mold && values["plate.adhesive_enabled"].Flag());
        }
    }

    internal CoverState Top { get; } = CoverState.Read(document);
    internal bool HasLocalPackageScene => BumpedDie || ThermalLand || SpreaderSection || QfnBottomView;
    string CoverType => Top.Type;
    JToken? Field(string key) => stepFields.GetValueOrDefault(key);

    string? Dimension(string key, string? name = null)
    {
        if (Field(key) is not { } field) return null;
        string symbol = TemplateSymbols.Resolve(field, document.Values);
        string label = (name ?? field["label"].Text()) + (symbol.Length == 0 ? "" : "  " + symbol);
        dimensions[label] = key;
        return label;
    }

    internal DrawingGroup CreatePackageScene()
    {
        componentBrushes.Clear();
        var scene = new DrawingGroup();
        using (dc = scene.Open())
        {
            PackageSection();
            Plan();
            if (!BumpedDie && !ThermalLand) Axes(48, 577);
            PackageLegend();
        }
        scene.Freeze();
        return scene;
    }

    internal DrawingGroup Create(string diagram, DrawingGroup? scene, string? activeModelingKey)
    {
        componentBrushes.Clear();
        var group = new DrawingGroup();
        using (dc = group.Open())
        {
            dc.PushTransform(new TranslateTransform(MarginX, diagram == "modeling" ? 0 : DrawingOffsetY));
            if (diagram == "modeling") ModelingComparison(activeModelingKey);
            else PackageViews(diagram, scene);
            dc.Pop();
        }
        group.Freeze();
        return group;
    }

    void PackageViews(string diagram, DrawingGroup? scene)
    {
        ViewCaption("剖视图", 87);
        ViewCaption(diagram switch
        {
            "balls" => "焊球面",
            "substrate" or "chip_metal" or "chip_vias" => "局部详图",
            _ when QfnBottomView || SpreaderSection || BumpedDie || ThermalLand => "底视图",
            _ => "俯视图"
        }, 322);
        switch (diagram)
        {
            case "package": dc.DrawDrawing(scene!); Package(); break;
            case "substrate": SubstrateDetail(); break;
            case "balls": BallArray(); break;
            case "chip_vias": ChipArrayVias(); break;
            case "chip_metal": ChipArrayMetal(); break;
            case "slug": SlugDiagram(); break;
        }
        if (diagram != "slug") SectionLabels();
    }

    static SolidColorBrush Brush(Color color)
    {
        var result = new SolidColorBrush(color);
        result.Freeze();
        return result;
    }
    void Rect(Brush? fill, double x, double y, double w, double h, bool edge = true)
    {
        if (fill != null) componentBrushes.Add(fill);
        dc.DrawRectangle(fill, edge ? new Pen(Outline, 1.15) : null, new(x, y, w, h));
    }
    void Line(double x1, double y1, double x2, double y2, Brush? color = null, double thickness = 1)
    {
        if (color != null) componentBrushes.Add(color);
        dc.DrawLine(new Pen(color ?? Ink, thickness), new(x1, y1), new(x2, y2));
    }
    void Ellipse(Brush? fill, double x, double y, double rx, double ry)
    {
        if (fill != null) componentBrushes.Add(fill);
        dc.DrawEllipse(fill, new Pen(Outline, 1), new(x, y), rx, ry);
    }

    void ViewCaption(string label, double y, double x = 0)
    {
        dc.DrawLine(new Pen(Accent, 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
            new(x + 2, y + 4), new(x + 2, y + 17));
        Text(label, x + 11, y, 14.5, Muted, bold: true);
    }

    void Text(string text, double x, double y, double size = LabelSize, Brush? color = null,
        TextAlignment align = TextAlignment.Left, bool bold = false)
    {
        var formatted = FormatText(text, size, color ?? Outline, bold);
        DrawLabel(text, formatted, new(x - (align == TextAlignment.Center ? formatted.Width / 2 :
            align == TextAlignment.Right ? formatted.Width : 0), y));
    }

    void DrawLabel(string label, FormattedText text, Point at)
    {
        dc.DrawText(text, at);
        if (dimensions.TryGetValue(label, out string? key))
            Targets.Add((key, new Rect(at.X + MarginX - 4, at.Y + DrawingOffsetY - 1, text.Width + 8, text.Height + 2)));
    }
    static FormattedText FormatText(string text, double size, Brush color, bool bold = false)
    {
        var label = new FormattedText(text, CultureInfo.GetCultureInfo("zh-CN"), FlowDirection.LeftToRight,
            LabelFace, size, color, 1);
        if (bold) label.SetFontWeight(FontWeights.SemiBold);
        int split = text.LastIndexOf("  ", StringComparison.Ordinal);
        if (split >= 0)
        {
            int start = split + 2, length = text.Length - start;
            label.SetFontTypeface(SymbolFace, start, length);
            label.SetForegroundBrush(Symbol, start, length);
            label.SetFontSize(size + 0.5, start, length);
        }
        return label;
    }

    void Arrow(double x, double y, double dx, double dy, Brush? color = null, double length = 6.5)
    {
        double n = Math.Sqrt(dx * dx + dy * dy);
        dx /= n; dy /= n;
        var geometry = new StreamGeometry();
        using (var c = geometry.Open())
        {
            c.BeginFigure(new(x, y), true, true);
            double halfWidth = length * 3 / 7;
            c.LineTo(new(x + dx * length - dy * halfWidth, y + dy * length + dx * halfWidth), true, false);
            c.LineTo(new(x + dx * length + dy * halfWidth, y + dy * length - dx * halfWidth), true, false);
        }
        dc.DrawGeometry(color ?? Ink, null, geometry);
    }
    void DimH(double x1, double x2, double objectY, double y, string key, string? name = null)
    {
        if (Dimension(key, name) is { } label) DrawDimH(x1, x2, objectY, y, label);
    }
    void DrawDimH(double x1, double x2, double objectY, double y, string label)
    {
        double direction = Math.Sign(y - objectY);
        foreach (double x in new[] { x1, x2 })
            Line(x, objectY + 2 * direction, x, y + 5 * direction, Guide, 0.9);
        bool narrow = x2 - x1 < 20;
        Line(x1 - (narrow ? 13 : 0), y, x2 + (narrow ? 13 : 0), y);
        Arrow(x1, y, narrow ? -1 : 1, 0); Arrow(x2, y, narrow ? 1 : -1, 0);
        Text(label, (x1 + x2) / 2, y + (direction > 0 ? 6 : -27), align: TextAlignment.Center);
    }
    void DimV(double y1, double y2, double objectX, double x, string key, bool left = false, string? name = null,
        double labelOffsetY = 0)
    {
        if (Dimension(key, name) is { } label) DrawDimV(y1, y2, objectX, x, label, left, labelOffsetY);
    }
    void DrawDimV(double y1, double y2, double objectX, double x, string label, bool left = false, double labelOffsetY = 0)
    {
        double direction = Math.Sign(x - objectX);
        foreach (double y in new[] { y1, y2 })
            Line(objectX + 2 * direction, y, x + 5 * direction, y, Guide, 0.9);
        bool narrow = y2 - y1 < 20;
        Line(x, y1 - (narrow ? 13 : 0), x, y2 + (narrow ? 13 : 0));
        Arrow(x, y1, 0, narrow ? -1 : 1); Arrow(x, y2, 0, narrow ? 1 : -1);
        double room = (left ? x : 700 - x) - 10;
        var text = FormatText(label, LabelSize, Outline);
        if (text.Width > room)
            text = FormatText(label, Math.Max(12.5, (LabelSize - 0.2) * room / text.Width), Outline);
        double mid = (y1 + y2) / 2;
        DrawLabel(label, text, new(left ? x - 11 - text.Width : x + 11, mid - text.Height / 2 + labelOffsetY));
    }
    void Callout(string label, double x, double y, double targetX, double targetY, bool arrow = false)
    {
        var text = FormatText(label, LabelSize, Outline);
        DrawLabel(label, text, new(x, y));
        const double gap = 6;
        double right = x + text.Width, bottom = y + text.Height;
        bool side = targetY >= y - 12 && targetY <= bottom + 12 && (targetX < x || targetX > right);
        double startX = side ? (targetX < x ? x - gap : right + gap) : Math.Clamp(targetX, x + 4, right - 4);
        double startY = side ? y + text.Height / 2 : targetY < y ? y - gap : bottom + gap;
        Line(startX, startY, targetX, targetY, Ink, 1.05);
        if (arrow) Arrow(targetX, targetY, startX - targetX, startY - targetY);
        else dc.DrawEllipse(Ink, null, new(targetX, targetY), 2.4, 2.4);
    }
    void DimensionCallout(string key, double x, double y, double targetX, double targetY, bool arrow = false)
    {
        if (Dimension(key) is { } label) Callout(label, x, y, targetX, targetY, arrow);
    }

    void DetailLink(double x, double y, double radius, double detailX, double detailY, string label)
    {
        var detail = new Pen(Accent, 1.8);
        dc.DrawEllipse(null, new Pen(Brushes.White, 3), new(x, y), radius, radius);
        dc.DrawEllipse(null, detail, new(x, y), radius, radius);
        var pen = new Pen(Accent, 1.35) { DashStyle = DashStyles.Dash };
        // Turn below the ball row, never through it.
        double elbowY = Math.Max(304, (y + radius + detailY) / 2);
        dc.DrawLine(pen, new(x, y + radius), new(x, elbowY));
        dc.DrawLine(pen, new(x, elbowY), new(detailX, elbowY));
        dc.DrawLine(pen, new(detailX, elbowY), new(detailX, detailY));
        Text(label, detailX, detailY + 7, 14, Symbol, TextAlignment.Center, bold: true);
    }
    void DimensionText(string key, double x, double y, TextAlignment align = TextAlignment.Left)
    {
        if (Dimension(key) is { } label) Text(label, x, y, align: align);
    }
    void BracketH(double x1, double x2, double y, string key)
    {
        if (Dimension(key) is not { } label) return;
        Line(x1, y, x2, y);
        Line(x1, y - 5, x1, y + 5); Line(x2, y - 5, x2, y + 5);
        Text(label, (x1 + x2) / 2, y + 7, align: TextAlignment.Center);
    }
    void BracketV(double x, double y1, double y2, string key, double labelY, bool left = true)
    {
        if (Dimension(key) is not { } label) return;
        Line(x, y1, x, y2);
        Line(x - 5, y1, x + 5, y1); Line(x - 5, y2, x + 5, y2);
        Text(label, left ? x - 10 : x + 10, labelY, align: left ? TextAlignment.Right : TextAlignment.Left);
    }
    void Axes(double x, double y, string vertical = "Y")
    {
        Line(x, y, x + 34, y, Muted); Arrow(x + 34, y, -1, 0, Muted);
        Line(x, y, x, y - 32, Muted); Arrow(x, y - 32, 0, 1, Muted);
        Text("X", x + 40, y - 10, 11, Muted); Text(vertical, x - 5, y - 51, 11, Muted);
    }
    void Legend(params (Brush Color, string Label)[] entries)
    {
        entries = entries.Where(entry => componentBrushes.Contains(entry.Color)).ToArray();
        const double swatchWidth = 15, labelGap = 7, itemGap = 22;
        var labels = entries.Select(e => FormatText(e.Label, 14, Muted)).ToArray();
        double RowWidth(IEnumerable<FormattedText> row) =>
            row.Sum(label => swatchWidth + labelGap + label.Width + itemGap) - itemGap;
        int columns = RowWidth(labels) <= 655 ? entries.Length : (entries.Length + 1) / 2;
        Line(0, 644, 700, 644, Rule);
        for (int start = 0; start < entries.Length; start += columns)
        {
            var row = labels.Skip(start).Take(columns).ToArray();
            double x = 350 - RowWidth(row) / 2;
            double y = columns == entries.Length ? 661 : 650 + start / columns * 23;
            for (int i = 0; i < row.Length; i++)
            {
                dc.DrawRoundedRectangle(entries[start + i].Color, null, new(x, y + (row[i].Height - 11) / 2, swatchWidth, 11), 2, 2);
                dc.DrawText(row[i], new(x + swatchWidth + labelGap, y));
                x += swatchWidth + labelGap + row[i].Width + itemGap;
            }
        }
    }
    void Wire(double x1, double y1, double x2, double y2, double rise = 50)
    {
        componentBrushes.Add(WireColor);
        var path = new StreamGeometry();
        using (var c = path.Open())
        {
            c.BeginFigure(new(x1, y1), false, false);
            c.BezierTo(new(x1, y1 - rise), new(x2, y2 - rise), new(x2, y2), true, false);
        }
        dc.DrawGeometry(null, new Pen(WireColor, 2.5), path);
    }
}
