using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LANCommander.Launcher.Fixtures;
using LANCommander.Launcher.Skins;
using LANCommander.Launcher.ViewModels;
using LANCommander.Launcher.ViewModels.Components;
using LANCommander.Launcher.Views;
using Xunit;

namespace LANCommander.Launcher.Tests.Tests;

/// <summary>A skin that draws the library itself, used with a real mouse as far as headless has one.</summary>
public class SkinLibraryTests : IDisposable
{
    private readonly FixtureContext _context = FixtureContext.Create();

    private MainWindow _window = null!;

    private ShellViewModel Shell => _context.Shell;
    private LibraryViewModel Library => _context.Shell.LibraryViewModel;
    private SkinLayer Layer => _window.GetVisualDescendants().OfType<SkinLayer>().Single();
    private bool ShowsPage => _window.FindControl<ContentControl>("MainContent")!.IsVisible;

    public void Dispose()
    {
        // Pictures still loading when a test ends never finish, and the next fixture would wait for them
        FixtureHost.Settle(_window);
        _window.ExitApplication();
        _context.Dispose();
    }

    [AvaloniaFact]
    public void EveryButtonCanBeClicked()
    {
        Open();

        foreach (var button in Buttons())
            Assert.True(Hit(button), $"something covers {ToolTip.GetTip(button)} ({button.Action})");

        // And on a page, where the library's own buttons are gone
        Click(SkinActions.Settings);

        var shown = Buttons();
        Assert.DoesNotContain(shown, b => b.Action == SkinActions.Primary);

        foreach (var button in shown)
            Assert.True(Hit(button), $"something covers {ToolTip.GetTip(button)} ({button.Action}) beside a page");
    }

    [AvaloniaFact]
    public void NavigationShowsThePagesInTheFrame()
    {
        Open();
        Assert.False(ShowsPage);

        foreach (var (action, page) in new[]
                 {
                     (SkinActions.Depot, typeof(DepotViewModel)),
                     (SkinActions.Downloads, typeof(DownloadQueueViewModel)),
                     (SkinActions.Settings, typeof(SettingsViewModel)),
                 })
        {
            Click(action);
            Assert.IsType(page, Shell.ContentView);
            Assert.True(ShowsPage);
            Assert.All(Buttons().Where(b => b.Action == action), b => Assert.True(b.IsSelected));

            Click(SkinActions.Library);
            Assert.False(ShowsPage);
        }
    }

    [AvaloniaFact]
    public void GamePageOpensAndCloses()
    {
        Open();

        Click(SkinActions.GamePage);
        Assert.True(ShowsPage);
        Assert.IsType<GameDetailViewModel>(Shell.ContentView);

        Click(SkinActions.Back);
        Assert.False(ShowsPage);
    }

    [AvaloniaFact]
    public void PreviousNextAndRandomMoveTheSelection()
    {
        Open();

        var start = Library.Games.IndexOf(Library.SelectedGame!);

        Layer.State.Run(SkinActions.Next);
        Assert.Equal(start + 1, Library.Games.IndexOf(Library.SelectedGame!));

        Layer.State.Run(SkinActions.Previous);
        Layer.State.Run(SkinActions.Previous);
        Assert.Equal(start - 1, Library.Games.IndexOf(Library.SelectedGame!));

        var before = Library.SelectedGame;
        Click(SkinActions.Random);
        Assert.NotSame(before, Library.SelectedGame);

        // The game opens a moment later. Until it has, the buttons would act on the last one, so they must be off.
        if (Shell.GameDetailViewModel.Id != Library.SelectedGame!.Id)
            Assert.All(Buttons().Where(b => b.Action is SkinActions.Primary or SkinActions.Play or SkinActions.Verify), b => Assert.False(b.IsEnabled));
    }

    [AvaloniaFact]
    public void RandomFromAPageGoesToTheLibrary()
    {
        Open();

        Click(SkinActions.Settings);
        Click(SkinActions.Random);

        Assert.False(ShowsPage);
        Assert.NotNull(Library.SelectedGame);
    }

