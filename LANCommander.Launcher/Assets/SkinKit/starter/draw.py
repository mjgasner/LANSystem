"""Draws the starter skin, "Tidepool": every picture, and skin.json. Run it from anywhere: python draw.py

It shows one way to make a whole skin from code. Change it beyond recognition. The shapes, buttons and panels below are
listed once and used for both the artwork and skin.json, so the two can't drift apart.
"""
import math, os, sys
import numpy as np

here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(here, '..', 'tools'))
from skinart import *

W, H = SIZE = 1600, 900
BRASS = (255, 214, 150)
TEAL = (70, 235, 215)
DEEP, DEEPER = (8, 44, 58), (3, 16, 28)
INK = '#E9FFF8'
ACCENT = '#5CF0DC'
shape = lambda pts: polygon(SIZE, pts)

# ── The body: lumps and tubes, never a rectangle ────────────────────────────
library = smooth([(62, 262), (150, 176), (300, 190), (405, 270), (432, 430), (398, 600), (420, 720), (300, 800), (130, 782), (48, 650), (78, 450)])
porthole = circle(742, 330, 226, 212, -8)
launch = capsule(742, 590, 300, 84, -3)
chat = smooth([(1190, 300), (1330, 258), (1480, 282), (1556, 400), (1532, 560), (1560, 720), (1470, 800), (1290, 806), (1170, 742), (1196, 600), (1160, 440)])
tank = smooth([(470, 742), (620, 704), (800, 724), (980, 700), (1108, 752), (1096, 832), (940, 858), (760, 846), (580, 862), (480, 822)])
dome = circle(1092, 196, 104, 128, 14)
spine = tube(SIZE, [(70, 120), (330, 66), (700, 84), (1040, 52), (1380, 96), (1520, 190)], [70, 104, 92, 112, 96, 120])

hull = union(
    spine,
    grow(shape(library), 24), grow(shape(porthole), 30), grow(shape(chat), 24), grow(shape(tank), 22), grow(shape(dome), 20), grow(shape(launch), 16),
    tube(SIZE, [(180, 110), (150, 180), (190, 250)], [60, 46, 90]), tube(SIZE, [(1420, 130), (1450, 200), (1420, 290)], [80, 54, 100]),
    tube(SIZE, [(400, 380), (480, 400), (560, 350)], [90, 44, 90]), tube(SIZE, [(930, 420), (1060, 470), (1190, 440)], [110, 46, 100]),
    tube(SIZE, [(742, 590), (700, 660), (690, 740)], [110, 50, 120]), tube(SIZE, [(350, 770), (440, 850), (560, 820)], [70, 34, 70]),
    tube(SIZE, [(1060, 790), (1140, 840), (1240, 770)], [80, 40, 80]), tube(SIZE, [(1000, 90), (1040, 110), (1080, 130)], [90, 80, 90]),
    # The tentacles are for nothing at all. Every skin needs a part like that.
    tube(SIZE, [(1540, 560), (1590, 640), (1550, 720), (1585, 820)], [50, 22, 18, 6]), tube(SIZE, [(60, 620), (14, 700), (50, 790), (16, 870)], [60, 24, 20, 6]),
    tube(SIZE, [(930, 840), (980, 890), (1080, 872), (1150, 892)], [50, 20, 16, 5]))
hull = (hull > .5).astype(np.float32) * hull.clip(.5, 1)

art = canvas(W, H, (4, 20, 30))
metal(art, hull, bevel=13, tint=BRASS)
metal(art, grow(hull, -11), bevel=5, tint=(214, 232, 236))
patina(art, grow(hull, -11), (46, 150, 140), 34, .75)
patina(art, hull, (190, 104, 52), 22, .35, seed=5)
for points in (library, porthole, chat, tank, dome, launch):
    metal(art, grow(shape(points), 9), bevel=5, tint=BRASS, shade=.4)
    glass(art, shape(points), DEEP, DEEPER, TEAL)

# ── The art that does nothing: something alive in the dome ──────────────────
inside = shape(dome)
glow(art, shape(circle(1090, 170, 40)), (20, 190, 190), 30, .7)
for i in range(9):
    x = 1046 + i * 11
    sway = 16 * math.sin(i * 1.9)
    t = tube(SIZE, [(x, 176), (x + sway, 214), (x - sway, 250), (x + sway * .6, 296 - abs(i - 4) * 9)], [5, 3.4, 2.4, 1]) * inside
    glow(art, t, (120, 90, 255), 3, .6)
    paint(art, t * .75, (150 + i * 10, 190, 255))
