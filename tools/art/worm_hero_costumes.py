"""Hero costumes for the rigged worm (Assets/WormRig): the owner's costume pieces (drawn for the rig, real alpha: a
sleeveless body piece, two cone sleeve tubes, headwear, a back piece and props) are fitted onto the rig as data, never
repainted.

  import <dir>   copies <dir>/<hero_id>/*.png into Assets/WormRig/Heroes/<hero_id>/ under the layer names (NAMES); the
                 previous rounds' files there are removed.
  fit            per costumes.json: a hood drawn in front of the head keeps its pixels inside the face window behind the
                 head (the face is never covered); hide_body.png is a copy of the base body with the pixels under the
                 body piece hidden (the costume swaps it in; same bones and weights, so no worm shows through in any
                 clip). The base arms (and their grey rings) are switched off under the sleeves; the hands come out of the cuffs. Pieces are
                 never warped: one uniform scale each.
  check          rest-pose check: face pixels covered by any layer (must be 0).
  preview [out]  composites every hero's rest pose (base parts + costume layers placed by costumes.json) into one sheet,
                 for quick fitting without Unity (Editor/WormHeroSkins renders the real clips).

Placement (Assets/WormRig/Heroes/costumes.json, read by Editor/WormHeroSkins): per layer the piece's centre x, y in rig
master px (worm_rig.json, y down), scale (master px per source px), rot (degrees, counter-clockwise), sorting order
(base parts: antennae 0/10, body 20, hand_R 30, arm_R 40, hand_L 50, arm_L 60, head 70, face 71-73) and how it rides the
rig: rigid on a bone (hats, hoods, a prop in a hand; a sleeve tube is turned to its arm and split across the arm into an
upper-arm, a forearm and a cuff part on the upper, fore and hand bones, so the hand always comes out of the cuff),
skinned (the body piece on the body bones, skin weights sampled from the base body so it moves exactly like it), spring (a cape swinging from a hinge on a
bone), float (a prop bobbing beside the worm), replace (a hide_<part> copy swapped in, or no file: the part is off) or
reorder (a base part's sorting order; unused). Headwear (any layer on the head bone) hides the antennae. Back to front:
back, hand, sleeve, body piece, hat, head, face, hood frame.

Run: arch -arm64 ~/AI/ComfyUI/.venv/bin/python tools/art/worm_hero_costumes.py import <dir> | fit | check | preview [out]
"""
import json
import pathlib
import sys

import numpy as np
from PIL import Image
from scipy import ndimage as ndi

ROOT = pathlib.Path(__file__).resolve().parents[2]
RIG_DIR = ROOT / 'client/RogueStars/Assets/WormRig'
OUT = RIG_DIR / 'Heroes'
CONFIG = OUT / 'costumes.json'
RIG = json.loads((RIG_DIR / 'worm_rig.json').read_text())

# delivered file stem → layer file stem
NAMES = {'body': 'coat', 'head': 'head', 'sleeve_left': 'sleeve_L', 'sleeve_right': 'sleeve_R', 'cape': 'back',
         'cloak': 'back', 'battery_pack': 'back'}


def do_import(src):
    src = pathlib.Path(src)
    for hero_dir in sorted(p for p in src.iterdir() if p.is_dir()):
        hero = hero_dir.name
        dst = OUT / hero
        dst.mkdir(parents=True, exist_ok=True)
        for old in dst.glob('*.png'):
            old.unlink()
            pathlib.Path(str(old) + '.meta').unlink(missing_ok=True)
        for f in sorted(hero_dir.glob('*.png')):
            name = NAMES.get(f.stem, 'prop_' + f.stem)
            Image.open(f).convert('RGBA').save(dst / f'{name}.png')
        print(hero, ', '.join(sorted(p.stem for p in dst.glob('*.png'))))


# ---- fit: hood windows and the hidden copies of the base parts -------------------------------------------------------------

PAD = 400  # master canvas margin
SOCKETS = {'arm_L': (500, 620), 'arm_R': (744, 622)}  # the arms' shoulder rings (upper bone heads)
NECK = 70  # master px below the collar's top down to which the worm's neck is hidden
HIDE_GROW = 24  # master px: the base worm is hidden this far around a garment piece's row span (small edge peeks)


