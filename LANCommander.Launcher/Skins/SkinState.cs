using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Threading;
using LANCommander.Launcher.Services;
using LANCommander.Launcher.ViewModels;
using LANCommander.Launcher.ViewModels.Components;
using LANCommander.SDK.Providers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace LANCommander.Launcher.Skins;

/// <summary>What a skin's buttons may do. Anything else in a package is refused.</summary>
public static class SkinActions
{
    public const string Minimize = "window.minimize";
    public const string Maximize = "window.maximize";
    public const string Menu = "window.menu";
    public const string Close = "window.close";
    public const string Library = "nav.library";
    public const string Depot = "nav.depot";
    public const string Downloads = "nav.downloads";
    public const string ClearDownloads = "download.clear";
    public const string Animations = "skin.animations";
    public const string Settings = "nav.settings";
    public const string Back = "nav.back";
    public const string Refresh = "library.refresh";
    public const string Filter = "library.filter";
    public const string Installed = "library.installed";
    public const string Favorites = "library.favorites";
    public const string Previous = "library.previous";
    public const string Next = "library.next";
    public const string Random = "library.random";
    public const string Search = "library.search";
    public const string Chat = "chat.open";
    public const string LiveChat = "chat.live";
    public const string Primary = "game.primary";
    public const string Play = "game.play";
    public const string Stop = "game.stop";
    public const string GameMenu = "game.menu";
    public const string GamePage = "game.page";
    public const string Manage = "game.manage";
    public const string Verify = "game.verify";
    public const string Folder = "game.folder";
    public const string Manual = "game.manual";
    public const string Favorite = "game.favorite";

    public static readonly IReadOnlySet<string> All = new HashSet<string>
    {
        Minimize, Maximize, Menu, Close, Library, Depot, Downloads, Settings, Back, Refresh, Filter, Installed, Previous,
        Next, Random, Search, Chat, Primary, Play, Stop, GameMenu, GamePage, Manage, Verify, Folder, Manual,
        Favorites, Favorite, ClearDownloads, Animations, LiveChat,
    };
}

/// <summary>What a skin's text and progress bars may show.</summary>
public static class SkinValues
{
    public const string PageTitle = "page.title";
    public const string PlayerName = "player.name";
    public const string Status = "launcher.status";
    public const string ServerStatus = "server.status";
    public const string DownloadTitle = "download.title";
    public const string DownloadSpeed = "download.speed";
    public const string DownloadDetail = "download.detail";
    public const string DownloadRemaining = "download.remaining";
    public const string DownloadQueue = "download.queue";
    public const string DownloadProgress = "download.progress";
    public const string LibraryCount = "library.count";
    public const string LibraryInstalled = "library.installed";
    public const string LibraryFilter = "library.filter";
    public const string LibraryPosition = "library.position";
    public const string PlayTime = "library.playTime";
    public const string ChatPeople = "chat.people";
    public const string PlayersPlaying = "players.playing";
    public const string GameTitle = "game.title";
    public const string GamePrimary = "game.primary";
    public const string GameGenres = "game.genres";
    public const string GameReleased = "game.released";
    public const string GamePlayers = "game.players";
    public const string GameSize = "game.size";
    public const string GameLastPlayed = "game.lastPlayed";

    public static readonly IReadOnlySet<string> Text = new HashSet<string>
    {
        PageTitle, PlayerName, Status, ServerStatus, DownloadTitle, DownloadSpeed, DownloadDetail, DownloadRemaining, DownloadQueue, LibraryCount,
        LibraryInstalled, LibraryFilter, LibraryPosition, PlayTime, ChatPeople, PlayersPlaying, GameTitle, GamePrimary, GameGenres,
        GameReleased, GamePlayers, GameSize, GameLastPlayed,
    };

    public static readonly IReadOnlySet<string> Progress = new HashSet<string> { DownloadProgress };
}

