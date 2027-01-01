using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace LANCommander.Launcher.Skins;

/// <summary>
/// Checks a skin folder against the rules in the skin kit (Assets/SkinKit/RULES.md) and draws it with sample data, without
/// a server or the launcher's window. Whoever makes a skin, or their AI agent, works from this.
/// </summary>
public static class SkinCheck
{
    public const string ReportFile = "check.txt";

    /// <param name="Problem">Why the launcher refuses the skin, or null if it can be used.</param>
    /// <param name="Advice">Where the skin falls short of a standard, each starting with the standard's number.</param>
    public sealed record Result(string? Problem, IReadOnlyList<string> Advice)
    {
        public string Describe()
        {
            var text = new StringBuilder();

            if (Problem != null)
                text.AppendLine("REFUSED. The launcher can't use this skin:").AppendLine("  " + Problem).AppendLine("Fix this and check again. Only the first problem is found.");
            else
                text.AppendLine(Advice.Count == 0 ? "OK. The skin can be used and meets every standard that can be measured." : $"USABLE, with {Advice.Count} to fix:");

            foreach (var line in Advice)
                text.AppendLine("  " + line);

            return text.ToString();
        }
    }

    /// <summary>Checks the folder. With <paramref name="output"/>, writes the report and pictures of the skin there.</summary>
    public static Result Run(string folder, string? output = null)
    {
        Result result;

        try
        {
            using var skin = Skin.Load(Path.GetFullPath(folder));

            result = new Result(null, Advise(skin, folder));

            if (output != null)
            {
                Directory.CreateDirectory(output);

                Save(skin, output, "preview.png", context => Draw(skin, context, page: false));
                Save(skin, output, "preview-map.png", context =>
                {
                    Draw(skin, context, page: false);
                    DrawMap(skin, context);
                });

                if (skin.ShowsLibrary)
                    Save(skin, output, "preview-page.png", context => Draw(skin, context, page: true));
            }
        }
        catch (SkinException ex)
        {
            result = new Result(ex.Message, []);
        }

        if (output != null)
        {
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, ReportFile), result.Describe());
        }

        return result;
    }

    // ── Standards ────────────────────────────────────────────────────────────

    private static List<string> Advise(Skin skin, string folder)
    {
        var advice = new List<string>();
        var definition = skin.Definition;
        var elements = definition.Elements;
        var outline = Geometry.Parse(definition.Outline);

        void Advice(string standard, string text) => advice.Add($"[{standard}] {text}");
        string Name(int i) => Skin.Describe(elements[i], i);

        var ratio = skin.Size.Width / skin.Size.Height;

        if (Math.Abs(ratio - 16 / 9d) > 0.03)
            Advice("S1", Invariant($"size is {skin.Size.Width}x{skin.Size.Height}, a ratio of {ratio:0.00}. Make it 16:9 (1.78), such as 1920x1080."));

        var body = skin.Image(definition.Body).PixelSize;

        if (Math.Abs(body.Width - skin.Size.Width * definition.ImageScale) > 2 || Math.Abs(body.Height - skin.Size.Height * definition.ImageScale) > 2)
            Advice("S2", Invariant($"{definition.Body} is {body.Width}x{body.Height} pixels, but size times imageScale is {skin.Size.Width * definition.ImageScale}x{skin.Size.Height * definition.ImageScale}. It will be stretched."));

        var actions = elements.Where(e => e.Type == SkinElementType.Button).Select(e => e.Action!).ToHashSet();

        string[] expected =
        [
            SkinActions.Library, SkinActions.Depot, SkinActions.Downloads, SkinActions.Settings, SkinActions.Back,
            .. skin.ShowsLibrary ? [SkinActions.Primary, SkinActions.GameMenu, SkinActions.Filter] : Array.Empty<string>(),
        ];

        foreach (var action in expected.Where(a => !actions.Contains(a)))
            Advice("S3", $"no button for {action}.");

        if (elements.Any(e => e.Animate.Count > 0) && !actions.Contains(SkinActions.Animations))
            Advice("S9", $"the skin moves but has no {SkinActions.Animations} button to turn that off.");

        if (elements.Count(e => e.Animate.Count > 0) is > 60 and var moving)
            Advice("S9", $"{moving} images move. Keep it to 60.");

        var pixels = ReadPixels(skin);

        for (var i = 0; i < elements.Count; i++)
        {
            var element = elements[i];
            var rect = RectOf(element);

            if (element.Type is SkinElementType.Button or SkinElementType.Panel or SkinElementType.Text && Inside(outline, element) is < 0.9 and var inside)
                Advice("S4", Invariant($"{Name(i)}: {1 - inside:0%} of it lies outside the outline, where it is cut off."));

            switch (element.Type)
            {
                case SkinElementType.Button:
                    if (rect.Width < 24 || rect.Height < 24)
                        Advice("S5", Invariant($"{Name(i)} is {rect.Width:0.#}x{rect.Height:0.#}. Buttons are at least 24x24."));

                    string[] states = ["hover", "pressed", "disabled"];

                    if (states.Where(s => !element.Images!.ContainsKey(s)).ToList() is { Count: > 0 } missing && element.Action is not (SkinActions.Menu or SkinActions.Close or SkinActions.Minimize))
                        Advice("S6", $"{Name(i)} has no image for {string.Join(", ", missing)}.");

                    break;

                case SkinElementType.Text or SkinElementType.Panel when element.View is not (SkinViews.GameCover or SkinViews.DownloadGraph):
                    if (element.FontSize < 12)
                        Advice("S7", Invariant($"{Name(i)}: fontSize {element.FontSize:0.#} is hard to read. Use 12 or more."));

                    if (rect.Height < element.FontSize * 1.3)
                        Advice("S7", Invariant($"{Name(i)}: {rect.Height:0.#} high is too low for fontSize {element.FontSize:0.#}. Allow {element.FontSize * 1.3:0.#}."));

                    var contrast = Math.Round(pixels.Contrast(rect, Color.Parse(element.Color)), 1);

                    if (contrast < (element.FontSize >= 20 ? 3 : 4.5))
                        Advice("S8", Invariant($"{Name(i)}: {element.Color} against the artwork behind it has a contrast of {contrast:0.0}. Aim for 4.5, or 3 from fontSize 20."));

                    break;
            }
        }

        // Whatever lies on the opening has to make way for the pages, unless it can't be clicked or read anyway
        if (skin.ShowsLibrary)
        {
            var opening = definition.Content.Shape is { } shape ? Geometry.Parse(shape) : new RectangleGeometry(skin.Content);

            for (var i = 0; i < elements.Count; i++)
                if (elements[i] is { Type: not SkinElementType.Image } element && !element.When.Contains(SkinCondition.Library) && Inside(opening, element) > 0.1)
                    Advice("S10", $"{Name(i)} lies over the opening for the launcher's pages. Add \"when\": [\"library\"] or move it.");
        }

        if (definition.Content.Frame is { Rect: [var x, var y, var width, _] } shown)
        {
            var image = skin.Image(shown.Image);
            var metal = ReadPixels(image, image.PixelSize.Width / width);

            for (var i = 0; i < elements.Count; i++)
                if (elements[i] is { Animate.Count: > 0 } element && !element.When.Contains(SkinCondition.Library) && MovesOver(p => metal.IsSolid(p - new Point(x, y)), element))
                    Advice("S10", $"{Name(i)} moves over the frame for the launcher's pages. Add \"when\": [\"library\"] or move it.");
        }

        Overlaps(elements, (i, j) => Advice("S10", $"{Name(i)} and {Name(j)} lie over each other, so one can't be clicked or read."));

        var bytes = elements.SelectMany(Images).Append(definition.Body).Append(definition.Content.Frame?.Image).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)
            .ToDictionary(f => f, f => skin.Image(f).PixelSize is var size ? size.Width * (long)size.Height * 4 : 0, StringComparer.OrdinalIgnoreCase);

        if (bytes.Values.Sum() / (1024 * 1024) is > 90 and var megabytes)
            Advice("S11", $"the artwork takes {megabytes} MB in memory. Keep it under 90: crop images to what they show.");

        var unused = Directory.GetFiles(folder).Select(f => Path.GetFileName(f)!).Where(f => Skin.IsImageName(f) && !bytes.ContainsKey(f) && !f.StartsWith("preview", StringComparison.Ordinal)).ToList();

        if (unused.Count > 0)
            Advice("S11", $"not used by skin.json: {string.Join(", ", unused.Take(8))}{(unused.Count > 8 ? $" and {unused.Count - 8} more" : string.Empty)}.");

        if (string.IsNullOrWhiteSpace(definition.Author))
            Advice("S12", "author is empty.");

        return advice;
    }

    private static IEnumerable<string> Images(SkinElement element) => (element.Images?.Values ?? Enumerable.Empty<string>()).Append(element.Image).OfType<string>();

    /// <summary>Controls and words that cover one another while both are on show.</summary>
    private static void Overlaps(List<SkinElement> elements, Action<int, int> report)
    {
        for (var i = 0; i < elements.Count; i++)
        for (var j = i + 1; j < elements.Count; j++)
        {
            var (a, b) = (elements[i], elements[j]);

            if (a.Type is SkinElementType.Image or SkinElementType.Progress || b.Type is SkinElementType.Image or SkinElementType.Progress || NeverTogether(a, b))
                continue;

            // Words on a button's face are the button's own
            if (a.Type == SkinElementType.Button ^ b.Type == SkinElementType.Button && (a.Type == SkinElementType.Text || b.Type == SkinElementType.Text))
                continue;

            if (Shared(a, b) > 0.3)
                report(i, j);
        }
    }

    /// <summary>How much of the smaller of two elements lies within the other.</summary>
    private static double Shared(SkinElement a, SkinElement b)
    {
        var (shapeA, shapeB) = (ShapeOf(a), ShapeOf(b));
        var (small, large) = shapeA.Bounds.Width * shapeA.Bounds.Height < shapeB.Bounds.Width * shapeB.Bounds.Height ? (shapeA, shapeB) : (shapeB, shapeA);

        if (!small.Bounds.Intersects(large.Bounds))
            return 0;

        var points = Points(small.Bounds).Where(small.FillContains).ToList();

        return points.Count == 0 ? 0 : points.Count(large.FillContains) / (double)points.Count;
    }

    private static IEnumerable<Point> Points(Rect rect) =>
        from x in Enumerable.Range(1, 11) from y in Enumerable.Range(1, 11) select new Point(rect.X + rect.Width * x / 12, rect.Y + rect.Height * y / 12);

    private static bool NeverTogether(SkinElement a, SkinElement b) =>
        Opposed(a, b, SkinCondition.Library, SkinCondition.Page) || Opposed(a, b, SkinCondition.Online, SkinCondition.Offline);

    private static bool Opposed(SkinElement a, SkinElement b, SkinCondition one, SkinCondition other) =>
        a.When.Contains(one) && b.When.Contains(other) || a.When.Contains(other) && b.When.Contains(one);

    private static Geometry ShapeOf(SkinElement element) => element.Shape is { } shape ? Geometry.Parse(shape) : new RectangleGeometry(RectOf(element));

    private static Rect RectOf(SkinElement element) => new(element.Rect[0], element.Rect[1], element.Rect[2], element.Rect[3]);

    /// <summary>How much of the element the window's outline leaves.</summary>
    private static bool MovesOver(Func<Point, bool> isFrame, SkinElement element)
    {
        if (isFrame(new Rect(element.Rect[0], element.Rect[1], element.Rect[2], element.Rect[3]).Center))
            return true;

        foreach (var route in element.Animate.Where(a => a.Kind == SkinAnimationKind.Path).Select(a => Geometry.Parse(a.Path!)))
            for (var step = 0; step <= 50; step++)
                if (route.TryGetPointAtDistance(route.ContourLength * step / 50, out var point) && isFrame(point))
                    return true;

        return false;
    }

    private static double Inside(Geometry outline, SkinElement element)
    {
        var shape = ShapeOf(element);
        var points = Points(shape.Bounds).Where(shape.FillContains).ToList();

        return points.Count == 0 ? 1 : points.Count(outline.FillContains) / (double)points.Count;
    }

    // ── The picture behind the words ─────────────────────────────────────────

    private sealed class Pixels(byte[] data, int width, int height, double scale)
    {
        public bool IsSolid(Point point)
        {
            var (x, y) = ((int)Math.Floor(point.X * scale), (int)Math.Floor(point.Y * scale));

            return x >= 0 && y >= 0 && x < width && y < height && data[(y * width + x) * 4 + 3] > 128;
        }

        /// <summary>Contrast as WCAG counts it, against the average of what is behind.</summary>
        public double Contrast(Rect rect, Color color)
        {
            var (sum, count) = (0d, 0);

            for (var y = Math.Max(0, (int)(rect.Y * scale)); y < Math.Min(height, rect.Bottom * scale); y += 2)
            for (var x = Math.Max(0, (int)(rect.X * scale)); x < Math.Min(width, rect.Right * scale); x += 2)
            {
                var i = (y * width + x) * 4;

                sum += Luminance(data[i + 2], data[i + 1], data[i]);
                count++;
            }

            var behind = count == 0 ? 0 : sum / count;
            var words = Luminance(color.R, color.G, color.B);

            return (Math.Max(behind, words) + 0.05) / (Math.Min(behind, words) + 0.05);
        }

        private static double Luminance(byte r, byte g, byte b) => 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);

        private static double Linear(byte value) => value / 255d is var v && v <= 0.03928 ? v / 12.92 : Math.Pow((value / 255d + 0.055) / 1.055, 2.4);
    }

    private static Pixels ReadPixels(Skin skin)
    {
        const double scale = 0.5;

        using var picture = Render(skin, scale, context => DrawArtwork(skin, context, page: false));

        return ReadPixels(picture, scale);
    }

    private static Pixels ReadPixels(Bitmap picture, double scale)
    {
        var size = picture.PixelSize;
        var data = new byte[size.Width * size.Height * 4];

        unsafe
        {
            fixed (byte* pointer = data)
                picture.CopyPixels(new PixelRect(size), (nint)pointer, data.Length, size.Width * 4);
        }

        if (picture.Format == PixelFormats.Rgba8888)
        {
            for (var i = 0; i < data.Length; i += 4)
                (data[i], data[i + 2]) = (data[i + 2], data[i]);
        }

        return new Pixels(data, size.Width, size.Height, scale);
    }

    // ── Pictures ─────────────────────────────────────────────────────────────

    private static readonly Dictionary<string, string> Sample = new()
    {
        [SkinValues.PageTitle] = "My Library", [SkinValues.PlayerName] = "Player One", [SkinValues.Status] = "Battlefield 1942", [SkinValues.ServerStatus] = "Online",
        [SkinValues.DownloadTitle] = "Battlefield 1942", [SkinValues.DownloadSpeed] = "18.4 MB/s", [SkinValues.DownloadDetail] = "2.04 GB / 5.05 GB (40%)",
        [SkinValues.DownloadRemaining] = "2m 43s remaining", [SkinValues.DownloadQueue] = "2 waiting  1 failed", [SkinValues.LibraryCount] = "1,814", [SkinValues.LibraryInstalled] = "27",
        [SkinValues.LibraryFilter] = "All Games", [SkinValues.LibraryPosition] = "8 / 1814", [SkinValues.PlayTime] = "537 h", [SkinValues.ChatPeople] = "12 people", [SkinValues.PlayersPlaying] = "3",
        [SkinValues.GameTitle] = "Unreal Tournament 2004", [SkinValues.GamePrimary] = "LAUNCH", [SkinValues.GameGenres] = "Action, First-Person Shooter", [SkinValues.GameReleased] = "2004",
        [SkinValues.GamePlayers] = "Single-player, 2–32 LAN", [SkinValues.GameSize] = "5.05 GB", [SkinValues.GameLastPlayed] = "3 days ago",
    };

    private static readonly string[] Games =
    [
        "Age of Empires II", "Battlefield 1942", "Command & Conquer: Red Alert 2", "Counter-Strike", "Diablo II", "Doom II", "Halo: Combat Evolved", "Quake III Arena",
        "StarCraft", "Unreal Tournament 2004", "Warcraft III", "Worms Armageddon", "Rise of Nations", "Serious Sam", "Soldat", "Tribes 2", "Total Annihilation", "Myth II",
    ];

    private static RenderTargetBitmap Render(Skin skin, double scale, Action<DrawingContext> draw)
    {
        var bitmap = new RenderTargetBitmap(new PixelSize((int)Math.Ceiling(skin.Size.Width * scale), (int)Math.Ceiling(skin.Size.Height * scale)));

        using var context = bitmap.CreateDrawingContext();
        using (context.PushTransform(Matrix.CreateScale(scale, scale)))
            draw(context);

        return bitmap;
    }

    private static void Save(Skin skin, string folder, string file, Action<DrawingContext> draw)
    {
        // Large enough to read, small enough for an agent to look at
        using var picture = Render(skin, Math.Min(1, 1920 / skin.Size.Width), draw);

        picture.Save(Path.Combine(folder, file));
    }

    private static bool IsShown(Skin skin, SkinElement element, bool page) =>
        !element.When.Contains(SkinCondition.Offline) && !element.When.Contains(page || !skin.ShowsLibrary ? SkinCondition.Library : SkinCondition.Page);

    private static void DrawArtwork(Skin skin, DrawingContext context, bool page)
    {
        using var clip = context.PushGeometryClip(Geometry.Parse(skin.OutlinePath(page)));

        context.DrawImage(skin.Image(skin.Definition.Body), new Rect(skin.Size));

        if (page && skin.Definition.Content.Frame is { } frame)
            context.DrawImage(skin.Image(frame.Image), new Rect(frame.Rect[0], frame.Rect[1], frame.Rect[2], frame.Rect[3]));

        foreach (var element in skin.Definition.Elements.Where(e => IsShown(skin, e, page)))
        {
            var file = element.Type switch
            {
                // What moves along a path, or only fades in, has no place of its own in a still
                SkinElementType.Image when element.Animate.All(a => a.Kind is SkinAnimationKind.Float or SkinAnimationKind.Spin) => element.Image,
                SkinElementType.Button => element.Action == (page ? SkinActions.Settings : SkinActions.Library) && element.Images!.TryGetValue("selected", out var selected) ? selected : element.Images!["normal"],
                _ => null,
            };

            if (file != null)
                context.DrawImage(skin.Image(file), RectOf(element));
        }
    }

    private static void Draw(Skin skin, DrawingContext context, bool page)
    {
        context.FillRectangle(Brushes.Black, new Rect(skin.Size));
        DrawArtwork(skin, context, page);

        using var clip = context.PushGeometryClip(Geometry.Parse(skin.OutlinePath(page)));

        if (page || !skin.ShowsLibrary)
        {
            using (context.PushGeometryClip(skin.Definition.Content.Shape is { } shape ? Geometry.Parse(shape) : new RectangleGeometry(skin.Content)))
            {
                context.FillRectangle(new SolidColorBrush(Color.Parse("#C0101828")), skin.Content);

                var inset = skin.Definition.Content.Inset ?? [0, 0, 0, 0];
                var inner = new Rect(skin.Content.X + inset[0], skin.Content.Y + inset[1], skin.Content.Width - inset[0] - inset[2], skin.Content.Height - inset[1] - inset[3]);

                context.DrawRectangle(new Pen(Brushes.White, 1, DashStyle.Dash), inner.Deflate(8));
                Write(context, skin, "The launcher's own pages go here", 22, Brushes.White, inner.Deflate(32), TextAlignment.Left, bold: true);
            }
        }

        foreach (var element in skin.Definition.Elements.Where(e => IsShown(skin, e, page)))
        {
            var rect = RectOf(element);
            var color = new SolidColorBrush(Color.Parse(element.Color));

            switch (element.Type)
            {
                case SkinElementType.Text:
                    Write(context, skin, Sample[element.Bind!], element.FontSize, color, rect,
                        element.Align switch { SkinTextAlign.Center => TextAlignment.Center, SkinTextAlign.Right => TextAlignment.Right, _ => TextAlignment.Left }, element.Bold, element.Italic);
                    break;

                case SkinElementType.Progress:
                    using (context.PushClip(rect.WithWidth(rect.Width * 0.4)))
                        context.DrawImage(skin.Image(element.Image!), rect);

                    break;

                case SkinElementType.Panel:
                    DrawPanel(skin, context, element, rect, color, new SolidColorBrush(Color.Parse(element.Accent ?? element.Color)));
                    break;
            }
        }
    }

    private static void DrawPanel(Skin skin, DrawingContext context, SkinElement element, Rect rect, IBrush color, IBrush accent)
    {
        void Words(string text, Rect place, IBrush brush, TextAlignment align = TextAlignment.Left) => Write(context, skin, text, element.FontSize, brush, place, align, element.Bold, element.Italic);

        void Rows(double height, Func<int, (string Left, string Right)?> row, double indent = 0)
        {
            for (var i = 0; (i + 1) * height <= rect.Height && row(i) is { } words; i++)
            {
                var y = rect.Y + i * height;
                var left = rect.X + Inset(element, (i + 0.5) * height);

                if (element.View == SkinViews.LibraryList && i == 7 && element.Images?.GetValueOrDefault("selected") is { } selected)
                    context.DrawImage(skin.Image(selected), new Rect(left, y, rect.Right - left, height));

                Words(words.Left, new Rect(left + indent, y + (height - element.FontSize * 1.3) / 2, Math.Max(1, (rect.Right - left - indent) * 0.68), element.FontSize * 1.4), i == 7 && indent > 0 ? accent : color);
                Words(words.Right, new Rect(left + (rect.Right - left) * 0.7, y + (height - element.FontSize * 1.3) / 2, (rect.Right - left) * 0.3, element.FontSize * 1.4), color, TextAlignment.Right);
            }
        }

        switch (element.View)
        {
            case SkinViews.LibraryList:
                Rows(element.RowHeight, i => (Games[i % Games.Length], i % 3 == 1 ? "Get" : "Installed"), element.RowHeight);

                if (element.Scroll is { } scroll)
                    context.DrawImage(skin.Image(element.Images!["thumb"]), new Rect(scroll[0], scroll[1], scroll[2], Math.Min(scroll[3], scroll[2] * 1.6)));

                break;

            case SkinViews.LibrarySearch:
                Words("Search games", rect, color);
                break;

            case SkinViews.GameCover:
                using (element.Shape is { } shape ? context.PushGeometryClip(Geometry.Parse(shape)) : context.PushClip(rect))
                {
                    context.FillRectangle(new LinearGradientBrush
                    {
                        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse("#9A5A86"), 0), new GradientStop(Color.Parse("#2E7D4F"), 1) },
                    }, rect);

                    Words("The chosen game's picture", rect.Deflate(new Thickness(rect.Width * 0.2, rect.Height * 0.42)), Brushes.White, TextAlignment.Center);
                }

                break;

            case SkinViews.DownloadRing:
                var radius = Math.Min(rect.Width, rect.Height) / 2 - 3;

                context.DrawEllipse(null, new Pen(new SolidColorBrush(Colors.White, 0.15), 4), rect.Center, radius, radius);
                context.DrawEllipse(null, new Pen(accent, 4, new DashStyle([radius * 2 * Math.PI * 0.4 / 4, 1000], 0)), rect.Center, radius, radius);
                Words("40%", new Rect(rect.X, rect.Center.Y - element.FontSize * 0.7, rect.Width, element.FontSize * 1.4), color, TextAlignment.Center);
                break;

            case SkinViews.DownloadGraph:
                for (var x = 0; x * 9 < rect.Width - 7; x++)
                {
                    var height = rect.Height * (0.55 + 0.4 * Math.Sin(x * 1.7) * Math.Cos(x * 0.6));

                    context.FillRectangle(color, new Rect(rect.X + x * 9, rect.Bottom - height, 7, height));
                }

                break;

            case SkinViews.Chat:
                var messages = new[] { ("Alex", "Who is up for UT2004?"), ("Jordan", "Me, 5 minutes."), ("Sam", "Installing it now, 62%."), ("Player One", "The server is up."), ("Casey", "Save me a slot!"), ("Alex", "Pizza is here") };
                var line = element.FontSize * 1.5;
                var bottom = rect.Bottom - element.FontSize * 2.4;

                for (var i = messages.Length - 1; i >= 0 && (bottom -= line * 2.5) >= rect.Y; i--)
                {
                    Words(messages[i].Item1, new Rect(rect.X + line * 1.8, bottom, rect.Width - line * 2, line), accent);
                    Words(messages[i].Item2, new Rect(rect.X + line * 1.8, bottom + line, rect.Width - line * 2, line), color);
                    context.DrawEllipse(accent, null, new Point(rect.X + line * 0.7, bottom + line * 0.9), line * 0.6, line * 0.6);
                }

                Words("Message everyone...", new Rect(rect.X + element.FontSize, rect.Bottom - element.FontSize * 1.8, rect.Width - element.FontSize * 2, line), color);
                break;

            default:
                Rows(element.RowHeight, i => i >= 12 ? null : element.View switch
                {
                    SkinViews.Playing => i < 4 ? (new[] { "Alex", "Jordan", "Sam", "Casey" }[i], Games[i * 3]) : null,
                    SkinViews.MostPlayed => (Games[(i * 5 + 7) % Games.Length], $"{214 / (i + 1)} h"),
                    SkinViews.Favorites => (Games[(i * 4 + 9) % Games.Length], i % 2 == 0 ? string.Empty : "Get"),
                    _ => (Games[(i * 7 + 3) % Games.Length], i == 0 ? "Today" : i == 1 ? "Yesterday" : $"Sep {20 - i}"),
                });
                break;
        }
    }

    private static double Inset(SkinElement element, double y)
    {
        if (element.Insets is not { Length: > 0 } insets)
            return 0;

        var next = Array.FindIndex(insets, i => i[0] >= y);

        if (next == 0)
            return insets[0][1];

        if (next < 0)
            return insets[^1][1];

        var (a, b) = (insets[next - 1], insets[next]);

        return a[1] + (b[1] - a[1]) * (y - a[0]) / (b[0] - a[0]);
    }

    /// <summary>Every control's place and name, and the outline and the opening for pages.</summary>
    private static void DrawMap(Skin skin, DrawingContext context)
    {
        context.FillRectangle(new SolidColorBrush(Colors.Black, 0.45), new Rect(skin.Size));

        context.DrawGeometry(null, new Pen(Brushes.White, 2), Geometry.Parse(skin.Definition.Outline));
        context.DrawRectangle(new Pen(Brushes.Gray, 1, DashStyle.Dash), skin.Content);

        foreach (var element in skin.Definition.Elements)
        {
            IBrush? brush = element.Type switch
            {
                SkinElementType.Button => Brushes.Lime,
                SkinElementType.Panel => Brushes.Cyan,
                SkinElementType.Text => Brushes.Yellow,
                SkinElementType.Progress => Brushes.Orange,
                _ => null,
            };

            if (brush == null)
                continue;

            var rect = RectOf(element);

            context.DrawGeometry(null, new Pen(brush, 1), element.Shape is { } shape ? Geometry.Parse(shape) : new RectangleGeometry(rect));
            context.DrawText(new FormattedText(element.Action ?? element.Bind ?? element.View!, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, 11, brush), rect.TopLeft);
        }
    }

    private static void Write(DrawingContext context, Skin skin, string text, double size, IBrush brush, Rect place, TextAlignment align, bool bold = false, bool italic = false)
    {
        if (text.Length == 0 || place.Width < 1)
            return;

        var typeface = new Typeface(skin.Font ?? FontFamily.Default, italic ? FontStyle.Italic : FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal);

        context.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, size, brush)
        {
            MaxTextWidth = place.Width, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = align,
        }, place.TopLeft);
    }

    private static string Invariant(FormattableString text) => FormattableString.Invariant(text);

    // ── From the command line ────────────────────────────────────────────────

    public const string Argument = "--check-skin";

    /// <summary>Handles <c>--check-skin folder [output folder]</c>. Zero if the skin can be used.</summary>
    public static int? RunFromCommandLine(string[] args)
    {
        var at = Array.FindIndex(args, a => a.Equals(Argument, StringComparison.OrdinalIgnoreCase));

        if (at < 0)
            return null;

        if (at + 1 >= args.Length)
        {
            Console.Error.WriteLine($"Usage: {Argument} <skin folder> [folder for the report and pictures]");
            return 2;
        }

        // Only what reads and draws pictures: no window, settings or server
        AppBuilder.Configure<Application>().UseSkia().UseWindowingSubsystem(() => { }, "None").UseStandardRuntimePlatformSubsystem().WithInterFont().SetupWithoutStarting();

        var folder = Path.GetFullPath(args[at + 1]);
        var result = Run(folder, at + 2 < args.Length ? Path.GetFullPath(args[at + 2]) : folder + "-check");

        Console.WriteLine(result.Describe());

        return result.Problem == null ? 0 : 1;
    }
}
