"""Hero costumes for the rigged worm (Assets/WormRig): the owner's costume sheets (redrawn for the rig: hat, hat ornament,
back, a front-facing coat without sleeves, two sleeve tubes, props) are fitted onto the rig as data, never repainted.

  import <sheets dir> <old pieces dir>
                 keys and splits the sheets (SHEETS / PIECES below) into Assets/WormRig/Heroes/<hero_id>/<layer>.png.
                 Only alpha changes: a flat white background is keyed by a flood fill from the cell borders through light
                 pixels (the pieces' dark outlines stop it) with the soft edge un-mixed from white (no halo); face holes
                 enclosed by hoods and helmets are keyed the same way; a hat's drawn head-hole ring (dark pixels around
                 the transparent hole, not touching the hat's coloured pixels) goes transparent. Props the sheets draw
                 worse are taken from the first delivery (OLD_PROPS, scraps at the crop edge dropped).
  fit            per costumes.json: a hood or helmet drawn in front of the head keeps its pixels inside the face window
                 behind the head (the face is never covered); hide_<part>.png are copies of the base body / arms with the
                 pixels under the coat and sleeves hidden (the costume swaps them in; same bones and weights, so no worm
                 shows through in any clip). Pieces are never warped: one uniform scale each.
  check          rest-pose check: face pixels covered by any layer (must be 0).
  preview [out]  composites every hero's rest pose (base parts + costume layers placed by costumes.json) into one sheet,
                 for quick fitting without Unity (Editor/WormHeroSkins renders the real clips).

Placement (Assets/WormRig/Heroes/costumes.json, read by Editor/WormHeroSkins): per layer the piece's centre x, y in rig
master px (worm_rig.json, y down), scale (master px per source px), rot (degrees, counter-clockwise), sorting order
(base parts: antennae 0/10, body 20, hand_R 30, arm_R 40, hand_L 50, arm_L 60, head 70, face 71-73) and how it rides the
rig: rigid on a bone (hats, hoods, a prop in a hand), skinned (the coat on the body bones, a sleeve tube on its arm
bones, skin weights sampled from that base part so it moves exactly like it), spring (a cape swinging from a hinge on a
bone), float (a prop bobbing beside the worm), replace (a hide_<part> copy swapped in) or reorder (a base part's sorting
order; unused). Headwear (any layer on the head bone) hides the antennae. Back to front: back, sleeves, coat, hat / hood
inside, head, face, hood or helmet frame, hat ornament.

Run: arch -arm64 ~/AI/ComfyUI/.venv/bin/python tools/art/worm_hero_costumes.py import <sheets> <old> | fit | check | preview [out]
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

# The sheets: (file, key). 'white' = flat white background to key; 'alpha' = real alpha.
SHEETS = {'nine': ('all_nine_heroes_variant_2.png', 'white'), 'alchemist': ('prism_alchemist_variant_3.png', 'alpha')}
# Per hero and layer: (sheet, box x0, y0, x1, y1 in sheet px). Sleeve tubes: the sheet's left one rides arm_L.
PIECES = {
    'hero_alchemist': {'head': ('alchemist', 51, 15, 395, 332), 'ornament': ('alchemist', 589, 79, 681, 273),
                       'coat': ('alchemist', 42, 409, 392, 760), 'sleeve_L': ('alchemist', 499, 469, 699, 704),
                       'sleeve_R': ('alchemist', 982, 469, 1180, 705), 'prop_orb': ('alchemist', 75, 844, 358, 1167)},
    'hero_glacier_monk': {'head': ('nine', 439, 14, 564, 153), 'ornament': ('nine', 612, 44, 647, 122),
                          'coat': ('nine', 432, 157, 581, 279), 'sleeve_L': ('nine', 596, 173, 672, 259),
                          'sleeve_R': ('nine', 722, 173, 798, 260)},
    'hero_star_knight': {'head': ('nine', 849, 7, 983, 141), 'back': ('nine', 1104, 14, 1241, 149),
                         'coat': ('nine', 858, 152, 976, 282), 'sleeve_L': ('nine', 1003, 162, 1090, 259),
                         'sleeve_R': ('nine', 1135, 162, 1221, 259)},
    'hero_beast_tamer': {'head': ('nine', 19, 424, 167, 554), 'ornament': ('nine', 206, 441, 238, 525),
                         'coat': ('nine', 38, 559, 156, 690), 'sleeve_L': ('nine', 191, 579, 268, 671),
                         'sleeve_R': ('nine', 308, 580, 385, 671)},
    'hero_chef': {'head': ('nine', 432, 428, 572, 549), 'coat': ('nine', 455, 557, 575, 689),
                  'sleeve_L': ('nine', 609, 579, 677, 657), 'sleeve_R': ('nine', 720, 579, 790, 657)},
    'hero_hourglass_hermit': {'head': ('nine', 852, 425, 988, 564), 'back': ('nine', 1111, 427, 1240, 559),
                              'coat': ('nine', 878, 565, 980, 691), 'sleeve_L': ('nine', 1016, 581, 1091, 673),
                              'sleeve_R': ('nine', 1147, 581, 1222, 673)},
    'hero_noodle_ninja': {'head': ('nine', 17, 842, 164, 995), 'coat': ('nine', 37, 988, 171, 1113),
                          'sleeve_L': ('nine', 192, 996, 267, 1086), 'sleeve_R': ('nine', 314, 996, 388, 1085)},
    'hero_sparkplug': {'head': ('nine', 435, 841, 569, 965), 'back': ('nine', 687, 848, 814, 971),
                       'coat': ('nine', 441, 980, 575, 1112), 'sleeve_L': ('nine', 598, 1000, 676, 1087),
                       'sleeve_R': ('nine', 722, 1000, 798, 1087)},
    'hero_void_pirate': {'head': ('nine', 842, 841, 991, 963), 'back': ('nine', 1100, 846, 1245, 1005),
                         'coat': ('nine', 856, 982, 993, 1126), 'sleeve_L': ('nine', 1021, 1002, 1092, 1084),
                         'sleeve_R': ('nine', 1142, 1002, 1212, 1084)},
}
# Face holes to key inside these pieces (hoods and open helmets drawn as frames around the face).
FRAMES = {'hero_glacier_monk', 'hero_hourglass_hermit', 'hero_noodle_ninja', 'hero_star_knight'}
# Props kept from the first delivery (larger, same look): <old dir>/<hero>/<hero>_<name>.png
OLD_PROPS = {'hero_beast_tamer': ['prop_alien_pet'], 'hero_chef': ['prop_ladle'], 'hero_glacier_monk': ['back', 'prop_prayer_beads'],
             'hero_hourglass_hermit': ['prop_hourglass'], 'hero_noodle_ninja': ['prop_throwing_star'], 'hero_sparkplug': ['prop_spark']}


def key_white(rgb):
    """(alpha 0..1, colour) of a sheet on a flat white background: background = light, unsaturated pixels connected to
    the border or the 3×3 cell lines; a 2 px band of the pieces next to it is un-mixed from white."""
    mx, mn = rgb.max(-1), rgb.min(-1)
    light = (mn > 200) & (mx - mn < 30)
    lab, _ = ndi.label(light)
    H, W = light.shape
    seeds = set(np.unique(np.r_[lab[0], lab[-1], lab[:, 0], lab[:, -1]]))
    for k in (1, 2):
        v, u = int(k * H / 3), int(k * W / 3)
        seeds |= set(np.unique(lab[max(0, v - 3):v + 3])) | set(np.unique(lab[:, max(0, u - 3):u + 3]))
    seeds.discard(0)
    bg = np.isin(lab, list(seeds))
    return unmix(rgb, bg, mn)


def unmix(rgb, bg, mn):
    fg = ndi.binary_opening(~bg, iterations=1)
    band = fg & ndi.binary_dilation(bg, iterations=2)
    whiteness = np.clip((mn - 60) / (255 - 60), 0, 1)
    alpha = np.where(fg, 1.0, 0.0)
    alpha = np.where(band, np.clip(1 - whiteness, 0, 1) ** 0.8, alpha)
    alpha = np.where(band & (alpha < 0.15), 0, alpha)
    a3 = np.maximum(alpha, 1e-3)[..., None]
    col = np.where(band[..., None], np.clip((rgb - (1 - a3) * 255) / a3, 0, 255), rgb)
    return alpha, col


def key_face_hole(rgba):
    """A frame's enclosed light face hole (and its soft rim) becomes transparent, un-mixed like the outer background."""
    rgb = rgba[..., :3].astype(float)
    mx, mn = rgb.max(-1), rgb.min(-1)
    light = (mn > 200) & (mx - mn < 30) & (rgba[..., 3] > 0)
    lab, n = ndi.label(light)
    if n == 0:
        return rgba
    sizes = ndi.sum(np.ones(lab.shape), lab, range(1, n + 1))
    hole = lab == int(np.argmax(sizes)) + 1
    if sizes.max() < 300:
        return rgba
    alpha, col = unmix(rgb, hole | (rgba[..., 3] == 0), mn)
    out = rgba.copy()
    out[..., :3] = col.astype(np.uint8)
    out[..., 3] = np.minimum(rgba[..., 3], (alpha * 255).astype(np.uint8))
    return out


