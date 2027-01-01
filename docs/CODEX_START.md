# Initial Codex Task — LAN System M0

Repository: mjgasner/LANSystem
Parent: LANCommander/LANCommander
Documentation branch: lan-system/m0-foundation
Current base: upstream 2.2.2, commit 81a0322b57090fcfa6662bb79e812069b3878977 (main was fast-forwarded on 2026-12-28)
Original upstream fork commit: 8e76e0c452dcbb45107b9e8113e7f2e2983c17f8 (2.2.0-rc.2)

Read AGENTS.md, docs/TODO.md, docs/LAN_SYSTEM_SPEC.md, docs/M0_PRELIM_AUDIT.md, docs/LOCAL_SETUP.md, README.md and CONTRIBUTING.md first. Execute M0; do not stop after drafting a plan.

1. Verify Git status, fork history and remotes. Configure upstream https://github.com/LANCommander/LANCommander.git if missing. Work on a feature branch; preserve unrelated work.
2. Inspect real launcher Avalonia window, styles, ViewModels and service architecture; plugins and SDK; server APIs; saves, LCX distribution, packaging monitor, game versions, redistributables and test suites.
3. The baseline is stable 2.2.2. Check whether upstream has a newer stable release and record what changed; do not move the base again without approval. Do not force rebase or rewrite history.
4. Verify a recent .NET 10 SDK (see AGENTS.md), Node.js and other prerequisites. Linux results are in docs/M0_PRELIM_AUDIT.md; the Windows build, tests and launcher smoke test are still needed. Run restore, server and launcher builds and appropriate tests. Smoke-test launcher/server where execution environment permits. Record exact commands and outcomes; do not claim tests succeeded without running them.
5. Create docs/ARCHITECTURE.md, docs/ROADMAP.md, docs/UPSTREAM_STRATEGY.md, docs/BASELINE_TEST_RESULTS.md, and docs/SKIN_ENGINE_DESIGN.md. Update docs/TODO.md based on verification.
6. Design the least invasive freeform XP-era Winamp/WMP skin seam with nonrectangular windows, transparent regions, decorative imagery, arbitrary buttons/hit zones, binding to real game data, fallback skin, and performance on HDD/4GB machines. Compare a separate shell view with a small core change: the plugin API cannot change the main window (see the skin findings in docs/M0_PRELIM_AUDIT.md).
7. After baseline build, implement at most one minimal non-destructive skin integration prototype if feasible. Do not begin later milestones or rewrite launcher.
8. Commit logical changes, prepare reviewable PR, report blockers and specific next task for M1.

Preserve original MIT and third-party licenses. Never delete saves, install untrusted components or perform destructive Git operations without approval.
