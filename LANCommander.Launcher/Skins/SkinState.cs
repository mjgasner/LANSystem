using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Input;
using Avalonia.Threading;
using LANCommander.Launcher.Services;
using LANCommander.Launcher.ViewModels;

namespace LANCommander.Launcher.Skins;

/// <summary>What a skin's buttons may do. Anything else in a package is refused.</summary>
public static class SkinActions
{
    public const string Minimize = "window.minimize";
    public const string Menu = "window.menu";
    public const string Close = "window.close";
    public const string Library = "nav.library";
    public const string Depot = "nav.depot";
    public const string Downloads = "nav.downloads";
    public const string Settings = "nav.settings";
    public const string Back = "nav.back";
    public const string Refresh = "library.refresh";
    public const string Chat = "chat.open";

    public static readonly IReadOnlySet<string> All = new HashSet<string>
    {
        Minimize, Menu, Close, Library, Depot, Downloads, Settings, Back, Refresh, Chat,
    };
}

/// <summary>What a skin's text and progress bars may show.</summary>
public static class SkinValues
{
    public const string PageTitle = "page.title";
    public const string PlayerName = "player.name";
    public const string Status = "launcher.status";
    public const string DownloadTitle = "download.title";
    public const string DownloadSpeed = "download.speed";
    public const string DownloadProgress = "download.progress";

    public static readonly IReadOnlySet<string> Text = new HashSet<string> { PageTitle, PlayerName, Status, DownloadTitle, DownloadSpeed };
    public static readonly IReadOnlySet<string> Progress = new HashSet<string> { DownloadProgress };
}

/// <summary>
/// The only thing a skin sees of the launcher: the actions and values above, taken from the same view models
/// the standard window binds to.
/// </summary>
internal sealed class SkinState : IDisposable
{
    private readonly MainWindowViewModel _main;
    private readonly INavigationService? _navigation;

    private DownloadQueueViewModel? _downloads;

    /// <summary>Raised on the UI thread when any action or value may have changed.</summary>
    public event Action? Changed;

    public SkinState(MainWindowViewModel main, INavigationService? navigation)
    {
        _main = main;
        _navigation = navigation;

        _main.PropertyChanged += OnChanged;
        Shell.PropertyChanged += OnChanged;
        Shell.Profile.PropertyChanged += OnChanged;

        if (_navigation != null)
            _navigation.PropertyChanged += OnChanged;

        FollowDownloads();
    }

    private ShellViewModel Shell => _main.ShellViewModel;

    public string? Text(string value) => value switch
    {
        SkinValues.PageTitle => _main.IsShellActive ? Shell.ContentViewTitle : null,
        SkinValues.PlayerName => _main.IsShellActive ? Shell.Profile.Alias : null,
        SkinValues.Status => ActiveDownload?.CurrentItem?.Title ?? (_main.IsShellActive && Shell.IsOfflineMode ? "OFFLINE" : null),
        SkinValues.DownloadTitle => ActiveDownload?.CurrentItem?.Title,
        SkinValues.DownloadSpeed => ActiveDownload?.TransferSpeedText,
        _ => null,
    };

    public double Progress(string value) => value switch
    {
        SkinValues.DownloadProgress => Math.Clamp(ActiveDownload?.CurrentProgress ?? 0, 0, 1),
        _ => 0,
    };

    /// <summary>The launcher's own command for an action. Null for the window's, which the window handles.</summary>
    public ICommand? Command(string action) => action switch
    {
        SkinActions.Library => Shell.ShowLibraryCommand,
        SkinActions.Depot => Shell.ShowDepotCommand,
        SkinActions.Downloads => Shell.ShowDownloadQueueCommand,
        SkinActions.Settings => Shell.ShowSettingsCommand,
        SkinActions.Refresh => Shell.RefreshCommand,
        SkinActions.Chat => Shell.OpenChatCommand,
        _ => null,
    };

    public void GoBack() => _navigation?.GoBack();

    public bool IsEnabled(string action) => action switch
    {
        SkinActions.Minimize or SkinActions.Close => true,
        // The rest belong to the shell, whose pages don't exist until someone has signed in
        _ when !_main.IsShellActive => false,
        SkinActions.Library => Shell.AreUserLibrariesEnabled,
        SkinActions.Refresh => !Shell.IsOfflineMode && !Shell.IsSyncing,
        SkinActions.Back => _navigation?.CanGoBack == true,
        _ => true,
    };

    public bool IsSelected(string action) => _main.IsShellActive && action switch
    {
        SkinActions.Library => Shell.ContentView is LibraryViewModel || Shell.IsLibraryRail,
        SkinActions.Depot => Shell.IsDepotRail || Shell.IsDepotBrowseRail,
        SkinActions.Downloads => Shell.ContentView is DownloadQueueViewModel,
        SkinActions.Settings => Shell.ContentView is SettingsViewModel,
        _ => false,
    };

    public void Dispose()
    {
        _main.PropertyChanged -= OnChanged;
        Shell.PropertyChanged -= OnChanged;
        Shell.Profile.PropertyChanged -= OnChanged;

        if (_navigation != null)
            _navigation.PropertyChanged -= OnChanged;

        if (_downloads != null)
            _downloads.PropertyChanged -= OnChanged;
    }

    private DownloadQueueViewModel? ActiveDownload =>
        _main.IsShellActive && Shell.DownloadQueue is { HasActiveDownload: true } downloads ? downloads : null;

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnChanged(sender, e));
            return;
        }

        FollowDownloads();
        Changed?.Invoke();
    }

    /// <summary>Every sign-in builds a new download queue, so listen to whichever is current.</summary>
    private void FollowDownloads()
    {
        var current = Shell.DownloadQueue;

        if (ReferenceEquals(current, _downloads))
            return;

        if (_downloads != null)
            _downloads.PropertyChanged -= OnChanged;

        _downloads = current;

        if (_downloads != null)
            _downloads.PropertyChanged += OnChanged;
    }
}
