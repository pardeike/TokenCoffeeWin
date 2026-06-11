using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using TokenCoffee.Core.Codex;
using TokenCoffee.Core.Quota;

namespace TokenCoffee.App;

public sealed class QuotaGraphControl(
    IReadOnlyList<QuotaSample> samples,
    QuotaProjection projection,
    RateLimitSnapshot? snapshot,
    DateTimeOffset now) : Control
{
    private AppPalette Palette => AppTheme.For(ActualThemeVariant);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property.Name == nameof(ActualThemeVariant))
        {
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var bounds = Bounds;
        if (projection.WeeklyResetDate is null || projection.WeeklyWindowStartDate is null)
        {
            DrawNoData(context, bounds);
            return;
        }

        var ceiling = Math.Max(120, Math.Ceiling(((projection.HighProjectedWeeklyUsedPercentAtReset ?? 100) + 10) / 10) * 10);
        var plot = new Rect(34, 4, Math.Max(10, bounds.Width - 38), Math.Max(10, bounds.Height - 18));
        DrawGrid(context, plot, ceiling);
        DrawActualLine(context, plot, ceiling);
        DrawProjection(context, plot, ceiling);

        var deadlineX = X(plot, projection.WeeklyResetDate.Value);
        context.DrawLine(new Pen(Palette.Red, 2), new Point(deadlineX, plot.Top), new Point(deadlineX, plot.Bottom));
    }

    private void DrawNoData(DrawingContext context, Rect bounds)
    {
        context.DrawRectangle(
            new SolidColorBrush(Color.FromArgb(50, 150, 150, 150)),
            null,
            new Rect(bounds.Size),
            8);
        DrawText(context, "No data", 12, Palette.SecondaryText, new Point(bounds.Width / 2 - 24, bounds.Height / 2 - 8));
    }

    private void DrawGrid(DrawingContext context, Rect plot, double ceiling)
    {
        foreach (var value in new[] { 0, 25, 50, 75, 100 })
        {
            var y = Y(plot, value, ceiling);
            context.DrawLine(new Pen(Palette.GraphGrid, 0.5), new Point(plot.Left, y), new Point(plot.Right, y));
            DrawText(context, value.ToString(CultureInfo.InvariantCulture), 9, Palette.SecondaryText, new Point(2, y - 7));
        }
    }

    private void DrawActualLine(DrawingContext context, Rect plot, double ceiling)
    {
        var points = samples.Select(sample => new Point(
                X(plot, sample.CapturedAt),
                Y(plot, sample.WeeklyUsedPercent, ceiling)))
            .Where(point => point.X >= plot.Left && point.X <= plot.Right)
            .ToArray();
        if (points.Length == 0 && snapshot?.Secondary is not null)
        {
            points =
            [
                new Point(X(plot, now), Y(plot, snapshot.Secondary.UsedPercent, ceiling))
            ];
        }

        DrawPolyline(context, points, Palette.Blue, 2);
        foreach (var point in points.TakeLast(Math.Min(24, points.Length)))
        {
            context.DrawEllipse(Palette.Blue, null, point, 2, 2);
        }
    }

    private void DrawProjection(DrawingContext context, Rect plot, double ceiling)
    {
        if (projection.ProjectedWeeklyUsedPercentAtReset is null)
        {
            return;
        }

        var current = projection.CurrentWeeklyUsedPercent;
        var high = projection.HighProjectedWeeklyUsedPercentAtReset ?? projection.ProjectedWeeklyUsedPercentAtReset.Value;
        var brush = high >= 100 ? Palette.Red : Palette.Orange;
        var points = new[]
        {
            new Point(X(plot, now), Y(plot, current, ceiling)),
            new Point(X(plot, projection.WeeklyResetDate!.Value), Y(plot, high, ceiling))
        };
        DrawPolyline(context, points, brush, 2.4);
        context.DrawLine(new Pen(Palette.Red, 1), new Point(plot.Left, Y(plot, 100, ceiling)), new Point(plot.Right, Y(plot, 100, ceiling)));
    }

    private void DrawPolyline(DrawingContext context, IReadOnlyList<Point> points, IBrush brush, double thickness)
    {
        if (points.Count == 0)
        {
            return;
        }

        if (points.Count == 1)
        {
            context.DrawEllipse(brush, null, points[0], 2, 2);
            return;
        }

        var geometry = new StreamGeometry();
        using (var stream = geometry.Open())
        {
            stream.BeginFigure(points[0], false);
            foreach (var point in points.Skip(1))
            {
                stream.LineTo(point, true);
            }
        }

        context.DrawGeometry(null, new Pen(brush, thickness), geometry);
    }

    private double X(Rect plot, DateTimeOffset date)
    {
        var start = projection.WeeklyWindowStartDate!.Value;
        var end = projection.WeeklyResetDate!.Value;
        var fraction = (date - start).TotalSeconds / Math.Max(1, (end - start).TotalSeconds);
        return plot.Left + Math.Clamp(fraction, 0, 1) * plot.Width;
    }

    private static double Y(Rect plot, double value, double ceiling)
    {
        var fraction = Math.Clamp(value / ceiling, 0, 1);
        return plot.Bottom - fraction * plot.Height;
    }

    private static void DrawText(DrawingContext context, string text, double size, IBrush brush, Point origin)
    {
        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Medium),
            size,
            brush);
        context.DrawText(formatted, origin);
    }
}
