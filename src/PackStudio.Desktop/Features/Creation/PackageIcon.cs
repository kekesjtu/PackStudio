using System.Windows;
using System.Windows.Media;

namespace PackStudio.Desktop;

/// <summary>封装选择和向导共用同一斜投影，前侧剖开以显示芯片与互连。</summary>
public sealed class PackageIcon : FrameworkElement
{
    public static readonly DependencyProperty ProfileProperty = DependencyProperty.Register(nameof(Profile), typeof(string),
        typeof(PackageIcon), new FrameworkPropertyMetadata("bare", FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty PaletteProperty = DependencyProperty.Register(nameof(Palette), typeof(Palette),
        typeof(PackageIcon), new FrameworkPropertyMetadata(Palettes.Default, FrameworkPropertyMetadataOptions.AffectsRender));
    public string Profile { get => (string)GetValue(ProfileProperty); set => SetValue(ProfileProperty, value); }
    public Palette Palette { get => (Palette)GetValue(PaletteProperty); set => SetValue(PaletteProperty, value); }

    static readonly Pen Edge = new(new SolidColorBrush(Color.FromRgb(44, 65, 86)), 1) { LineJoin = PenLineJoin.Round };

    protected override void OnRender(DrawingContext dc)
    {
        double scale = Math.Min(ActualWidth / 128, ActualHeight / 60);
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, (ActualWidth - 128 * scale) / 2, (ActualHeight - 60 * scale) / 2));
        var p = Palette;
        var gold = new SolidColorBrush(p.Metal);

        void Face(Brush fill, Point a, Point b, Point c, Point d)
        {
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(a, true, true);
                ctx.LineTo(b, true, false);
                ctx.LineTo(c, true, false);
                ctx.LineTo(d, true, false);
            }
            dc.DrawGeometry(fill, Edge, geometry);
        }

        void Layer(Color color, double x, double y, double width, double height, double depth = 14)
        {
            double right = x + width, rise = depth * 0.72;
            var shaded = Color.FromRgb((byte)(color.R * 0.74), (byte)(color.G * 0.77), (byte)(color.B * 0.8));
            var fill = new SolidColorBrush(color);
            Face(fill, new(x, y), new(x + depth, y - rise), new(right + depth, y - rise), new(right, y));
            Face(new SolidColorBrush(shaded), new(right, y), new(right + depth, y - rise),
                new(right + depth, y + height - rise), new(right, y + height));
            dc.DrawRectangle(fill, Edge, new(x, y, width, height));
        }

        void Wire(double x, double end, double bottom)
        {
            var path = new StreamGeometry();
            using (var ctx = path.Open())
            {
                ctx.BeginFigure(new(x, bottom - 6), false, false);
                ctx.BezierTo(new(x, bottom - 17), new(end, bottom - 17), new(end, bottom), true, false);
            }
            dc.DrawGeometry(null, new Pen(Edge.Brush, 2.8), path);
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(p.Wire), 1.5), path);
        }

        void Array(bool ceramic, bool flip, bool fine)
        {
            int count = fine ? 12 : 9;
            double radius = fine ? 3 : 4;
            var solder = new SolidColorBrush(p.Solder);
            for (int i = 0; i < count; i++)
                dc.DrawEllipse(solder, Edge, new(13 + i * 88.0 / (count - 1), 43 + radius), radius, radius);
            Layer(ceramic ? p.Ceramic : p.Substrate, 7, 33, 100, 10);
            if (!ceramic)
                foreach (int y in new[] { 35, 40 }) dc.DrawLine(new Pen(gold, 1.6), new(8, y), new(106, y));
            if (flip)
            {
                var bump = new SolidColorBrush(p.Bump);
                dc.DrawRectangle(new SolidColorBrush(p.Attach), null, new(30, 27, 54, 6));
                for (int i = 0; i < 7; i++) dc.DrawEllipse(bump, Edge, new(33 + i * 8, 30), 2.7, 2.7);
                Layer(p.Die, 30, 19, 54, 8, 11);
            }
            else
            {
                Layer(p.Mold, fine ? 7 : 17, 16, fine ? 100 : 80, 17);
                dc.DrawRectangle(new SolidColorBrush(p.Die), Edge, new(36, 27, 42, 6));
                Wire(39, fine ? 16 : 23, 33);
                Wire(75, fine ? 98 : 91, 33);
            }
        }

        void Pins(bool sop, bool leadless)
        {
            double left = sop ? 11 : 23, width = 110 - 2 * left;
            double depth = sop ? 17 : 23;
            int count = sop ? 8 : 6;
            for (int i = 0; i < count; i++)
            {
                double x = left + (i + 0.5) * width / count;
                if (!leadless) dc.DrawRectangle(gold, Edge, new(x + depth - 2, 24 - depth * 0.72, 5, 9));
            }
            Layer(p.Mold, left, 26, width, 18, depth);
            if (!sop)
                for (int i = 0; i < 4; i++)
                {
                    double offset = 3 + i * 5.2, y = 40 - offset * 0.72;
                    if (!leadless) dc.DrawRectangle(gold, Edge, new(left + offset - 13, y, 11, 3));
                    dc.DrawRectangle(gold, Edge, new(left + width + offset - 2, y, leadless ? 4 : 13, 3.4));
                }
            dc.DrawRectangle(gold, Edge, new(33, 40, 44, 4));
            dc.DrawRectangle(new SolidColorBrush(p.Die), Edge, new(38, 34, 34, 6));
            Wire(41, left + 6, 40);
            Wire(69, left + width - 6, 40);
            for (int i = 0; i < count; i++)
            {
                double x = left + (i + 0.5) * width / count;
                dc.DrawRectangle(gold, Edge, new(x - 2.5, 40, 5, leadless ? 5 : 10));
                if (!leadless) Face(gold, new(x - 2.5, 50), new(x + 2.5, 50), new(x - 2.5, 54), new(x - 7.5, 54));
            }
        }

        switch (Profile)
        {
            case "ceramic_flip_bga": Array(true, true, false); break;
            case "flip_bga": Array(false, true, false); break;
            case "wire_bga": Array(false, false, false); break;
            case "chip_array": Array(false, false, true); break;
            case "qfn": Pins(false, true); break;
            case "pqfp": Pins(false, false); break;
            case "sop": Pins(true, false); break;
            case "bare":
                Layer(p.Die, 15, 39, 62, 10, 36);
                for (int i = 0; i < 6; i++)
                    foreach (int offset in new[] { 5, 30 })
                        dc.DrawRectangle(gold, Edge, new(18 + offset + i * 10, 37 - offset * 0.72, 5, 3));
                break;
        }
        dc.Pop();
    }
}