bell = shape(smooth([(1032, 182), (1046, 132), (1090, 112), (1136, 134), (1150, 184), (1122, 176), (1106, 188), (1090, 178), (1074, 190), (1058, 178)]))
glass(art, bell, (120, 250, 235), (90, 60, 200), (255, 255, 255), 8)
for x, y, r in ((60, 860, 5), (1180, 120, 7), (1020, 270, 4), (1152, 262, 5), (1036, 104, 4)):
    paint(art, shape(circle(x, y, r)) * inside * .6, TEAL)
# rivets along the back
for t in np.linspace(.04, .96, 22):
    p = np.array(smooth([(70, 120), (330, 66), (700, 84), (1040, 52), (1380, 96), (1520, 190)], 30, closed=False))[int(t * 150)]
    metal(art, shape(circle(p[0], p[1] - 31, 3.4)), bevel=2, tint=BRASS, shade=.3)

# ── Titles are painted. Numbers, names and lists are live text, so their places stay empty ──
for text, x, y in (('GAME LIBRARY', 250, 226), ('EVERYONE', 1368, 300), ('DOWNLOADS', 590, 742)):
    words(art, text, x, y, 17, (190, 255, 240))
for x, y, w, h in ((98, 250, 148, 30), (256, 250, 146, 30), (1204, 742, 318, 34), (560, 776, 470, 18)):
    well = shape(capsule(x + w / 2, y + h / 2, w, h))
    paint(art, well, (2, 12, 20))
    art += (well * (1 - blur(well, 2)))[..., None] * np.array(TEAL, np.float32) * .55

# ── Buttons: a face, an icon or a word, and its states ──────────────────────
elements = []
L = ['library']