    [AvaloniaFact]
    public void InstalledOnlyAndSearchNarrowTheList()
    {
        Open();

        var all = Library.Games.Count;

        Click(SkinActions.Installed);
        Assert.True(Library.ShowInstalledOnly);
        Assert.True(Library.Games.Count < all && Library.Games.All(g => g.IsInstalled));

        Click(SkinActions.Installed);
        Assert.Equal(all, Library.Games.Count);

        Click(SkinActions.Search);
        Assert.IsType<TextBox>(_window.FocusManager!.GetFocusedElement());

        _window.KeyTextInput("star");
        Assert.Equal("star", Library.SearchText);

        _window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Assert.Equal(string.Empty, Library.SearchText);
    }

    [AvaloniaTheory]
    [InlineData(SkinActions.Filter)]
    [InlineData(SkinActions.GameMenu)]
    public void MenusOpenOnTheirButton(string action)
    {
        Open();

        Click(action);

        Assert.NotEmpty(_window.GetVisualDescendants().OfType<MenuItem>()
            .Concat(OverlayLayer.GetOverlayLayer(_window)!.GetVisualDescendants().OfType<MenuItem>()));
    }

    [AvaloniaFact]
    public void ClickingARowChoosesThatGame()
    {
        Open();

        var row = Layer.GetVisualDescendants().OfType<ListBoxItem>().First(i => !i.IsSelected);
        var game = row.DataContext;

        Click(Center(row));

        Assert.Same(game, Library.SelectedGame);
        Assert.Equal(((GameItemViewModel)game!).Title, AutomationProperties.GetName(row));
        Assert.True(row.GetVisualDescendants().OfType<Image>().First().IsEffectivelyVisible, "the chosen row isn't marked");
    }

    [AvaloniaFact]
    public void GameButtonsFollowTheGame()
    {
        Open();

        bool On(string action) => Buttons().Where(b => b.Action == action).All(b => b.IsEnabled);
        var bar = Shell.GameDetailViewModel.ActionBar;

        Assert.True(On(SkinActions.Primary) && On(SkinActions.Verify) && On(SkinActions.Folder));
        Assert.True(Shows("LAUNCH"));

        bar.IsRunning = true;
        Dispatcher.UIThread.RunJobs();

        Assert.True(Shows("STOP"));
    }

    [AvaloniaFact]
    public void OfflineIsShown()
    {
        Open();
        Assert.True(Shows("Online"));

        Shell.SetOfflineMode(true);
        Dispatcher.UIThread.RunJobs();

        Assert.True(Shows("Offline"));
    }

    [AvaloniaFact]
    public void ArtworkIsLoadedNoLargerThanItIsShown()
    {
        Open();

        using var ordinary = Skin.Load("Orbital", pixelsPerUnit: 1);
        using var sharp = Skin.Load("Orbital", pixelsPerUnit: 3);

        Assert.Equal(1931, ordinary.Image(ordinary.Definition.Body).PixelSize.Width);
        Assert.Equal(3862, sharp.Image(sharp.Definition.Body).PixelSize.Width);
    }

    [AvaloniaFact]
    public void WindowIsCutAlongTheArtwork()
    {
        Open();

        using var skin = Skin.Load("Orbital", pixelsPerUnit: 1);

        Assert.All(new[] { new Point(5, 5), new Point(1926, 5), new Point(5, 1080), new Point(1926, 1080) },
            corner => Assert.False(skin.Outline(1).FillContains(corner)));

        // In the notch at the edge between Favorites and the chat
        Assert.False(skin.Outline(1).FillContains(new Point(1920, 360)));
        Assert.False(skin.Outline(1, withFrame: true).FillContains(new Point(1920, 360)));

        foreach (var button in Buttons())
            Assert.True(skin.Outline(1).FillContains(Center(button)), $"{button.Action} is cut off");
    }

