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

A folder with `skin.json` and PNG or JPEG files. `Assets/Skins/Reactor` is a complete example.

| Field | Meaning |
|---|---|
| `schema` | `1`. Anything else is refused |
| `name`, `author` | Shown to people |
| `size` | Window size in design units; all positions use these |
| `imageScale` | Artwork pixels per unit. Reactor ships at 2 for high-DPI screens |
| `body` | The main artwork |
| `outline` | Window shape as SVG path data. Prefix `F1` and wind a contour the other way to cut a hole |
| `content` | `rect` for the pages (at least 600x400) and an optional `shape` |
| `elements` | `button`, `text` or `progress`, each with a `rect` |

**Buttons** have an `action`, a `label` for tooltips and screen readers, an optional click `shape`, and images for `normal`, `hover`, `pressed`, `disabled` and `selected`. Only `normal` is required.

- Window: `window.minimize`, `window.menu`, `window.close`. All three are required, so a skin can't trap anyone.
- Launcher: `nav.library`, `nav.depot`, `nav.downloads`, `nav.settings`, `nav.back`, `library.refresh`, `chat.open`.

**Text** shows `page.title`, `player.name`, `launcher.status`, `download.title` or `download.speed`. The status is the game downloading, or OFFLINE; after losing the server the launcher retries for about 40 seconds before it counts as offline. **Progress** shows `download.progress`.

Any part of the body that isn't a control drags the window.

## Safety

- A skin is data. It can't run code, load a web address or name a file outside its folder.
- Unknown properties, actions and values are refused rather than ignored.
- Files are limited to 16 MB, images to 16 megapixels, and a skin to 200 elements.
- A skin that can't be used is logged, and the standard window is shown.

## Accessibility

Skin buttons are real buttons: Tab, Enter, gamepad navigation, screen reader names and a focus outline. Gamepad navigation across a skin has not been tested.

## Older PCs

- Text keeps its normal size. A skin shrinks to fit the screen down to 85%; below that the standard window is used.
- Artwork is static, so an idle skin should redraw nothing.
- Each skin's artwork is decoded in full: Reactor's body takes about 14 MB. Decode to the size shown in M1.
- Cost on a dual-core PC with 4 GB and a hard drive is **not measured**.

## Try it

Set `LANCOMMANDER_SKIN` to `Reactor`, or to the full path of a skin folder, before starting the launcher. In a Debug build, `LANCOMMANDER_FIXTURE=Skin.Library` previews it with sample data and no server.

`node Scripts/skins/reactor.mjs` redraws the artwork.

## Left for M1

- Choose a skin in Settings, save the choice, and switch without restarting.
- Animated elements, detached panels, sliders, and showing elements only in some states, such as offline or update available. Those two notices sit in the standard title bar, so a skin hides them today.
- A page layout for skins: the standard rail and footer repeat the skin's own buttons, and at this width the footer's download numbers touch its progress bar.
- Resizing by a skin's edges. Skinned windows are a fixed size.
- Sharing skins as a single file, and a guide for making them.
