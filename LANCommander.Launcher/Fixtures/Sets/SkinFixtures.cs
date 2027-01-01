#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Platform;
using Avalonia.VisualTree;
using LANCommander.Launcher.Settings.Enums;
using LANCommander.Launcher.Skins;
using LANCommander.Launcher.ViewModels;
using LANCommander.Launcher.Views;
using LANCommander.SDK.Models;
using LANCommander.SDK.Providers;
using Microsoft.Extensions.DependencyInjection;

namespace LANCommander.Launcher.Fixtures.Sets;

/// <summary>The main window in the bundled freeform skin, over the same pages as the standard window.</summary>
public static class SkinFixtures
{
    public static IReadOnlyList<ViewFixture> All { get; } =
    [
        Skinned("Skin.Library", "The library in the Reactor skin, with a game downloading", context =>
        {
            var library = context.Shell.LibraryViewModel;

            library.SelectedViewType = GameViewType.Grid;
            library.SeedFixture(FixtureGames.Library.Select(g => g.ToItem(libraryBadge: false)));

            DownloadFixtures.SeedQueue(context.Shell.DownloadQueue, expanded: false);

            return context.ShellWindow(library);
        }),

        Skinned("Skin.SignIn", "Signing in with the Reactor skin on, before the shell's buttons can do anything", context =>
        {
            context.Main.LoginViewModel.ServerAddress = FixtureContext.ServerAddress;

            return context.MainWindow(context.Main.LoginViewModel);
        }),

        Skinned("Skin.Alert", "A dialog in the Reactor skin, its dimming kept to the window's shape", context =>
            context.ShellWindow(context.Shell.LibraryViewModel)) with
        {
            Prepare = (_, window) => OverlayFixtures.AddToOverlayLayer(window, new AlertOverlay("Plugins Installed", "Restart the launcher to start using them.")),
        },

        Orbital("Skin.Orbital", "The library in the Orbital skin, its panels showing an installed game", context =>
        {
            Seed(context);

            return context.ShellWindow(GameDetailFixtures.Fill(context.Shell.GameDetailViewModel, FixtureGames.Quake3));
        }),

        Orbital("Skin.Orbital.Depot", "The depot in the Orbital skin's page frame", context =>
        {
            Seed(context);

            DepotFixtures.FillHome(context.Shell.DepotViewModel);

            return context.ShellWindow(context.Shell.DepotViewModel);
        }),

        Orbital("Skin.Orbital.Settings", "Settings in the Orbital skin's page frame", context =>
        {
            Seed(context);

            return context.ShellWindow(context.Shell.SettingsViewModel);
        }),

        Orbital("Skin.Orbital.SignIn", "Signing in with the Orbital skin on", context =>
        {
            context.Main.LoginViewModel.ServerAddress = FixtureContext.ServerAddress;

            return context.MainWindow(context.Main.LoginViewModel);
        }),

        Orbital("Skin.Starter", "The starter skin from the skin kit", context =>
        {
            Seed(context);

            return context.ShellWindow(GameDetailFixtures.Fill(context.Shell.GameDetailViewModel, FixtureGames.Quake3));
        }, load: LoadStarter) with { Width = 1600, Height = 900 },

        Orbital("Skin.Starter.Settings", "Settings in the starter skin's page frame", context =>
        {
            Seed(context);

            return context.ShellWindow(context.Shell.SettingsViewModel);
        }, load: LoadStarter) with { Width = 1600, Height = 900 },

        // As over Remote Desktop on a small, sharp screen: everything shrinks, the pages too
        Orbital("Skin.Orbital.SmallScreen", "The Orbital library on a screen too small for it", context =>
        {
            Seed(context);

            return context.ShellWindow(GameDetailFixtures.Fill(context.Shell.GameDetailViewModel, FixtureGames.Quake3));
        }, new Size(1240, 552)),

        Orbital("Skin.Orbital.SmallScreen.Settings", "Settings in the Orbital skin on a screen too small for it", context =>
        {
            Seed(context);

            return context.ShellWindow(context.Shell.SettingsViewModel);
        }, new Size(1240, 552)),
    ];

