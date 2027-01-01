using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LANCommander.Launcher.Fixtures;
using LANCommander.Launcher.Skins;
using LANCommander.Launcher.ViewModels;
using LANCommander.Launcher.Views;
using Xunit;

namespace LANCommander.Launcher.Tests.Tests;

public class SkinTests
{
    private static Stream Bundled(string file) =>
        AssetLoader.Open(new Uri($"avares://LANCommander.Launcher/Assets/Skins/Reactor/{file}"));

    /// <summary>The bundled skin with its skin.json changed.</summary>
    private static Skin LoadEdited(Action<JsonNode> edit)
    {
        using var stream = Bundled("skin.json");
        var json = JsonNode.Parse(stream)!;

        edit(json);

        return Skin.Load(file => file == "skin.json" ? new MemoryStream(Encoding.UTF8.GetBytes(json.ToJsonString())) : Bundled(file));
    }

    private static readonly Dictionary<string, Action<JsonNode>> BadSkins = new()
    {
        { "newer schema", json => json["schema"] = 2 },
        { "unknown property", json => json["script"] = "calc.exe" },
        { "unknown action", json => json["elements"]![0]!["action"] = "process.start" },
        { "unknown value", json => json["elements"]!.AsArray().Last()!["bind"] = "auth.token" },
        { "file outside the package", json => json["body"] = "../../secret.png" },
        { "missing artwork", json => json["body"] = "missing.png" },
        { "artwork that isn't an image", json => json["body"] = "skin.json" },
        { "broken outline", json => json["outline"] = "M 0 0 Q banana" },
        { "no outline", json => json["outline"] = null },
        { "element outside the window", json => json["elements"]![0]!["rect"] = new JsonArray(1210, 0, 50, 50) },
        { "opening too small", json => json["content"]!["rect"] = new JsonArray(0, 0, 100, 100) },
        { "no way to close the window", json => json["elements"]!.AsArray().RemoveAll(e => (string?)e!["action"] == SkinActions.Close) },
        { "inset leaving no room", json => json["content"]!["inset"] = new JsonArray(500, 0, 500, 0) },
        { "surface that isn't a color", json => json["content"]!["surface"] = "mostly blue" },
        { "unknown condition", json => json["elements"]![0]!["when"] = new JsonArray("raining") },
        { "animated button", json => json["elements"]![0]!["animate"] = new JsonArray(new JsonObject { ["kind"] = "pulse" }) },
        { "flashing image", json => json["elements"]!.AsArray().Add(new JsonObject { ["type"] = "image", ["image"] = (string)json["body"]!, ["rect"] = new JsonArray(0, 0, 50, 50), ["animate"] = new JsonArray(new JsonObject { ["kind"] = "pulse", ["seconds"] = 0.1 }) }) },
        { "null elements", json => json["elements"] = null },
    };

    [AvaloniaFact]
    public void BadSkinsAreRefused()
    {
        LoadEdited(_ => { }).Dispose();

        foreach (var (problem, edit) in BadSkins)
            Assert.True(Record.Exception(() => LoadEdited(edit)) is SkinException, $"accepted or crashed on: {problem}");
    }

    [AvaloniaTheory]
    [InlineData("NoSuchSkin")]
    [InlineData("../Reactor")]
    [InlineData("/no/such/folder")]
    public void MissingSkinIsRefused(string name) => Assert.Throws<SkinException>(() => Skin.Load(name));

    [AvaloniaFact]
    public void UnusableRequestedSkinLeavesTheStandardWindow()
    {
        using var context = FixtureContext.Create();
        var window = context.ShellWindow(context.Shell.LibraryViewModel);

        Environment.SetEnvironmentVariable(MainWindow.SkinVariable, "NoSuchSkin");

        try
        {
            window.ApplyRequestedSkin(null);
        }
        finally
        {
            Environment.SetEnvironmentVariable(MainWindow.SkinVariable, null);
        }

        window.Show();

        Assert.False(window.IsSkinned);
        Assert.True(window.FindControl<Grid>("TitleBar")!.IsVisible);

        window.ExitApplication();
    }

    [AvaloniaFact]
    public void ButtonsWorkInsideTheirShapeOnly()
    {
        using var context = FixtureContext.Create();
        var window = Show(context);

        Click(window, new Point(104, 444));
        Assert.IsType<DownloadQueueViewModel>(context.Shell.ContentView);

        // Inside the Settings button's bounds, but in the gap beside its curved edge
        Click(window, new Point(20, 330));
        Assert.IsType<DownloadQueueViewModel>(context.Shell.ContentView);

        Click(window, new Point(40, 380));
        Assert.IsType<SettingsViewModel>(context.Shell.ContentView);

        window.ExitApplication();
    }