/// <summary>The live panels a skin may place.</summary>
public static class SkinViews
{
    public const string LibraryList = "library.list";
    public const string LibrarySearch = "library.search";
    public const string RecentlyPlayed = "library.recent";
    public const string MostPlayed = "library.mostPlayed";
    public const string Favorites = "library.favorites";
    public const string GameCover = "game.cover";
    public const string Playing = "players.playing";
    public const string DownloadRing = "download.ring";
    public const string DownloadGraph = "download.graph";
    public const string Chat = "chat.live";

    public static readonly IReadOnlySet<string> All = new HashSet<string>
    {
        LibraryList, LibrarySearch, RecentlyPlayed, MostPlayed, Favorites, GameCover, Playing, DownloadRing, DownloadGraph, Chat,
    };
}

/// <summary>
/// The only thing a skin sees of the launcher: the actions, values and views above, taken from the same view
/// models the standard window binds to.
/// </summary>
internal sealed class SkinState : IDisposable
{
    /// <summary>Long enough that holding an arrow key down the list doesn't load every game on the way.</summary>
    private static readonly TimeSpan OpenDelay = TimeSpan.FromMilliseconds(200);

    private readonly MainWindowViewModel _main;
    private readonly INavigationService? _navigation;
    private readonly PresenceService? _presence;
    private readonly SettingsProvider<Settings.Settings>? _settings;
    private readonly bool _showsLibrary;
    private readonly DispatcherTimer _openTimer;

    /// <summary>View models that come and go with sign-ins and games, listened to while they're current.</summary>
    private List<INotifyPropertyChanged> _followed = [];

    private ViewModelBase? _lastContent;
    private bool _showGamePage;
    private bool _disposed;

    /// <summary>The game already asked for since the library came on show, so one that can't be opened isn't retried forever.</summary>
    private Guid _requested;

    /// <summary>The game last chosen. Filling the list again clears its selection, sometimes before the choice has opened.</summary>
    private Guid _chosen;

    /// <summary>A game to choose as soon as the list has it.</summary>
    private Guid _wanted;

    private INotifyCollectionChanged? _followedGames;
    private bool _listChanged;

    private IReadOnlyList<GameItemViewModel>? _historyFor;
    private string? _historyAt;

    /// <summary>Raised on the UI thread when any action or value may have changed.</summary>
    public event Action? Changed;

    /// <param name="showsLibrary">The skin has panels for the library and its games, so their pages stay closed.</param>
    public SkinState(MainWindowViewModel main, INavigationService? navigation, bool showsLibrary = false)
    {
        _main = main;
        _navigation = navigation;
        _showsLibrary = showsLibrary;
        _presence = App.Services?.GetService<PresenceService>();
        _settings = App.Services?.GetService<SettingsProvider<Settings.Settings>>();

        PlaySessionTracker.Changed += OnPlayingChanged;

        _openTimer = new DispatcherTimer { Interval = OpenDelay };
        _openTimer.Tick += (_, _) => OpenSelected();

        _main.PropertyChanged += OnChanged;
        Shell.PropertyChanged += OnChanged;
        Shell.Profile.PropertyChanged += OnChanged;

        if (_navigation != null)
            _navigation.PropertyChanged += OnChanged;

        if (_presence != null)
            _presence.Changed += OnPresenceChanged;

        Refresh();
    }

    private ShellViewModel Shell => _main.ShellViewModel;

    /// <summary>Null until someone has signed in.</summary>
    public LibraryViewModel? Library => _main.IsShellActive ? Shell.LibraryViewModel : null;

    public ChatWindowViewModel? Chat => _main.IsShellActive ? Shell.Chat : null;

    /// <summary>The library game on show, once one has been opened.</summary>
    public GameDetailViewModel? Game => Library != null && Shell.GameDetailViewModel is { } game && game.Id != Guid.Empty ? game : null;

