# LAN System — Architecture

Read from source at upstream 2.2.2 on 2026-12-31. Paths are relative to the repository root.

## Overview

```
Launcher (Avalonia, .NET 10)            Server (ASP.NET Blazor, .NET 10)
  Views / ViewModels                      Server.UI, Endpoints/ (minimal APIs), Hubs (SignalR)
  Launcher.Services                       Server.Services
  Launcher.Data (SQLite cache)            Server.Data (SQLite, MySQL or PostgreSQL)
        └────────── LANCommander.SDK: API clients, models, scripts, plugin loader ──────────┘
```

Both sides depend on `LANCommander.SDK`, so their versions must be kept close: a major version mismatch can stop them talking.

## Launcher

| Part | Where | Notes |
|---|---|---|
| Startup | `LANCommander.Launcher/Program.cs`, `App.axaml.cs` | Registers services, creates `MainWindow` directly, then runs `StartupSequence`: storage, finish update, connect, plugins |
| Window | `Views/MainWindow.axaml` | Borderless. Hosts `CurrentView` (splash, server selection, sign-in, shell) under a floating title bar |
| Shell | `Views/ShellView.axaml`, `ViewModels/ShellViewModel.cs` | Left rail, page, footer. `ShellViewModel` owns the pages and is rebuilt on every sign-in |
| View lookup | `LANCommander.Launcher.Plugins/ViewRegistry.cs` | View model type to view. The most derived type wins, then the last one registered |
| Navigation | `Services/NavigationService.cs` | Current page and back history |
| Dialogs | `Views/*Overlay.axaml` | Added to the main window's `OverlayLayer` |
| Theme | `Theme/ColorPalette.axaml`, `Theme/LANCommander.axaml` | Colours, fonts, control styles |
| Installing | `LANCommander.Launcher.Services/InstallService.cs` | One shared queue; also updates and version switches |
| Library sync | `LANCommander.Launcher.Services/ImportService.cs` | Copies server records to the local cache, refreshes installed games |
| Fixtures | `LANCommander.Launcher/Fixtures/` | Every screen from canned data, for screenshot tests and `LANCOMMANDER_FIXTURE` previews |

**Where data goes** (`LANCommander.SDK/AppPaths.cs`): `LANCOMMANDER_DATA_DIR` environment variable if set, otherwise `Data` in the *current folder* when that is writable, otherwise the user's local app data. Starting the same launcher from a different folder can therefore open a different, empty profile.

## Server

| Part | Where |
|---|---|
| HTTP API | `LANCommander.Server/Endpoints/*.cs`, one file per area (`/api/Games`, `/api/Depot`, `/api/Library`, `/api/Saves`, ...) |
| Live connections | `LANCommander.Server/Startup/SignalR.cs`: RPC, chat, game servers, logging, script debugger |
| Logic and records | `LANCommander.Server.Services/`, `LANCommander.Server.Data/Models/` |
| Import and export | `LANCommander.Server.ImportExport/` |
| Self-update | `LANCommander.Server.Services/GitHubService.cs` and `UpdateService.cs`; the release source is this fork's repository (`LANCommander.SDK/Updating/ForkReleases.cs`) |

## Reused capabilities, by later milestone

| Milestone | Already there | Missing |
|---|---|---|
| M2 saves | Upload and download (`SDK/Clients/SaveClient.cs`, `Endpoints/SaveEndpoints.cs`), per user, with an optional limit (`UserSaves.MaxSaves`, off by default) | Conflict handling between two PCs is unverified |
| M3 LAN | Discovery by UDP broadcast on port 35891 (`SDK/Clients/DiscoveryBeacon.cs`, `DiscoveryProbe.cs`), chat, presence, matches, network relay | Play-next voting, polls, game requests. `Rating` records hold a score and its source, not players' votes |
| M4 versions | `GameVersion` records with drafts, publishing, and their own archive, scripts, actions, save paths and options (`GameVersionService.cs`) | A limit on versions kept, change detection, deduplication, incremental transfer |
| M5 capture | `.lcx` builder (`LANCommander.Packaging/LCX/`), directory comparison (`Analysis/`), install monitor (`LANCommander.Packaging.Worker.Core/`), launcher wizard (`ViewModels/Packaging/`) | Clean VM baselines, independent replay |

An `.lcx` is a zip with `Manifest.yml` and one `Archives/{id}` entry per archive.

## Plugins

Loaded by `LANCommander.SDK/Plugins/PluginLoaderService.cs`; a plugin runs as full .NET code, not sandboxed.

- **Launcher** (`LANCommander.Launcher.Plugins/Extensions/`): context menu items, footer controls, game detail tabs, manage sections, pages, settings sections. None reaches the window itself.
- **Server** (`LANCommander.Server.Plugins/`): endpoints, pages and navigation, their own database tables (`Data/PluginDbContext.cs`), recurring jobs (`IRecurringJobScheduler`), package import and export, events.

Server plugins can hold M3 voting and the planned nightly library scan without changing core code.

## Tests

`LANCommander.*.Tests`. Results and known failures are in BASELINE_TEST_RESULTS.md. Launcher service tests mostly use EF's in-memory database, which accepts queries SQLite rejects; use SQLite when testing a query.