def master_mask(part, trunk=False):
    """Alpha mask (bool) of a base part in a padded master canvas; trunk: the body without the tail's curl."""
    p = next(p for p in RIG['parts'] if p['name'] == part)
    m = np.zeros((RIG['masterH'] + 2 * PAD, RIG['masterW'] + 2 * PAD), bool)
    a = np.array(Image.open(RIG_DIR / p['file']).convert('RGBA'))[..., 3] > 96
    m[p['y0'] + PAD:p['y0'] + PAD + a.shape[0], p['x0'] + PAD:p['x0'] + PAD + a.shape[1]] = a
    if trunk:  # below the belly the tail curls off to the right: the garment covers the trunk only
        m[830 + PAD:, 745 + PAD:] = False
    return m


def to_master(l, w, h, u, v):
    """Source px (u, v) of a w×h piece placed by layer l → master px (x, y)."""
    t = np.radians(l.get('rot', 0)); s = l.get('scale', 1)
    du, dv = (u - w / 2) * s, (v - h / 2) * s
    return l['x'] + du * np.cos(t) + dv * np.sin(t), l['y'] - du * np.sin(t) + dv * np.cos(t)


def hull_mask(hero, l):
    """Master-canvas mask of the piece's row spans (leftmost to rightmost opaque pixel of each of its own rows): what the
    piece covers, gaps between trouser legs or coat tails included."""
    a = np.array(Image.open(OUT / hero / l.get('hullFrom', l['file'])).convert('RGBA'))[..., 3] > 128
    hull = np.zeros_like(a)
    for v in range(a.shape[0]):
        xs = np.where(a[v])[0]
        if len(xs):
            hull[v, xs[0]:xs[-1] + 1] = True
    img = Image.fromarray((hull * 255).astype(np.uint8))
    s = l.get('scale', 1)
    img = img.resize((max(1, round(img.width * s)), max(1, round(img.height * s))), Image.BILINEAR)
    if l.get('rot'):
        img = img.rotate(l['rot'], resample=Image.BILINEAR, expand=True)
    x, y = round(l['x'] - img.width / 2), round(l['y'] - img.height / 2)
    m = np.zeros((RIG['masterH'] + 2 * PAD, RIG['masterW'] + 2 * PAD), bool)
    b = np.array(img) > 127
    m[y + PAD:y + PAD + b.shape[0], x + PAD:x + PAD + b.shape[1]] = b
    return m


