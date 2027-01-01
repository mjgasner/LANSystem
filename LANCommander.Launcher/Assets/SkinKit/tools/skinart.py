"""Helpers for making skin artwork. Needs Python 3.9+, Pillow 10.1+ and numpy, nothing else.

Two ways to work, which can be mixed:

  From a painted picture (an image model, a drawing program):
      pic = load('picture.png')
      erase(pic, (x, y, w, h))                 take painted words off a panel, so live text can go there
      save_states(cut(pic, rect, shape), 'launch', folder)      a button's five pictures from the painted one
      outline_of(mask)                         the window's outline, as path data for skin.json

  Drawn by code:
      m = union(blob(...), tube(...))          shapes, as masks
      metal(canvas, m, ...), glass(canvas, m, ...)              sculpted material on a shape

All positions are in the skin's own units. SCALE is how many pixels one unit gets: the skin's imageScale.
Pictures are numpy arrays [row, column, channel] of floats from 0 to 255, in RGB or RGBA order.
"""
import json, math, os
import numpy as np
from PIL import Image, ImageDraw, ImageFont

SCALE = 2


# ── Files ───────────────────────────────────────────────────────────────────

def load(path):
    return np.asarray(Image.open(path).convert('RGB'), np.float32).copy()


def save(picture, path, quality=92):
    image = Image.fromarray(picture.clip(0, 255).round().astype(np.uint8))
    os.makedirs(os.path.dirname(path) or '.', exist_ok=True)
    image.save(path, **({'quality': quality, 'subsampling': 0} if path.endswith('.jpg') else {'optimize': True}))


def canvas(width, height, color=(0, 0, 0)):
    picture = np.zeros((round(height * SCALE), round(width * SCALE), 3), np.float32)
    picture[:] = color
    return picture


# ── Shapes: masks the size of the canvas, from 0 to 1 ───────────────────────

def polygon(size, points):
    """A filled shape through the points, with smooth edges. size is the canvas's (width, height) in units."""
    w, h = round(size[0] * SCALE), round(size[1] * SCALE)
    xs, ys = zip(*points)
    # Only the part the shape is in, drawn at twice the size
    x0, y0 = (max(0, math.floor(min(v) * SCALE) - 2) for v in (xs, ys))
    x1, y1 = (min(n, math.ceil(max(v) * SCALE) + 2) for v, n in ((xs, w), (ys, h)))
    mask = np.zeros((h, w), np.float32)
    if x1 > x0 and y1 > y0:
        image = Image.new('L', ((x1 - x0) * 2, (y1 - y0) * 2))
        ImageDraw.Draw(image).polygon([((x * SCALE - x0) * 2, (y * SCALE - y0) * 2) for x, y in points], fill=255)
        mask[y0:y1, x0:x1] = np.asarray(image.resize((x1 - x0, y1 - y0), Image.LANCZOS), np.float32) / 255
    return mask


def smooth(points, steps=12, closed=True):
    """A flowing curve through a few points."""
    p = [tuple(map(float, q)) for q in points]
    n = len(p)
    at = (lambda i: p[i % n]) if closed else (lambda i: p[min(max(i, 0), n - 1)])
    out = []
    for i in range(n if closed else n - 1):
        a, b, c, d = (np.array(at(i + j)) for j in (-1, 0, 1, 2))
        for t in np.arange(steps) / steps:
            out.append(tuple(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)))
    return out + ([] if closed else [p[-1]])


def tube(size, points, widths):
    """A tube along a curve, its width changing from one point to the next."""
    line = np.array(smooth(points, 16, closed=False))
    w = np.interp(np.linspace(0, 1, len(line)), np.linspace(0, 1, len(widths)), widths) / 2
    d = np.gradient(line, axis=0)
    normal = np.column_stack([-d[:, 1], d[:, 0]]) / np.maximum(np.hypot(*d.T), 1e-6)[:, None]
    body = polygon(size, [*map(tuple, line + normal * w[:, None]), *map(tuple, (line - normal * w[:, None])[::-1])])
    return union(body, *(polygon(size, circle(*line[i], w[i])) for i in (0, -1)))


def circle(x, y, rx, ry=None, turn=0, n=72):
    """The points of an ellipse, for polygon() and path()."""
    ry = ry or rx
    c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    return [(x + c * rx * math.cos(a) - s * ry * math.sin(a), y + s * rx * math.cos(a) + c * ry * math.sin(a)) for a in np.linspace(0, 2 * math.pi, n, endpoint=False)]


