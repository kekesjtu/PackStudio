using System.Windows;
using System.Windows.Media;

namespace PackStudio.Desktop;

internal sealed partial class SchematicDrawing
{
    // 同一行左右两图共用斜投影与示例尺寸。
    static Point Project(double x, double y, double z) => new(x - 0.54 * y, 0.23 * x + 0.36 * y - z);
    static double EqualAreaSide(double diameter) => diameter * Math.Sqrt(Math.PI) / 2;

    void Face(Brush fill, Point a, Point b, Point c, Point d, double shade = 0, double stroke = 0.9)
    {
        var face = new StreamGeometry();
        using (var path = face.Open())
        {
            path.BeginFigure(a, true, true);
            path.LineTo(b, true, false);
            path.LineTo(c, true, false);
            path.LineTo(d, true, false);
        }
        dc.DrawGeometry(fill, new Pen(Outline, stroke), face);
        if (shade > 0)
        {
            dc.PushOpacity(shade);
            dc.DrawGeometry(Outline, null, face);
            dc.Pop();
        }
    }

    void Cuboid(Brush fill, double x, double y, double z, double length, double width, double height, double stroke = 0.9)
    {
        double right = x + length, front = y + width, top = z + height;
        var a = Project(x, front, top);
        var b = Project(right, front, top);
        var c = Project(right, y, top);
        var bottom = Project(right, front, z);
        Face(fill, c, b, bottom, Project(right, y, z), 0.25, stroke);
        Face(fill, a, b, bottom, Project(x, front, z), 0.12, stroke);
        Face(fill, Project(x, y, top), a, b, c, stroke: stroke);
    }

    void PlatedHole(Point top, double diameter, double height)
    {
        double r = diameter / 2, halfDepth = r * 0.42;
        var wall = new StreamGeometry();
        using (var path = wall.Open())
        {
            path.BeginFigure(new(top.X - r, top.Y), true, true);
            path.LineTo(new(top.X - r, top.Y + height), true, false);
            path.ArcTo(new(top.X + r, top.Y + height), new(r, halfDepth), 0, false, SweepDirection.Counterclockwise, true, false);
            path.LineTo(new(top.X + r, top.Y), true, false);
        }
        dc.DrawGeometry(Metal, new Pen(Outline, 0.9), wall);
        Ellipse(Metal, top.X, top.Y, r, halfDepth);
        dc.DrawEllipse(Outline, null, top, r * 0.55, halfDepth * 0.55);
    }

    enum ArrayComponent { Bumps, Balls, Vias }

    void ModelingArray(bool model, ArrayComponent component, bool discrete = false)
    {
        var (fill, columns, rows, pitch, diameter, height) = component switch
        {
            ArrayComponent.Bumps => (Bump, 7, 4, 23.0, 13.0, 13.0),
            ArrayComponent.Balls => (Solder, 5, 3, 34.0, 20.0, 20.0),
            ArrayComponent.Vias => (Metal, 5, 3, 34.0, 20.0, 32.0),
            _ => throw new ArgumentOutOfRangeException(nameof(component))
        };
        if (model && !discrete)
        {
            double length = (columns - 1) * pitch + diameter, width = (rows - 1) * pitch + diameter;
            Cuboid(fill, -length / 2, -width / 2, -height / 2, length, width, height);
            return;
        }

        double side = EqualAreaSide(diameter);
        for (int row = 0; row < rows; row++)
            for (int col = 0; col < columns; col++)
            {
                double x = Centered(col, columns, pitch, 0), y = Centered(row, rows, pitch, 0);
                if (model) Cuboid(fill, x - side / 2, y - side / 2, -height / 2, side, side, height);
                else if (component == ArrayComponent.Vias) PlatedHole(Project(x, y, height / 2), diameter, height);
                else dc.DrawEllipse(fill, new Pen(Outline, 1), Project(x, y, 0), diameter / 2, diameter / 2);
            }
    }