    [AvaloniaFact]
    public void SkinShrinksToASmallScreenAndStillWorks()
    {
        Open("Skin.Orbital.SmallScreen");

        Assert.True(_window.IsSkinned);
        Assert.Equal(552, _window.Height, 1);

        foreach (var button in Buttons())
            Assert.True(Hit(button), $"something covers {button.Action}");

        Click(SkinActions.Settings);
        Assert.True(ShowsPage);

        // The page keeps the width it needs and is drawn smaller to fit the opening
        var page = _window.FindControl<ContentControl>("MainContent")!;
        Assert.True(page.Bounds.Width >= 899, $"the page is {page.Bounds.Width} wide");

        var save = page.GetVisualDescendants().OfType<Button>().First(b => b.Command == Shell.SettingsViewModel.SaveCommand);
        var at = Center(save);
        Assert.True(new Rect(_window.Bounds.Size).Contains(at));
        Assert.True(_window.InputHitTest(at) is Visual hit && (hit == save || save.IsVisualAncestorOf(hit)));
    }

    [AvaloniaFact]
    public async Task FilteringKeepsTheListAndTheGameTogether()
    {
        Open();

        void AssertTogether(string step)
        {
            var list = Layer.GetVisualDescendants().OfType<ListBox>().First();

            Assert.True(Library.SelectedGame != null, $"{step}: no game chosen");
            Assert.True(Library.Games.Contains(Library.SelectedGame!), $"{step}: the chosen game isn't in the list");
            Assert.True(ReferenceEquals(Library.SelectedGame, list.SelectedItem), $"{step}: the chosen game isn't highlighted");
            Assert.True(Library.SelectedGame!.Id == Shell.GameDetailViewModel.Id, $"{step}: {Shell.GameDetailViewModel.Title} is on show, not {Library.SelectedGame.Title}");
            Assert.False(ShowsPage, $"{step}: left the library");
        }

        // The fixture has no database to open games from, so do that part here
        async Task Settle()
        {
            await Task.Delay(300);

            if (Library.SelectedGame is { } game && game.Id != Shell.GameDetailViewModel.Id)
                Shell.OnGameSelected(Library, new SDK.Models.Game { Id = game.Id, Title = game.Title });

            await Task.Delay(100);
            _window.UpdateLayout();
        }

        async Task Choose(string title)
        {
            var row = Layer.GetVisualDescendants().OfType<ListBoxItem>()
                .First(i => i.IsEffectivelyVisible && (i.DataContext as GameItemViewModel)?.Title.StartsWith(title) == true);

            Click(Center(row));
            Assert.StartsWith(title, Library.SelectedGame?.Title);
            await Settle();
            AssertTogether($"choosing {title}");
        }

        Library.ShowInstalledOnly = true;
        await Settle();
        AssertTogether("installed only");
        await Choose("Doom");

        // Leaves out the game on show
        Library.ShowInstalledOnly = false;
        Library.SelectedGenre = Library.AvailableGenres.First(g => g.Name == "Real-Time Strategy");
        await Settle();
        AssertTogether("genre");
        await Choose("StarCraft");

        // A reload makes new items for the same games
        Library.SeedFixture(FixtureGames.Library.Select(g => g.ToItem(libraryBadge: false)));
        await Settle();
        AssertTogether("reload");
        Assert.Equal("StarCraft", Library.SelectedGame!.Title);

        // One between choosing a game and its opening
        Click(Center(Layer.GetVisualDescendants().OfType<ListBoxItem>().First(i => i.IsEffectivelyVisible && !i.IsSelected)));
        var chosen = Library.SelectedGame.Title;
        Library.SeedFixture(FixtureGames.Library.Select(g => g.ToItem(libraryBadge: false)));
        await Settle();
        AssertTogether("reload while opening");
        Assert.Equal(chosen, Library.SelectedGame!.Title);
    }

