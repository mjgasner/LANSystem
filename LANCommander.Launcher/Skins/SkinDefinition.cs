using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace LANCommander.Launcher.Skins;

/// <summary>
/// A skin.json file as written. A skin is data only: it names artwork, shapes, and actions and values the
/// launcher already has. See docs/SKIN_ENGINE_DESIGN.md. All positions are in the skin's own design units.
/// </summary>
public sealed class SkinDefinition
{
    /// <summary>Where the kit's schema is, for editors that check against it. Not used.</summary>
    [JsonPropertyName("$schema")]
    public string? SchemaFile { get; set; }

    public int Schema { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;

    /// <summary>Width and height of the window.</summary>
    public double[] Size { get; set; } = [];

    /// <summary>Artwork pixels per design unit, so a skin can ship sharp art for high-DPI screens.</summary>
    public double ImageScale { get; set; } = 1;

    public string Body { get; set; } = string.Empty;

    /// <summary>A font family: in the skin's folder for a bundled skin, installed on the computer for others.</summary>
    public string? Font { get; set; }

    /// <summary>The window's shape as SVG path data. Outside it nothing is drawn or clickable.</summary>
    public string Outline { get; set; } = string.Empty;

    public SkinContent Content { get; set; } = new();
    public List<SkinElement> Elements { get; set; } = [];
}

/// <summary>Where the launcher's own pages go.</summary>
public sealed class SkinContent
{
    public double[] Rect { get; set; } = [];

    /// <summary>Optional shape for the opening, as SVG path data.</summary>
    public string? Shape { get; set; }

    /// <summary>
    /// How far the signed-in pages stay from the opening's edges, as [left, top, right, bottom], where a curved shape
    /// would cut into them. Sign-in, which is mostly a picture, still fills the opening.
    /// </summary>
    public double[]? Inset { get; set; }

    /// <summary>The color of the pages' bars and cards, to suit the artwork around them.</summary>
    public string? Surface { get; set; }

    /// <summary>Artwork shown behind the pages, for a skin that only opens up while a page is on show.</summary>
    public SkinFrame? Frame { get; set; }
}

public sealed class SkinFrame
{
    public double[] Rect { get; set; } = [];
    public string Image { get; set; } = string.Empty;

    /// <summary>The window's shape while the frame is on show, for one that reaches outside the skin's own.</summary>
    public string? Outline { get; set; }
}

public sealed class SkinElement
{
    public SkinElementType Type { get; set; }
    public double[] Rect { get; set; } = [];

    /// <summary>What must all be true for the element to be on show. Always on show, if left out.</summary>
    public List<SkinCondition> When { get; set; } = [];

    /// <summary>Movement, for images only. Several add up.</summary>
    public List<SkinAnimation> Animate { get; set; } = [];

    // Buttons
    public string? Action { get; set; }
    public string? Label { get; set; }
    public string? Shape { get; set; }
    public Dictionary<string, string>? Images { get; set; }

    // Text and progress
    public string? Bind { get; set; }
    public string? Empty { get; set; }
    public double FontSize { get; set; } = 12;
    public string Color { get; set; } = "#FFFFFF";
    public SkinTextAlign Align { get; set; }
    public string? Image { get; set; }
    public bool Bold { get; set; }
    public bool Italic { get; set; }

    // Panels
    public string? View { get; set; }
    public string? Accent { get; set; }
    public double RowHeight { get; set; } = 24;

    /// <summary>Where the list's scroll thumb travels.</summary>
    public double[]? Scroll { get; set; }

    /// <summary>
    /// How far rows start from the panel's left edge, as [y, inset] pairs from top to bottom, so a list can
    /// follow a slanted or curved edge.
    /// </summary>
    public double[][]? Insets { get; set; }
}

public sealed class SkinAnimation
{
    public SkinAnimationKind Kind { get; set; }

    /// <summary>How long one round takes.</summary>
    public double Seconds { get; set; } = 4;

    /// <summary>How long it waits between rounds, not showing if it's a pulse or on a path.</summary>
    public double Pause { get; set; }

    /// <summary>How far into its rounds it starts, so that several don't move as one.</summary>
    public double Delay { get; set; }

    /// <summary>How far a floating image goes to each side of its place, as [x, y].</summary>
    public double[]? Move { get; set; }

    /// <summary>The way an image on a path goes, as SVG path data.</summary>
    public string? Path { get; set; }
}

/// <summary>
/// Pulse fades an image in and out, and Path sends one along a line: both are out of sight while animations are off.
/// Float drifts and Spin turns an image that is otherwise in its place.
/// </summary>
public enum SkinAnimationKind { Pulse, Float, Spin, Path }

public enum SkinElementType { Button, Text, Progress, Panel, Image }

/// <summary>Library is the skin's own view of the library and the chosen game; Page is any of the launcher's pages.
/// Playable means that the launch button would do something.</summary>
public enum SkinCondition { Library, Page, Online, Offline, Downloading, Playable }

public enum SkinTextAlign { Left, Center, Right }

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(SkinDefinition))]
internal sealed partial class SkinJsonContext : JsonSerializerContext;
