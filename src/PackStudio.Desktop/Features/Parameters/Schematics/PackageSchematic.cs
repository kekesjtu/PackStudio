using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using PackStudio.Core;
using Vector = System.Windows.Vector;

namespace PackStudio.Desktop;

/// <summary>尺寸示意不随实际数值变形。标注命中、缩放和平移共用绘图坐标。</summary>
public sealed class PackageSchematic : FrameworkElement
{
    sealed record Illustration(DrawingGroup Drawing, IReadOnlyList<(string Key, Rect Bounds)> Targets, bool Staggered);
    readonly Dictionary<string, Illustration> illustrations = [];
    DrawingGroup? drawing;
    IReadOnlyList<(string Key, Rect Bounds)> targets = [];
    DrawingGroup? packageScene;
    SchematicDrawing.CoverState sceneCover;
    PackageDefinition? sceneTemplate;
    Palette? scenePalette;
    string? activeKey;
    Point? press;
    Vector offset, dragStart;
    bool dragging;
    static readonly Brush Highlight = new SolidColorBrush(Color.FromArgb(48, 45, 137, 221));
    static readonly Pen HighlightEdge = new(new SolidColorBrush(Color.FromRgb(32, 107, 175)), 1.2);

    public Palette Palette { get; set; } = Palettes.Default;
    public string TemplateId { get; private set; } = "";
    public string StepKey { get; private set; } = "";
    public string DiagramKey { get; private set; } = "";
    public bool HasDiagram => drawing != null;
    public double Zoom { get; private set; } = 1;
    internal Func<string, bool>? CanLocate { get; set; }
    internal event Action<string>? ParameterRequested;

    public PackageSchematic()
    {
        ClipToBounds = true;
        Focusable = true;
    }

    public void Update(PackageDefinition template, ProjectDocument document, string step, string label, string? activeParameter = null)
    {
        if (sceneTemplate != template || StepKey != step) ZoomToFit();
        TemplateId = document.TemplateId;
        StepKey = step;
        DiagramKey = template.Steps.Single(s => s["key"].Text() == step)["diagram"].Text();
        System.Windows.Automation.AutomationProperties.SetName(this, $"{template.Info.Name} · {label}");
        activeKey = activeParameter;
        var cover = SchematicDrawing.CoverState.Read(document);
        if (sceneTemplate != template || sceneCover != cover || scenePalette != Palette)
        {
            illustrations.Clear();
            packageScene = null;
            sceneTemplate = template;
            sceneCover = cover;
            scenePalette = Palette;
        }

        bool staggered = step switch
        {
            "solder_balls" => document.Values["bga.staggered"].Flag(),
            "central_solder_balls" => document.Values["bga.center_staggered"].Flag(),
            _ => false
        };
        // 每栏只保留一张冻结尺寸图。建模对照内容由当前可见字段和选项决定，单独绘制。
        if (!illustrations.TryGetValue(step, out var frame) || frame.Staggered != staggered)
        {
            var renderer = new SchematicDrawing(template, document, step, Palette);
            DrawingGroup? scene = null;
            if (DiagramKey == "package")
                scene = renderer.HasLocalPackageScene ? renderer.CreatePackageScene() : packageScene ??= renderer.CreatePackageScene();
            frame = new(renderer.Create(DiagramKey, scene, activeParameter), renderer.Targets, staggered);
            if (DiagramKey != "modeling") illustrations[step] = frame;
        }
        drawing = frame.Drawing;
        targets = frame.Targets;
        InvalidateVisual();
    }

    double Scale => Zoom * Math.Min(ActualWidth / SchematicDrawing.Width, ActualHeight / SchematicDrawing.Height);
    Point Center => new(ActualWidth / 2, ActualHeight / 2);
    Matrix Transform
    {
        get
        {
            double scale = Scale;
            double x = (SchematicDrawing.Width * scale - ActualWidth) / 2;
            double y = (SchematicDrawing.Height * scale - ActualHeight) / 2;
            offset.X = Math.Clamp(offset.X, -Math.Max(0, x), Math.Max(0, x));
            offset.Y = Math.Clamp(offset.Y, -Math.Max(0, y), Math.Max(0, y));
            return new(scale, 0, 0, scale, offset.X - x, offset.Y - y);
        }
    }

    public void ZoomToFit() => SetZoom(1, Center);
    public void ZoomBy(double factor) => SetZoom(Zoom * factor, Center);

    void SetZoom(double value, Point anchor)
    {
        double level = Math.Clamp(value, 1, 5);
        offset = level == 1 ? default : offset + (1 - level / Zoom) * (anchor - Center - offset);
        Zoom = level;
        InvalidateVisual();
    }

    string? ParameterAt(Point point)
    {
        var matrix = Transform;
        if (!matrix.HasInverse) return null;
        matrix.Invert();
        Point local = matrix.Transform(point);
        foreach (var (key, bounds) in targets)
            if (bounds.Contains(local) && CanLocate?.Invoke(key) != false) return key;
        return null;
    }

    public bool LocateParameter(Point point)
    {
        if (ParameterRequested == null || ParameterAt(point) is not { } key) return false;
        ParameterRequested(key);
        return true;
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        SetZoom(Zoom * Math.Pow(1.2, e.Delta / 120d), e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        press = e.GetPosition(this);
        dragStart = offset;
        dragging = false;
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var point = e.GetPosition(this);
        if (press is Point origin && IsMouseCaptured && Zoom > 1)
        {
            var delta = point - origin;
            dragging |= Math.Abs(delta.X) >= SystemParameters.MinimumHorizontalDragDistance ||
                Math.Abs(delta.Y) >= SystemParameters.MinimumVerticalDragDistance;
            if (dragging)
            {
                offset = dragStart + delta;
                InvalidateVisual();
            }
        }
        Cursor = dragging ? Cursors.SizeAll : ParameterAt(point) != null ? Cursors.Hand : Zoom > 1 ? Cursors.SizeAll : null;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (press is not Point start) return;
        bool clicked = !dragging && (e.GetPosition(this) - start).Length < SystemParameters.MinimumHorizontalDragDistance;
        ReleaseMouseCapture();
        if (clicked) LocateParameter(start);
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        press = null;
        dragging = false;
        Cursor = null;
        base.OnLostMouseCapture(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.OemPlus or Key.Add: ZoomBy(1.25); break;
            case Key.OemMinus or Key.Subtract: ZoomBy(0.8); break;
            case Key.Home or Key.D0 or Key.NumPad0: ZoomToFit(); break;
            default: base.OnKeyDown(e); return;
        }
        e.Handled = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (drawing == null || Scale <= 0) return;
        dc.DrawRectangle(Brushes.White, null, new Rect(RenderSize));
        dc.PushTransform(new MatrixTransform(Transform));
        dc.DrawDrawing(drawing);
        if (activeKey != null && DiagramKey != "modeling")
            foreach (var (key, bounds) in targets)
                if (key == activeKey) dc.DrawRoundedRectangle(Highlight, HighlightEdge, bounds, 3, 3);
        dc.Pop();
    }
}