def capsule(x, y, w, h, turn=0, n=14):
    """The points of a pill around the middle x, y."""
    r, half = h / 2, (w - h) / 2
    arc = np.linspace(-math.pi / 2, math.pi / 2, n)
    pts = [(half + r * math.cos(a), r * math.sin(a)) for a in arc] + [(-half - r * math.cos(a), -r * math.sin(a)) for a in arc]
    c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    return [(x + c * a - s * b, y + s * a + c * b) for a, b in pts]


def _near(mask, units):
    """The part of the canvas a shape is in, and so many units around it. Keeps large canvases quick."""
    rows, columns = np.flatnonzero(mask.max(1) > 0), np.flatnonzero(mask.max(0) > 0)
    if not len(rows):
        return slice(0, 1), slice(0, 1)
    pad = math.ceil(units * SCALE)
    return slice(max(0, rows[0] - pad), rows[-1] + pad + 1), slice(max(0, columns[0] - pad), columns[-1] + pad + 1)


def union(*masks):
    return np.maximum.reduce(masks)


def blur(mask, units):
    """Blurs a mask or a picture."""
    # Three running averages come close to a Gaussian, and keep fractions that 8-bit blurring would turn into steps
    r = max(1, round(units * SCALE * .97))
    for axis in (0, 1) * 3:
        ends = [(0, 0)] * mask.ndim
        ends[axis] = (r + 1, r)
        total = np.cumsum(np.pad(mask, ends, 'edge'), axis, dtype=np.float64)
        n = total.shape[axis]
        mask = ((np.take(total, range(2 * r + 1, n), axis) - np.take(total, range(0, n - 2 * r - 1), axis)) / (2 * r + 1)).astype(np.float32)
    return mask


def grow(mask, units):
    """Makes a shape larger by about so many units, or smaller with a negative number."""
    near, out = _near(mask, abs(units) * 4), np.zeros_like(mask)
    out[near] = ((blur(mask[near], abs(units) * 1.2) - (.16 if units > 0 else .84)) * 12 + .5).clip(0, 1)
    return out


def path(points):
    """Path data for skin.json."""
    return 'M ' + ' L '.join(f'{x:.1f} {y:.1f}' for x, y in points) + ' Z'


# ── Material ────────────────────────────────────────────────────────────────

def paint(picture, mask, color):
    """Lays a color, or another picture of the same size, over the picture where the mask is."""
    near, color = _near(mask, 0), np.asarray(color, np.float32)
    if color.ndim == 3:
        color = np.broadcast_to(color, picture.shape)
    mask = mask[near][..., None]
    picture[near] = picture[near] * (1 - mask) + (color[near] if color.ndim == 3 else color) * mask


def glow(picture, mask, color, units, strength=1.):
    near = _near(mask, units * 3)
    picture[near] += blur(mask[near], units)[..., None] * np.asarray(color, np.float32) * strength


def _normals(mask, units):
    height = blur(mask, units) * units * 2.2 * SCALE
    dy, dx = np.gradient(height)
    length = np.sqrt(dx * dx + dy * dy + 1)
    return -dx / length, -dy / length


# Light as polished metal shows it: a bright sky, a hard dark horizon and a warm ground. Position 0 is facing up.
CHROME = [(0, 255, 255, 255), (.12, 226, 232, 244), (.3, 150, 158, 182), (.46, 84, 88, 112), (.52, 26, 26, 40), (.6, 70, 66, 84), (.78, 168, 158, 168), (.92, 214, 202, 200), (1, 120, 112, 120)]


def metal(picture, mask, bevel=9, tint=(255, 255, 255), stops=CHROME, shade=.9):
    """Sculpts the shape out of polished metal. bevel is how far its edge curves, in units."""
    near = _near(mask, 24 + bevel)
    picture, mask = picture[near], mask[near]
    nx, ny = _normals(mask, bevel)
    where = ((ny + 1) / 2 + nx * .12).clip(0, 1)
    color = np.dstack([np.interp(where, [s[0] for s in stops], [s[i] for s in stops]) for i in (1, 2, 3)]).astype(np.float32)
    flat = (1 - np.hypot(nx, ny) * 2.2).clip(0, 1)[..., None]
    color = color * (1 - flat * .35) + np.array([150, 154, 172.]) * flat * .35
    shadow = blur(mask, 7)
    picture *= (1 - np.roll(shadow, round(5 * SCALE), 0) * (1 - mask) * .6 * shade)[..., None]
    paint(picture, mask, color * np.asarray(tint, np.float32) / 255)


