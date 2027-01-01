# LAN System — Skin Engine Design

## Goal

Sculpted, irregular, early-2000s Winamp and Windows Media Player style windows around the real launcher. Not colour themes.

## Decision: a small change to the main window

| Option | For | Against |
|---|---|---|
| Plugin | No core change | Plugins load after the window exists and can't reach it |
| Replace `ShellView` through `ViewRegistry` | Existing hook | Covers only the signed-in shell; the window, title bar, splash and sign-in stay rectangular. Copies upstream's shell, so every upstream change must be copied too |
| A second main window | Full freedom | Tray, updates, links, big screen and dialogs all look for `MainWindow` |
| **Skin mode in `MainWindow`** (chosen) | Pages, commands and dialogs stay upstream's; four names and one line change in upstream files | Pages keep their own layout inside the opening |

## How it works

Code is in `LANCommander.Launcher/Skins/` and `Views/MainWindow.Skin.cs`.

1. `Skin.Load` reads and checks the whole package, artwork included, before the window changes.
2. The window becomes transparent. Its title bar and resize borders are hidden, not removed.
3. The body artwork goes behind the pages, and the pages are moved and clipped into the skin's opening.
4. The skin's buttons, text and progress bars go on top.
5. The window is clipped to the outline, dialogs included. On Windows the outline is also set as the window's region, so clicks in the gaps reach whatever is behind.

Every change is undone when the skin is removed. Maximizing or entering big screen mode shows the standard window, and the skin returns afterwards.

## Package format, version 1

A folder with `skin.json` and PNG or JPEG files. The format, every action, value and panel, and the standards for a good skin are in [RULES.md](../LANCommander.Launcher/Assets/SkinKit/RULES.md) of the skin kit, the only place they're written down. A test fails when the code has something the rules don't.

`Assets/Skins/Reactor` is a frame around the standard pages; `Assets/Skins/Orbital` draws the library itself. Skins share nothing: each folder holds everything it uses.

One clock at 20 frames a second moves animated images. It stops while the window is minimized or hidden, while a game started from the launcher is being played, and when the user turns animations off.

`chat.live` is the server's ordinary thread between all its users, so it works with an unchanged server and shows up in the standard launcher too. The first message starts it. When someone new signs up, the next message starts a new thread that includes them. What was said before stays on screen until the launcher restarts, and in the old thread in the chat window.

A skin with a `library.list` replaces the library page and the game page's buttons. The pages appear, in the frame, for everything else: depot, downloads, settings, sign-in and a game's full page.

Any part of the body that isn't a control drags the window.

## Choosing, adding and making skins

Settings has a Skin section: choose one (at once, without a restart), add one from a .zip, open the folder they're in, and export the **skin kit**, which people give to their own AI agent. Added skins are in `Skins` beside the launcher's settings. `Skins/SkinLibrary.cs` does this.

The kit is `Assets/SkinKit`: the rules, a JSON Schema made from the types that read `skin.json` (`SkinSchema.cs`), a starter skin drawn by a script, and Python helpers for artwork. `LANCommander.Launcher --check-skin <folder>` (`SkinCheck.cs`) says why a skin is refused or where it misses a standard, and draws it with sample data, without a window or server.

## Safety

- A skin is data. It can't run code, load a web address or name a file outside its folder.
- Unknown properties, actions and values are refused rather than ignored.
- Files are limited to 16 MB, images to 16 megapixels, and a skin to 200 elements.
- A skin that can't be used is logged, and the standard window is shown.
- From a .zip only `skin.json` and artwork are unpacked, by bare file name, at most 200 MB. It is added only if it can be used, and never over a skin that is there.
- Only the launcher's own skins bring a font file. Others name an installed font.

## Accessibility

Skin buttons are real buttons: Tab, Enter, gamepad navigation, screen reader names and a focus outline. Gamepad navigation across a skin has not been tested.

## Older PCs

- Text keeps its normal size. Skins shrink to fit the screen down to 40%, and fit again when the screen changes; below that the standard window is used. Pages are laid out at least 900 wide and drawn smaller when the opening is narrower.
- A skin without animations, or with them off, redraws nothing while idle. Orbital's animations cost about 6% of one core on a desktop PC with an RTX 3090, against 2% with them off. Before only the changed areas were redrawn and the artwork stayed on the graphics card, it was 62%. Not measured on an older PC.
- Artwork is held in memory decoded: Reactor's body takes about 14 MB, Orbital's about 34 MB and its page frame 17 MB at full size. Artwork is loaded no sharper than the sharpest screen can show, which on an ordinary screen is a quarter of that.
- Cost on a dual-core PC with 4 GB and a hard drive is **not measured**.

## Try it

Choose one in Settings. Or set `LANCOMMANDER_SKIN` to `Orbital` or `Reactor`, or to the full path of a skin folder, before starting the launcher; it goes before the one in Settings. In a Debug build, `LANCOMMANDER_FIXTURE=Skin.Orbital` or `Skin.Library` previews one with sample data and no server.

`node Scripts/skins/reactor.mjs` redraws Reactor's artwork. Orbital's comes from a painted picture with its text removed.

## Left for M1

- Detached panels and sliders. The offline and update notices sit in the standard title bar, so a skin hides them; Orbital shows offline itself.
- A page layout for skins: the standard rail and footer repeat the skin's own buttons, and at this width the footer's download numbers touch its progress bar.
- Resizing by a skin's edges. Skinned windows are a fixed size.
- Bring Reactor up to the kit's standards: it is 1220x760 and has two texts smaller than 12.
