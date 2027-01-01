using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace LANCommander.Launcher.Skins;

/// <summary>A skin that can't be used. The message says what is wrong with the package.</summary>
public sealed class SkinException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// A skin that has been read and checked in full, artwork included, so applying it can't fail halfway
/// through on a bad package.
/// </summary>
public sealed partial class Skin : IDisposable
{
    public const int CurrentSchema = 1;

    /// <summary>Every skin must offer these; otherwise its window couldn't be closed or signed out of.</summary>
    private static readonly string[] RequiredActions = [SkinActions.Minimize, SkinActions.Menu, SkinActions.Close];

    private static readonly string[] ButtonStates = ["normal", "hover", "pressed", "disabled", "selected"];

    private static readonly string[] PanelImages = ["selected", "installed", "missing", "thumb"];

    private const long MaxFileBytes = 16 * 1024 * 1024;
    private const long MaxImagePixels = 16_000_000;
    private const int MaxElements = 200;

    private const string BundledRoot = "avares://LANCommander.Launcher/Assets/Skins/";

    private readonly Dictionary<string, Bitmap> _images = new(StringComparer.OrdinalIgnoreCase);

    public SkinDefinition Definition { get; }
    public Size Size { get; }
    public Rect Content { get; }

    /// <summary>The skin's own font, if it has one.</summary>
    public FontFamily? Font { get; }

    /// <summary>Whether the skin draws the library itself, and only opens for the launcher's other pages.</summary>
    public bool ShowsLibrary { get; }

    /// <summary>Pixels per design unit in the artwork as loaded, at most the skin's own.</summary>
    public double ImageScale { get; }

