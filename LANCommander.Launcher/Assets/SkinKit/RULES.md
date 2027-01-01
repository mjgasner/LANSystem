# Rules for making a LAN System skin

For AI agents and people. Version 1 of the format. **Must** means that the launcher refuses the skin otherwise. **Standard** means that the skin works without it but isn't finished; each has a number, which the checker uses.

A skin replaces the launcher's whole window with a sculpted picture that has working buttons, lists and text in it, as Winamp and Windows Media Player skins did in the early 2000s. It is a folder with `skin.json` and pictures. It holds no code.

## 1. What a good skin looks like

1. **It is an object, not a theme.** Something made of chrome, glass, bone, brass, slime or stone, with light falling on it. If it would still work as a page with other colors, start again.
2. **Ridiculousness: 10 out of 10.** A 6 is a nice window with a fancy border. A 10 wastes space on purpose, puts things at odd angles, and gives a whole region to art that does nothing at all. Look at `examples/orbital.jpg`.
3. **No plain rectangles.** The window has an irregular outline with bays, horns or tails. Panels have curved or slanted edges. Lists follow those edges (`insets`).
4. **One object.** Every panel sits in the same body, with the same material and light, and is visibly attached to it. Nothing floats beside the window, and nothing looks added later.
5. **One clear thing to do.** However wild the rest is, the launch button is the brightest and largest control, and everything that can be clicked looks like it.
6. **Words stay readable.** Live text goes on dark, calm glass. Wildness belongs around the words, not behind them.
7. **It moves a little.** Lights that breathe, something that drifts. Nothing flashes.
8. **It is its own.** Share nothing with another skin: no files, no layout. Copying a part and then changing it is fine.

**Leave out of the art:** game covers, logos and characters, other companies' logos, real people, and features the launcher doesn't have (only the actions in section 5 exist). Skins get passed around, so use only pictures you may share.

## 2. How to make one

Do these in order. Look at the pictures after each step.

1. **Plan on paper.** Size 1920x1080. Decide the object, the material, the one useless region, and where these go: library list with filter and search, the chosen game's picture with the launch button, downloads, favorites or chat, the main buttons, and the window buttons.
2. **Make one picture of the whole window**, straight from the front, on a plain background.
   - *With an image model:* ask for the finished window with its panels **empty**: "a freeform early-2000s media player skin, front view, [your object], dark empty glass panels, no text". Get 16:9 and upscale it to 3840x2160. Show it to the person before going on.
   - *With code:* start from `starter/draw.py` and `tools/skinart.py`. Draw everything from the same list of shapes that writes `skin.json`.
3. **Empty the panels.** Anything that changes is live text, so no words, numbers or sample rows may be left in the painting: `erase()`. Painted titles ("GAME LIBRARY") and button names are fine. Paint out every button, checkbox and scroll bar that won't work as well: nothing may look clickable and do nothing.
4. **Cut out the buttons** with their exact shape and make their states: `cut()` and `save_states()`. The normal button may stay in the body picture too; the button's image lies over it.
5. **Trace the outline**: paint or select the object as a mask, then `outline_of(mask)`. Holes between parts can stay dark, or be real holes (section 4).
6. **Make a frame for the launcher's own pages** (depot, downloads, settings, sign-in). It is a picture shown over the middle of the skin while a page is open. Keep the main buttons and the window buttons outside it.
7. **Write `skin.json`**, then run the checker:

   ```
   LANCommander.Launcher.exe --check-skin <skin folder> [folder for the results]
   ```

   In PowerShell, put ` | Out-Host` behind it to see the report there too; without it the command returns at once and the report is only in `check.txt`.

   It writes `check.txt`, `preview.png` (the library), `preview-page.png` (with a page open) and `preview-map.png` (where everything is). **Look at all three pictures.** The report finds what can be measured; only looking finds a list running over a panel's edge.
8. **Fix and check again** until it says OK and the pictures look right. Then zip the folder.

No launcher at hand? Check `skin.json` against `skin.schema.json`, go through section 3 by hand, and tell the person that the skin hasn't been checked by the launcher.

## 3. Standards

