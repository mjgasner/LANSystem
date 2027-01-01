# LAN System — Preliminary M0 Audit

**Date:** 2026-11-18  
**Upstream:** https://github.com/LANCommander/LANCommander  
**Fork:** https://github.com/mjgasner/LANSystem  
**Fork state:** GitHub API confirms fork=true and parent/source LANCommander/LANCommander.  
**Base commit at first audit:** 8e76e0c452dcbb45107b9e8113e7f2e2983c17f8 (2.2.0-rc.2)  
**Current base:** 81a0322b57090fcfa6662bb79e812069b3878977 (2.2.2, updated 2026-12-28)

## Verified by reading actual repository files

- LICENSE: MIT License, copyright LANCommander.
- Directory.Build.props: current source identifies Version 2.2.2 and most projects target .NET 10.
- CONTRIBUTING.md: requires .NET 10 SDK and Node.js; provides commands:
  - dotnet restore
  - dotnet build LANCommander.Server
  - dotnet build LANCommander.Launcher
  - dotnet run --project LANCommander.Server
  - dotnet run --project LANCommander.Launcher -f net10.0-windows10.0.19041.0
- Launcher uses Avalonia, ReactiveUI/MVVM and SVG/Skia components. Do not assume WinForms.
- Server is an ASP.NET Blazor project.
- LANCommander.slnx includes launcher service/model/plugin projects; server services, UI and database adapters; packaging/monitor workers; SDK and extensive test projects.
- README documents local game distribution, user management, saves, redistributables, packaging/registry capture, auto-discovery and SDK. These are claims of existing features, not yet experimentally tested.
- Windows launcher has multiple target frameworks with distinct local development data locations; client/server major version mismatch can prevent communication.
- AGENTS.md did not exist at the upstream repository root when checked; still inspect nested or newly added instructions.

## Findings on 2.2.2 (2026-12-28, from source)

- **Skins:** plugin extension points add pages, settings sections, tabs, menu items and footer widgets. None can change the main window. `App.axaml.cs` creates `MainWindow` directly, and `MainWindow.axaml` is borderless but sets no transparency and has a 900x600 minimum size.
- **Skin seam to evaluate:** `ViewRegistry` maps view models to views, and the last registration for a type wins, so a skinned shell view could replace `ShellView`. Plugins are initialized after the main view model, so check the timing.
- **Transparency example:** `Views/UpdateWindow.axaml` already uses `TransparencyLevelHint="Transparent"` with `SystemDecorations="None"`.
- **Self-updating:** the server looks for releases in LANCommander/LANCommander (constants in `LANCommander.Server.Services/GitHubService.cs`) and offers them to launchers. No setting to turn this off was found in the server's `UpdateSettings`. An official build would replace a fork build.
- **Game versions:** version records, drafts, publishing and switching exist. No limit on how many versions are kept was found.
- **Voting, ratings, polls, game requests:** nothing found.

## Linux build and test results (2026-12-28)

Ubuntu 24.04, Node 22.24.0, tag v2.2.2. The current base differs from that tag only in the version numbers in `Directory.Build.props`. The launcher was built for `net10.0` with SDK 10.0.116; the server needed SDK 10.0.405.

| Project | Passed | Failed | Skipped |
|---|---|---|---|
| Server.Tests | 1045 | 0 | 6 |
| Server.UI.Tests | 706 | 215 | 1 |
| Launcher.Tests | 479 | 11 | 0 |
| Launcher.Services.Tests | 328 | 1 | 0 |
| Launcher.IntegrationTests | 13 | 0 | 0 |
| SDK.Tests | 721 | 24 | 17 |
| Packaging.Tests | 63 | 16 | 0 |
| Packaging.Worker.Tests | 30 | 1 | 0 |

- The server started and redirected to its login page. The launcher was not started.
- Playwright's browser was not installed, which fails the browser-based Server.UI tests. Many SDK and Packaging failures are tests that expect Windows paths. Not every failure was traced, so repeat the suites on Windows before treating any as known.

## Remaining verification

1. Clone and configure local remotes.
2. Run restore, server build, Windows launcher build, relevant tests and launch smoke tests in an environment with .NET 10 and Node.
3. Map real code seams for renderer/window management, launcher services, plugins and game data bindings.
4. Document performance considerations on low-spec Windows 10/11 hardware.

## Important limitations

This audit is source inspection plus the Linux builds and tests above. Later Windows results are in BASELINE_TEST_RESULTS.md. No runtime memory benchmarking, package capture test or server deployment has been performed. Do not mark such steps completed before running them.
