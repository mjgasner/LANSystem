#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using LANCommander.Launcher.Settings.Enums;
using LANCommander.Launcher.Skins;
using LANCommander.Launcher.ViewModels;
using LANCommander.Launcher.Views;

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
    ];

    private static ViewFixture Skinned(string name, string description, Func<FixtureContext, MainWindow> create) =>
        new(name, description, context =>
        {
            var window = create(context);

            window.ApplySkin(Skin.Load("Reactor"));

            return window;
        }) { Width = 1220, Height = 760 };
}
#endif
