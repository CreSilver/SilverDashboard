using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using SilverDashboard.Models;

namespace SilverDashboard.Views;

/// @brief Renders XY scatter, bar, and pie charts for notebook graph blocks.
public sealed class NotebookGraphCanvas : Control
{
    private static readonly Color[] SlicePalette =
    [
        Color.Parse("#2563EB"),
        Color.Parse("#059669"),
        Color.Parse("#D97706"),
        Color.Parse("#DC2626"),
        Color.Parse("#7C3AED"),
        Color.Parse("#0891B2"),
        Color.Parse("#DB2777"),
        Color.Parse("#65A30D")
    ];

    public NotebookGraphType GraphType { get; set; } = NotebookGraphType.Bar;
    public double MinValue { get; set; }
    public IReadOnlyList<NotebookGraphPoint> Points { get; set; } = Array.Empty<NotebookGraphPoint>();
    public IBrush AccentBrush { get; set; } = Brushes.RoyalBlue;

    /// @brief Renders the configured graph type using Avalonia drawing primitives.
    /// @param context Drawing context supplied by Avalonia.
    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (Bounds.Width < 40 || Bounds.Height < 40 || Points.Count == 0)
            return;

        var primaryBrush = GetThemeBrush("TextPrimaryBrush", Brushes.White);
        var secondaryBrush = GetThemeBrush("TextSecondaryBrush", Brushes.Gray);
        var gridBrush = GetThemeBrush("BorderSubtleBrush", new SolidColorBrush(Color.FromArgb(45, 160, 160, 160)));