    /// <summary>Whether the skin's own library panels are on show, rather than one of the launcher's pages.</summary>
    public bool IsLibraryMode => _showsLibrary && !_showGamePage && IsLibraryContent;

    /// <summary>The library, or a game opened from it.</summary>
    private bool IsLibraryContent => _main.IsShellActive &&
        (Shell.ContentView is LibraryViewModel || Shell.ContentView is GameDetailViewModel { FromLibrary: true } and not DepotGameDetailViewModel);

    public IReadOnlyList<SkinPlayedGame> History { get; private set; } = [];

    public IReadOnlyList<SDK.Models.UserPresence> Playing => _main.IsShellActive ? _seededPlaying ?? _presence?.Everyone ?? [] : [];

    private IReadOnlyList<SDK.Models.UserPresence>? _seededPlaying;

    public DateTime Now => _seededNow ?? DateTime.Now;

    private DateTime? _seededNow;

    /// <summary>How far the current download is, from 0 to 1. Null when there is none.</summary>
    public double? DownloadProgress => ActiveDownload == null ? null : Progress(SkinValues.DownloadProgress);

    /// <summary>The current download's speed over its last moments, oldest first. Null when there is none.</summary>
    public IReadOnlyList<double>? DownloadSpeeds => ActiveDownload == null ? null : ActiveDownload.CurrentItem?.SpeedHistory ?? [];

    /// <summary>Animations are on, and there is no game being played that could use the computer's attention.</summary>
    public bool IsAnimated => _settings?.CurrentValue.Window.SkinAnimations == true && !PlaySessionTracker.IsAnyActive;

    public bool Is(SkinCondition condition) => condition switch
    {
        SkinCondition.Library => IsLibraryMode,
        SkinCondition.Page => !IsLibraryMode,
        SkinCondition.Online => _main.IsShellActive && !Shell.IsOfflineMode,
        SkinCondition.Offline => !_main.IsShellActive || Shell.IsOfflineMode,
        SkinCondition.Downloading => ActiveDownload != null,
        SkinCondition.Playable => IsEnabled(SkinActions.Primary),
        _ => false,
    };

    public string? Text(string value) => value switch
    {
        SkinValues.PageTitle => _main.IsShellActive ? Shell.ContentViewTitle : null,
        SkinValues.PlayerName => _main.IsShellActive ? Shell.Profile.Alias : null,
        SkinValues.Status => ActiveDownload?.CurrentItem?.Title ?? (_main.IsShellActive && Shell.IsOfflineMode ? "OFFLINE" : null),
        SkinValues.ServerStatus => !_main.IsShellActive ? "Not signed in" : Shell.IsOfflineMode ? "Offline" : "Online",
        SkinValues.DownloadTitle => ActiveDownload?.CurrentItem?.Title,
        SkinValues.DownloadSpeed => ActiveDownload?.TransferSpeedText,
        SkinValues.DownloadDetail => ActiveDownload?.CurrentProgressText,
        SkinValues.DownloadRemaining => ActiveDownload?.TimeRemainingText,
        SkinValues.DownloadQueue => QueueText(),
        SkinValues.LibraryCount => Library?.Games.Count.ToString("N0"),
        SkinValues.LibraryInstalled => Library?.Games.Count(g => g.IsInstalled).ToString("N0"),
        SkinValues.LibraryFilter => Library is not { } library ? null : library.SelectedGenre?.Name ?? (library.ShowFavoritesOnly ? "Favorites" : library.ShowInstalledOnly ? "Installed" : "All Games"),
        SkinValues.LibraryPosition => Position() is >= 0 and var index ? $"{index + 1:N0} / {Library!.Games.Count:N0}" : null,
        SkinValues.PlayTime => SkinPlayHistory.Hours(TimeSpan.FromTicks(History.Sum(g => g.Played.Ticks))),
        SkinValues.ChatPeople => Chat?.RoomPeople switch { null or 0 => null, 1 => "Just you", var people => $"{people} people" },
        SkinValues.PlayersPlaying => Playing.Count.ToString("N0"),
        SkinValues.GameTitle => Game?.Title,
        SkinValues.GamePrimary => Game is { } game ? PrimaryLabel(game.ActionBar) : null,
        SkinValues.GameGenres => Game?.Genres,
        SkinValues.GameReleased => Game?.ReleaseYear,
        SkinValues.GamePlayers => Game?.PlayersText.ReplaceLineEndings(", "),
        SkinValues.GameSize => Game is not { } game ? null
            : game.SizeOnDiskText is { Length: > 0 } size ? size
            : game.ActionBar.IsInstalled ? null : "Not installed",
        SkinValues.GameLastPlayed => Game?.ActionBar.LastPlayed,
        _ => null,
    };