    [AvaloniaFact]
    public void FavoritesAreKeptListedAndFiltered()
    {
        Open();

        var bar = Shell.GameDetailViewModel.ActionBar;
        var title = Shell.GameDetailViewModel.Title;
        var state = Layer.State;

        var before = Library.FavoriteGames.Select(g => g.Title).ToList();
        Assert.DoesNotContain(title, before);

        try
        {
            Assert.True(state.Run(SkinActions.Favorite));
            Assert.True(state.IsSelected(SkinActions.Favorite));
            Assert.Equal("Remove from Favorites", bar.FavoriteLabel);
            Assert.Equal(before.Append(title).Order(), Library.FavoriteGames.Select(g => g.Title).Order());
            Assert.True(Shows(title));

            state.Run(SkinActions.Favorites);
            Assert.Equal(before.Append(title).Order(), Library.Games.Select(g => g.Title).Order());
            Assert.Equal("Favorites", state.Text(SkinValues.LibraryFilter));
        }
        finally
        {
            bar.ToggleFavoriteCommand.Execute(null);
        }

        Assert.Equal(before, Library.FavoriteGames.Select(g => g.Title));
        Assert.DoesNotContain(title, Library.Games.Select(g => g.Title));
    }

    [AvaloniaFact]
    public void OpeningAGameThatIsFilteredOutBringsItBack()
    {
        Open();

        Library.SelectedGenre = Library.AvailableGenres.First(g => g.Name == "Real-Time Strategy");
        Dispatcher.UIThread.RunJobs();

        var quake = FixtureGames.Quake3;
        Assert.DoesNotContain(Library.Games, g => g.Id == quake.Id);

        Layer.State.Open(quake.Id);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(Library.SelectedGenre);
        Assert.Equal(quake.Id, Library.SelectedGame?.Id);
    }

    [AvaloniaFact]
    public void AnimationsMoveOnlyWhileTheyAreOnAndCanBeSeen()
    {
        Open();

        var images = Layer.Children.OfType<Image>().ToList();
        var before = images.Select(i => i.Opacity).ToList();

        // The fixtures have them off
        Assert.False(Layer.Animator.IsRunning);
        Assert.Contains(images, i => i.Opacity == 0);

        try
        {
            Click(SkinActions.Animations);
            Assert.True(Layer.Animator.IsRunning);

            Layer.Animator.Show(1.3);
            Assert.NotEqual(before, images.Select(i => i.Opacity));

            _window.WindowState = WindowState.Minimized;
            Assert.False(Layer.Animator.IsRunning);
            Assert.Equal(before, images.Select(i => i.Opacity));

            _window.WindowState = WindowState.Normal;
            Assert.True(Layer.Animator.IsRunning);

            var game = Guid.NewGuid();
            Services.PlaySessionTracker.TryBegin(game);
            Dispatcher.UIThread.RunJobs();
            Assert.False(Layer.Animator.IsRunning);

            Services.PlaySessionTracker.End(game);
            Dispatcher.UIThread.RunJobs();
            Assert.True(Layer.Animator.IsRunning);
        }
        finally
        {
            Click(SkinActions.Animations);
        }

        Assert.False(Layer.Animator.IsRunning);
    }

    private bool Shows(string text) => Layer.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text && t.IsEffectivelyVisible);

    private void Open(string fixture = "Skin.Orbital")
    {
        _window = (MainWindow)FixtureHost.Show(FixtureCatalog.Get(fixture), _context);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }

    private List<SkinButton> Buttons() => Layer.GetVisualDescendants().OfType<SkinButton>().Where(b => b.IsEffectivelyVisible).ToList();

    private Point Center(Visual visual) => visual.TranslatePoint(new Point(visual.Bounds.Width / 2, visual.Bounds.Height / 2), _window)!.Value;

    /// <summary>Hit testing skips controls that are off, so look at what is under the point whether on or off.</summary>
    private bool Hit(SkinButton button) =>
        _window.InputHitTest(Center(button), enabledElementsOnly: false) is Visual hit && (hit == button || button.IsVisualAncestorOf(hit));

    private void Click(string action) => Click(Center(Buttons().First(b => b.Action == action)));

    private void Click(Point point)
    {
        _window.MouseDown(point, MouseButton.Left);
        _window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        _window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }
}