def drop_head_ring(rgba):
    """A hat's drawn head-hole ring: dark pixels around the enclosed transparent hole that do not touch the hat's own
    coloured pixels go transparent (alpha only)."""
    a = rgba[..., 3] > 32
    hole = ndi.binary_fill_holes(a) & ~a
    lab, n = ndi.label(hole)
    if n == 0:
        return rgba
    sizes = ndi.sum(np.ones(lab.shape), lab, range(1, n + 1))
    hole = lab == int(np.argmax(sizes)) + 1
    rgb = rgba[..., :3].astype(float)
    dark = a & (rgb.max(-1) < 70)
    coloured = a & ~dark
    near_hole = ndi.binary_dilation(hole, iterations=8)
    ring = dark & near_hole & ~ndi.binary_dilation(coloured, iterations=3)
    ring = ndi.binary_dilation(ring, iterations=1) & dark
    out = rgba.copy()
    out[ring, 3] = 0
    return out


def main_piece(rgba):
    """Drops small components touching the left/right crop edge that are not part of the piece (neighbour scraps)."""
    a = rgba[..., 3]
    lab, n = ndi.label(a > 16)
    if n <= 1:
        return rgba
    sizes = ndi.sum(np.ones_like(a), lab, range(1, n + 1))
    main = int(np.argmax(sizes)) + 1
    objs = ndi.find_objects(lab)
    drop = np.zeros_like(a, dtype=bool)
    w = a.shape[1]
    for i, sl in enumerate(objs, start=1):
        if i == main or sizes[i - 1] > 0.15 * sizes[main - 1]:
            continue
        if sl[1].start == 0 or sl[1].stop == w:
            drop |= lab == i
    drop = ndi.binary_dilation(drop, iterations=2) & ~ndi.binary_dilation(lab == main, iterations=1)
    out = rgba.copy()
    out[drop] = 0
    return out