        switch (GraphType)
        {
            case NotebookGraphType.Scatter:
                RenderScatter(context, primaryBrush, secondaryBrush, gridBrush);
                break;
            case NotebookGraphType.Pie:
                RenderPie(context, primaryBrush, secondaryBrush);
                break;
            default:
                RenderBar(context, primaryBrush, secondaryBrush, gridBrush);
                break;
        }
    }

    /// @brief Renders a vertical bar chart starting from MinValue.
    private void RenderBar(DrawingContext context, IBrush primary, IBrush secondary, IBrush gridBrush)
    {
        const double leftPad = 48;
        const double rightPad = 16;
        const double topPad = 18;
        const double bottomPad = 30;

        var plotWidth = Bounds.Width - leftPad - rightPad;
        var plotHeight = Bounds.Height - topPad - bottomPad;
        if (plotWidth <= 10 || plotHeight <= 10)
            return;

        var minVal = MinValue;
        var maxVal = Points.Max(p => p.Y);
        if (maxVal <= minVal)
            maxVal = minVal + 1;

        var range = maxVal - minVal;
        var gridPen = new Pen(gridBrush, 1);
        var axisPen = new Pen(secondary, 1.2);
        var typeface = Typeface.Default;

        // Horizontal grid lines and Y-axis ticks
        const int tickCount = 4;
        for (var i = 0; i <= tickCount; i++)
        {
            var ratio = i / (double)tickCount;
            var y = topPad + plotHeight - (ratio * plotHeight);
            var value = minVal + (ratio * range);
            context.DrawLine(i == 0 ? axisPen : gridPen, new Point(leftPad, y), new Point(leftPad + plotWidth, y));

            var tickText = CreateText(FormatNumber(value), 11, secondary, typeface);
            context.DrawText(tickText, new Point(Math.Max(0, leftPad - tickText.Width - 6), y - (tickText.Height / 2)));
        }

        context.DrawLine(axisPen, new Point(leftPad, topPad), new Point(leftPad, topPad + plotHeight));

        var slotWidth = plotWidth / Points.Count;
        var barWidth = Math.Clamp(slotWidth * 0.62, 6, 56);

        for (var i = 0; i < Points.Count; i++)
        {
            var point = Points[i];
            var clampedVal = Math.Clamp(point.Y, minVal, maxVal);
            var barHeight = ((clampedVal - minVal) / range) * plotHeight;
            var x = leftPad + (i * slotWidth) + ((slotWidth - barWidth) / 2);
            var y = topPad + plotHeight - barHeight;

            var color = GetSeriesColor(i);
            var brush = new SolidColorBrush(color);
            var rect = new Rect(x, y, barWidth, Math.Max(0, barHeight));
            context.DrawRectangle(brush, null, rect, 4, 4);

            var valueLabel = CreateText(FormatNumber(point.Y), 10, primary, typeface);
            context.DrawText(valueLabel, new Point(x + (barWidth - valueLabel.Width) / 2, Math.Max(0, y - valueLabel.Height - 2)));

            var labelText = string.IsNullOrWhiteSpace(point.Label) ? (i + 1).ToString() : point.Label;
            var xLabel = CreateText(labelText, 11, secondary, typeface);
            context.DrawText(xLabel, new Point(x + (barWidth - xLabel.Width) / 2, topPad + plotHeight + 6));
        }
    }

    /// @brief Renders an XY scatter plot with Y-axis starting at MinValue.
    private void RenderScatter(DrawingContext context, IBrush primary, IBrush secondary, IBrush gridBrush)
    {
        const double leftPad = 48;
        const double rightPad = 20;
        const double topPad = 18;
        const double bottomPad = 30;

        var plotWidth = Bounds.Width - leftPad - rightPad;
        var plotHeight = Bounds.Height - topPad - bottomPad;
        if (plotWidth <= 10 || plotHeight <= 10)
            return;

        var minX = Points.Min(p => p.X);
        var maxX = Points.Max(p => p.X);
        if (maxX <= minX)
        {
            minX -= 1;
            maxX += 1;
        }
        var xRange = maxX - minX;

        var minY = MinValue;
        var maxY = Points.Max(p => p.Y);
        if (maxY <= minY)
            maxY = minY + 1;
        var yRange = maxY - minY;

        var gridPen = new Pen(gridBrush, 1);
        var axisPen = new Pen(secondary, 1.2);
        var typeface = Typeface.Default;

        const int tickCount = 4;
        for (var i = 0; i <= tickCount; i++)
        {
            var ratio = i / (double)tickCount;

            var y = topPad + plotHeight - (ratio * plotHeight);
            var yVal = minY + (ratio * yRange);
            context.DrawLine(i == 0 ? axisPen : gridPen, new Point(leftPad, y), new Point(leftPad + plotWidth, y));
            var yText = CreateText(FormatNumber(yVal), 11, secondary, typeface);
            context.DrawText(yText, new Point(Math.Max(0, leftPad - yText.Width - 6), y - (yText.Height / 2)));

            var x = leftPad + (ratio * plotWidth);
            var xVal = minX + (ratio * xRange);
            context.DrawLine(i == 0 ? axisPen : gridPen, new Point(x, topPad), new Point(x, topPad + plotHeight));
            var xText = CreateText(FormatNumber(xVal), 11, secondary, typeface);
            context.DrawText(xText, new Point(x - (xText.Width / 2), topPad + plotHeight + 6));
        }

        var screenPoints = Points
            .OrderBy(p => p.X)
            .Select(point =>
            {
                var normX = (point.X - minX) / xRange;
                var normY = (Math.Clamp(point.Y, minY, maxY) - minY) / yRange;
                var px = leftPad + (normX * plotWidth);
                var py = topPad + plotHeight - (normY * plotHeight);
                return (Point: point, Position: new Point(px, py));
            })
            .ToList();

        if (screenPoints.Count > 1)
        {
            var linePen = new Pen(AccentBrush, 2.2);
            for (var i = 0; i < screenPoints.Count - 1; i++)
                context.DrawLine(linePen, screenPoints[i].Position, screenPoints[i + 1].Position);
        }

        var pointBorder = new Pen(GetThemeBrush("BgElevatedBrush", Brushes.Black), 1.5);
        foreach (var (point, position) in screenPoints)
        {
            context.DrawEllipse(AccentBrush, pointBorder, position, 5.5, 5.5);

            var coordsText = CreateText($"({FormatNumber(point.X)}, {FormatNumber(point.Y)})", 10, primary, typeface);
            var labelX = Math.Min(position.X + 8, Math.Max(leftPad, Bounds.Width - coordsText.Width - 4));
            var labelY = Math.Max(2, position.Y - coordsText.Height - 2);
            context.DrawText(coordsText, new Point(labelX, labelY));
        }
    }

    /// @brief Renders a proportional pie chart with a legend on the right side.
    private void RenderPie(DrawingContext context, IBrush primary, IBrush secondary)
    {
        var positivePoints = Points.Where(p => p.Y > 0).ToList();
        var total = positivePoints.Sum(p => p.Y);
        if (total <= 0)
            return;

        var diameter = Math.Min(Bounds.Height - 24, Math.Min(Bounds.Width * 0.48, 190));
        if (diameter < 40)
            return;

        var typeface = Typeface.Default;
        var legendEntries = positivePoints
            .Select((point, i) =>
            {
                var percent = (point.Y / total) * 100;
                var label = string.IsNullOrWhiteSpace(point.Label) ? $"#{i + 1}" : point.Label;
                var formatted = CreateText($"{label}: {FormatNumber(point.Y)} ({percent:0.#}%)", 12, primary, typeface);
                return (Color: GetSeriesColor(i), Text: formatted);
            })
            .ToList();

        const double gap = 28;
        const double swatchOffset = 20;
        var maxLegendWidth = legendEntries.Max(entry => entry.Text.Width) + swatchOffset;
        var groupWidth = diameter + gap + maxLegendWidth;
        var startX = Math.Max(12, (Bounds.Width - groupWidth) / 2);

        var radius = diameter / 2;
        var center = new Point(startX + radius, Bounds.Height / 2);
        var sliceStroke = new Pen(GetThemeBrush("BgElevatedBrush", Brushes.Black), 2);
        var startAngle = -Math.PI / 2;

        for (var i = 0; i < positivePoints.Count; i++)
        {
            var point = positivePoints[i];
            var fraction = point.Y / total;
            var sweep = fraction * 2 * Math.PI;
            var fill = new SolidColorBrush(legendEntries[i].Color);

            if (fraction >= 0.9999)
            {
                context.DrawEllipse(fill, sliceStroke, center, radius, radius);
            }
            else
            {
                var endAngle = startAngle + sweep;
                var startPoint = new Point(
                    center.X + (radius * Math.Cos(startAngle)),
                    center.Y + (radius * Math.Sin(startAngle)));
                var endPoint = new Point(
                    center.X + (radius * Math.Cos(endAngle)),
                    center.Y + (radius * Math.Sin(endAngle)));

                var geometry = new StreamGeometry();
                using (var builder = geometry.Open())
                {
                    builder.BeginFigure(center, isFilled: true);
                    builder.LineTo(startPoint);
                    builder.ArcTo(
                        endPoint,
                        new Size(radius, radius),
                        rotationAngle: 0,
                        isLargeArc: sweep > Math.PI,
                        sweepDirection: SweepDirection.Clockwise);
                    builder.EndFigure(isClosed: true);
                }

                context.DrawGeometry(fill, sliceStroke, geometry);
            }

            startAngle += sweep;
        }

        // Draw centered legend beside the pie
        var legendX = startX + diameter + gap;
        var rowHeight = 22.0;
        var totalLegendHeight = legendEntries.Count * rowHeight;
        var legendY = Math.Max(12, (Bounds.Height - totalLegendHeight) / 2);

        for (var i = 0; i < legendEntries.Count; i++)
        {
            var y = legendY + (i * rowHeight);
            if (y + rowHeight > Bounds.Height - 4)
                break;

            var swatchRect = new Rect(legendX, y + 4, 12, 12);
            context.DrawRectangle(new SolidColorBrush(legendEntries[i].Color), null, swatchRect, 3, 3);
            context.DrawText(legendEntries[i].Text, new Point(legendX + swatchOffset, y + 2));
        }
    }

    /// @brief Resolves a series color using the notebook accent color for the first entry.
    private Color GetSeriesColor(int index)
    {
        if (index == 0 && AccentBrush is SolidColorBrush solid)
            return solid.Color;

        return SlicePalette[index % SlicePalette.Length];
    }

    /// @brief Creates a formatted text layout object for canvas rendering.
    private static FormattedText CreateText(string text, double size, IBrush brush, Typeface typeface)
    {
        return new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            typeface,
            size,
            brush);
    }

    /// @brief Formats a numeric tick or value cleanly without unnecessary trailing zeros.
    private static string FormatNumber(double value) => value.ToString("0.##", CultureInfo.CurrentCulture);

    /// @brief Reads a themed brush resource or returns the supplied fallback.
    private IBrush GetThemeBrush(string key, IBrush fallback)
    {
        if (Application.Current?.TryGetResource(key, ActualThemeVariant, out var resource) == true &&
            resource is IBrush brush)
        {
            return brush;
        }

        return fallback;
    }
}