    private string? QueueText()
    {
        if (!_main.IsShellActive || Shell.DownloadQueue is not { } downloads)
            return null;

        var waiting = downloads.QueueItems.Count(i => i.IsQueued);
        var failed = downloads.QueueItems.Count(i => i.IsFailed);

        return string.Join("  ", new[] { (waiting, "waiting"), (failed, "failed") }.Where(c => c.Item1 > 0).Select(c => $"{c.Item1} {c.Item2}"));
    }

    private static string PrimaryLabel(GameActionBarViewModel game) =>
        game.IsRunning ? "STOP"
        : game.IsStarting ? "STARTING"
        : game.IsUninstalling ? "REMOVING"
        : game.IsQueued ? "QUEUED"
        : game.ShowInstallingLabel ? "INSTALLING"
        : !game.IsInstalled ? "INSTALL"
        : game.IsUpdateAvailable ? "UPDATE"
        : "LAUNCH";

    public double Progress(string value) => value switch
    {
        SkinValues.DownloadProgress => Math.Clamp(ActiveDownload?.CurrentProgress ?? 0, 0, 1),
        _ => 0,
    };

    /// <summary>Carries out an action. False for the window's own, and those that open a menu on the button.</summary>
    public bool Run(string action)
    {
        switch (action)
        {
            case SkinActions.Library when _showsLibrary && IsLibraryContent:
                SetGamePage(false);
                return true;

            case SkinActions.Back when _showGamePage:
                SetGamePage(false);
                return true;

            case SkinActions.Back:
                _navigation?.GoBack();
                return true;

            case SkinActions.GamePage:
                SetGamePage(true);
                return true;

            case SkinActions.Animations:
                _settings?.Update(s => s.Window.SkinAnimations = !s.Window.SkinAnimations);
                Changed?.Invoke();
                return true;

            case SkinActions.Installed:
                ShowLibrary();
                Library!.ShowInstalledOnly = !Library.ShowInstalledOnly;
                return true;

            case SkinActions.Favorites:
                ShowLibrary();
                Library!.ShowFavoritesOnly = !Library.ShowFavoritesOnly;
                return true;

            case SkinActions.Previous:
                ShowLibrary(keepGamePage: true);
                Step(-1);
                return true;

            case SkinActions.Next:
                ShowLibrary(keepGamePage: true);
                Step(1);
                return true;

            case SkinActions.Random:
                ShowLibrary(keepGamePage: true);
                // Any other one than the current
                Step(System.Random.Shared.Next(1, Math.Max(2, Library!.Games.Count)));
                return true;
        }

        if (Command(action) is not { } command)
            return false;

        if (command.CanExecute(null))
            command.Execute(null);

        return true;
    }