    private Skin(SkinDefinition definition, Func<string, Stream> open, string? fontFolder, double pixelsPerUnit)
    {
        Definition = definition;
        ImageScale = Math.Min(definition.ImageScale, Math.Max(1, pixelsPerUnit));

        Require(definition.Schema == CurrentSchema, $"schema {definition.Schema} is not supported (expected {CurrentSchema})");
        Require(definition.Name is { Length: > 0 and <= 80 }, "name is missing or too long");
        Require(definition.Size is [>= 640 and <= 4096, >= 480 and <= 4096], "size must be two numbers, from 640x480 to 4096x4096");
        Require(definition.ImageScale is >= 1 and <= 4, "imageScale must be from 1 to 4");
        Require(definition.Elements.Count <= MaxElements, $"more than {MaxElements} elements");

        Size = new Size(definition.Size[0], definition.Size[1]);
        Content = ReadRect(definition.Content.Rect, "content");

        Require(Content.Width >= 600 && Content.Height >= 400, "content must be at least 600x400");

        ReadShape(definition.Outline, "outline");

        if (definition.Content.Shape is { } contentShape)
            ReadShape(contentShape, "content shape");

        if (definition.Content.Inset is { } inset)
            Require(inset is [>= 0, >= 0, >= 0, >= 0] && Content.Width - inset[0] - inset[2] >= 600 && Content.Height - inset[1] - inset[3] >= 400,
                "content inset must be four numbers that leave at least 600x400");

        Require(definition.Content.Surface is not { } surface || Color.TryParse(surface, out _), $"'{definition.Content.Surface}' is not a color");

        if (definition.Content.Frame is { } frame)
        {
            ReadRect(frame.Rect, "content frame");

            if (frame.Outline != null)
                ReadShape(frame.Outline, "content frame outline");
        }

        if (definition.Font is { } font)
        {
            Require(FontName().IsMatch(font), $"'{font}' is not a font family name");

            // Font files are parsed by native code, so only the launcher's own are loaded. Other skins name a font
            // that is installed, with the launcher's for computers without it.
            Font = new FontFamily(fontFolder != null ? $"{fontFolder}#{font}" : $"{font}, {FontFamily.DefaultFontFamilyName}");
        }

        ShowsLibrary = definition.Elements.Any(e => e is { Type: SkinElementType.Panel, View: SkinViews.LibraryList });

        try
        {
            LoadImage(definition.Body, open);

            if (definition.Content.Frame != null)
                LoadImage(definition.Content.Frame.Image, open);

            for (var i = 0; i < definition.Elements.Count; i++)
            {
                try
                {
                    ReadElement(definition.Elements[i], open);
                }
                catch (Exception ex)
                {
                    throw new SkinException($"{Describe(definition.Elements[i], i)}: {ex.Message}", ex);
                }
            }

            foreach (var action in RequiredActions)
                Require(definition.Elements.Any(e => e.Type == SkinElementType.Button && e.Action == action), $"no button for {action}");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>
    /// Loads a skin by the name of one bundled with the launcher, or from the folder at a full path.
    /// </summary>
    /// <param name="pixelsPerUnit">
    /// The sharpest the artwork will be shown. Loading it no larger saves memory: a skin drawn for high-DPI screens
    /// takes four times as much as an ordinary screen can show.
    /// </param>
    /// <exception cref="SkinException">The skin is missing, malformed or unsafe to use.</exception>
    public static Skin Load(string nameOrPath, double pixelsPerUnit = double.MaxValue)
    {
        if (Path.IsPathFullyQualified(nameOrPath))
            return Load(file => File.OpenRead(Path.Combine(nameOrPath, file)), pixelsPerUnit: pixelsPerUnit);

        Require(FolderName().IsMatch(nameOrPath), $"'{nameOrPath}' is neither a bundled skin's name nor a full path");

        return Load(file => AssetLoader.Open(new Uri($"{BundledRoot}{nameOrPath}/{file}")), $"{BundledRoot}{nameOrPath}", pixelsPerUnit);
    }

    internal static Skin Load(Func<string, Stream> open, string? fontFolder = null, double pixelsPerUnit = double.MaxValue)
    {
        try
        {
            using var stream = OpenLimited("skin.json", open);

            var definition = JsonSerializer.Deserialize(stream, SkinJsonContext.Default.SkinDefinition)
                             ?? throw new SkinException("skin.json is empty");

            return new Skin(definition, open, fontFolder, pixelsPerUnit);
        }
        catch (SkinException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Bad JSON, missing files, nulls where the format has none: all the same to the caller
            throw new SkinException($"The skin could not be read: {ex.Message}", ex);
        }
    }

    /// <summary>Which element a message is about: its place in the file, and what it is for.</summary>
    internal static string Describe(SkinElement? element, int index) =>
        $"elements[{index}]" + (element == null ? string.Empty : $" ({element.Type.ToString().ToLowerInvariant()} {element.Action ?? element.Bind ?? element.View ?? element.Image})");

    internal static bool IsImageName(string file) => ImageName().IsMatch(file);

    public Bitmap Image(string file) => _images[file];

    /// <summary>The window's shape, scaled.</summary>
    public Geometry Outline(double scale, bool withFrame = false) => Scaled(OutlinePath(withFrame), scale);

    public string OutlinePath(bool withFrame) => withFrame && Definition.Content.Frame?.Outline is { } outline ? outline : Definition.Outline;

    /// <summary>The opening for the launcher's pages, scaled and relative to the opening's own corner.</summary>
    public Geometry? ContentShape(double scale)
    {
        if (Definition.Content.Shape is not { } shape)
            return null;

        var geometry = Geometry.Parse(shape);
        geometry.Transform = new MatrixTransform(Matrix.CreateTranslation(-Content.X, -Content.Y) * Matrix.CreateScale(scale, scale));

        return geometry;
    }

    public void Dispose()
    {
        foreach (var image in _images.Values)
            image.Dispose();

        _images.Clear();
    }

    private static Geometry Scaled(string path, double scale)
    {
        var geometry = Geometry.Parse(path);
        geometry.Transform = new ScaleTransform(scale, scale);

        return geometry;
    }

    private static void ReadAnimations(SkinElement element)
    {
        Require(element.Animate.Count == 0 || element.Type == SkinElementType.Image, "only images can be animated");
        Require(element.Animate.Count <= 4, "an image has more than 4 animations");

        foreach (var animation in element.Animate)
        {
            // Nothing that flashes fast
            Require(animation.Seconds is >= 0.5 and <= 600 && animation.Pause is >= 0 and <= 600 && animation.Delay is >= 0 and <= 600, "an animation takes from 0.5 to 600 seconds");

            if (animation.Kind == SkinAnimationKind.Float)
                Require(animation.Move is [>= -200 and <= 200, >= -200 and <= 200], "a floating image needs a move of up to 200 each way");

            if (animation.Kind == SkinAnimationKind.Path)
                ReadShape(animation.Path ?? string.Empty, "animation path");
        }
    }

    private void ReadElement(SkinElement element, Func<string, Stream> open)
    {
        ReadRect(element.Rect, $"{element.Type} element");
        ReadAnimations(element);

        switch (element.Type)
        {
            case SkinElementType.Button:
                Require(element.Action != null && SkinActions.All.Contains(element.Action), $"unknown action '{element.Action}'");
                Require(!string.IsNullOrWhiteSpace(element.Label), $"the {element.Action} button has no label");
                Require(element.Images?.ContainsKey("normal") == true, $"the {element.Action} button has no normal image");

                foreach (var (state, file) in element.Images!)
                {
                    Require(ButtonStates.Contains(state), $"unknown button state '{state}'");
                    LoadImage(file, open);
                }

                if (element.Shape != null)
                    ReadShape(element.Shape, $"{element.Action} button");

                break;

            case SkinElementType.Text:
                Require(element.Bind != null && SkinValues.Text.Contains(element.Bind), $"unknown text value '{element.Bind}'");
                Require(element.FontSize is >= 6 and <= 200, "fontSize must be from 6 to 200");
                Require(Color.TryParse(element.Color, out _), $"'{element.Color}' is not a color");
                break;

            case SkinElementType.Progress:
                Require(element.Bind != null && SkinValues.Progress.Contains(element.Bind), $"unknown progress value '{element.Bind}'");
                LoadImage(element.Image ?? string.Empty, open);
                break;

            case SkinElementType.Image:
                LoadImage(element.Image ?? string.Empty, open);
                break;

            case SkinElementType.Panel:
                Require(element.View != null && SkinViews.All.Contains(element.View), $"unknown view '{element.View}'");
                Require(element.FontSize is >= 6 and <= 200, "fontSize must be from 6 to 200");
                Require(element.RowHeight is >= 12 and <= 200, "rowHeight must be from 12 to 200");
                Require(Color.TryParse(element.Color, out _), $"'{element.Color}' is not a color");
                Require(element.Accent == null || Color.TryParse(element.Accent, out _), $"'{element.Accent}' is not a color");
                Require(element.Insets is not { } insets || insets.Length <= 50 && insets.All(i => i is [_, >= 0]), "insets must be [y, inset] pairs");

                foreach (var (use, file) in element.Images ?? [])
                {
                    Require(PanelImages.Contains(use), $"unknown panel image '{use}'");
                    LoadImage(file, open);
                }

                if (element.Scroll != null)
                {
                    ReadRect(element.Scroll, $"{element.View} scroll track");
                    Require(element.Images?.ContainsKey("thumb") == true, $"{element.View} has a scroll track but no thumb image");
                }

                if (element.Shape != null)
                    ReadShape(element.Shape, $"{element.View} panel");

                break;
        }
    }

    private Rect ReadRect(double[] values, string what)
    {
        Require(values is [>= 0, >= 0, > 0, > 0], $"{what} has no valid rect");

        var rect = new Rect(values[0], values[1], values[2], values[3]);

        Require(rect.Right <= Size.Width && rect.Bottom <= Size.Height, $"{what} reaches outside the window");

        return rect;
    }

    private static void ReadShape(string path, string what)
    {
        Require(path is { Length: > 0 and <= 20_000 }, $"{what} is missing or too long");

        Rect bounds;

        try
        {
            bounds = Geometry.Parse(path).Bounds;
        }
        catch (Exception ex)
        {
            throw new SkinException($"{what} is not valid path data", ex);
        }

        Require(bounds is { Width: > 0, Height: > 0 }, $"{what} is empty");
    }

    private void LoadImage(string file, Func<string, Stream> open)
    {
        if (_images.ContainsKey(file))
            return;

        // A bare file name, so a package can't reach outside its own folder
        Require(ImageName().IsMatch(file), $"'{file}' is not a .png or .jpg file name");

        using var stream = OpenLimited(file, open);

        // The size in the header first: a small file can unpack to far more memory than this is worth
        int width;

        using (var codec = SKCodec.Create(new SKMemoryStream(stream.ToArray())))
        {
            Require(codec != null, $"{file} is not an image");
            Require((long)codec!.Info.Width * codec.Info.Height <= MaxImagePixels, $"{file} is too large");

            width = codec.Info.Width;
        }

        stream.Position = 0;
        _images[file] = ImageScale < Definition.ImageScale
            ? Bitmap.DecodeToWidth(stream, Math.Max(1, (int)Math.Ceiling(width * ImageScale / Definition.ImageScale)), BitmapInterpolationMode.HighQuality)
            : new Bitmap(stream);
    }

    private static MemoryStream OpenLimited(string file, Func<string, Stream> open)
    {
        using var source = open(file);

        var copy = new MemoryStream();
        var buffer = new byte[81920];

        for (int read; (read = source.Read(buffer)) > 0;)
        {
            Require(copy.Length + read <= MaxFileBytes, $"{file} is too large");
            copy.Write(buffer, 0, read);
        }

        copy.Position = 0;

        return copy;
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
            throw new SkinException(problem);
    }

    [GeneratedRegex(@"\A[\w-]+\.(png|jpg)\z", RegexOptions.IgnoreCase)]
    private static partial Regex ImageName();

    [GeneratedRegex(@"\A[\w-]+\z")]
    private static partial Regex FolderName();

    [GeneratedRegex(@"\A[A-Za-z0-9 ]{1,60}\z")]
    private static partial Regex FontName();
}
