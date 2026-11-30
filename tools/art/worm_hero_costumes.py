"""Hero costumes for the rigged worm (Assets/WormRig): the owner's costume layers (head / body / back / props, drawn tightly
cropped, not on the rig's canvases) are fitted onto the rig as data, never repainted.

  import <dir>   copies <dir>/<hero_id>/<hero_id>_<layer>.png into Assets/WormRig/Heroes/<hero_id>/<layer>.png, with splits
                 only (no pixel is redrawn): stray scraps of neighbouring pieces at the crop edge are dropped; hoods and the
                 knight's helmet (HOODS) split into head_back.png (dark interior, behind the head) and head_front.png
                 (shell); the piece dangling from a hat (DANGLES) into head_dangle.png (in front of the head, the hat
                 behind it); the body garment into torso.png and its near sleeve (SLEEVES) sleeve_L.png, mirrored as
                 sleeve_R.png for the other arm (cut crumbs dropped).
  fit            geometric fitting per costumes.json: a hood shell's pixels inside the face window go behind the head
                 (the face is never covered); the torso is stretched to reach the ground and every garment piece is
                 widened row by row (smoothed, at most KMAX) over the base part it covers (*_fit.png); hide_<part>.png
                 are copies of the base body / arms with the pixels under the garment hidden (the costume swaps them
                 in; same bones and weights, so no worm shows through gaps or at the edges in any clip).
  check          rest-pose check: face pixels covered by any layer (must be 0).
  preview [out]  composites every hero's rest pose (base parts + costume layers placed by costumes.json) into one sheet,
                 for quick fitting without Unity (Editor/WormHeroSkins renders the real clips).

Placement (Assets/WormRig/Heroes/costumes.json, read by Editor/WormHeroSkins): per layer the piece's centre x, y in rig
master px (worm_rig.json, y down), scale (master px per source px), rot (degrees, counter-clockwise), sorting order
(base parts: antennae 0/10, body 20, hand_R 30, arm_R 40, hand_L 50, arm_L 60, head 70, face 71-73) and how it rides the
rig: rigid on a bone (hats, hoods, a prop in a hand), skinned (the torso on the body bones, a sleeve on its arm bones,
skin weights sampled from that base part so it moves exactly like it), spring (a cape swinging from a hinge on a bone),
float (a prop bobbing beside the worm), replace (a hide_<part> copy swapped in) or reorder (a base part's sorting
order: the head goes to 69 so the collar sits over its chin). Headwear (any layer on the head bone) hides the antennae.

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
HOODS = {'hero_hourglass_hermit', 'hero_noodle_ninja', 'hero_star_knight'}

# Cut lines (source px of the delivered piece, x right / y down): polygons around the near sleeve of a body garment and
# around the small piece dangling from a hat (drawn in front of the head
# while the hat is behind it). Pixels inside a polygon move to the new layer; nothing is redrawn.
SLEEVES = {  # the near (image-left) sleeve tube below the shoulder; caps, pads and pauldrons stay on the torso. The far
    # sleeve of these three-quarter views is a sliver at the torso's right edge: it stays, and arm_R wears the near sleeve
    # mirrored.
    'hero_alchemist': [(0, 88), (50, 88), (64, 98), (60, 128), (0, 132)],
    'hero_beast_tamer': [(0, 72), (36, 72), (36, 122), (0, 122)],
    'hero_chef': [(0, 78), (48, 78), (58, 96), (56, 124), (36, 134), (0, 134)],
    'hero_glacier_monk': [(0, 98), (52, 98), (66, 104), (62, 140), (0, 145)],
    'hero_hourglass_hermit': [(0, 85), (36, 85), (42, 100), (40, 132), (0, 136)],
    'hero_noodle_ninja': [(0, 78), (44, 78), (42, 110), (38, 196), (0, 196)],
    'hero_sparkplug': [(0, 60), (40, 60), (46, 80), (40, 108), (30, 152), (0, 152)],
    'hero_star_knight': [(0, 70), (40, 62), (52, 80), (48, 112), (0, 112)],
    'hero_void_pirate': [(0, 70), (30, 70), (40, 85), (36, 140), (0, 140)],
}
DANGLES = {
    'hero_alchemist': [(14, 152), (62, 152), (62, 196), (14, 196)],
    'hero_beast_tamer': [(44, 196), (82, 196), (82, 246), (44, 246)],
}


def poly_mask(shape, poly):
    from PIL import ImageDraw
    m = Image.new('L', (shape[1], shape[0]), 0)
    ImageDraw.Draw(m).polygon(poly, fill=255)
    return np.array(m) > 0


def crop(rgba):
    """The piece's own bounding box (+2 px): a cut-out layer does not carry the whole garment canvas."""
    ys, xs = np.where(rgba[..., 3] > 0)
    return Image.fromarray(rgba[max(0, ys.min() - 2):ys.max() + 3, max(0, xs.min() - 2):xs.max() + 3])