    /// <summary>The launcher's own command for an action, looked up each time as games and sign-ins change them.</summary>
    private ICommand? Command(string action) => action switch
    {
        SkinActions.Library => Shell.ShowLibraryCommand,
        SkinActions.Depot => Shell.ShowDepotCommand,
        SkinActions.Downloads => Shell.ShowDownloadQueueCommand,
        SkinActions.Settings => Shell.ShowSettingsCommand,
        SkinActions.ClearDownloads => Shell.DownloadQueue?.ClearCompletedCommand,
        SkinActions.Refresh => Shell.RefreshCommand,
        SkinActions.Chat => Shell.OpenChatCommand,
        SkinActions.Primary => Game is { ActionBar.IsInstalled: true } installed ? installed.ActionBar.PrimaryActionCommand : Game?.ActionBar.InstallCommand,
        SkinActions.Play => Game?.ActionBar.PlayCommand,
        SkinActions.Stop => Game?.ActionBar.StopCommand,
        SkinActions.Manage => Game?.ActionBar.ManageCommand,
        SkinActions.Verify => Game?.ActionBar.VerifyFilesCommand,
        SkinActions.Folder => Game?.ActionBar.BrowseFilesCommand,
        SkinActions.Manual => Game?.ActionBar.OpenFirstManualCommand,
        SkinActions.Favorite => Game?.ActionBar.ToggleFavoriteCommand,
        _ => null,
    };

    public bool IsEnabled(string action) => action switch
    {
        SkinActions.Minimize or SkinActions.Maximize or SkinActions.Close or SkinActions.Animations => true,
        // The rest belong to the shell, whose pages don't exist until someone has signed in
        _ when !_main.IsShellActive => false,
        SkinActions.ClearDownloads => Shell.DownloadQueue?.HasFinishedItems == true,
        SkinActions.Library => Shell.AreUserLibrariesEnabled,
        SkinActions.Refresh => !Shell.IsOfflineMode && !Shell.IsSyncing,
        SkinActions.Back => _showGamePage || !IsLibraryMode && _navigation?.CanGoBack == true,
        SkinActions.Installed or SkinActions.Favorites or SkinActions.Filter or SkinActions.Search => Library != null,
        SkinActions.LiveChat => !Shell.IsOfflineMode,
        SkinActions.Previous or SkinActions.Next or SkinActions.Random => Library?.Games.Count > 1,
        _ when action.StartsWith("game.", StringComparison.Ordinal) => IsGameEnabled(action),
        _ => true,
    };

    private bool IsGameEnabled(string action)
    {
        // While another game is being opened the buttons would still act on the last one
        if (Game is not { } game || Library!.SelectedGame is { } selected && selected.Id != game.Id || game.ActionBar.GameId != game.Id)
            return false;

        var bar = game.ActionBar;

        return action switch
        {
            SkinActions.Primary => bar.IsInstalled ? bar.PlayButtonIsEnabled : bar.CanInstall,
            SkinActions.Play => bar.CanPlay,
            SkinActions.Stop => bar.IsRunning && !bar.IsStopping,
            SkinActions.Manage => bar.CanManage,
            SkinActions.Verify => bar.CanUninstall,
            SkinActions.Folder => bar.IsInstalled,
            SkinActions.Manual => bar.HasManuals,
            _ => true,
        };
    }

    public bool IsSelected(string action) => action == SkinActions.Animations ? _settings?.CurrentValue.Window.SkinAnimations == true : _main.IsShellActive && action switch
    {
        SkinActions.Library => Shell.ContentView is LibraryViewModel || Shell.IsLibraryRail,
        SkinActions.Depot => Shell.IsDepotRail || Shell.IsDepotBrowseRail,
        SkinActions.Downloads => Shell.ContentView is DownloadQueueViewModel,
        SkinActions.Settings => Shell.ContentView is SettingsViewModel,
        SkinActions.Installed => Library?.ShowInstalledOnly == true,
        SkinActions.Favorites => Library?.ShowFavoritesOnly == true,
        SkinActions.Favorite => Game?.ActionBar.IsFavorite == true,
        _ => false,
    };