| | Standard | Why |
|---|---|---|
| S1 | `size` is 16:9. 1920x1080 is usual | It fills a screen without waste. Larger screens show it at its own size, smaller ones shrink it |
| S2 | `imageScale` 2, and the body picture exactly `size` times that | Sharp on high-DPI screens. Never upscale a small picture just to get there |
| S3 | Buttons for `nav.library`, `nav.depot`, `nav.downloads`, `nav.settings` and `nav.back`; with a library list also `game.primary`, `game.menu` and `library.filter` | Without them people get stuck. Settings is where a skin is changed |
| S4 | Controls and text lie inside the outline | Outside it they're cut off |
| S5 | Buttons are at least 24x24 | Skins shrink to 40% on small screens. Make the main ones 40 high |
| S6 | Buttons have `hover`, `pressed` and `disabled` images, and `selected` where the button shows a state (pages, favorites, animations) | People see what they can do |
| S7 | `fontSize` at least 12, lists and body text 14 to 16. A text's rect at least 1.3 times as high as its `fontSize` | Readable, and not cut off |
| S8 | Contrast of 4.5 between text and what is behind it, or 3 from `fontSize` 20 | Readable on a bad projector at 3 in the morning |
| S9 | At most 60 moving images, rounds of 2 seconds or more, and a `skin.animations` button if anything moves | Old PCs, and people who get sick from movement |
| S10 | Controls and text don't cover one another, and whatever lies or moves where pages and their frame open has `"when": ["library"]` | Otherwise one can't be clicked, or text shows through the page |
| S11 | At most 90 MB of artwork in memory (width x height x 4 bytes, all pictures together), no unused files | Old PCs. Crop pictures to what they show; use .jpg for the body |
| S12 | `name` and `author` filled in | So people know whose work it is |

Two that can't be measured: allow for long values (a game can be called "The Lord of the Rings: The Battle for Middle-earth II", a player has any name), and give buttons a `label` that says what they do, because screen readers and tooltips use it.

## 4. The file

`skin.json`, in UTF-8. Positions are in design units, the numbers `size` is given in, from the top left. Rects are `[x, y, width, height]`. Shapes are SVG path data, in the window's units too, not the element's.

| Field | Meaning |
|---|---|
| `schema` | **Must** be `1` |
| `name`, `author` | Shown to people. `name` **must** be given, at most 80 characters |
| `size` | `[width, height]` of the window. **Must** be from 640x480 to 4096x4096 |
| `imageScale` | Picture pixels per unit, 1 to 4 |
| `font` | The name of one font that comes with Windows, such as `Trebuchet MS`, `Bahnschrift` or `Impact`. Computers without it use the launcher's own. Left out, text is monospace. Font files aren't loaded |
| `body` | The picture of the whole window |
| `outline` | The window's shape. Outside it nothing shows and clicks go to what is behind. Start with `F1` and wind a contour the other way to cut a hole |
| `content` | Where the launcher's own pages go, below |
| `elements` | Everything on top of the body, later ones in front. At most 200 |

`content`:

| Field | Meaning |
|---|---|
| `rect` | The opening. **Must** be at least 600x400. Pages are laid out at least 900 wide and drawn smaller in a narrower opening, so aim for 900 or more |
| `shape` | The opening's shape, if it isn't a rectangle |
| `inset` | `[left, top, right, bottom]` that keeps pages away from curved edges |
| `surface` | Color of the pages' bars and cards, to match the glass. May be see-through: `#AARRGGBB` |
| `frame` | For a skin with a library list: `image` and `rect` of the picture behind an open page, and `outline`, the window's shape while it shows, if the frame reaches outside the usual one |

A skin **without** a `library.list` panel is a frame around the launcher's own pages, which then always show. That is much less work, and much less of a skin.

**Elements** have a `type`, a `rect` inside the window, and optionally `when`: conditions that all have to be true for it to show.

| `when` | True while |
|---|---|
| `library` | The skin's own library is on show |
| `page` | One of the launcher's pages is |
| `online`, `offline` | The server is there, or isn't |
| `downloading` | Something downloads |
| `playable` | The launch button would do something |

**`button`**: `action` (section 5), `label`, `images` with at least `normal`, and an optional `shape` for where it can be clicked. All states have the button's rect.

**`text`**: `bind` (section 6), `fontSize`, `color`, `align` (`left`, `center`, `right`), `bold`, `italic`, and `empty`, shown when there is nothing to say. One line, cut with "..." where it doesn't fit.

**`progress`**: `bind` is `download.progress`, `image` is the full bar. It is uncovered from left to right. Paint the empty track in the body.

**`image`**: `image`, and optionally `animate`, a list of up to 4:

| `kind` | Does | Also needs |
|---|---|---|
| `pulse` | Fades in and out. Hidden when animations are off, so draw the lit version and leave the unlit one in the body | |
| `path` | Travels along `path`. Hidden when animations are off | `path` |
| `float` | Drifts by `move` to each side of its place | `move`: `[x, y]`, at most 200 |
| `spin` | Turns around its middle | |

`seconds` is how long a round takes (**must** be 0.5 or more), `pause` the wait between rounds, `delay` how far in it starts. Give neighbors different times, so that they don't move as one.

