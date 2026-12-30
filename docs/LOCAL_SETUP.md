# LAN System — Local Files and Server

**Updated:** 2026-12-30

This repository is public. Do not add computer names, network addresses, accounts, passwords or game files to it.

## Where things are

Work moved to a new Windows PC on 2026-12-29 and 2026-12-30. These paths are on that PC:

| What | Location |
|---|---|
| Original game collection (394,056 files, 347 GB) | `D:\LAN\GamesToLAN` |
| Import project: scripts, artwork, import records | `D:\LAN\LANSystem` |
| Changed files kept from the old test installs | `D:\LAN\LANSystem-test-install-changes` |
| LANCommander server, database and archives | `D:\LAN\LANCommander` |
| Untouched database and settings backup | `D:\LAN\Backups\LANCommander-2.2.0-rc.2-2026-12-30` |

The 106 GB of old test installs was not copied. The originals are still on the previous PC, whose server must stay off so the two libraries do not drift apart.

## Running server

- Official LANCommander 2.2.0-rc.2, not a build of this fork. This fork's code is based on 2.2.2.
- SQLite database, 3,143 archives, 1,243 published games.
- Start: `D:\LAN\LANCommander\Server\LANCommander.Server.exe`. Stop: Ctrl+C in its window. It does not start with Windows.
- Checked on 2026-12-30: files match the previous PC by size and date, the database passes its integrity check, every archive is present at the right size, 22 archives were read in full, and the login page loads.
- Not checked: signing in, installing a game, connecting from another computer.

## Still to do

- [ ] Sign in, then install and launch a game from another computer.
- [ ] Update the import scripts, which still use the previous PC's paths. They need PowerShell 7.4 or later, DOSBox and ScummVM.
- [ ] Import the 14 prepared games, finish 5 drafts, and fix 33 with startup problems.
- [ ] Back up the database and settings again, then upgrade the server to 2.2.2.
