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

A folder with `skin.json` and PNG or JPEG files. `Assets/Skins/Reactor` is a frame around the standard pages; `Assets/Skins/Orbital` draws the library itself. Skins share nothing: each folder holds everything it uses.

| Field | Meaning |
|---|---|
| `schema` | `1`. Anything else is refused |
| `name`, `author` | Shown to people |
| `size` | Window size in design units; all positions use these |
| `imageScale` | Artwork pixels per unit. Reactor ships at 2 for high-DPI screens |
| `body` | The main artwork |
| `outline` | Window shape as SVG path data. Prefix `F1` and wind a contour the other way to cut a hole |
| `font` | A font family in the folder. Bundled skins only, because fonts are parsed by native code |
| `content` | `rect` for the pages (at least 600x400), an optional `shape`, an `inset` that keeps signed-in pages off curved edges, a `surface` color for the pages' bars and cards, and a `frame` image shown only behind a page, which can have its own window `outline` |
| `elements` | `button`, `text`, `progress`, `image` or `panel`, each with a `rect` and an optional `when` |

`when` lists what must all be true: `library` (the skin's own library is on show), `page` (one of the launcher's pages is), `online`, `offline`, `downloading`, `playable` (the launch button would do something).

**Images** can move. `animate` is a list of up to 4, each with a `kind`, the `seconds` a round takes (0.5 or more, so nothing flashes), a `pause` between rounds and a `delay`:

- `pulse` fades the image in and out, and `path` sends it along SVG path data. Both are hidden while animations are off.
- `float` drifts by `move` to each side, and `spin` turns. Without animations these images stay in their place.

One clock at 20 frames a second moves everything. It stops while the window is minimized or hidden, while a game started from the launcher is being played, and when the user turns animations off with a `skin.animations` button. The choice is saved in the launcher's settings.

**Buttons** have an `action`, a `label` for tooltips and screen readers, an optional click `shape`, and images for `normal`, `hover`, `pressed`, `disabled` and `selected`. Only `normal` is required.

- Window: `window.minimize`, `window.menu`, `window.close`. All three are required, so a skin can't trap anyone. Also `window.maximize`, which shows the standard window until it is restored.
- Launcher: `nav.library`, `nav.depot`, `nav.downloads`, `nav.settings`, `nav.back`, `chat.open` (the chat window), `chat.live` (the skin's own chat), `download.clear`, `skin.animations`.
- Library: `library.refresh`, `library.filter`, `library.installed`, `library.favorites`, `library.previous`, `library.next`, `library.random`, `library.search`.
- The chosen game: `game.primary` (install, launch, update or stop), `game.play`, `game.stop`, `game.menu`, `game.page`, `game.manage`, `game.verify`, `game.folder`, `game.manual`, `game.favorite`.

**Text** shows one of:

- `page.title`, `player.name`, `launcher.status`, `server.status`, `players.playing`, `chat.people`
- `download.title`, `download.speed`, `download.detail`, `download.remaining`, `download.queue`
- `library.count`, `library.installed`, `library.filter`, `library.position`, `library.playTime`
- `game.title`, `game.primary`, `game.genres`, `game.released`, `game.players`, `game.size`, `game.lastPlayed`

 The status is the game downloading, or OFFLINE; after losing the server the launcher retries for about 40 seconds before it counts as offline. **Progress** shows `download.progress`.

**Panels** are live views:

| View | Shows |
|---|---|
| `library.list` | The library. `insets` let rows follow a slanted edge, and `scroll` is the track for a `thumb` image |
| `library.search` | The search box |
| `library.recent`, `library.mostPlayed` | This computer's play sessions |
| `game.cover` | The chosen game's background picture, or its cover, cut to `shape` |
| `players.playing` | Who on the server is in a game |
| `library.favorites` | The games marked as favorites on this computer |
| `download.ring`, `download.graph` | How far the download is, and its speed over the last moments |
| `chat.live` | One conversation with everyone on the server |

`chat.live` is the server's ordinary thread between all its users, so it works with an unchanged server and shows up in the standard launcher too. The first message starts it. When someone new signs up, the next message starts a new thread that includes them. What was said before stays on screen until the launcher restarts, and in the old thread in the chat window.

A skin with a `library.list` replaces the library page and the game page's buttons. The pages appear, in the frame, for everything else: depot, downloads, settings, sign-in and a game's full page.

Any part of the body that isn't a control drags the window.

## Safety

- A skin is data. It can't run code, load a web address or name a file outside its folder.
- Unknown properties, actions and values are refused rather than ignored.
- Files are limited to 16 MB, images to 16 megapixels, and a skin to 200 elements.
- A skin that can't be used is logged, and the standard window is shown.

## Accessibility

Skin buttons are real buttons: Tab, Enter, gamepad navigation, screen reader names and a focus outline. Gamepad navigation across a skin has not been tested.

## Older PCs

- Text keeps its normal size. Skins shrink to fit the screen down to 40%, and fit again when the screen changes; below that the standard window is used. Pages are laid out at least 900 wide and drawn smaller when the opening is narrower.
- A skin without animations, or with them off, redraws nothing while idle. Orbital's animations cost about 6% of one core on a desktop PC with an RTX 3090, against 2% with them off. Before only the changed areas were redrawn and the artwork stayed on the graphics card, it was 62%. Not measured on an older PC.
- Artwork is held in memory decoded: Reactor's body takes about 14 MB, Orbital's about 34 MB and its page frame 17 MB at full size. Artwork is loaded no sharper than the sharpest screen can show, which on an ordinary screen is a quarter of that.
- Cost on a dual-core PC with 4 GB and a hard drive is **not measured**.

## Try it

Set `LANCOMMANDER_SKIN` to `Orbital` or `Reactor`, or to the full path of a skin folder, before starting the launcher. In a Debug build, `LANCOMMANDER_FIXTURE=Skin.Orbital` or `Skin.Library` previews one with sample data and no server.

`node Scripts/skins/reactor.mjs` redraws Reactor's artwork. Orbital's comes from a painted picture with its text removed.

## Left for M1

- Choose a skin in Settings, save the choice, and switch without restarting.
- Detached panels and sliders. The offline and update notices sit in the standard title bar, so a skin hides them; Orbital shows offline itself.
- A page layout for skins: the standard rail and footer repeat the skin's own buttons, and at this width the footer's download numbers touch its progress bar.
- Resizing by a skin's edges. Skinned windows are a fixed size.
- Sharing skins as a single file, and a guide for making them.