def glass(picture, mask, top, bottom, rim=(120, 200, 255), depth=10):
    """A dark glass opening with light caught along its edge: what panels and words go on."""
    near = _near(mask, depth)
    picture, mask = picture[near], mask[near]
    rows = np.flatnonzero(mask.max(1) > .5)
    t = ((np.arange(len(mask)) - rows[0]) / max(1, rows[-1] - rows[0])).clip(0, 1)[:, None, None]
    paint(picture, mask, np.asarray(top, np.float32) * (1 - t) + np.asarray(bottom, np.float32) * t)
    edge = mask * (1 - blur(mask, depth * .5)).clip(0, 1) * 2
    _, ny = _normals(mask, depth * .6)
    picture += (edge * (.35 + .65 * ny.clip(0, 1)))[..., None] * np.asarray(rim, np.float32) * .8
    picture *= (1 - edge * (-ny).clip(0, 1) * .5)[..., None]


def patina(picture, mask, color, units=40, amount=.5, seed=1):
    """Uneven color over a shape, as on old metal. Keeps large plain areas from looking empty."""
    small = np.random.RandomState(seed).rand(*(max(2, int(n / SCALE / units) + 2) for n in mask.shape)).astype(np.float32)
    cloud = np.asarray(Image.fromarray(small).resize((mask.shape[1], mask.shape[0]), Image.BICUBIC), np.float32)
    cover = ((cloud - .42) * 3).clip(0, 1) * mask * amount
    gray = picture.mean(2, keepdims=True) / 170
    picture[:] = picture * (1 - cover[..., None]) + gray * np.asarray(color, np.float32) * cover[..., None]


# ── Buttons ─────────────────────────────────────────────────────────────────

def cut(picture, rect, mask):
    """What lies in rect (x, y, width, height) of the picture, see-through outside the mask."""
    x, y, w, h = (round(v * SCALE) for v in rect)
    return np.dstack([picture, mask * 255])[y:y + h, x:x + w].copy()


def state(image, name, accent=(120, 220, 255)):
    """One of a button's states, made from its normal picture."""
    c, a = image[..., :3], image[..., 3:]
    gray = c.mean(2, keepdims=True)
    c = {
        'normal': c,
        'hover': c * 1.22 + 18,
        'pressed': c * .62,
        'disabled': (c * .25 + gray * .35) * .8,
        'selected': c * .6 + gray * np.asarray(accent, np.float32) / 255 * 1.05,
    }[name]
    return np.dstack([c, a])


def save_states(image, name, folder, states=('normal', 'hover', 'pressed', 'disabled'), accent=(120, 220, 255)):
    """Writes name-normal.png and so on, and returns the "images" of the button for skin.json."""
    for s in states:
        save(state(image, s, accent), os.path.join(folder, f'{name}-{s}.png'))
    return {s: f'{name}-{s}.png' for s in states}


def words(picture, text, x, y, size, color=(255, 255, 255), anchor='mm', shadow=True):
    """Painted lettering, for button faces and panel titles. Never for anything that changes."""
    layer = Image.new('L', (picture.shape[1], picture.shape[0]))
    ImageDraw.Draw(layer).text((x * SCALE, y * SCALE), text, 255, ImageFont.load_default(size * SCALE), anchor=anchor)
    mask = np.asarray(layer, np.float32) / 255
    if shadow:
        picture *= (1 - np.roll(blur(mask, 1.2), round(1.5 * SCALE), 0) * .7)[..., None]
    paint(picture, mask, color)