    /// <summary>Opens a library game by id, as from the recently played list.</summary>
    public void Open(Guid gameId)
    {
        if (Library is not { } library)
            return;

        ShowLibrary(keepGamePage: true);

        // Through the list, so both always show the same game. One that's filtered out clears the filters, and is
        // chosen once it's back: the search filter takes a moment.
        if (library.Games.FirstOrDefault(g => g.Id == gameId) is { } item)
            library.SelectedGame = item;
        else
        {
            _wanted = gameId;
            library.ClearFiltersCommand.Execute(null);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        PlaySessionTracker.Changed -= OnPlayingChanged;
        _openTimer.Stop();

        _main.PropertyChanged -= OnChanged;
        Shell.PropertyChanged -= OnChanged;
        Shell.Profile.PropertyChanged -= OnChanged;

        if (_navigation != null)
            _navigation.PropertyChanged -= OnChanged;

        if (_presence != null)
            _presence.Changed -= OnPresenceChanged;

        if (_followedGames != null)
            _followedGames.CollectionChanged -= OnGamesChanged;

        foreach (var followed in _followed)
            followed.PropertyChanged -= OnChanged;

        _followed = [];
    }

    private DownloadQueueViewModel? ActiveDownload =>
        _main.IsShellActive && Shell.DownloadQueue is { HasActiveDownload: true } downloads ? downloads : null;

    private void SetGamePage(bool show)
    {
        _showGamePage = show;
        Refresh();
    }

    /// <summary>Goes to the skin's library from any other page, so that what a library button did can be seen.</summary>
    public void ShowLibrary(bool keepGamePage = false)
    {
        if (!_showsLibrary)
            return;

        if (!IsLibraryContent)
            Shell.ShowLibraryCommand.Execute(null);
        else if (_showGamePage && !keepGamePage)
            SetGamePage(false);
    }

    private int Position() => (Library?.SelectedGame is { } selected ? Library.Games.IndexOf(selected) : -1);

    private void Step(int by)
    {
        if (Library is not { Games.Count: > 0 } library)
            return;

        var count = library.Games.Count;
        var from = Position();

        library.SelectedGame = from < 0 ? library.Games[by > 0 ? (by - 1) % count : count - 1] : library.Games[(from + by + count) % count];
    }

    private void OnPlayingChanged(Guid gameId, bool isPlaying) => OnPresenceChanged(null, null);

    private void OnPresenceChanged(object? sender, Guid? userId) => Dispatcher.UIThread.Post(() =>
    {
        if (!_disposed)
            Changed?.Invoke();
    });

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnChanged(sender, e));
            return;
        }

        if (!_disposed)
            Refresh();
    }

    private void Refresh()
    {
        Follow();

        if (!ReferenceEquals(Shell.ContentView, _lastContent))
        {
            // Going from one library game to another keeps the full page open; going anywhere else closes it
            if (!IsLibraryContent || Shell.ContentView is LibraryViewModel)
                _showGamePage = false;

            _lastContent = Shell.ContentView;
            _requested = Guid.Empty;
        }

        if (_showsLibrary)
            FollowLibrary();

        Changed?.Invoke();
    }

    /// <summary>Keeps the list's highlight and the game on show the same, whichever of them changed.</summary>
    private void FollowLibrary()
    {
        if (Library is not { } library)
            return;

        LoadHistory(library);

        if (!IsLibraryContent || library.Games.Count == 0)
            return;

        if (library.Games.FirstOrDefault(g => g.Id == _wanted) is { } wanted)
        {
            _wanted = Guid.Empty;
            library.SelectedGame = wanted;
        }

        // Reloading or filtering the list empties its selection, or leaves one that is no longer in it
        if (library.SelectedGame is not { } current || !library.Games.Contains(current))
        {
            GameItemViewModel? Find(Guid? id) => id is { } wanted ? library.Games.FirstOrDefault(g => g.Id == wanted) : null;

            // With the last game filtered out, the first one left takes its place, so the game on show is always in the list
            library.SelectedGame = Find(_chosen) ?? Find(Game?.Id) ?? Find(library.RecentlyPlayedGames.FirstOrDefault()?.Id) ?? library.Games[0];
        }

        var selected = library.SelectedGame!.Id;

        _chosen = selected;

        // The library page itself has no game: open the last one again, which also follows whether it's running
        if (selected == _requested || selected == Game?.Id && Shell.ContentView is GameDetailViewModel)
            return;

        _requested = selected;
        _openTimer.Stop();
        _openTimer.Start();
    }

    private void OpenSelected()
    {
        _openTimer.Stop();

        if (_disposed || !IsLibraryContent || Library is not { } library)
            return;

        // The list was being filled again just then; ask anew once it has a choice
        if (library.SelectedGame is not { } game)
        {
            _requested = Guid.Empty;
            return;
        }

        // Going back from the depot leaves this set, and the game would open as one of the depot's
        Shell.IsDepotActive = false;
        library.ViewGameDetailsCommand.Execute(game);
    }

    /// <summary>Reads the play sessions again when the library reloads and when a game's last session changes.</summary>
    private void LoadHistory(LibraryViewModel library)
    {
        var lastPlayed = $"{Game?.Id} {Game?.ActionBar.LastPlayed}";

        if (ReferenceEquals(library.RecentlyPlayedGames, _historyFor) && lastPlayed == _historyAt)
            return;

        _historyFor = library.RecentlyPlayedGames;
        _historyAt = lastPlayed;

        _ = ReadHistoryAsync();
    }

    private async Task ReadHistoryAsync()
    {
        if (App.Services is not { } services)
            return;

        try
        {
            var history = await Task.Run(() => SkinPlayHistory.ReadAsync(services));

            if (_disposed)
                return;

            SetHistory(history);
        }
        catch (Exception ex)
        {
            services.GetService<ILogger<SkinState>>()?.LogWarning(ex, "Could not read the play history for the skin");
        }
    }