def tidy(rgba, keep=0.015):
    """Drops crumbs a cut leaves behind: components smaller than `keep` of the largest one."""
    lab, n = ndi.label(rgba[..., 3] > 16)
    if n <= 1:
        return rgba
    sizes = ndi.sum(np.ones(lab.shape), lab, range(1, n + 1))
    small = np.isin(lab, 1 + np.where(sizes < keep * sizes.max())[0])
    small = ndi.binary_dilation(small, iterations=1) & ~ndi.binary_dilation(np.isin(lab, 1 + np.where(sizes >= keep * sizes.max())[0]), iterations=1)
    out = rgba.copy()
    out[small] = 0
    return out


def cut(rgba, poly):
    """(inside, rest) of a polygon cut, both without the crumbs the cut line leaves."""
    m = poly_mask(rgba.shape, poly)
    inside, rest = rgba.copy(), rgba.copy()
    inside[~m] = 0
    rest[m] = 0
    return tidy(inside, 0.1), tidy(rest)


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
    # the soft rim of a dropped scrap (alpha <= 16) goes with it
    drop = ndi.binary_dilation(drop, iterations=2) & ~ndi.binary_dilation(lab == main, iterations=1)
    out = rgba.copy()
    out[drop] = 0
    return out


def hood_split(rgba):
    """(interior, shell): the hood's dark inside (thick dark region, thin outlines opened away) vs the rest."""
    f = rgba.astype(float)
    lum = 0.3 * f[..., 0] + 0.59 * f[..., 1] + 0.11 * f[..., 2]
    dark = (lum < 80) & (rgba[..., 3] > 128)
    core = ndi.binary_opening(dark, iterations=5)
    lab, n = ndi.label(core)
    k = int(np.argmax(ndi.sum(core, lab, range(1, n + 1)))) + 1
    m = ndi.binary_fill_holes(ndi.binary_dilation(lab == k, iterations=5) & dark)
    inner, shell = rgba.copy(), rgba.copy()
    inner[~m] = 0
    shell[m] = 0
    return inner, shell


def do_import(src):
    src = pathlib.Path(src)
    for hero_dir in sorted(p for p in src.iterdir() if p.is_dir()):
        hero = hero_dir.name
        dst = OUT / hero
        dst.mkdir(parents=True, exist_ok=True)
        for f in sorted(hero_dir.glob(f'{hero}_*.png')):
            layer = f.stem[len(hero) + 1:]
            rgba = main_piece(np.array(Image.open(f).convert('RGBA')))
            if layer == 'head' and hero in HOODS:
                inner, shell = hood_split(rgba)
                Image.fromarray(inner).save(dst / 'head_back.png')
                Image.fromarray(shell).save(dst / 'head_front.png')
                print(hero, 'head -> head_back + head_front')
                continue
            if layer == 'head' and hero in DANGLES:
                dangle, rgba = cut(rgba, DANGLES[hero])
                Image.fromarray(dangle).save(dst / 'head_dangle.png')  # same canvas as the hat: same placement
                print(hero, 'head -> head + head_dangle')
            if layer == 'body' and hero in SLEEVES:
                left, rgba = cut(rgba, SLEEVES[hero])
                crop(left).save(dst / 'sleeve_L.png')
                crop(left).transpose(Image.FLIP_LEFT_RIGHT).save(dst / 'sleeve_R.png')  # mirrored for the right arm
                Image.fromarray(rgba).save(dst / 'torso.png')
                print(hero, 'body -> torso + sleeve_L (+ mirrored sleeve_R)')
                continue
            Image.fromarray(rgba).save(dst / f'{layer}.png')
            print(hero, layer)


# ---- fit: widen a garment piece over the base part it covers -------------------------------------------------------------

PAD = 400  # master canvas margin
KMAX = 1.5  # widest stretch of a row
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