def strokes(picture, lines, x, y, size, color=(255, 255, 255), width=2.4):
    """A simple icon: lines of points from -1 to 1, drawn around x, y. A line of one point is a dot."""
    k = 4 * SCALE
    n = round((size + width) * 1.4 * k)
    layer = Image.new('L', (n, n))
    draw, r = ImageDraw.Draw(layer), width * k / 2
    for line in lines:
        pts = [(n / 2 + a * size / 2 * k, n / 2 + b * size / 2 * k) for a, b in line]
        if len(pts) > 1:
            draw.line(pts, 255, round(width * k), 'curve')
        for a, b in pts:
            draw.ellipse((a - r, b - r, a + r, b + r), 255)
    small = np.asarray(layer.resize((n // 4, n // 4), Image.LANCZOS), np.float32) / 255
    top, left = round(y * SCALE - n / 8), round(x * SCALE - n / 8)
    mask = np.zeros(picture.shape[:2], np.float32)
    mask[top:top + n // 4, left:left + n // 4] = small
    paint(picture, mask, color)


# ── Painted pictures ────────────────────────────────────────────────────────

def erase(picture, rect, soft=3):
    """Takes what is painted in rect (x, y, width, height) away, and fills it from what is calm around it.

    Lit edges and letters that the rect touches are left out, so they don't smear. For panels and button faces. Keep the
    rect off the panel's border, and look at the result: where two materials meet, use two rects.
    """
    x, y, w, h = (round(v * SCALE) for v in rect)
    pad = round(10 * SCALE)
    near = slice(max(0, y - pad), y + h + pad), slice(max(0, x - pad), x + w + pad)
    part = picture[near].copy()
    hole = np.zeros(part.shape[:2], np.float32)
    top, left = y - near[0].start, x - near[1].start
    hole[top:top + h, left:left + w] = 1
    light = part.mean(2)
    around = light[hole == 0]
    calm = (hole == 0) & (light < np.median(around) * 1.5 + 12)
    total, weight = np.zeros_like(part), np.zeros_like(hole)
    for units in (1, 3, 8, 20, 50):
        k = 1 / units ** 3
        total += blur(part * calm[..., None], units) * k
        weight += blur(calm.astype(np.float32), units) * k
    fill = total / np.maximum(weight, 1e-9)[..., None]
    cover = np.maximum(hole, blur(hole, soft) * (blur(hole, soft) > .25))[..., None] if soft else hole[..., None]
    picture[near] = part * (1 - cover) + fill * cover


def outline_of(mask, tolerance=.5):
    """The edge of the largest piece of a mask, as path data. Use it for the window's outline and for odd openings."""
    step = max(1, SCALE)
    solid = np.pad(mask[::step, ::step] > .5, 1)
    label = np.zeros(solid.shape, np.int32)
    best, size = 0, 0
    for start in zip(*np.nonzero(solid)):
        if label[start]:
            continue
        mark = label.max() + 1 if best else 1
        stack, count = [start], 0
        label[start] = mark
        while stack:
            r, c = stack.pop()
            count += 1
            for q in ((r + 1, c), (r - 1, c), (r, c + 1), (r, c - 1)):
                if solid[q] and not label[q]:
                    label[q] = mark
                    stack.append(q)
        if count > size:
            best, size = mark, count
    piece = label == best
    # Walk around it, keeping it to the right
    start = tuple(np.argwhere(piece)[0])
    around = [(-1, 0), (-1, 1), (0, 1), (1, 1), (1, 0), (1, -1), (0, -1), (-1, -1)]
    at, facing, edge = start, 2, []
    while True:
        edge.append(at)
        for turn in range(8):
            d = (facing + 6 + turn) % 8
            q = at[0] + around[d][0], at[1] + around[d][1]
            if piece[q]:
                at, facing = q, d
                break
        if at == start and len(edge) > 2 or len(edge) > 200000:
            break
    unit = step / SCALE
    points = np.array([((c - .5) * unit, (r - .5) * unit) for r, c in edge])
    n = len(points)
    points = np.mean([np.roll(points, k, 0) for k in range(-3, 4)], 0)
    keep, stack = {0, n - 1}, [(0, n - 1)]
    while stack:
        a, b = stack.pop()
        if b - a < 2:
            continue
        p, q = points[a], points[b]
        line = points[a + 1:b] - p
        length = np.hypot(*(q - p))
        off = np.abs(line[:, 0] * (q - p)[1] - line[:, 1] * (q - p)[0]) / length if length > 1e-6 else np.hypot(*line.T)
        i = int(off.argmax())
        if off[i] > tolerance:
            keep.add(a + 1 + i)
            stack += [(a, a + 1 + i), (a + 1 + i, b)]
    return path(points[sorted(keep)])


def write_skin(skin, folder):
    with open(os.path.join(folder, 'skin.json'), 'w', encoding='utf-8') as f:
        json.dump(skin, f, indent=1, ensure_ascii=False)