**`panel`**: `view` (section 7), `fontSize`, `color`, `accent`, `rowHeight`, `bold`, `italic`, and for some views `shape`, `insets`, `scroll` and `images`.

Files **must** be .png or .jpg, at most 16 MB and 16 megapixels each, in the skin's own folder, with names of only letters, digits, `-` and `_`. Anything the format doesn't know is refused, so don't add fields of your own.

## 5. What buttons can do

The window **must** have `window.minimize`, `window.menu` and `window.close`, so that nobody gets trapped.

| `action` | Does |
|---|---|
| `window.minimize`, `window.close` | As named. Closing hides the launcher by the clock |
| `window.maximize` | Shows the standard look on the full screen until it's restored |
| `window.menu` | Opens the profile menu. It is off until someone signs in |
| `nav.library`, `nav.depot`, `nav.downloads`, `nav.settings` | Opens that page. The library is the skin's own if it has a list |
| `nav.back` | Goes back |
| `library.filter` | Opens the filter menu: all, favorites, installed, genres |
| `library.installed`, `library.favorites` | Turns that filter on or off |
| `library.search` | Puts the cursor in the search box |
| `library.refresh` | Reads the library from the server again |
| `library.previous`, `library.next`, `library.random` | Chooses another game |
| `game.primary` | Installs, launches, updates or stops the chosen game, whichever fits. Put the text `game.primary` on it |
| `game.play`, `game.stop` | Only that |
| `game.menu` | Opens everything that can be done with the game |
| `game.page`, `game.manage`, `game.verify`, `game.folder`, `game.manual` | Its page, settings, file check, folder and manual |
| `game.favorite` | Marks it as a favorite or not |
| `download.clear` | Clears finished downloads |
| `chat.live` | Puts the cursor in the skin's own chat |
| `chat.open` | Opens the separate window for private chats |
| `skin.animations` | Turns movement on or off |

The launcher turns buttons off by itself when they can't do anything. They then show `disabled`.

## 6. What text can show

| `bind` | For example |
|---|---|
| `page.title` | My Library |
| `player.name` | Player One |
| `launcher.status` | The game downloading, OFFLINE, or what `empty` says |
| `server.status` | Online |
| `players.playing` | 3 |
| `chat.people` | 12 people |
| `library.count`, `library.installed` | 1814 and 27 |
| `library.filter` | All Games |
| `library.position` | 8 / 1814 |
| `library.playTime` | 537 h |
| `game.title` | Unreal Tournament 2004 |
| `game.primary` | LAUNCH, INSTALL, INSTALLING, QUEUED, UPDATE, STARTING, STOP, REMOVING |
| `game.genres`, `game.released`, `game.players`, `game.size`, `game.lastPlayed` | Action, First-Person Shooter / 2004 / Single-player, 2–32 LAN / 5.05 GB / 3 days ago |
| `download.title`, `download.speed`, `download.detail` | Battlefield 1942 / 18.4 MB/s / 2.04 GB / 5.05 GB (40%) |
| `download.remaining`, `download.queue` | 2m 43s remaining / 2 waiting  1 failed |
| `download.progress` | Only for `progress` |

## 7. Live panels

| `view` | Shows | Its own options |
|---|---|---|
| `library.list` | The library, scrolling. Can hold thousands of games | `insets`: `[[y, inset], ...]` from the top, so that rows start along a slanted edge. `scroll`: the rect the scroll thumb travels in. `images`: `selected` (behind the chosen row), `installed` and `missing` (small marks), `thumb` |
| `library.search` | The search box, without a background: paint one | |
| `library.favorites` | The player's favorites, scrolling | |
| `library.recent`, `library.mostPlayed` | What was played on this computer | |
| `game.cover` | The chosen game's picture, cropped to fill | `shape` cuts it |
| `players.playing` | Who is in which game | |
| `download.ring` | A ring that fills, with the percentage. `accent` is the ring | Make it square |
| `download.graph` | Bars of the speed over the last moments, in `color` up to `accent` | |
| `chat.live` | One conversation with everyone on the server, and a line to write in at the bottom | The bottom 2.3 times `fontSize` is the writing line: paint a field there |

`rowHeight` applies to the lists, 12 to 200. About 1.7 times `fontSize` reads well.

## 8. Before handing it over

- [ ] The checker says OK, and you looked at all three pictures
- [ ] Everything that looks like a control is one
- [ ] No words or numbers are painted where live ones go, and no game's art or anyone's logo is in the picture
- [ ] The launch button is the first thing you see
- [ ] There is a region that does nothing and makes people smile
- [ ] Settings can be opened, and the window can be closed, with a page open too
- [ ] The zip holds `skin.json` and its pictures, at the top or in one folder
