using System;
using System.Collections.Generic;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace LANCommander.Launcher.Skins;

/// <summary>
/// Moves everything a skin animates from one clock, so that stopping it stops all of the work. While it's stopped the
/// skin looks as it does without animations: glows and traveling lights are out, and the rest stays in its place.
/// </summary>
internal sealed class SkinAnimator : IDisposable
{
    /// <summary>Smooth enough for glows and drifting, at less than half the cost of following the screen.</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(50);

    private const int PathPoints = 240;

    private readonly List<Action<double?>> _animations = [];
    private readonly Stopwatch _clock = new();
    private readonly DispatcherTimer _timer;

    public SkinAnimator()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = Interval };
        _timer.Tick += (_, _) => Show(_clock.Elapsed.TotalSeconds);
    }

    public bool IsRunning => _timer.IsEnabled;

    /// <param name="show">Given the seconds so far, or null for how things look without animations.</param>
    public void Add(Action<double?> show)
    {
        _animations.Add(show);
        show(null);
    }

    public void Add(Control control, SkinElement element)
    {
        if (element.Animate.Count == 0)
            return;

        var move = new TranslateTransform();
        var turn = new RotateTransform();

        control.RenderTransform = new TransformGroup { Children = { turn, move } };
        control.RenderTransformOrigin = RelativePoint.Center;

        var animations = element.Animate.ConvertAll(a => (Animation: a, Points: a.Path == null ? null : Sample(a.Path)));
        var center = new Point(element.Rect[0] + element.Rect[2] / 2, element.Rect[1] + element.Rect[3] / 2);

        Add(seconds =>
        {
            var (x, y, angle, opacity) = (0d, 0d, 0d, 1d);

            foreach (var (animation, points) in animations)
            {
                // From 0 to 1 over each round, or null between rounds
                var at = seconds is { } now ? Progress(animation, now) : null;

                switch (animation.Kind)
                {
                    case SkinAnimationKind.Pulse:
                        opacity *= at is { } p ? 0.5 - 0.5 * Math.Cos(p * 2 * Math.PI) : 0;
                        break;

                    case SkinAnimationKind.Float when at is { } f:
                        x += Math.Sin(f * 2 * Math.PI) * animation.Move![0];
                        y += Math.Sin(f * 2 * Math.PI) * animation.Move[1];
                        break;

                    case SkinAnimationKind.Spin when at is { } s:
                        angle += s * 360;
                        break;

                    case SkinAnimationKind.Path when at is { } t:
                        var point = points![(int)(t * (PathPoints - 1))];

                        x += point.X - center.X;
                        y += point.Y - center.Y;
                        // Comes up and goes out at the ends instead of popping
                        opacity *= Math.Min(1, Math.Min(t, 1 - t) * 8);
                        break;

                    case SkinAnimationKind.Path:
                        opacity = 0;
                        break;
                }
            }

            (move.X, move.Y, turn.Angle) = (x, y, angle);

            // In steps too small to see, so that a slow glow isn't drawn again every time
            control.Opacity = Math.Round(opacity * 32) / 32;
        });
    }

    public void Run(bool run)
    {
        if (run == IsRunning)
            return;

        if (run)
        {
            _clock.Start();
            _timer.Start();

            return;
        }

        _clock.Stop();
        _timer.Stop();

        Show(null);
    }

    public void Dispose()
    {
        _timer.Stop();
        _animations.Clear();
    }

    internal void Show(double? seconds)
    {
        foreach (var show in _animations)
            show(seconds);
    }

    private static double? Progress(SkinAnimation animation, double now)
    {
        var at = (now + animation.Delay) % (animation.Seconds + animation.Pause);

        return at < animation.Seconds ? at / animation.Seconds : null;
    }

    private static Point[] Sample(string path)
    {
        var geometry = Geometry.Parse(path);
        var points = new Point[PathPoints];

        for (var i = 0; i < PathPoints; i++)
            geometry.TryGetPointAtDistance(geometry.ContourLength * i / (PathPoints - 1), out points[i]);

        return points;
    }
}
