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
- **Launcher:** opened in preview mode with sample data, drew the Depot page and closed cleanly. A normal start, sign-in and installing a game are **not tested**. A normal start shares a single-instance lock with any installed launcher and takes over `lancommander://` links.
- The login page crashes if the server is started from a folder without `wwwroot\static\login`.
- In Development mode the server logs "Could not run application migrations" and continues. Database migrations still ran.

Performance on older hardware has not been measured.