    [AvaloniaFact]
    public void ShellButtonsAreOffUntilSignedIn()
    {
        using var context = FixtureContext.Create();
        var window = context.MainWindow(context.Main.LoginViewModel);

        window.ApplySkin(Skin.Load("Reactor"));
        window.Show();

        var enabled = Buttons(window).Where(b => b.IsEffectivelyEnabled).Select(b => b.Action);

        Assert.Equal([SkinActions.Close, SkinActions.Minimize], enabled.Order());

        window.ExitApplication();
    }

    [AvaloniaFact]
    public void DisplayShowsWhenTheLauncherIsOffline()
    {
        using var context = FixtureContext.Create();
        var window = context.ShellWindow(context.Shell.LibraryViewModel);

        window.ApplySkin(Skin.Load("Reactor"));
        window.Show();

        bool Shows(string text) => window.GetVisualDescendants().OfType<SkinLayer>().Single()
            .GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text);

        Assert.True(Shows("READY"));

        context.Shell.SetOfflineMode(true);
        Assert.True(Shows("OFFLINE"));

        context.Shell.SetOfflineMode(false);
        Assert.True(Shows("READY"));

        window.ExitApplication();
    }

    [AvaloniaFact]
    public void MaximizingSetsTheSkinAsideAndRemovingItRestoresTheWindow()
    {
        using var context = FixtureContext.Create();
        var window = context.ShellWindow(context.Shell.LibraryViewModel);
        var (width, minWidth) = (window.Width, window.MinWidth);

        window.ApplySkin(Skin.Load("Reactor"));
        window.Show();
        Assert.True(window.IsSkinned);

        window.WindowState = WindowState.Maximized;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1220, window.Width);
        Assert.False(window.IsSkinned);
        Assert.True(window.FindControl<Grid>("TitleBar")!.IsVisible);

        window.WindowState = WindowState.Normal;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((1220, 760), (window.Width, window.Height));
        Assert.True(window.IsSkinned);
        Assert.False(window.FindControl<Grid>("TitleBar")!.IsVisible);

        window.RemoveSkin();

        Assert.False(window.IsSkinned);
        Assert.Empty(Buttons(window));
        Assert.True(window.FindControl<Grid>("TitleBar")!.IsVisible);
        Assert.Equal(default, window.FindControl<ContentControl>("MainContent")!.Margin);
        Assert.Equal((width, minWidth), (window.Width, window.MinWidth));

        window.ExitApplication();
    }

    /// <summary>The polygons given to Windows must match the outline Avalonia draws, holes included.</summary>
    [AvaloniaFact]
    public void WindowsRegionMatchesTheOutline()
    {
        using var skin = Skin.Load("Reactor");
        const double scale = 1.5;

        var outline = skin.Outline(scale);
        var (points, counts) = WindowRegion.Flatten(skin.Definition.Outline, scale);

        Assert.Equal(5, counts.Count);

        var mismatches = 0;

        for (var x = 7; x < skin.Size.Width * scale; x += 24)
        for (var y = 7; y < skin.Size.Height * scale; y += 24)
        {
            if (Winds(points, counts, x, y) != outline.FillContains(new Point(x, y)))
                mismatches++;
        }

        // A sample can land on the edge itself, where rounding to whole pixels decides
        Assert.True(mismatches <= 5, $"{mismatches} points differ");
        Assert.False(Winds(points, counts, 1180 * scale, 450 * scale), "the cutout on the right is filled in");
        Assert.False(Winds(points, counts, 110 * scale, 180 * scale), "the gap on the left is filled in");
    }

    private static bool Winds(List<WindowRegion.Point> points, List<int> counts, double x, double y)
    {
        var (winding, start) = (0, 0);

        foreach (var count in counts)
        {
            for (var i = 0; i < count; i++)
            {
                var (a, b) = (points[start + i], points[start + (i + 1) % count]);

                if (a.Y <= y == b.Y <= y || a.X + (y - a.Y) * (b.X - a.X) / (b.Y - a.Y) <= x)
                    continue;

                winding += b.Y > a.Y ? 1 : -1;
            }

            start += count;
        }

        return winding != 0;
    }

    private static MainWindow Show(FixtureContext context)
    {
        var window = context.ShellWindow(context.Shell.LibraryViewModel);

        window.ApplySkin(Skin.Load("Reactor"));
        window.Show();
        FixtureHost.Settle(window);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();

        return window;
    }

    private static void Click(Window window, Point point)
    {
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static List<SkinButton> Buttons(Window window) => window.GetVisualDescendants().OfType<SkinButton>().ToList();
}
