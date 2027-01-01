using System;
using System.Linq;
using CommunityToolkit.Mvvm.Messaging;
using LANCommander.SDK.Providers;

namespace LANCommander.Launcher.Services;

/// <summary>The games marked as favorites on this computer, kept with the launcher's settings.</summary>
public sealed class FavoriteGames(SettingsProvider<Settings.Settings> settings)
{
    /// <summary>A game became a favorite, or stopped being one.</summary>
    public sealed record Changed(Guid GameId);

    public bool Contains(Guid gameId) => settings.CurrentValue.Favorites.Contains(gameId);

    public void Toggle(Guid gameId)
    {
        if (gameId == Guid.Empty)
            return;

        // A new list each time, so that one being read or saved meanwhile doesn't change under its reader
        settings.Update(s => s.Favorites = s.Favorites.Contains(gameId)
            ? s.Favorites.Where(id => id != gameId).ToList()
            : s.Favorites.Append(gameId).ToList());

        WeakReferenceMessenger.Default.Send(new Changed(gameId));
    }
}
