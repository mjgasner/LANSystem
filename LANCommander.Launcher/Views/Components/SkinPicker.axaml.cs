using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LANCommander.Launcher.Helpers;
using LANCommander.Launcher.Skins;
using LANCommander.SDK.Providers;
using Microsoft.Extensions.DependencyInjection;

namespace LANCommander.Launcher.Views.Components;

/// <summary>Chooses the window's skin, adds skins, and exports the kit for making them. Takes effect at once, without Save.</summary>
public partial class SkinPicker : UserControl
{
    private static readonly SkinChoice Standard = new(string.Empty, "None (standard window)");

    private bool _filling;

    public SkinPicker()
    {
        InitializeComponent();
        Fill();
    }

    private static SettingsProvider<Settings.Settings>? SettingsProvider => App.Services?.GetService<SettingsProvider<Settings.Settings>>();

    private MainWindow? MainWindow => TopLevel.GetTopLevel(this) as MainWindow;

    private void Fill()
    {
        _filling = true;

        var chosen = Environment.GetEnvironmentVariable(MainWindow.SkinVariable) is { Length: > 0 } asked ? asked : SettingsProvider?.CurrentValue.Window.Skin;

        SkinChoice[] choices = [Standard, .. SkinLibrary.List()];

        Choices.ItemsSource = choices;
        Choices.SelectedItem = choices.FirstOrDefault(c => c.Id == chosen) ?? Standard;
        Animations.IsChecked = SettingsProvider?.CurrentValue.Window.SkinAnimations;

        _filling = false;
    }

    private void OnChosen(object? sender, SelectionChangedEventArgs e)
    {
        if (!_filling && Choices.SelectedItem is SkinChoice choice)
            Choose(choice);
    }

    private void Choose(SkinChoice choice)
    {
        if (MainWindow is not { } window)
            return;

        try
        {
            window.ChooseSkin(choice == Standard ? null : choice.Id);

            Say(Advice(window, choice));
        }
        catch (Exception ex)
        {
            Say($"{choice.Title} can't be used:\n{ex.Message}");
        }

        Fill();
    }

    /// <summary>What someone making this skin, or trying it, should know. Nothing for the launcher's own.</summary>
    private static string? Advice(MainWindow window, SkinChoice choice)
    {
        if (choice == Standard)
            return null;

        if (!window.IsSkinned)
            return "This screen is too small for the skin, so the standard window is shown.";

        if (choice.IsOwn && SkinCheck.Run(SkinLibrary.PathOf(choice.Id)!) is { Advice.Count: > 0 } check)
            return check.Describe();

        return RenderingOptions.HasSkinRendering ? null : "Restart the launcher once for the smoothest animations.";
    }

    private void OnReload(object? sender, RoutedEventArgs e)
    {
        Fill();

        if (Choices.SelectedItem is SkinChoice choice && choice != Standard)
            Choose(choice);
    }

    private void OnAnimationsChanged(object? sender, RoutedEventArgs e)
    {
        if (!_filling)
            SettingsProvider?.Update(s => s.Window.SkinAnimations = Animations.IsChecked == true);
    }

    private async void OnAdd(object? sender, RoutedEventArgs e) => await Try(async storage =>
    {
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Choose a skin", FileTypeFilter = [new FilePickerFileType("Skin (.zip)") { Patterns = ["*.zip"] }] });

        if (files.FirstOrDefault()?.TryGetLocalPath() is not { } path)
            return;

        var choice = await Task.Run(() => SkinLibrary.Add(path));

        Fill();
        Choose(choice);
    });

    private async void OnOpenFolder(object? sender, RoutedEventArgs e) => await Try(async _ =>
    {
        Directory.CreateDirectory(SkinLibrary.Folder);

        await TopLevel.GetTopLevel(this)!.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(SkinLibrary.Folder));
    });

    private async void OnExport(object? sender, RoutedEventArgs e) => await Try(async storage =>
    {
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export the skin kit", SuggestedFileName = "lan-system-skin-kit.zip", DefaultExtension = "zip", FileTypeChoices = [new FilePickerFileType("Zip file") { Patterns = ["*.zip"] }],
        });

        if (file == null)
            return;

        await using (var stream = await file.OpenWriteAsync())
            SkinLibrary.ExportKit(stream);

        Say("Skin kit exported. Give the file to your AI agent, and start with its README.");
    });

    private async Task Try(Func<IStorageProvider, Task> work)
    {
        try
        {
            if (TopLevel.GetTopLevel(this)?.StorageProvider is { } storage)
                await work(storage);
        }
        catch (Exception ex)
        {
            Say(ex.Message);
        }
    }

    private void Say(string? message)
    {
        Message.Text = message?.TrimEnd();
        Message.IsVisible = !string.IsNullOrEmpty(message);
    }
}
