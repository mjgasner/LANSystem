using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SkiaSharp;

namespace LANCommander.Launcher.Skins;

/// <summary>
/// Gives a window a skin's shape in Windows itself. Transparency alone only looks right: Windows would still
/// send clicks in the gaps to the launcher rather than to whatever is visible behind it.
/// </summary>
[SupportedOSPlatform("windows")]
internal static partial class WindowRegion
{
    private const int Winding = 2;
    private const int Or = 2;

    /// <param name="scale">Physical pixels per design unit.</param>
    public static bool Apply(IntPtr window, string outline, double scale)
    {
        var (points, counts) = Flatten(outline, scale);

        if (counts.Count == 0)
            return false;

        var region = CreateRectRgn(0, 0, 0, 0);

        // Regions have hard edges. Grown by a pixel each way, the artwork's smooth edge falls inside.
        for (var x = -1; x <= 1; x++)
        for (var y = -1; y <= 1; y++)
        {
            var shape = CreatePolyPolygonRgn(points.ToArray(), counts.ToArray(), counts.Count, Winding);

            OffsetRgn(shape, x, y);
            CombineRgn(region, region, shape, Or);
            DeleteObject(shape);
        }

        // Windows owns the region once this succeeds
        if (SetWindowRgn(window, region, true) != 0)
            return true;

        DeleteObject(region);

        return false;
    }

    public static void Clear(IntPtr window) => SetWindowRgn(window, IntPtr.Zero, true);

    /// <summary>Turns path data into polygons, one per contour, with a point about every two pixels.</summary>
    internal static (List<Point> Points, List<int> Counts) Flatten(string outline, double scale)
    {
        var points = new List<Point>();
        var counts = new List<int>();

        // The fill rule prefix is Avalonia's, not SVG's
        using var path = SKPath.ParseSvgPathData(outline.TrimStart().StartsWith("F1", StringComparison.Ordinal) ? outline.TrimStart()[2..] : outline);

        if (path == null)
            return (points, counts);

        path.Transform(SKMatrix.CreateScale((float)scale, (float)scale));

        using var measure = new SKPathMeasure(path, forceClosed: true);

        do
        {
            var steps = (int)Math.Ceiling(measure.Length / 2);

            if (steps < 3)
                continue;

            for (var i = 0; i < steps; i++)
            {
                var position = measure.GetPosition(measure.Length * i / steps);
                points.Add(new Point((int)Math.Round(position.X), (int)Math.Round(position.Y)));
            }

            counts.Add(steps);
        } while (measure.NextContour());

        return (points, counts);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct Point(int X, int Y);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreatePolyPolygonRgn([In] Point[] points, [In] int[] counts, int count, int mode);

    [LibraryImport("gdi32.dll")]
    private static partial int OffsetRgn(IntPtr region, int x, int y);

    [LibraryImport("gdi32.dll")]
    private static partial int CombineRgn(IntPtr destination, IntPtr first, IntPtr second, int mode);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr handle);

    [LibraryImport("user32.dll")]
    private static partial int SetWindowRgn(IntPtr window, IntPtr region, [MarshalAs(UnmanagedType.Bool)] bool redraw);
}