#if DEBUG
    /// <summary>Fills the history and the players from canned data, for fixtures, which have no server or play sessions.</summary>
    internal void SeedFixture(IReadOnlyList<SkinPlayedGame> history, IReadOnlyList<SDK.Models.UserPresence> playing, DateTime now)
    {
        _seededNow = now;
        _seededPlaying = playing;
        SetHistory(history);
    }
#endif

    private void SetHistory(IReadOnlyList<SkinPlayedGame> history)
    {
        History = history;
        Changed?.Invoke();
    }

    /// <summary>The list is refilled one game at a time, so this waits until it's done.</summary>
    private void OnGamesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_listChanged)
            return;

        _listChanged = true;

        Dispatcher.UIThread.Post(() =>
        {
            _listChanged = false;

            if (!_disposed)
                Refresh();
        });
    }

    /// <summary>Every sign-in builds new view models and game pages take turns, so listen to whichever are current.</summary>
    private void Follow()
    {
        var current = new INotifyPropertyChanged?[]
        {
            Shell.DownloadQueue,
            _showsLibrary ? Shell.Chat : null,
            _showsLibrary ? Shell.LibraryViewModel : null,
            _showsLibrary ? Shell.GameDetailViewModel : null,
            _showsLibrary ? Shell.GameDetailViewModel?.ActionBar : null,
        }.OfType<INotifyPropertyChanged>().ToList();

        var games = _showsLibrary ? Shell.LibraryViewModel?.Games : null;

        if (!ReferenceEquals(games, _followedGames))
        {
            if (_followedGames != null)
                _followedGames.CollectionChanged -= OnGamesChanged;

            if (games != null)
                games.CollectionChanged += OnGamesChanged;

            _followedGames = games;
        }

        if (current.SequenceEqual(_followed))
            return;

        foreach (var old in _followed.Except(current))
            old.PropertyChanged -= OnChanged;

        foreach (var added in current.Except(_followed))
            added.PropertyChanged += OnChanged;

        _followed = current;
    }
}