    void ModelingChipVias(bool model, bool approximate)
    {
        // 精确建模保留相对焊球的偏移，近似建模按焊球对中。
        const double ball = 28, via = 13, dx = 11, dy = -6;
        double ballSide = EqualAreaSide(ball), viaSide = approximate ? ballSide : EqualAreaSide(via);
        for (int row = 0; row < 2; row++)
            for (int col = 0; col < 3; col++)
            {
                double x = Centered(col, 3, 55, 0), y = Centered(row, 2, 55, 0);
                if (!model)
                {
                    dc.DrawEllipse(Solder, new Pen(Outline, 1), Project(x, y, -11), ball / 2, ball / 2);
                    PlatedHole(Project(x + dx, y + dy, 25), via, 22);
                    continue;
                }
                Cuboid(Solder, x - ballSide / 2, y - ballSide / 2, -19, ballSide, ballSide, 22);
                Cuboid(Metal, x + (approximate ? 0 : dx) - viaSide / 2, y + (approximate ? 0 : dy) - viaSide / 2,
                    3, viaSide, viaSide, 22);
            }
    }

    void ModelingWires(bool model, bool include = true, int steps = 1)
    {
        double extent = Qfn ? 114 : 80;
        if (Bga) Cuboid(Board, -77, -42, -17, 154, 84, 7);
        else Cuboid(Metal, -73, -45, -17, 63, 90, 7);
        Cuboid(Die, -62, -40, -10, 41, 80, 29);
        Cuboid(Metal, 45, -extent / 2, -10, 16, extent, 3);
        if (!model)
        {
            for (int i = -2; i <= 2; i++)
            {
                var arch = new StreamGeometry();
                using (var wire = arch.Open())
                {
                    wire.BeginFigure(Project(-29, 17 * i, 19), false, false);
                    wire.BezierTo(Project(-17, 17 * i, 60), Project(28, extent * i / 5, 51),
                        Project(53, extent * i / 5, -7), true, false);
                }
                dc.DrawGeometry(null, new Pen(Outline, 3.4), arch);
                dc.DrawGeometry(null, new Pen(WireColor, 2), arch);
            }
            return;
        }
        if (!include) return;
        Cuboid(WireColor, 47, -extent / 2, -7, 6, extent, 20);
        double span = 74.0 / steps;
        for (int i = 0; i < steps; i++)
        {
            double width = steps == 1 ? extent : 80 + (extent - 80) * i / (steps - 1);
            Cuboid(WireColor, -21 + i * span, -width / 2, 13, span, width, 6, Math.Min(0.9, span / 4));
        }
    }

    void ModelingPins(bool grouped)
    {
        double width = grouped ? 146 : 16;
        for (int i = 0; i < (grouped ? 1 : 6); i++)
        {
            double y = -73 + i * 26;
            Cuboid(Solder, -31, y, -18, 78, width, 12);
            Cuboid(Metal, -31, y, -6, 78, width, 10);
            Cuboid(Metal, -47, y, 4, 94, width, 14);
        }
    }

    void ModelingLeadFrame(bool model)
    {
        if (model)
        {
            Cuboid(Metal, -72, -56, 10, 90, 112, 7);
            Cuboid(Metal, 11, -56, -17, 7, 112, 27);
            Cuboid(Metal, 18, -56, -17, 54, 112, 7);
            return;
        }
        for (int i = 0; i < 5; i++)
        {
            double y = -56 + i * 25;
            Cuboid(Metal, -72, y, 10, 77, 12, 7);
            Face(Metal, Project(5, y + 12, 17), Project(5, y + 12, 10),
                Project(23, y + 12, -17), Project(23, y + 12, -10), 0.12);
            Face(Metal, Project(5, y, 17), Project(5, y + 12, 17),
                Project(23, y + 12, -10), Project(23, y, -10), 0.25);
            Cuboid(Metal, 23, y, -17, 49, 12, 7);
        }
    }
}
