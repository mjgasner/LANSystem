using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia.Platform;
using LANCommander.SDK;

namespace LANCommander.Launcher.Skins;

/// <summary>A skin someone can choose. The id is what settings remember.</summary>
public sealed record SkinChoice(string Id, string Title)
{
    public bool IsOwn => Id.StartsWith(SkinLibrary.OwnPrefix, StringComparison.Ordinal);

    public override string ToString() => Title;
}

/// <summary>The skins this launcher has: its own, and those added to the Skins folder beside its settings.</summary>
public static partial class SkinLibrary
{
    internal const string OwnPrefix = "own:";

    private const string Assets = "avares://LANCommander.Launcher/Assets/";
    private const string Kit = "SkinKit";

    private const int MaxFiles = 500;
    private const long MaxUnpackedBytes = 200 * 1024 * 1024;

    private static readonly string[] Bundled = ["Orbital", "Reactor"];

    private static string? _folder;

    /// <summary>Where added skins are, one folder each.</summary>
    public static string Folder
    {
        get => _folder ?? AppPaths.GetConfigPath("Skins");
        internal set => _folder = value;
    }

    public static IReadOnlyList<SkinChoice> List()
    {
        var own = Directory.Exists(Folder)
            ? Directory.GetDirectories(Folder)
                .Where(d => !Path.GetFileName(d).StartsWith('.') && File.Exists(Path.Combine(d, "skin.json")))
                .Select(d => new SkinChoice(OwnPrefix + Path.GetFileName(d), TitleOf(d)))
                .OrderBy(c => c.Title, StringComparer.CurrentCultureIgnoreCase)
            : Enumerable.Empty<SkinChoice>();

        return [.. Bundled.Select(name => new SkinChoice(name, name)), .. own];
    }

    /// <summary>The folder of an added skin, or null for a bundled one.</summary>
    public static string? PathOf(string id) => id.StartsWith(OwnPrefix, StringComparison.Ordinal)
        ? Path.Combine(Folder, Path.GetFileName(id[OwnPrefix.Length..]))
        : null;

    /// <summary>Loads a skin by its id, or by the full path of a folder.</summary>
    /// <exception cref="SkinException">The skin is missing, malformed or unsafe to use.</exception>
    public static Skin Load(string id, double pixelsPerUnit = double.MaxValue) => Skin.Load(PathOf(id) is { } path ? Path.GetFullPath(path) : id, pixelsPerUnit);

    /// <summary>
    /// Adds the skin in a .zip file, with its skin.json at the top or in one folder. Only artwork and skin.json are
    /// unpacked, and only if the skin can be used.
    /// </summary>
    /// <remarks>Call on the UI thread: Avalonia's shapes, which loading a skin reads, only work there.</remarks>
    /// <exception cref="SkinException">The file holds no usable skin.</exception>
    public static async Task<SkinChoice> AddAsync(string zipPath)
    {
        var temporary = Path.Combine(Folder, $".adding-{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(temporary);

            try
            {
                await Task.Run(() => Unpack(zipPath, temporary));
            }
            catch (InvalidDataException ex)
            {
                throw new SkinException("This isn't a .zip file.", ex);
            }

            string name;

            using (var skin = Skin.Load(temporary, 1))
                name = skin.Definition.Name;

            var folderName = NotInFolderName().Replace(name, "-").Trim('-') is { Length: > 0 } safe ? safe : "Skin";
            var target = Path.Combine(Folder, folderName);

            // Never over one that is there: it may hold somebody's work
            for (var i = 2; Directory.Exists(target); i++)
                target = Path.Combine(Folder, $"{folderName}-{i}");

            Directory.Move(temporary, target);

            return new SkinChoice(OwnPrefix + Path.GetFileName(target), TitleOf(target));
        }
        finally
        {
            if (Directory.Exists(temporary))
                Directory.Delete(temporary, true);
        }
    }

    private static void Unpack(string zipPath, string folder)
    {
        using var zip = ZipFile.OpenRead(zipPath);

        if (zip.Entries.Count > MaxFiles)
            throw new SkinException($"The file holds more than {MaxFiles} files.");

        var definition = zip.Entries.Where(e => e.Name == "skin.json").MinBy(e => e.FullName.Length)
                         ?? throw new SkinException("The file holds no skin.json.");

        var root = definition.FullName[..^"skin.json".Length];
        var left = MaxUnpackedBytes;

        foreach (var entry in zip.Entries)
        {
            // By bare name, so an entry can't be written anywhere else
            if (!entry.FullName.StartsWith(root, StringComparison.Ordinal) || entry.FullName[root.Length..] is not { } file ||
                file != "skin.json" && !Skin.IsImageName(file))
                continue;

            using var source = entry.Open();
            using var target = File.Create(Path.Combine(folder, file));

            // Counted as it unpacks: the sizes written in the file can be wrong
            var buffer = new byte[81920];

            for (int read; (read = source.Read(buffer)) > 0;)
            {
                if ((left -= read) < 0)
                    throw new SkinException("The file unpacks to too much.");

                target.Write(buffer, 0, read);
            }
        }
    }

    /// <summary>Writes the kit for making skins: the rules, the format's schema, and a starter skin to copy.</summary>
    public static void ExportKit(Stream destination)
    {
        using var zip = new ZipArchive(destination, ZipArchiveMode.Create, leaveOpen: true);

        var root = new Uri($"{Assets}{Kit}/");

        foreach (var asset in AssetLoader.GetAssets(root, null).OrderBy(a => a.AbsolutePath, StringComparer.Ordinal))
        {
            var name = Uri.UnescapeDataString(asset.AbsolutePath)[root.AbsolutePath.Length..];

            using var source = AssetLoader.Open(asset);
            using var target = zip.CreateEntry($"lan-system-skin-kit/{name}").Open();

            source.CopyTo(target);
        }
    }

    private static string TitleOf(string folder)
    {
        try
        {
            using var stream = File.OpenRead(Path.Combine(folder, "skin.json"));
            using var json = JsonDocument.Parse(stream);

            if (json.RootElement.GetProperty("name").GetString() is { Length: > 0 and <= 80 } name)
                return name;
        }
        catch (Exception)
        {
            // Listed all the same, so that choosing it says what is wrong
        }

        return Path.GetFileName(folder);
    }

    [GeneratedRegex(@"[^\w-]+")]
    private static partial Regex NotInFolderName();
}