def button(name, action, label, points, icon=None, text=None, tint=(60, 170, 178), when=None, selectable=False, size=17, ink=(240, 255, 250)):
    xs, ys = zip(*points)
    mask, (cx, cy) = shape(points), ((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2)
    metal(art, grow(mask, 4), bevel=3, tint=BRASS, shade=.5)
    glass(art, mask, [min(255, v * 1.5 + 30) for v in tint], [v * .42 for v in tint], (255, 255, 255), 7)
    if icon:
        strokes(art, icon, cx, cy, size, ink)
    if text:
        words(art, text, cx, cy, size, ink)
    rect = [math.floor(min(xs)) - 2, math.floor(min(ys)) - 2, math.ceil(max(xs) - min(xs)) + 5, math.ceil(max(ys) - min(ys)) + 5]
    states = ('normal', 'hover', 'pressed', 'disabled') + (('selected',) if selectable else ())
    elements.append({'type': 'button', 'action': action, 'label': label, 'rect': rect, 'shape': path(points),
                     'images': save_states(cut(art, rect, mask), name, here, states, (255, 220, 120)), **({'when': when} if when else {})})


ICONS = {
    'min': [[(-.6, .5), (.6, .5)]], 'max': [[(-.6, -.6), (.6, -.6), (.6, .6), (-.6, .6), (-.6, -.6)]], 'close': [[(-.6, -.6), (.6, .6)], [(.6, -.6), (-.6, .6)]],
    'menu': [[(math.cos(a) * .36, math.sin(a) * .36 - .45) for a in np.linspace(0, 6.3, 20)], [(-.8, .9), (-.5, .3), (.5, .3), (.8, .9)]],
    'back': [[(.4, -.8), (-.5, 0), (.4, .8)]], 'star': [[(math.sin(a * math.pi / 5) * (1 if a % 2 == 0 else .42), -math.cos(a * math.pi / 5) * (1 if a % 2 == 0 else .42)) for a in range(11)]],
    'dots': [[(-.8, 0)], [(0, 0)], [(.8, 0)]], 'dice': [[(-.8, -.8), (.8, -.8), (.8, .8), (-.8, .8), (-.8, -.8)], [(-.3, -.3)], [(.3, .3)]], 'down': [[(-.7, -.5), (0, .4), (.7, -.5)]],
    'spark': [[(0, -1), (0, 1)], [(-1, 0), (1, 0)], [(-.5, -.5), (.5, .5)], [(.5, -.5), (-.5, .5)]], 'page': [[(-.6, -.9), (.6, -.9), (.6, .9), (-.6, .9), (-.6, -.9)], [(-.2, -.3), (.2, -.3)], [(-.2, .2), (.2, .2)]],
}
back = smooth([(70, 120), (330, 66), (700, 84), (1040, 52), (1380, 96), (1520, 190)], 40, closed=False)
for i, (name, action, label, text, w) in enumerate((('games', 'nav.library', 'My library', 'GAMES', 124), ('depot', 'nav.depot', 'Depot', 'DEPOT', 124), ('downloads', 'nav.downloads', 'Downloads', 'DOWNLOADS', 150), ('settings', 'nav.settings', 'Settings', 'SETTINGS', 136))):
    x, y = back[46 + i * 21]
    a, b = back[44 + i * 21], back[48 + i * 21]
    button(name, action, label, capsule(x, y + 2, w, 42, math.degrees(math.atan2(b[1] - a[1], b[0] - a[0]))), text=text, selectable=True)
button('back', 'nav.back', 'Back', circle(262, 80, 23), ICONS['back'])
button('menu', 'window.menu', 'Profile and menu', circle(128, 112, 32), ICONS['menu'], size=24, tint=(190, 120, 50))
button('min', 'window.minimize', 'Minimize', circle(1352, 92, 19), ICONS['min'], size=15)
button('max', 'window.maximize', 'Maximize (standard look)', circle(1404, 108, 19), ICONS['max'], size=13)
button('close', 'window.close', 'Close', circle(1460, 138, 24), ICONS['close'], size=17, tint=(210, 70, 50))
button('launch', 'game.primary', 'Install or launch', launch, tint=(235, 150, 30), when=L)
button('more', 'game.menu', 'Game options', circle(938, 560, 27), ICONS['dots'], size=20, when=L)
button('page', 'game.page', 'Game page', circle(982, 500, 24), ICONS['page'], size=18, when=L)
button('star', 'game.favorite', 'Favorite', circle(548, 528, 25), ICONS['star'], size=22, when=L, selectable=True)
button('dice', 'library.random', 'Pick a random game', circle(502, 462, 22), ICONS['dice'], size=17, when=L)
button('filter', 'library.filter', 'Filter the library', circle(232, 265, 12.5), ICONS['down'], size=9, when=L)
button('anim', 'skin.animations', 'Animations on or off', circle(1290, 78, 17), ICONS['spark'], size=14, selectable=True)

# ── What moves ──────────────────────────────────────────────────────────────
bubble = canvas(24, 24)
m = polygon((24, 24), circle(12, 12, 9))
rim = (m * (1 - blur(m, 2)) * 2.2).clip(0, 1)
save(np.dstack([bubble + 1 * np.array([190, 255, 245.]), (rim * 220 + m * 26).clip(0, 255)]), os.path.join(here, 'bubble.png'))
for i, (x, y, top, size, seconds) in enumerate(((1060, 300, 90, 14, 7), (1120, 306, 84, 10, 5.5), (1092, 312, 76, 8, 6.3), (330, 770, 700, 12, 4.5), (1500, 720, 610, 12, 6))):
    elements.append({'type': 'image', 'image': 'bubble.png', 'rect': [x - size / 2, y - size / 2, size, size],
                     'animate': [{'kind': 'path', 'seconds': seconds, 'pause': 1.5 + i * .6, 'delay': i * 1.3, 'path': f'M {x} {y} C {x + 16} {y - (y - top) * .3:.0f} {x - 16} {y - (y - top) * .7:.0f} {x + 6} {top}'}],
                     # These rise where a page's frame opens
                     **({'when': L} if 274 < x < 1186 else {})})

# ── What is live ────────────────────────────────────────────────────────────
bar = canvas(470, 18)
m = polygon((470, 18), capsule(235, 9, 462, 10))
metal(bar, m, 3, (255, 200, 90))
save(np.dstack([bar, m * 255]), os.path.join(here, 'bar.png'))
row = canvas(330, 26)
m = polygon((330, 26), capsule(165, 13, 326, 22))
save(np.dstack([row + np.array([255, 190, 70.]), m * 90 + (m * (1 - blur(m, 1.5)) * 2).clip(0, 1) * 130]), os.path.join(here, 'row.png'))
thumb = canvas(12, 30)
m = polygon((12, 30), capsule(6, 15, 26, 9, 90))
metal(thumb, m, 3, BRASS)
save(np.dstack([thumb, m * 255]), os.path.join(here, 'thumb.png'))


def text(bind, rect, size, when=None, **more):
    elements.append({'type': 'text', 'bind': bind, 'rect': rect, 'fontSize': size, 'color': INK, **({'when': when} if when else {}), **more})


text('library.filter', [112, 255, 104, 21], 14, L)
text('game.primary', [612, 570, 260, 40], 28, L, align='center', bold=True)
elements[-1]['color'] = '#2A1400'
text('download.title', [660, 732, 220, 22], 15, L, empty='Nothing downloading')
text('download.detail', [880, 732, 170, 22], 14, L, align='right')
text('download.speed', [560, 802, 150, 22], 15, L, bold=True)
text('download.remaining', [730, 802, 170, 22], 14, L)
text('download.queue', [890, 802, 140, 22], 14, L, align='right')
text('server.status', [1240, 322, 120, 22], 14)
text('chat.people', [1390, 322, 110, 22], 14, align='right')
elements += [
    {'type': 'progress', 'bind': 'download.progress', 'image': 'bar.png', 'rect': [560, 776, 470, 18], 'when': L},
    {'type': 'panel', 'view': 'game.cover', 'rect': [518, 120, 448, 420], 'shape': path(porthole), 'when': L, 'fontSize': 24, 'color': '#FFFFFF', 'bold': True},
    {'type': 'panel', 'view': 'library.search', 'rect': [272, 255, 116, 21], 'when': L, 'fontSize': 14, 'color': INK, 'accent': ACCENT},
    {'type': 'panel', 'view': 'library.list', 'rect': [78, 296, 318, 460], 'when': L, 'fontSize': 15, 'color': INK, 'accent': '#FFD98A', 'rowHeight': 27,
     'insets': [[0, 24], [90, 18], [180, 16], [260, 4], [340, 2], [400, 12], [460, 40]], 'scroll': [398, 330, 10, 360], 'images': {'selected': 'row.png', 'thumb': 'thumb.png'}},
    {'type': 'panel', 'view': 'chat.live', 'rect': [1208, 352, 312, 426], 'fontSize': 15, 'color': INK, 'accent': ACCENT},
]

# ── The frame for the launcher's own pages ──────────────────────────────────
# Drawn on its own and shown over the middle of the skin. Chat stays in view beside it.
FX, FY, FW, FH = 274, 96, 912, 764
SIZE = (FW, FH)
page = smooth([(66, 82), (266, 56), (586, 70), (838, 58), (854, 262), (838, 482), (852, 686), (626, 712), (326, 698), (70, 712), (56, 502), (72, 282)])
frame = canvas(FW, FH)
metal(frame, grow(shape(page), 24), bevel=10, tint=BRASS)
glass(frame, shape(page), DEEP, DEEPER, TEAL)
save(np.dstack([frame, grow(shape(page), 24) * 255]), os.path.join(here, 'page.png'))
whole = hull.copy()
part = whole[FY * SCALE:(FY + FH) * SCALE, FX * SCALE:(FX + FW) * SCALE]
np.maximum(part, grow(shape(page), 24), out=part)

save(art, os.path.join(here, 'body.jpg'))
write_skin({
    '$schema': '../skin.schema.json', 'schema': 1, 'name': 'Tidepool', 'author': 'LAN System skin kit', 'size': [W, H], 'imageScale': SCALE, 'font': 'Trebuchet MS', 'body': 'body.jpg', 'outline': outline_of(hull),
    'content': {'rect': [326, 150, 808, 660], 'inset': [20, 6, 16, 10], 'shape': path([(x + FX, y + FY) for x, y in page]), 'surface': '#A0062434',
                'frame': {'rect': [FX, FY, FW, FH], 'image': 'page.png', 'outline': outline_of(whole)}},
    'elements': elements,
}, here)
print(len(elements), 'elements')
