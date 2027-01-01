namespace LANCommander.Launcher.Settings;

public class WindowSettings
{
    public bool Maximized { get; set; } = false;
    public bool BigScreenMode { get; set; } = false;
    /// <summary>The chosen skin. None for the standard window.</summary>
    public string? Skin { get; set; }

    /// <summary>Whether a skin may move. Off for older computers.</summary>
    public bool SkinAnimations { get; set; } = true;

    public int Width { get; set; } = 1024;
    public int Height { get; set; } = 768;
    public int X { get; set; } = 0;
    public int Y { get; set; } = 0;
}