def hide_parts(hero, layers):
    """Per base part a garment covers (body, arm_L, arm_R): a copy with its pixels under the garment hidden
    (Heroes/<id>/hide_<part>.png, same canvas as the part; the costume swaps it in), so no worm shows through gaps or at
    the edges in any clip (the garment and the copy share the part's skin weights)."""
    for part in sorted({l['fitTo'] for l in layers if l.get('fitTo')}):
        cover = np.zeros((RIG['masterH'] + 2 * PAD, RIG['masterW'] + 2 * PAD), bool)
        for l in layers:
            if l.get('fitTo') == part:
                cover |= hull_mask(hero, l)
        if part == 'body':
            # exactly under the coat's row spans (gaps between legs or coat tails included): where the worm is wider than
            # the coat it continues behind it with its own outline, and below the hem its tail shows
            cover = ndi.binary_dilation(cover, structure=np.ones((1, 3), bool), iterations=1)
            # the neck above the collar goes too: the head sits on the collar
            top = np.where(cover.any(1))[0][0]
            cover[:top + NECK] = True
        else:  # under the sleeve, and the shoulder ring at the arm's root (the sleeve starts there)
            cover = ndi.binary_dilation(cover, iterations=HIDE_GROW // 2)
            sx, sy = SOCKETS[part]
            yy, xx = np.mgrid[0:cover.shape[0], 0:cover.shape[1]]
            cover |= (xx - sx - PAD) ** 2 + (yy - sy - PAD) ** 2 < 80 ** 2
        if part == 'body':
            cover &= master_mask('body', trunk=True)
        p = next(p for p in RIG['parts'] if p['name'] == part)
        img = np.array(Image.open(RIG_DIR / p['file']).convert('RGBA'))
        h, w = img.shape[:2]
        hide = cover[p['y0'] + PAD:p['y0'] + PAD + h, p['x0'] + PAD:p['x0'] + PAD + w]
        img[hide] = 0
        Image.fromarray(img).save(OUT / hero / f'hide_{part}.png')
        print(hero, f'hide_{part}.png', int(hide.sum()), 'px hidden')


def face_window():
    """The face's window (master canvas): the convex hull of every eye and mouth state, grown by 10 px."""
    from scipy.spatial import ConvexHull
    from PIL import ImageDraw
    f = face_mask()
    ys, xs = np.where(f)
    pts = np.c_[xs, ys]
    hull = pts[ConvexHull(pts).vertices]
    img = Image.new('L', (f.shape[1], f.shape[0]), 0)
    ImageDraw.Draw(img).polygon([tuple(map(int, p)) for p in hull], fill=255)
    return ndi.binary_dilation(np.array(img) > 0, iterations=10)


def window_split(hero, l):
    """A hood shell drawn in front of the head must not cover the face: the shell's pixels inside the face window are
    split off (head_front_window.png, drawn behind the head) so the hood's rim passes behind the face."""
    src = np.array(Image.open(OUT / hero / l['fitFrom']).convert('RGBA'))
    h, w = src.shape[:2]
    vv, uu = np.mgrid[0:h, 0:w]
    mx, my = to_master(l, w, h, uu + 0.5, vv + 0.5)
    win = face_window()
    inside = win[np.clip(np.round(my).astype(int) + PAD, 0, win.shape[0] - 1),
                 np.clip(np.round(mx).astype(int) + PAD, 0, win.shape[1] - 1)]
    front, back = src.copy(), src.copy()
    front[inside] = 0
    back[~inside] = 0
    Image.fromarray(front).save(OUT / hero / l['file'])
    Image.fromarray(back).save(OUT / hero / l['window'])
    print(hero, l['file'], '+', l['window'], int((inside & (src[..., 3] > 0)).sum()), 'px behind the head')


def fit(only=None):
    for h in json.loads(CONFIG.read_text())['heroes']:
        if only and h['hero'] not in only:
            continue
        for l in h['layers']:
            if l.get('window'):
                window_split(h['hero'], l)
            if l.get('turnFrom'):
                # a sleeve tube turned once to its arm's angle and split across the arm at the elbow and at the wrist: the
                # upper part rides the upper-arm bone, the lower part the forearm bone and the cuff the hand bone (so the
                # hand always comes out of it), each overlapping the next
                img = Image.open(OUT / h['hero'] / l['turnFrom']).convert('RGBA')
                img = np.array(img.rotate(l['turn'], resample=Image.BICUBIC, expand=True))
                H, Wd = img.shape[:2]
                vv, uu = np.mgrid[0:H, 0:Wd]
                s = l.get('scale', 1)
                mx, my = l['x'] + (uu + 0.5 - Wd / 2) * s, l['y'] + (vv + 0.5 - H / 2) * s
                ax, ay = l['axis']
                te = (mx - l['elbow'][0]) * ax + (my - l['elbow'][1]) * ay
                tw = (mx - l['wrist'][0]) * ax + (my - l['wrist'][1]) * ay
                ov = l['overlap']
                keep = {'upper': te <= ov, 'lower': (te >= -ov) & (tw <= 0), 'cuff': tw >= -ov}[l['half']]
                img[~keep] = 0
                Image.fromarray(img).save(OUT / h['hero'] / l['file'])
        hide_parts(h['hero'], h['layers'])


# ---- checks ------------------------------------------------------------------------------------------------------------

def placed_mask(hero, l):
    order, img, x, y = placed(l, hero)
    m = np.zeros((RIG['masterH'] + 2 * PAD, RIG['masterW'] + 2 * PAD), bool)
    a = np.array(img)[..., 3] > 128
    m[y + PAD:y + PAD + a.shape[0], x + PAD:x + PAD + a.shape[1]] = a
    return m


def face_mask():
    m = np.zeros((RIG['masterH'] + 2 * PAD, RIG['masterW'] + 2 * PAD), bool)
    for f in RIG['face']:
        for st in f['states']:
            a = np.array(Image.open(RIG_DIR / f"Parts/Face/{f['slot']}_{st}.png").convert('RGBA'))[..., 3] > 32
            m[f['y0'] + PAD:f['y0'] + PAD + a.shape[0], f['x0'] + PAD:f['x0'] + PAD + a.shape[1]] |= a
    return m


def check(only=None):
    """Rest-pose checks per hero: face pixels covered by a layer drawn above the face, and base-worm pixels still showing
    within 40 px around the garment pieces (edge peeks the hidden copies and the widening did not catch)."""
    face = face_mask()
    for h in json.loads(CONFIG.read_text())['heroes']:
        if only and h['hero'] not in only:
            continue
        hero = h['hero']
        layers = [l for l in h['layers'] if l.get('kind') not in ('replace', 'reorder')]
        cover = sum(int((placed_mask(hero, l) & face).sum()) for l in layers if l.get('order', 0) > 73)
        peeks = []
        for part in sorted({l['fitTo'] for l in layers if l.get('fitTo')}):
            near = np.zeros_like(face)
            for l in layers:
                if l.get('fitTo') == part:
                    near |= hull_mask(hero, l)
            near = ndi.binary_dilation(near, iterations=40) & ~near
            shown = master_mask(part, trunk=part == 'body')
            p = next(p for p in RIG['parts'] if p['name'] == part)
            hid = np.zeros_like(face)
            a = np.array(Image.open(OUT / hero / f'hide_{part}.png'))[..., 3] > 96
            hid[p['y0'] + PAD:p['y0'] + PAD + a.shape[0], p['x0'] + PAD:p['x0'] + PAD + a.shape[1]] = a
            shown &= hid
            covered = np.zeros_like(face)
            for l in layers:
                if l.get('order', 0) > p['order'] * 10:
                    covered |= placed_mask(hero, l)
            peeks.append('%s %d' % (part, int((shown & near & ~covered).sum())))
        print(hero, 'face covered px', cover, '| visible worm near garment', ', '.join(peeks))


# ---- preview -----------------------------------------------------------------------------------------------------------

def base_layers():
    """(order, image, x0, y0) of the base worm at rest."""
    out = []
    for p in RIG['parts']:
        out.append((p['order'] * 10, Image.open(RIG_DIR / p['file']).convert('RGBA'), p['x0'], p['y0']))
    rest = {'eye_L': 'open', 'eye_R': 'open', 'mouth': 'smile'}
    for i, f in enumerate(RIG['face']):
        img = Image.open(RIG_DIR / f"Parts/Face/{f['slot']}_{rest[f['slot']]}.png").convert('RGBA')
        out.append((71 + i, img, f['x0'], f['y0']))
    return out


def placed(layer, hero):
    img = Image.open(OUT / hero / layer['file']).convert('RGBA')
    s = layer.get('scale', 1)
    img = img.resize((max(1, round(img.width * s)), max(1, round(img.height * s))), Image.LANCZOS)
    if layer.get('rot'):
        img = img.rotate(layer['rot'], resample=Image.BICUBIC, expand=True)
    return layer.get('order', 0), img, round(layer['x'] - img.width / 2), round(layer['y'] - img.height / 2)


def compose(hero=None, cfg=None):
    layers = base_layers()
    if hero:
        hl = cfg[hero]['layers']
        swap = {l['name']: l['file'] for l in hl if l.get('kind') == 'replace' and l.get('file')}
        off = {l['name'] for l in hl if l.get('kind') == 'replace' and not l.get('file')}
        reorder = {l['name']: l['order'] for l in hl if l.get('kind') == 'reorder'}
        hide_ant = any(l.get('bone') == 'head' for l in hl)
        parts = RIG['parts']
        layers = [(reorder.get(p['name'], o), Image.open(OUT / hero / swap[p['name']]).convert('RGBA') if p['name'] in swap else img, x, y)
                  for (o, img, x, y), p in zip(layers[:len(parts)], parts)
                  if not (hide_ant and p['name'].startswith('antenna')) and p['name'] not in off] + layers[len(parts):]
        layers += [placed(l, hero) for l in hl if l.get('kind') not in ('replace', 'reorder')]
    canvas = Image.new('RGBA', (RIG['masterW'] + 400, RIG['masterH'] + 500), (0, 0, 0, 0))
    for order, img, x, y in sorted(layers, key=lambda t: t[0]):
        canvas.alpha_composite(img, (x + 200, y + 400))
    return canvas


def preview(out, only=None):
    cfg = {h['hero']: h for h in json.loads(CONFIG.read_text())['heroes']}
    heroes = [None] + sorted(h for h in cfg if not only or h in only)
    cell = 560
    cols = min(5, len(heroes))
    rows = (len(heroes) + cols - 1) // cols
    sheet = Image.new('RGBA', (cols * cell, rows * cell), (29, 38, 59, 255))
    for i, h in enumerate(heroes):
        c = compose(h, cfg)
        c.thumbnail((cell, cell), Image.LANCZOS)
        sheet.alpha_composite(c, ((i % cols) * cell, (i // cols) * cell))
    sheet.save(out)
    print('wrote', out)


if __name__ == '__main__':
    if len(sys.argv) >= 3 and sys.argv[1] == "import":
        do_import(sys.argv[2])
    elif len(sys.argv) >= 2 and sys.argv[1] == 'fit':
        fit(sys.argv[2:])
    elif len(sys.argv) >= 2 and sys.argv[1] == 'check':
        check(sys.argv[2:])
    elif len(sys.argv) >= 2 and sys.argv[1] == 'preview':
        preview(sys.argv[2] if len(sys.argv) > 2 else '/tmp/worm_costumes.png', sys.argv[3:])
    else:
        print(__doc__)
