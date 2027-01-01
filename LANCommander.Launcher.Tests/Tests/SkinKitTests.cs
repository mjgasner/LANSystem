using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using LANCommander.Launcher.Fixtures;
using LANCommander.Launcher.Skins;
using LANCommander.Launcher.Views;
using LANCommander.Launcher.Views.Components;
using LANCommander.SDK.Providers;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LANCommander.Launcher.Tests.Tests;

/// <summary>The kit people give to an AI agent to make a skin, and the way the result comes back in.</summary>
public sealed class SkinKitTests : IDisposable
{
    private static readonly string Assets = Path.Combine(SourceFolder(), "..", "..", "LANCommander.Launcher", "Assets");
    private static readonly string Kit = Path.Combine(Assets, "SkinKit");

    private readonly string _scratch = Directory.CreateTempSubdirectory("skin-kit").FullName;
    private readonly string _folder = SkinLibrary.Folder;

    public SkinKitTests() => SkinLibrary.Folder = Path.Combine(_scratch, "Skins");

    public void Dispose()
    {
        SkinLibrary.Folder = _folder;
        Directory.Delete(_scratch, true);
    }

    private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    /// <summary>After changing the format, run this with UPDATE_SKIN_SCHEMA=1, and change RULES.md by hand.</summary>
    [Fact]
    public void SchemaMatchesTheFormat()
    {
        var file = Path.Combine(Kit, "skin.schema.json");

        if (Environment.GetEnvironmentVariable("UPDATE_SKIN_SCHEMA") == "1")
            File.WriteAllText(file, SkinSchema.Create());

        Assert.Equal(SkinSchema.Create(), File.ReadAllText(file).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void RulesCoverTheWholeFormat()
    {
        var rules = File.ReadAllText(Path.Combine(Kit, "RULES.md"));

        var words = SkinActions.All.Concat(SkinViews.All).Concat(SkinValues.Text).Concat(SkinValues.Progress)
            .Concat(Enum.GetNames<SkinCondition>().Concat(Enum.GetNames<SkinAnimationKind>()).Concat(Enum.GetNames<SkinElementType>()).Select(n => n.ToLowerInvariant()))
            .Concat(new[] { typeof(SkinDefinition), typeof(SkinContent), typeof(SkinFrame), typeof(SkinElement), typeof(SkinAnimation) }
                .SelectMany(t => t.GetProperties()).Where(p => p.Name != nameof(SkinDefinition.SchemaFile)).Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..]));

        Assert.Empty(words.Distinct().Where(w => !rules.Contains($"`{w}`")));

        // Every number the checker uses is explained
        var check = File.ReadAllText(Path.Combine(SourceFolder(), "..", "..", "LANCommander.Launcher", "Skins", "SkinCheck.cs"));

        Assert.Empty(Regex.Matches(check, "Advice\\(\"(S\\d+)\"").Select(m => m.Groups[1].Value).Distinct().Where(s => !rules.Contains($"| {s} |")));
    }

    [AvaloniaFact]
    public void StarterAndOrbitalMeetTheStandards()
    {
        foreach (var skin in new[] { Path.Combine(Kit, "starter"), Path.Combine(Assets, "Skins", "Orbital") })
        {
            var result = SkinCheck.Run(skin, Path.Combine(_scratch, "check"));

            Assert.True(result is { Problem: null, Advice.Count: 0 }, result.Describe());
            Assert.Equal(["check.txt", "preview-map.png", "preview-page.png", "preview.png"], Directory.GetFiles(Path.Combine(_scratch, "check")).Select(Path.GetFileName).Order());
        }
    }

    [AvaloniaFact]
    public void CheckNamesWhatIsWrong()
    {
        var folder = CopyStarter();

        void Expect(string from, string to, string message)
        {
            var file = Path.Combine(folder, "skin.json");
            var before = File.ReadAllText(file);

            Assert.Contains(from, before);
            File.WriteAllText(file, new Regex(Regex.Escape(from)).Replace(before, to, 1));
            Assert.Contains(message, SkinCheck.Run(folder).Describe());
            File.WriteAllText(file, before);
        }

        Expect("\"nav.depot\"", "\"nav.nowhere\"", "elements[1] (button nav.nowhere): unknown action 'nav.nowhere'");
        Expect("\"action\": \"nav.depot\"", "\"action\": \"nav.library\"", "[S3] no button for nav.depot");
        Expect("\"action\": \"skin.animations\"", "\"action\": \"library.installed\"", "[S9]");
        Expect("\"fontSize\": 14", "\"fontSize\": 9", "[S7]");
        Expect("\"color\": \"#E9FFF8\"", "\"color\": \"#102030\"", "[S8]");

        // The same picture, moving over the middle
        Expect("\"M 1500 720 C", "\"M 700 400 L 1500 720 C", "(image bubble.png) moves over the frame");

        File.Copy(Path.Combine(folder, "bar.png"), Path.Combine(folder, "left-over.png"));
        Assert.Contains("left-over.png", SkinCheck.Run(folder).Describe());
    }

