# LAN System — Baseline Build and Test Results

**Windows run:** 2026-12-31, commit `80f9250` (upstream 2.2.2 plus documentation)  
**Linux run:** 2026-12-28, tag v2.2.2 (see M0_PRELIM_AUDIT.md)

## Windows environment

Windows 11 Pro build 26300.10251, .NET SDK 10.0.404, Node 24.21.0, npm 11.19.0, git 2.56.0.

## Commands

```
dotnet restore
npm ci --prefix LANCommander.Server.UI
npm ci --prefix LANCommander.Server
dotnet build LANCommander.Server
dotnet build LANCommander.Launcher
dotnet build LANCommander.<suite>
dotnet test LANCommander.<suite> --no-build
```

The server and launcher both build. On Windows:

- Run both `npm ci` commands before building.
- Do not pass `-f net10.0-windows10.0.19041.0`. Upstream removed that launcher target (`e38aa5fb`); CONTRIBUTING.md still mentions it.
- The launcher build needs Visual Studio's `vswhere.exe` on PATH.

## Tests (passed / failed / skipped)

| Suite | Windows | Linux |
|---|---|---|
| Server.Tests | 1045 / 0 / 6 | 1045 / 0 / 6 |
| Server.UI.Tests | 741 / 180 / 1 | 706 / 215 / 1 |
| Launcher.Tests | 390 / 100 / 0 | 479 / 11 / 0 |
| Launcher.Services.Tests | 329 / 0 / 0 | 328 / 1 / 0 |
| Launcher.IntegrationTests | 13 / 0 / 0 | 13 / 0 / 0 |
| SDK.Tests | 739 / 6 / 12, plus 5 not run | 721 / 24 / 17 |
| Packaging.Tests | 79 / 0 / 0 | 63 / 16 / 0 |
| Packaging.Worker.Tests | 31 / 0 / 0 | 30 / 1 / 0 |

The 5 SDK tests not run write, or try to write, to the Windows registry.

### Windows failures

| Count | Suite | Cause | Confidence |
|---|---|---|---|
| 177 | Server.UI | No reference screenshots in the repository | Certain |
| 2 | Server.UI | Tests look for the word "Delete" on a button upstream made icon-only (`db9fd2c1`) | Very likely |
| 1 | Server.UI | Upstream style check rejects lines in two `.scss` files | Certain |
| 100 | Launcher | Screenshot comparisons, 1–5% of pixels different, probably Windows font drawing | Likely; only one of the 100 images was opened |
| 6 | SDK | Tests assume the default Documents location; it was redirected on the test PC | Certain |

No failure found so far points to a broken feature.

## Windows smoke test

- **Server:** starts on 127.0.0.1 with separate data. An empty database opens first-time setup; with sample data the login page loads. Signing in was not tested.
- **Launcher:** a normal start of the debug build reached the server screen in 7 seconds. Against a separate test server it connected, signed in, listed a dummy package, installed it (all 4 files matched) and uninstalled it. Playing a game was not tested. A normal start shares a single-instance lock with any installed launcher and takes over `lancommander://` links.
- **Fixed since:** the launcher logged "Could not load installed games to refresh their config" (a database exception); the install still worked. It is an upstream bug, also seen in the official 2.2.2 launcher, that skipped updating installed games' settings on every library sync. Fixed in `ImportService.cs` with a SQLite test. It also got a 404 for the save download, probably because the new package had no saves.
- **Self-update offers (M0.17):** see the last section.
- **Working directory matters:** the installed 2.2.0-rc.2 launcher, started with its own folder as the working directory, ignored the existing profile and created a new one there.
- The login page crashes if the server is started from a folder without `wwwroot\static\login`.
- In Development mode the server logs "Could not run application migrations" and continues. Database migrations still ran.

Performance on older hardware has not been measured.

## After the fix and skin prototype (Linux, 2026-12-31)

| Suite | Passed / failed / skipped | Compared with the baseline |
|---|---|---|
| Launcher.Tests | 491 / 11 / 0 | 12 new tests pass; same number of failures, none in new code |
| Launcher.Services.Tests | 329 / 1 / 0 | Same number of failures; the new SQLite test passes, and fails without the fix |

## Skin prototype on Windows (preview mode, 2026-12-31)

Windows 11 at 125% scale, commit `80505853`. The PC was locked.

- The window takes the skin's shape: all 5 sampled gaps are outside its region. The menu opens beside its button.
- Position, size, shape and footer survive maximize, minimize and restore. The standard title bar shows while maximized.
- One run each, on different pages: 305 MB private memory with the skin, 232 MB with the standard window.
- **Not checked:** real screenshots, mouse input, clicks through the gaps, other display scales, big screen mode, older PCs.

## Self-update and the skin against a server (Windows, 2026-12-31)

Commit `ca1e518e`. The PC was locked, so buttons were pressed through accessibility controls, at 125% scale.

| Suite | Passed / failed / skipped |
|---|---|
| Server.Tests | 1051 / 0 / 6 |
| Launcher.Services.Tests | 332 / 0 / 0 |
| UpdateServiceOfferTests, Release | 7 / 0 / 0 |

- **Self-update:** a Release server offered no update and its recorded web requests went only to this repository. Prerelease and Nightly channels, and a running Release launcher, were not checked.
- **Skin against a separate test server:** connecting, signing in, library, game page, install with display and progress bar, uninstall, every button, minimize, maximize and restart all worked. After a 40 second server stop the launcher reconnected by itself.
- **Fixed since:** the display had no offline state, and the download footer's text overlapped its bar in the skin's narrower opening. Both were checked on Linux only (Launcher.Tests 492 / 11 / 0, the same 11 failures).
- **Seen, not investigated:** at first sign-in three covers failed with "file is being used by another process", and one collection was listed three times, possibly because of the sample data.
- **Not checked:** real screenshots, mouse input, clicks through the gaps, a server stop long enough to go offline.
