using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace LANCommander.Launcher.Skins;

/// <summary>
/// A skin.json file as written. A skin is data only: it names artwork, shapes, and actions and values the
/// launcher already has. See docs/SKIN_ENGINE_DESIGN.md. All positions are in the skin's own design units.
/// </summary>
public sealed class SkinDefinition
{
    public int Schema { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;

    /// <summary>Width and height of the window.</summary>
    public double[] Size { get; set; } = [];

    /// <summary>Artwork pixels per design unit, so a skin can ship sharp art for high-DPI screens.</summary>
    public double ImageScale { get; set; } = 1;

    public string Body { get; set; } = string.Empty;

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
}

public sealed class SkinElement
{
    public SkinElementType Type { get; set; }
    public double[] Rect { get; set; } = [];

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
}

public enum SkinElementType { Button, Text, Progress }

public enum SkinTextAlign { Left, Center, Right }

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(SkinDefinition))]
internal sealed partial class SkinJsonContext : JsonSerializerContext;