    private static void Seed(FixtureContext context)
    {
        var library = context.Shell.LibraryViewModel;

        library.SeedFixture(FixtureGames.Library.Select(g => g.ToItem(libraryBadge: false)));
        library.SelectedGame = library.Games.FirstOrDefault(g => g.Id == FixtureGames.Quake3.Id);
        context.Shell.Profile.Alias = "Player One";

        DownloadFixtures.SeedQueue(context.Shell.DownloadQueue, expanded: false);
        // Only in memory, as a fixture's settings are
        App.Services!.GetRequiredService<SettingsProvider<Settings.Settings>>().CurrentValue.Favorites =
            [FixtureGames.UnrealTournament2004.Id, FixtureGames.StarCraft.Id, FixtureGames.Worms.Id, FixtureGames.Halo.Id];

        context.Shell.Chat.SeedRoomFixture(Conversation, people: 12);
    }

    private static Skin LoadStarter() => Skin.Load(file => AssetLoader.Open(new Uri($"avares://LANCommander.Launcher/Assets/SkinKit/starter/{file}")), pixelsPerUnit: 1);

    private static ChatThread Conversation => new()
    {
        Id = FixtureGames.IdFor("chat room"),
        MessageGroups = new(new (string Name, int Minute, string[] Messages)[]
        {
            ("Alex", 2, ["Who is up for UT2004?"]), ("Jordan", 3, ["Me, 5 minutes."]), ("Sam", 4, ["Installing it now, 62%.", "Which mods do I need?"]),
            ("Player One", 6, ["None. The server is up, we start with Onslaught and go on to capture the flag once everybody is in."]),
            ("Casey", 9, ["Save me a slot!"]), ("Alex", 11, ["Pizza is here"]),
        }
        .Select(g => new ChatMessageGroup
        {
            UserId = FixtureGames.IdFor("user " + g.Name),
            UserName = g.Name,
            Messages = new(g.Messages.Select(m => new ChatMessage
            {
                Id = FixtureGames.IdFor("message " + m), UserId = FixtureGames.IdFor("user " + g.Name), UserName = g.Name, Content = m,
                SentOn = new DateTimeOffset(FixtureContext.Now.Date.AddHours(19).AddMinutes(g.Minute)),
            })),
        })),
    };

    private static ViewFixture Orbital(string name, string description, Func<FixtureContext, MainWindow> create, Size? screen = null, Func<Skin>? load = null) =>
        new(name, description, context =>
        {
            var window = create(context);

            window.SkinSpace = screen;
            window.ApplySkin(load?.Invoke() ?? Skin.Load("Orbital", pixelsPerUnit: 1));

            return window;
        })
        {
            Width = screen is { } small ? small.Height * 1931 / 1086 : 1931,
            Height = screen?.Height ?? 1086,
            Prepare = (_, window) => window.GetVisualDescendants().OfType<SkinLayer>().Single().State.SeedFixture(History, Playing, FixtureContext.Now),
        };

    private static IReadOnlyList<SkinPlayedGame> History { get; } =
        new (FixtureGame Game, int DaysAgo, double Hours)[]
        {
            (FixtureGames.Quake3, 0, 214), (FixtureGames.UnrealTournament2004, 1, 176.5), (FixtureGames.StarCraft, 3, 98),
            (FixtureGames.Halo, 12, 41.5), (FixtureGames.Worms, 30, 6.2), (FixtureGames.Diablo2, 45, 0.5),
        }
        .Select(g => new SkinPlayedGame(g.Game.Id, g.Game.Title, FixtureContext.Now.ToUniversalTime().AddDays(-g.DaysAgo), TimeSpan.FromHours(g.Hours)))
        .ToList();

    private static IReadOnlyList<UserPresence> Playing { get; } =
        new (string Name, FixtureGame Game)[]
        {
            ("Alex", FixtureGames.Quake3), ("Jordan", FixtureGames.UnrealTournament2004), ("Sam", FixtureGames.StarCraft),
        }
        .Select(p => new UserPresence { UserId = FixtureGames.IdFor("user " + p.Name), UserName = p.Name, GameId = p.Game.Id, GameTitle = p.Game.Title })
        .ToList();

    private static ViewFixture Skinned(string name, string description, Func<FixtureContext, MainWindow> create) =>
        new(name, description, context =>
        {
            var window = create(context);

            window.ApplySkin(Skin.Load("Reactor"));

            return window;
        }) { Width = 1220, Height = 760 };
}
#endif
