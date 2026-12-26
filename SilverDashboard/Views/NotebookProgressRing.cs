using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SilverDashboard.Views;

/// @brief Draws a circular track and a proportional progress arc.
public sealed class NotebookProgressRing : Control
{
    private double _progress;

    public IBrush TrackBrush { get; set; } = Brushes.Gray;
    public IBrush ProgressBrush { get; set; } = Brushes.Blue;

    public double Progress
    {
        get => _progress;
        set
        {
            _progress = Math.Clamp(value, 0, 1);
            InvalidateVisual();
        }
    }

    /// @brief Renders the track and the clamped progress value.
    /// @param context Drawing context supplied by Avalonia.
    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var diameter = Math.Min(Bounds.Width, Bounds.Height);
        const double thickness = 10;
        var radius = (diameter - thickness) / 2;
        if (radius <= 0)
            return;

        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        context.DrawEllipse(TrackBrush, null, center, radius, radius);

        if (_progress <= 0)
            return;

        var pen = new Pen(ProgressBrush, thickness);
        if (_progress >= 1)
        {
            context.DrawEllipse(null, pen, center, radius, radius);
            return;
        }

        var start = new Point(center.X, center.Y - radius);
        var angle = -Math.PI / 2 + 2 * Math.PI * _progress;
        var end = new Point(
            center.X + radius * Math.Cos(angle),
            center.Y + radius * Math.Sin(angle));

        var geometry = new StreamGeometry();
        using (var builder = geometry.Open())
        {
            builder.BeginFigure(start, isFilled: false);
            builder.ArcTo(
                end,
                new Size(radius, radius),
                rotationAngle: 0,
                isLargeArc: _progress > 0.5,
                sweepDirection: SweepDirection.Clockwise);
            builder.EndFigure(isClosed: false);
        }

        context.DrawGeometry(null, pen, geometry);
    }
}