    [AvaloniaFact]
    public async Task ExportedKitIsCompleteAndItsSkinCanBeAdded()
    {
        var exported = Path.Combine(_scratch, "kit.zip");

        using (var stream = File.Create(exported))
            SkinLibrary.ExportKit(stream);

        ZipFile.ExtractToDirectory(exported, _scratch);

        var kit = Path.Combine(_scratch, "lan-system-skin-kit");
        string[] Files(string root) => Directory.GetFiles(root, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(root, f)).Where(f => !f.EndsWith(".pyc")).Order().ToArray();

        Assert.Equal(Files(Kit), Files(kit));

        // Zipped with the folder in it, and things a skin doesn't need
        var zip = Path.Combine(_scratch, "tidepool.zip");
        ZipFile.CreateFromDirectory(Path.Combine(kit, "starter"), zip, CompressionLevel.Fastest, includeBaseDirectory: true);

        var (first, second) = (await SkinLibrary.AddAsync(zip), await SkinLibrary.AddAsync(zip));

        Assert.Equal(("own:Tidepool", "own:Tidepool-2"), (first.Id, second.Id));
        Assert.Equal(["Orbital", "Reactor", first.Id, second.Id], SkinLibrary.List().Select(c => c.Id));
        Assert.DoesNotContain(Directory.GetFiles(SkinLibrary.PathOf(first.Id)!), f => f.EndsWith(".py"));

        SkinLibrary.Load(first.Id).Dispose();
    }

    [AvaloniaFact]
    public async Task UnusableFilesAreNotAdded()
    {
        string Zip(Action<ZipArchive> fill)
        {
            var path = Path.Combine(_scratch, $"{Guid.NewGuid():N}.zip");

            using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
            fill(zip);

            return path;
        }

        var starter = Path.Combine(Kit, "starter");

        void AddAll(ZipArchive zip, Func<string, bool> which)
        {
            foreach (var file in Directory.GetFiles(starter).Where(f => which(Path.GetFileName(f))))
                zip.CreateEntryFromFile(file, Path.GetFileName(file), CompressionLevel.NoCompression);
        }

        var notZip = Path.Combine(_scratch, "not.zip");
        File.WriteAllText(notZip, "hello");

        await Assert.ThrowsAsync<SkinException>(() => SkinLibrary.AddAsync(notZip));
        await Assert.ThrowsAsync<SkinException>(() => SkinLibrary.AddAsync(Zip(z => AddAll(z, f => f != "skin.json"))));
        await Assert.ThrowsAsync<SkinException>(() => SkinLibrary.AddAsync(Zip(z => AddAll(z, f => f != "body.jpg"))));
        Assert.Empty(Directory.GetDirectories(SkinLibrary.Folder));

        // An entry that points outside the folder is left out
        await SkinLibrary.AddAsync(Zip(z =>
        {
            AddAll(z, f => !f.EndsWith(".py"));
            z.CreateEntryFromFile(Path.Combine(starter, "bar.png"), "../escaped.png");
        }));

        Assert.Empty(Directory.GetFiles(_scratch, "escaped.png", SearchOption.AllDirectories));
    }

    [AvaloniaFact]
    public void SkinIsChosenInSettingsAndRemembered()
    {
        using var context = FixtureContext.Create();
        SkinLibrary.Folder = Path.Combine(_scratch, "Skins");

        var broken = Path.Combine(SkinLibrary.Folder, "Broken");
        Directory.CreateDirectory(broken);
        File.WriteAllText(Path.Combine(broken, "skin.json"), "{ \"name\": \"Half done\" }");

        context.Shell.SettingsViewModel.Load();

        var window = context.ShellWindow(context.Shell.SettingsViewModel);
        window.Show();
        FixtureHost.Settle(window);

        var picker = window.GetVisualDescendants().OfType<SkinPicker>().Single();
        var choices = picker.FindControl<ComboBox>("Choices")!;
        var message = picker.FindControl<SelectableTextBlock>("Message")!;
        var settings = App.Services!.GetRequiredService<SettingsProvider<Settings.Settings>>();

        void Choose(string id) => choices.SelectedItem = choices.Items.OfType<SkinChoice>().Single(c => c.Id == id);

        window.Position = new PixelPoint(5000, 5000);
        Choose("Orbital");
        Assert.True(window.IsSkinned);

        var screen = window.Screens.Primary!.WorkingArea;
        Assert.True(screen.Contains(new PixelRect(window.Position, PixelSize.FromSize(new Size(window.Width, window.Height), window.RenderScaling))), $"{window.Position} on {screen}");
        Assert.Equal("Orbital", settings.CurrentValue.Window.Skin);

        Choose("own:Broken");
        Assert.Contains("Half done can't be used", message.Text);
        Assert.True(window.IsSkinned);
        Assert.Equal("Orbital", settings.CurrentValue.Window.Skin);
        Assert.Equal("Orbital", ((SkinChoice)choices.SelectedItem!).Id);

        Choose(string.Empty);
        Assert.False(window.IsSkinned);
        Assert.Null(settings.CurrentValue.Window.Skin);

        window.ExitApplication();
    }

    private string CopyStarter()
    {
        var folder = Path.Combine(_scratch, "starter");
        Directory.CreateDirectory(folder);

        foreach (var file in Directory.GetFiles(Path.Combine(Kit, "starter")))
            File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));

        return folder;
    }
}
