using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace LANCommander.Launcher.Skins;

/// <summary>How far the current download is, as a ring that fills up around the percentage.</summary>
internal sealed class SkinRing : Control
{
    private const double Thickness = 5;

    private readonly IBrush _accent;
    private readonly IBrush _color;
    private readonly IPen _track;
    private readonly IPen _fill;
    private readonly IPen _light;
    private readonly Typeface _typeface;
    private readonly double _fontSize;

    private double? _progress;
    private double? _seconds;

    public SkinRing(Skin skin, SkinElement element)
    {
        _color = new SolidColorBrush(Color.Parse(element.Color));
        _accent = new SolidColorBrush(Color.Parse(element.Accent ?? element.Color));
        _track = new Pen(new SolidColorBrush(Color.Parse(element.Color), 0.18), Thickness);
        _fill = new Pen(_accent, Thickness, lineCap: PenLineCap.Round);
        _light = new Pen(new SolidColorBrush(Color.Parse(element.Color), 0.85), Thickness / 2, lineCap: PenLineCap.Round);
        _typeface = new Typeface(skin.Font ?? FontFamily.Default, weight: FontWeight.Bold);
        _fontSize = element.FontSize;

        IsHitTestVisible = false;
    }

    /// <param name="progress">From 0 to 1, or null when nothing is downloading.</param>
    public void Set(double? progress)
    {
        if (_progress == progress)
            return;

        _progress = progress;
        InvalidateVisual();
    }

    public void Show(double? seconds)
    {
        if (_seconds == seconds)
            return;

        _seconds = seconds;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var radius = Math.Min(Bounds.Width, Bounds.Height) / 2 - Thickness / 2;

        context.DrawEllipse(null, _track, center, radius, radius);

        if (_progress is > 0 and var progress)
            context.DrawGeometry(null, _fill, Arc(center, radius, 0, progress));

        // A light runs round while something is downloading, and slowly when nothing is
        if (_seconds is { } seconds)
            context.DrawGeometry(null, _light, Arc(center, radius, seconds / (_progress == null ? 9 : 2.4) % 1, _progress == null ? 0.06 : 0.1));

        if (_progress is { } shown)
        {
            var text = new FormattedText($"{Math.Floor(shown * 100):0}%", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, _typeface, _fontSize, _color);

            context.DrawText(text, center - new Point(text.Width / 2, text.Height / 2));
        }
        else
        {
            // An arrow into a tray
            var size = radius * 0.42;
            var pen = new Pen(_accent, Thickness * 0.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);

            context.DrawLine(pen, center + new Point(0, -size), center + new Point(0, size * 0.35));
            context.DrawLine(pen, center + new Point(-size * 0.55, -size * 0.2), center + new Point(0, size * 0.35));
            context.DrawLine(pen, center + new Point(size * 0.55, -size * 0.2), center + new Point(0, size * 0.35));
            context.DrawLine(pen, center + new Point(-size * 0.9, size), center + new Point(size * 0.9, size));
        }
    }

    /// <param name="from">Where it starts, in turns from the top.</param>
    /// <param name="length">How far it goes, in turns.</param>
    private static StreamGeometry Arc(Point center, double radius, double from, double length)
    {
        Point At(double turns) => center + new Point(Math.Sin(turns * 2 * Math.PI) * radius, -Math.Cos(turns * 2 * Math.PI) * radius);

        // An arc back to its own start would be empty
        length = Math.Min(length, 0.9999);

        var geometry = new StreamGeometry();

        using var draw = geometry.Open();

        draw.BeginFigure(At(from), false);
        draw.ArcTo(At(from + length), new Size(radius, radius), 0, length > 0.5, SweepDirection.Clockwise);
        draw.EndFigure(false);

        return geometry;
    }
}

/// <summary>The speed of the current download over its last moments, in the lit segments of an equalizer.</summary>
internal sealed class SkinSpeedGraph : Control
{
    private const double BarWidth = 8;
    private const double BarPitch = 10.5;
    private const double SegmentHeight = 3;
    private const double SegmentPitch = 4.5;

    private readonly Color _low;
    private readonly Color _high;
    private readonly IBrush _off;
    private readonly int _bars;
    private readonly int _segments;
    private readonly IBrush[] _brushes;
    private readonly double[] _targets;
    private readonly double[] _shown;

    private bool _isActive;
    private double? _seconds;

    public SkinSpeedGraph(SkinElement element)
    {
        _low = Color.Parse(element.Color);
        _high = Color.Parse(element.Accent ?? element.Color);
        _off = new SolidColorBrush(_low, 0.1);

        _bars = Math.Max(1, (int)((element.Rect[2] + BarPitch - BarWidth) / BarPitch));
        _segments = Math.Max(1, (int)((element.Rect[3] + SegmentPitch - SegmentHeight) / SegmentPitch));
        _targets = new double[_bars];
        _shown = new double[_bars];

        _brushes = Enumerable.Range(0, _segments).Select(i => (IBrush)new SolidColorBrush(Mix(_low, _high, i / Math.Max(1d, _segments - 1)))).ToArray();

        IsHitTestVisible = false;
    }

    /// <param name="speeds">Oldest first, or null when nothing is downloading.</param>
    public void Set(IReadOnlyList<double>? speeds)
    {
        _isActive = speeds != null;

        var top = speeds is { Count: > 0 } ? speeds.Max() : 0;

        for (var i = 0; i < _bars; i++)
        {
            var index = (speeds?.Count ?? 0) - _bars + i;

            _targets[i] = top > 0 && index >= 0 ? speeds![index] / top : 0;
        }

        if (_seconds == null)
            _targets.CopyTo(_shown, 0);

        InvalidateVisual();
    }

    public void Show(double? seconds)
    {
        if (_seconds == null && seconds == null)
            return;

        _seconds = seconds;

        for (var i = 0; i < _bars; i++)
            _shown[i] = seconds is { } now ? _shown[i] + (Target(i, now) - _shown[i]) * 0.3 : _targets[i];

        InvalidateVisual();
    }

    /// <summary>The measured speed with a flicker of its own, or a low wave while nothing is downloading.</summary>
    private double Target(int bar, double seconds) => _isActive
        ? _targets[bar] * (0.93 + 0.07 * Math.Sin(seconds * 7 + bar * 2.4))
        : 0.2 + 0.16 * Math.Sin(seconds * 1.6 - bar * 0.45) + 0.06 * Math.Sin(seconds * 2.7 + bar * 1.3);

    public override void Render(DrawingContext context)
    {
        for (var bar = 0; bar < _bars; bar++)
        {
            // At least one is lit, so that the display never looks broken
            var lit = Math.Clamp((int)Math.Round(_shown[bar] * _segments), 1, _segments);

            for (var i = 0; i < _segments; i++)
                context.FillRectangle(i < lit ? _brushes[i] : _off, new Rect(bar * BarPitch, Bounds.Height - SegmentHeight - i * SegmentPitch, BarWidth, SegmentHeight));
        }
    }

    private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}
