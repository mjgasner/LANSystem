# LAN System — Upstream Strategy

## Remotes and branches

- `origin` is mjgasner/LANSystem, `upstream` is LANCommander/LANCommander.
- `main` follows upstream's latest **stable** release plus reviewed LAN System work. Nightlies and betas are not merged.
- Work happens on `lan-system/<topic>` branches and reaches `main` through a pull request.

## Taking an upstream release

1. Get approval to move the base, and read upstream's release notes.
2. Merge the release commit into a branch. Merge, don't rebase: published history is never rewritten.
3. Check that `Directory.Build.props` has the version the release claims. The v2.2.2 tag itself still said 2.2.1.
4. Build, run the suites in BASELINE_TEST_RESULTS.md, and compare with the recorded failures.
5. Back up a server's folder and database before running the new version on it. Migrations are not reversible.

## Keeping merges easy

- Put new work in new files. Current changes to upstream files are four element names in `MainWindow.axaml`, one line in `App.axaml.cs`, the update source in `GitHubService.cs`, one check in the launcher's `UpdateService.cs`, the development-only isolated mode in `SingleInstanceService.cs` and `App.axaml.cs`, the download bar's minimum width in `ShellView.axaml`, and the fix below.
- Don't rename or reformat upstream code, projects or namespaces.
- Prefer a plugin when its extension points are enough.
- Keep fixes to upstream code in their own commits so they can be offered upstream. Offering one needs Mike's approval.

| Fix | Status |
|---|---|
| Installed games' config never refreshed on SQLite (`ImportService.cs`) | Fixed here; still present in upstream `main` on 2026-12-31; not reported |

## Versions and releases

- A fork release built on upstream 2.2.2 is versioned `2.2.3-lan.1`, then `2.2.3-lan.2`. That sorts above 2.2.2 and below upstream's 2.2.3; `2.2.2-lan.1` would sort *below* 2.2.2. No release has been made yet.
- The fork updates itself only to releases in its own repository with the `lan` marker (`LANCommander.SDK/Updating/ForkReleases.cs`). The server looks nowhere else, and the launcher declines official versions a server offers.
- Until a fork release exists, a fork server lists no launchers to download unless some are placed in its launcher folder.
- An official launcher or server doesn't know these rules. It can move to a fork build only when someone installs one.

## Licences

- Keep upstream's MIT `LICENSE` and copyright, and `THIRD-PARTY-NOTICES.md`. Add new dependencies to the notices.
- Skin artwork must be original or carry a licence that allows sharing. Reactor's is original and drawn by `Scripts/skins/reactor.mjs`. Orbital's was made for this project; game logos and covers in the source picture were removed. Its font is Open Sans, narrowed and renamed, under the licence in its folder.
- No game files, saves, keys or Windows components in the repository. It is public.
