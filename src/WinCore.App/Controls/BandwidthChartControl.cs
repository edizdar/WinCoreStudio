using System.Globalization;
using System.Windows;
using System.Windows.Media;
using WinCore.Network.Models;
using WinCore.Shared;

namespace WinCore.App.Controls;

public sealed class BandwidthChartControl : FrameworkElement
{
    private IReadOnlyList<BandwidthSample> _samples = [];

    public void UpdateSamples(IReadOnlyList<BandwidthSample> samples)
    {
        _samples = samples;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 40 || h < 40) return;

        double padLeft = 72;
        double padRight = 12;
        double padTop = 10;
        double padBottom = 14;
        double plotW = Math.Max(10, w - padLeft - padRight);
        double plotH = Math.Max(10, h - padTop - padBottom);

        double maxBps = 1024.0;
        foreach (var s in _samples)
        {
            if (s.DownloadBps > maxBps) maxBps = s.DownloadBps;
            if (s.UploadBps > maxBps) maxBps = s.UploadBps;
        }
        maxBps *= 1.15;

        var gridBrush = TryFindResource("DividerBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(30, 41, 59));
        var labelBrush = TryFindResource("TextMutedBrush") as Brush ?? Brushes.Gray;
        var gridPen = new Pen(gridBrush, 1);
        var typeface = new Typeface("Segoe UI");
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        for (int i = 0; i <= 3; i++)
        {
            double frac = i / 3.0;
            double y = padTop + plotH * frac;
            dc.DrawLine(gridPen, new Point(padLeft, y), new Point(padLeft + plotW, y));

            double val = maxBps * (1.0 - frac);
            var ft = new FormattedText(
                ByteFormatter.FormatSpeed(val),
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                11,
                labelBrush,
                dpi);
            dc.DrawText(ft, new Point(4, y - ft.Height / 2));
        }

        if (_samples.Count < 2) return;

        DrawSeries(dc, _samples, s => s.DownloadBps, maxBps, padLeft, padTop, plotW, plotH,
            Color.FromRgb(6, 182, 212));
        DrawSeries(dc, _samples, s => s.UploadBps, maxBps, padLeft, padTop, plotW, plotH,
            Color.FromRgb(139, 92, 246));
    }

    private static void DrawSeries(
        DrawingContext dc,
        IReadOnlyList<BandwidthSample> samples,
        Func<BandwidthSample, double> selector,
        double maxBps,
        double padLeft, double padTop, double plotW, double plotH,
        Color color)
    {
        int n = samples.Count;
        var lineGeo = new StreamGeometry();
        var fillGeo = new StreamGeometry();
        double baseY = padTop + plotH;

        using (var lc = lineGeo.Open())
        using (var fc = fillGeo.Open())
        {
            for (int i = 0; i < n; i++)
            {
                double x = padLeft + (plotW * i / Math.Max(1, n - 1));
                double v = Math.Clamp(selector(samples[i]) / maxBps, 0, 1);
                double y = baseY - (plotH * v);
                var pt = new Point(x, y);

                if (i == 0)
                {
                    lc.BeginFigure(pt, false, false);
                    fc.BeginFigure(new Point(x, baseY), true, true);
                    fc.LineTo(pt, false, false);
                }
                else
                {
                    lc.LineTo(pt, true, true);
                    fc.LineTo(pt, false, false);
                }

                if (i == n - 1)
                {
                    fc.LineTo(new Point(x, baseY), false, false);
                }
            }
        }

        lineGeo.Freeze();
        fillGeo.Freeze();

        var fillBrush = new LinearGradientBrush(
            Color.FromArgb(65, color.R, color.G, color.B),
            Color.FromArgb(5, color.R, color.G, color.B),
            90);
        var pen = new Pen(new SolidColorBrush(color), 2.0);
        dc.DrawGeometry(fillBrush, null, fillGeo);
        dc.DrawGeometry(null, pen, lineGeo);
    }
}
