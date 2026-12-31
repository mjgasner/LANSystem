# LAN System — Roadmap

Order and reasons. Tasks and their state are in TODO.md.

| Milestone | Outcome | Depends on | Main risk |
|---|---|---|---|
| M0 | Verified base, docs, one skin prototype | — | — |
| M1 | Skins people can pick, make and share | Prototype | Cost on old PCs; pages designed for a wide window |
| M2 | Pages and saves that hold up in daily use | M1 for the look; save checks can start now | Two PCs using one player's saves |
| M3 | Voting, polls, requests | Server plugin points | Little; new and separate |
| M4 | Current plus five versions, smaller updates | Upstream version records | Deleting the wrong version; needs backups first |
| M5 | Repeatable installs captured in clean VMs | Upstream packaging | DRM, drivers and machine-bound games won't transfer |
| M6 | Other ways to run stubborn games | M5 findings | May not be worth it; experiments only |

## Next

1. **M0.17, self-update.** Small, and required before any PC but the test PC runs a fork build.
2. **M1**, in this order: a skin picker with the choice saved, a leaner page layout inside skins, tests on an old PC, then more skins and a guide for making them.
3. **M3 voting** as a server plugin can run alongside M1, since the two share no code.
