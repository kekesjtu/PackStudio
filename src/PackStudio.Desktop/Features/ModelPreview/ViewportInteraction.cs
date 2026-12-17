using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace PackStudio.Desktop;

public sealed partial class ModelPresenter
{
    readonly DispatcherTimer navigationIdle = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(160) };
    double currentScale;
    bool hasDenseBatches;
    Point? pointerOrigin;
    bool pointerDragged;

    void BeginNavigation()
    {
        if (!hasDenseBatches) return;
        bool started = !navigationIdle.IsEnabled;
        navigationIdle.Stop();
        navigationIdle.Start();
        if (started && currentScale > 0) UpdateDetail(currentScale);
    }

    void EndNavigation()
    {
        if (!navigationIdle.IsEnabled) return;
        navigationIdle.Stop();
        if (currentScale > 0) UpdateDetail(currentScale);
    }

    void Viewport_PointerDown(object sender, MouseButtonEventArgs e)
    {
        EndNavigation();
        pointerOrigin = e.GetPosition(Viewport.Viewport);
        pointerDragged = false;
    }

    void Viewport_PointerMove(object sender, MouseEventArgs e)
    {
        if (e.RightButton == MouseButtonState.Pressed) BeginNavigation();
        if (pointerOrigin is not Point origin || e.LeftButton != MouseButtonState.Pressed) return;
        var delta = e.GetPosition(Viewport.Viewport) - origin;
        pointerDragged |= Math.Abs(delta.X) >= SystemParameters.MinimumHorizontalDragDistance ||
            Math.Abs(delta.Y) >= SystemParameters.MinimumVerticalDragDistance;
        if (pointerDragged) BeginNavigation();
    }

    void Viewport_PointerUp(object sender, MouseButtonEventArgs e)
    {
        if (pointerOrigin is not Point origin) return;
        var point = e.GetPosition(Viewport.Viewport);
        var delta = point - origin;
        bool clicked = !pointerDragged && Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance;
        pointerOrigin = null;
        if (clicked) SelectViewportBlock(point);
        else EndNavigation();
    }
}