def do_import(sheets_dir, old_dir):
    sheets_dir, old_dir = pathlib.Path(sheets_dir), pathlib.Path(old_dir)
    keyed = {}
    for name, (f, how) in SHEETS.items():
        rgba = np.array(Image.open(sheets_dir / f).convert('RGBA'))
        if how == 'white':
            alpha, col = key_white(rgba[..., :3].astype(float))
            rgba = np.dstack([col, alpha * 255]).astype(np.uint8)
        keyed[name] = rgba
    for hero, pieces in PIECES.items():
        dst = OUT / hero
        dst.mkdir(parents=True, exist_ok=True)
        for old in dst.glob('*.png'):  # the first delivery's cuts are gone
            old.unlink()
            pathlib.Path(str(old) + '.meta').unlink(missing_ok=True)
        for layer, (sheet, x0, y0, x1, y1) in pieces.items():
            src = keyed[sheet]
            P = 6
            box = src[max(0, y0 - P):y1 + P, max(0, x0 - P):x1 + P].copy()
            # only components that lie mostly inside the box (no neighbouring piece's edge)
            lab, n = ndi.label(box[..., 3] > 0)
            inner = np.zeros(lab.shape, bool); inner[P:-P, P:-P] = True
            keep = [i for i in range(1, n + 1) if (inner & (lab == i)).sum() > 0.6 * (lab == i).sum()]
            box[~np.isin(lab, keep)] = 0
            if layer == 'head' and hero in FRAMES:
                box = key_face_hole(box)
            if layer == 'head' and sheet == 'alchemist':
                box = drop_head_ring(box)
            ys, xs = np.where(box[..., 3] > 0)
            box = box[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
            Image.fromarray(box).save(dst / f'{layer}.png')
        for name in OLD_PROPS.get(hero, []):
            rgba = main_piece(np.array(Image.open(old_dir / hero / f'{hero}_{name}.png').convert('RGBA')))
            Image.fromarray(rgba).save(dst / f'{name}.png')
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
        swap = {l['name']: l['file'] for l in hl if l.get('kind') == 'replace'}
        reorder = {l['name']: l['order'] for l in hl if l.get('kind') == 'reorder'}
        hide_ant = any(l.get('bone') == 'head' for l in hl)
        parts = RIG['parts']
        layers = [(reorder.get(p['name'], o), Image.open(OUT / hero / swap[p['name']]).convert('RGBA') if p['name'] in swap else img, x, y)
                  for (o, img, x, y), p in zip(layers[:len(parts)], parts)
                  if not (hide_ant and p['name'].startswith('antenna'))] + layers[len(parts):]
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
    if len(sys.argv) >= 4 and sys.argv[1] == "import":
        do_import(sys.argv[2], sys.argv[3])
    elif len(sys.argv) >= 2 and sys.argv[1] == 'fit':
        fit(sys.argv[2:])
    elif len(sys.argv) >= 2 and sys.argv[1] == 'check':
        check(sys.argv[2:])
    elif len(sys.argv) >= 2 and sys.argv[1] == 'preview':
        preview(sys.argv[2] if len(sys.argv) > 2 else '/tmp/worm_costumes.png', sys.argv[3:])
    else:
        print(__doc__)
