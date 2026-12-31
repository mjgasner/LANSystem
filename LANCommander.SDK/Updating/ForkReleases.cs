using System;
using System.Linq;
using Semver;

namespace LANCommander.SDK.Updating;

/// <summary>
/// Which releases this fork may update itself to. Official LANCommander releases would replace the fork's own
/// changes, so only releases from its repository, with its version marker, are ever offered or accepted.
/// </summary>
/// <remarks>
/// A fork release built on upstream 2.2.2 is versioned <c>2.2.3-lan.1</c>, then <c>2.2.3-lan.2</c>: newer than
/// the version it is built on, and older than upstream's next one.
/// </remarks>
public static class ForkReleases
{
    public const string Owner = "mjgasner";
    public const string Repository = "LANSystem";
    public const string VersionMarker = "lan";

    public static bool IsForkVersion(SemVersion? version) =>
        version?.PrereleaseIdentifiers.FirstOrDefault().Value == VersionMarker;

    /// <summary>Whether a release tag or version string, with or without a leading v, is one of the fork's.</summary>
    public static bool IsForkVersion(string? version) =>
        SemVersion.TryParse(version, SemVersionStyles.Any, out var parsed) && IsForkVersion(parsed);
}
