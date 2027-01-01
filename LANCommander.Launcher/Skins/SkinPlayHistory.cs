using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LANCommander.Launcher.Data;
using LANCommander.Launcher.Data.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LANCommander.Launcher.Skins;

/// <summary>One game's play sessions on this computer, added up.</summary>
public sealed record SkinPlayedGame(Guid Id, string Title, DateTime LastPlayed, TimeSpan Played);

internal static class SkinPlayHistory
{
    public static async Task<IReadOnlyList<SkinPlayedGame>> ReadAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();

        var sessions = await scope.ServiceProvider.GetRequiredService<DatabaseContext>().Set<PlaySession>()
            .Where(s => s.Game != null && s.Start != null && s.End != null)
            .Select(s => new { Id = s.GameId!.Value, s.Game!.Title, Start = s.Start!.Value, End = s.End!.Value })
            .ToListAsync();

        return sessions
            .GroupBy(s => s.Id)
            .Select(g => new SkinPlayedGame(
                g.Key,
                g.First().Title ?? string.Empty,
                g.Max(s => s.End),
                // A clock set back during a game would otherwise take time away
                TimeSpan.FromTicks(g.Sum(s => Math.Max(0, (s.End - s.Start).Ticks)))))
            .OrderByDescending(g => g.LastPlayed)
            .ToList();
    }

    /// <summary>"Today", "Yesterday", "Tuesday", then the date.</summary>
    public static string When(DateTime lastPlayedUtc, DateTime now)
    {
        var day = DateTime.SpecifyKind(lastPlayedUtc, DateTimeKind.Utc).ToLocalTime().Date;

        return (now.Date - day).Days switch
        {
            <= 0 => "Today",
            1 => "Yesterday",
            < 7 => day.ToString("dddd"),
            _ when day.Year == now.Year => day.ToString("MMM d"),
            _ => day.ToString("MMM yyyy"),
        };
    }

    public static string Hours(TimeSpan played) =>
        played.TotalMinutes < 1 ? "0 h"
        : played.TotalHours < 1 ? $"{played.TotalMinutes:0} min"
        : played.TotalHours < 10 ? $"{played.TotalHours:0.#} h"
        : $"{played.TotalHours:N0} h";
}