def fit_piece(hero, l):
    """Widens each row of the piece (its own frame) about its centre column so it covers the target base part's
    cross-section in that row with a margin: a geometric warp (horizontal stretch per row, smoothed), no new pixels."""
    img = Image.open(OUT / hero / l['fitFrom']).convert('RGBA')
    if l.get('stretchY', 1) != 1:  # a robe reaching down to the ground: a vertical stretch of the whole piece
        img = img.resize((img.width, round(img.height * l['stretchY'])), Image.LANCZOS)
    src = np.array(img).astype(float)
    h, w = src.shape[:2]
    P = w // 2
    W = w + 2 * P
    pad = np.zeros((h, W, 4)); pad[:, P:P + w] = src
    target = master_mask(l['fitTo'], trunk=l['fitTo'] == 'body')
    if l['fitTo'] == 'body':  # the collar also covers the head sprite's neck stub
        stub = master_mask('head'); stub[:500 + PAD] = False
        target |= stub
    vv, uu = np.mgrid[0:h, 0:W]
    mx, my = to_master(l, W, h, uu + 0.5, vv + 0.5)
    xi = np.clip(np.round(mx).astype(int) + PAD, 0, target.shape[1] - 1)
    yi = np.clip(np.round(my).astype(int) + PAD, 0, target.shape[0] - 1)
    T = target[yi, xi]
    A = pad[..., 3] > 128
    m = l.get('margin', 14) / l.get('scale', 1)
    c = W / 2
    kl, kr = np.ones(h), np.ones(h)
    for v in range(h):
        g = np.where(A[v])[0]; t = np.where(T[v])[0]
        if len(g) == 0 or len(t) == 0:
            continue
        gl, gr, tl, tr = g[0], g[-1] + 1, t[0] - m, t[-1] + 1 + m
        # rows where the piece barely reaches past its centre column (a tip, a strap) are not blown up
        if gl < c - 0.15 * w and tl < gl: kl[v] = min(KMAX, (c - tl) / (c - gl))
        if gr > c + 0.15 * w and tr > gr: kr[v] = min(KMAX, (tr - c) / (gr - c))
    kl = ndi.gaussian_filter1d(ndi.maximum_filter1d(kl, 31), 10)
    kr = ndi.gaussian_filter1d(ndi.maximum_filter1d(kr, 31), 10)
    pre = pad.copy(); pre[..., :3] *= pre[..., 3:4] / 255
    out = np.zeros_like(pad)
    xs = np.arange(W) + 0.5
    for v in range(h):
        k = np.where(xs < c, kl[v], kr[v])
        su = c + (xs - c) / k - 0.5
        for ch in range(4):
            out[v, :, ch] = np.interp(su, np.arange(W), pre[v, :, ch], left=0, right=0)
    a = out[..., 3:4]
    out[..., :3] = np.where(a > 0, out[..., :3] * 255 / np.maximum(a, 1e-6), 0)
    cols = np.where(out[..., 3].max(0) > 2)[0]
    half = int(np.ceil(max(c - cols[0], cols[-1] + 1 - c))) + 2
    out = out[:, int(c) - half:int(c) + half]
    Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(OUT / hero / l['file'])
    print(hero, l['file'], 'max stretch L %.2f R %.2f' % (kl.max(), kr.max()))


def hull_mask(hero, l):
    """Master-canvas mask of the piece's row spans (leftmost to rightmost opaque pixel of each of its own rows): what the
    piece covers, gaps between trouser legs or coat tails included."""
    a = np.array(Image.open(OUT / hero / l['file']).convert('RGBA'))[..., 3] > 128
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
            # down to where the garment is still solid (its row span >= 80 % of its widest), the trunk is hidden edge to
            # edge (the garment is the silhouette there); below, between legs or coat tails, inside the row spans only
            span = cover.sum(1)
            rows = np.where(span > 0)[0]
            solid = rows[span[rows] >= 0.8 * span.max()]
            full = np.zeros_like(cover); full[rows[0]:solid[-1] + 1] = True
            cover = ndi.binary_dilation(cover, structure=np.ones((1, 3), bool), iterations=HIDE_GROW // 2) | full
        else:  # a sleeve also hides the arm's shoulder ring around its root
            cover = ndi.binary_dilation(cover, iterations=HIDE_GROW // 2)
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
            elif l.get('fitFrom'):
                fit_piece(h['hero'], l)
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
    if len(sys.argv) >= 3 and sys.argv[1] == 'import':
        do_import(sys.argv[2])
    elif len(sys.argv) >= 2 and sys.argv[1] == 'fit':
        fit(sys.argv[2:])
    elif len(sys.argv) >= 2 and sys.argv[1] == 'check':
        check(sys.argv[2:])
    elif len(sys.argv) >= 2 and sys.argv[1] == 'preview':
        preview(sys.argv[2] if len(sys.argv) > 2 else '/tmp/worm_costumes.png', sys.argv[3:])
    else:
        print(__doc__)
