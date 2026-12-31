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

- Put new work in new files. Current changes to upstream's launcher files are four element names in `MainWindow.axaml`, one line in `App.axaml.cs`, and the fix below.
- Don't rename or reformat upstream code, projects or namespaces.
- Prefer a plugin when its extension points are enough.
- Keep fixes to upstream code in their own commits so they can be offered upstream. Offering one needs Mike's approval.

| Fix | Status |
|---|---|
| Installed games' config never refreshed on SQLite (`ImportService.cs`) | Fixed here; still present in upstream `main` on 2026-12-31; not reported |

## Versions and releases

- Fork builds use upstream's version with a suffix, such as `2.2.2-lan.1`. Not in use yet.
- No fork build is given to anyone until self-updating stops offering official builds (TODO M0.17).

## Licences

- Keep upstream's MIT `LICENSE` and copyright, and `THIRD-PARTY-NOTICES.md`. Add new dependencies to the notices.
- Skin artwork must be original or carry a licence that allows sharing. Reactor's is original and drawn by `Scripts/skins/reactor.mjs`.
- No game files, saves, keys or Windows components in the repository. It is public.
