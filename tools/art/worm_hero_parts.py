"""Cut a hero skin (the limbless worm in costume, Art/Hero/Skins/hero_<id>.png, 512 px, faces left) into rig parts that
replace the rigged worm's own body, head and antennae (Assets/WormRig, worm_rig.json). The arms and hands stay the base
rig's (the skins have none). Output per hero: Assets/WormRig/Heroes/<id>/*.png + hero_rig.json (parts in rig master px,
y down, with their bones and draw order), which Editor/WormHeroSkins.cs turns into skinned sprites and a WormHeroSkin
asset (runtime: WormHeroSkin.Apply swaps them onto a worm instance).

How each part is fitted (the skins all share the base worm's pose and frame, so one set of landmarks serves every hero):
- body (below the chin line): a curvilinear warp from the base worm's neck → belly → tail centre line onto the rig's
  neck → hips → tail bones; across the line, the skin's local half-widths map onto the rig body's. The rig body's own
  silhouette (and so its mesh, bones and weights) is kept; skin pixels are painted over it (rig art where the skin has none).
- head (above the chin line, with the hat / helmet / hood) and antennae (pink stalk + ball above the head, split off for
  their spring bones): mirrored (the rig faces right) and scaled onto the rig's head; one rigid transform for all of them
  so the antennae stay where they leave the hat.
- extras (costume or pets outside the base worm's silhouette: capes, shields, pets): each blob is a rigid part on the
  nearest body bone, in front of the body when it sits on the worm's front, behind it otherwise.
- face: the skin's own eyes and mouth stay painted in the head; the rig's face layers (blink, squint ...) are off.

Run: arch -arm64 ~/AI/ComfyUI/.venv/bin/python tools/art/worm_hero_parts.py [hero_id ...]   (default: every skin)
"""
import json
import pathlib
import sys

import numpy as np
from PIL import Image
from scipy import ndimage as ndi
from scipy.spatial import cKDTree

ROOT = pathlib.Path(__file__).resolve().parents[2]
ASSETS = ROOT / 'client/RogueStars/Assets'
SKINS = ASSETS / 'Art/Resources/Art/Hero/Skins'
BASE = ASSETS / 'Art/Resources/Art/Hero/hero_worm.png'
RIG_DIR = ASSETS / 'WormRig'
OUT = RIG_DIR / 'Heroes'
RIG = json.loads((RIG_DIR / 'worm_rig.json').read_text())

# ---- landmarks (skin px, y down) ------------------------------------------------------------------------------------
# Base worm centre line: neck (below the head) → bottom of the belly (↔ rig hips) → tail tip.
HERO_BODY = [(228, 335), (226, 380), (233, 425), (262, 462)]
HERO_TAIL = [(262, 462), (310, 452), (348, 428), (372, 408)]
# Defaults per hero, overridden below: chin = head/body cut line; ant_y = antennae are split off above this line;
# drop = boxes (x0, y0, x1, y1) of stray pixels that belong to nothing.
DEFAULT = {'chin': 312, 'ant_y': 128, 'drop': []}
HEROES = {
    'star_knight': {'chin': 296, 'ant_y': 116},
    'chef': {'chin': 314, 'ant_y': 148},
    'beast_tamer': {'chin': 300, 'ant_y': 112},
    'worm': {'chin': 312, 'ant_y': 132},  # the base worm itself (control)
}
# Head (and antennae) transform: mirror (x → 511 - x), scale, then the base head's centre lands on the rig head's centre.
HEAD_SCALE = 1.9
HERO_HEAD_C = (511 - 227.5, 225.0)
RIG_HEAD_C = (622.0, 352.0)
FEATHER = 8  # px (skin) of soft edge where the head is cut at the chin
EXTRA_SCALE = 1.9
MIN_EXTRA = 300  # px (skin): smaller blobs are dropped


def load(path):
    return np.array(Image.open(path).convert('RGBA')).astype(np.float32)


def bones():
    return {b['name']: b for b in RIG['bones']}


def polyline(points, n):
    p = np.array(points, np.float32)
    seg = np.linalg.norm(np.diff(p, axis=0), axis=1)
    s = np.concatenate([[0], np.cumsum(seg)])
    t = np.linspace(0, s[-1], n)
    x = np.interp(t, s, p[:, 0])
    y = np.interp(t, s, p[:, 1])
    pts = np.stack([x, y], 1)
    tan = np.gradient(pts, axis=0)
    tan /= np.linalg.norm(tan, axis=1, keepdims=True) + 1e-9
    nrm = np.stack([-tan[:, 1], tan[:, 0]], 1)
    return pts, nrm, t / max(s[-1], 1e-6)


def widths(alpha, pts, nrm, limit):
    """Half-widths of the silhouette (alpha > 128) on both sides of each centre-line point, along its normal."""
    h, w = alpha.shape
    out = np.zeros((len(pts), 2), np.float32)
    for i, (p, n) in enumerate(zip(pts, nrm)):
        for k, sgn in enumerate((1, -1)):
            d = 0.0
            while d < limit:
                x, y = p + sgn * n * (d + 1)
                xi, yi = int(round(x)), int(round(y))
                if xi < 0 or yi < 0 or xi >= w or yi >= h or alpha[yi, xi] < 128:
                    break
                d += 1
            out[i, k] = max(d, 2)
    # smooth (rays that slip through a gap or run along the outline)
    for k in range(2):
        out[:, k] = ndi.median_filter(out[:, k], 9, mode='nearest')
    return out


def bilinear(img, x, y):
    h, w = img.shape[:2]
    x = np.clip(x, 0, w - 1.001)
    y = np.clip(y, 0, h - 1.001)
    x0 = np.floor(x).astype(int)
    y0 = np.floor(y).astype(int)
    fx = (x - x0)[..., None]
    fy = (y - y0)[..., None]
    a = img[y0, x0] * (1 - fx) + img[y0, x0 + 1] * fx
    b = img[y0 + 1, x0] * (1 - fx) + img[y0 + 1, x0 + 1] * fx
    return a * (1 - fy) + b * fy


def premul_sample(img, x, y):
    """Bilinear sample with premultiplied alpha (no dark fringes), returned straight."""
    pm = img.copy()
    pm[..., :3] *= pm[..., 3:4] / 255
    s = bilinear(pm, x, y)
    a = s[..., 3:4]
    s[..., :3] = np.where(a > 0, s[..., :3] * 255 / np.maximum(a, 1e-3), 0)
    return s


class BodyMap:
    """Rig body pixel (master px) → skin pixel, along the two centre lines (body and tail matched segment by segment)."""

    def __init__(self, base_alpha, rig_alpha_master):
        b = bones()
        rig_body = [(b['head']['hx'], b['head']['hy'])] + [(b[n]['hx'], b[n]['hy']) for n in ('neck', 'chest', 'belly', 'hips')]
        rig_tail = [(b['hips']['hx'], b['hips']['hy']), (b['tail1']['tx'], b['tail1']['ty']),
                    (b['tail2']['tx'], b['tail2']['ty']), (b['tail3']['tx'], b['tail3']['ty'])]
        self.rb, self.rbn, self.rbs = polyline(rig_body, 300)
        self.rt, self.rtn, self.rts = polyline(rig_tail, 300)
        self.hb, self.hbn, _ = polyline(HERO_BODY, 300)
        self.ht, self.htn, _ = polyline(HERO_TAIL, 300)
        self.rbw = widths(rig_alpha_master, self.rb, self.rbn, 400)
        self.rtw = widths(rig_alpha_master, self.rt, self.rtn, 400)
        self.hbw = widths(base_alpha, self.hb, self.hbn, 200)
        self.htw = widths(base_alpha, self.ht, self.htn, 200)
        self.r_pts = np.concatenate([self.rb, self.rt])
        self.tree = cKDTree(self.r_pts)

    def lookup(self, x, y):
        """Rig point(s) → (index into the joint table, signed distance d, local rig half-width, hero centre, normal, hero half-width)."""
        q = np.stack([x.ravel(), y.ravel()], 1)
        _, idx = self.tree.query(q)
        tail = idx >= len(self.rb)
        i = np.where(tail, idx - len(self.rb), idx)
        rp = np.where(tail[:, None], self.rt[i], self.rb[i])
        rn = np.where(tail[:, None], self.rtn[i], self.rbn[i])
        d = ((q - rp) * rn).sum(1)
        side = (d < 0).astype(int)
        rw = np.where(tail, self.rtw[i, side], self.rbw[i, side])
        hp = np.where(tail[:, None], self.ht[i], self.hb[i])
        hn = np.where(tail[:, None], self.htn[i], self.hbn[i])
        hw = np.where(tail, self.htw[i, side], self.hbw[i, side])
        return d, rw, hp, hn, hw

    def to_skin(self, x, y):
        d, rw, hp, hn, hw = self.lookup(x, y)
        u = np.clip(d / rw, -1.15, 1.15)
        hw_signed = hw
        p = hp + hn * (u * hw_signed)[:, None]
        return p[:, 0].reshape(x.shape), p[:, 1].reshape(x.shape)

    def to_rig(self, px, py):
        """Skin point (outside the body allowed) → rig point: same arc position, same distance past the outline (scaled)."""
        h_pts = np.concatenate([self.hb, self.ht])
        dist = ((h_pts - (px, py)) ** 2).sum(1)
        if py < HERO_TAIL[-1][1]:  # level with the body: hangs from the body, not from the tail tip
            dist[len(self.hb):] = np.inf
        k = int(np.argmin(dist))
        tail = k >= len(self.hb)
        i = k - len(self.hb) if tail else k
        hp, hn = (self.ht[i], self.htn[i]) if tail else (self.hb[i], self.hbn[i])
        d = float(np.dot(np.array([px, py]) - hp, hn))
        side = 0 if d >= 0 else 1
        hw = (self.htw if tail else self.hbw)[i, side]
        rw = (self.rtw if tail else self.rbw)[i, side]
        rp, rn = (self.rt[i], self.rtn[i]) if tail else (self.rb[i], self.rbn[i])
        sgn = 1 if d >= 0 else -1
        past = abs(d) - hw
        rd = (rw * abs(d) / hw) if past <= 0 else rw + past * EXTRA_SCALE
        return rp + rn * sgn * rd


def pink(img):
    r, g, b, a = img[..., 0], img[..., 1], img[..., 2], img[..., 3]
    return (a > 128) & (r > 165) & (r - g > 45) & (b > g - 15) & (b < r)


def worm_skin(img):
    """The worm's own skin: pink to light belly pink (not the saturated reds of capes or tongues)."""
    r, g, b, a = img[..., 0], img[..., 1], img[..., 2], img[..., 3]
    highlight = (r > 225) & (g > 185) & (b > g) & (r - g > 6)  # glossy highlights on the pink
    return (a > 128) & (r > 160) & (r - g > 25) & (b > g - 20) & (b < r + 5) & (g > 0.38 * r) | (a > 128) & highlight


def dark(img):
    return (img[..., 3] > 128) & (img[..., :3].max(-1) < 90)


def antennae(img, cfg):
    """The two antenna stalks + balls above ant_y: pink blobs (with their dark outline). Returns a mask per side."""
    p = pink(img)
    p[cfg['ant_y']:] = False
    lab, n = ndi.label(p)
    blobs = []
    for k in range(1, n + 1):
        m = lab == k
        ys, xs = np.nonzero(m)
        if m.sum() < 150 or ys.mean() < 30:
            continue
        blobs.append((m.sum(), xs.mean(), m))
    blobs = sorted(blobs, key=lambda t: -t[0])[:2]
    out = []
    for _, cx, m in sorted(blobs, key=lambda t: t[1]):
        grown = ndi.binary_dilation(m, iterations=7) & (pink(img) | dark(img) | (img[..., 3] > 40) & ~(img[..., :3].min(-1) > 200))
        grown[cfg['ant_y']:] = False
        out.append(grown & (img[..., 3] > 8))
    return out


def head_transform(x, y):
    """Skin px → master px for the head and antennae (mirror, scale, translate)."""
    mx = 511 - x
    return RIG_HEAD_C[0] + (mx - HERO_HEAD_C[0]) * HEAD_SCALE, RIG_HEAD_C[1] + (y - HERO_HEAD_C[1]) * HEAD_SCALE


def render_rigid(img, mask_soft, mirror, scale, centre_skin, centre_master):
    """A skin region (soft mask) resampled rigidly into master px: returns (rgba, x0, y0)."""
    ys, xs = np.nonzero(mask_soft > 0.01)
    x0s, x1s, y0s, y1s = xs.min() - 2, xs.max() + 3, ys.min() - 2, ys.max() + 3
    corners = []
    for cx in (x0s, x1s):
        for cy in (y0s, y1s):
            sx = (511 - cx) if mirror else cx
            ccx = (511 - centre_skin[0]) if mirror else centre_skin[0]
            corners.append((centre_master[0] + (sx - ccx) * scale, centre_master[1] + (cy - centre_skin[1]) * scale))
    corners = np.array(corners)
    mx0, my0 = np.floor(corners.min(0)).astype(int)
    mx1, my1 = np.ceil(corners.max(0)).astype(int)
    gy, gx = np.mgrid[my0:my1, mx0:mx1].astype(np.float32)
    ccx = (511 - centre_skin[0]) if mirror else centre_skin[0]
    sx = (gx - centre_master[0]) / scale + ccx
    if mirror:
        sx = 511 - sx
    sy = (gy - centre_master[1]) / scale + centre_skin[1]
    src = img.copy()
    src[..., 3] *= mask_soft
    out = premul_sample(src, sx, sy)
    return out, int(mx0), int(my0)


def crop(rgba, x0, y0):
    a = rgba[..., 3]
    ys, xs = np.nonzero(a > 2)
    if len(xs) == 0:
        return None
    ya, yb, xa, xb = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    return rgba[ya:yb, xa:xb], x0 + int(xa), y0 + int(ya)


def save(rgba, path):
    Image.fromarray(np.clip(rgba, 0, 255).astype(np.uint8), 'RGBA').save(path, optimize=True)


def nearest_bone(mx, my, names):
    b = bones()
    best, bd = None, 1e18
    for n in names:
        a = np.array([b[n]['hx'], b[n]['hy']])
        c = np.array([b[n]['tx'], b[n]['ty']])
        p = np.array([mx, my])
        t = np.clip(np.dot(p - a, c - a) / max(np.dot(c - a, c - a), 1e-6), 0, 1)
        d = np.linalg.norm(a + t * (c - a) - p)
        if d < bd:
            best, bd = n, d
    return best


def build(hero_id, skin_path, base_img, body_map, rig_body):
    cfg = dict(DEFAULT, **HEROES.get(hero_id, {}))
    img = load(skin_path)
    for (x0, y0, x1, y1) in cfg['drop']:
        img[y0:y1, x0:x1, 3] = 0
    # stray art cut off at the canvas top (a neighbouring frame of the generator sheet): blobs touching the top row
    lab, _ = ndi.label(img[..., 3] > 16)
    for k in np.unique(lab[:3]):
        if k:
            img[lab == k, 3] = 0
    a = img[..., 3] > 16
    H, W = a.shape
    YY, XX = np.mgrid[0:H, 0:W]
    out_dir = OUT / hero_id
    out_dir.mkdir(parents=True, exist_ok=True)
    for old in out_dir.glob('*.png'):
        old.unlink()
    parts, notes = [], []
    rig_parts = {p['name']: p for p in RIG['parts']}

    # body: the rig's own body stays (the skins' worm body is short and fat, the rig's long and slim: a warp of the
    # whole body stretched the costume into streaks); the costume on it is cut out below as overlays

    # antennae
    ants = antennae(img, cfg)
    ant_all = np.zeros_like(a)
    for m in ants:
        ant_all |= m
    if len(ants) < 2:
        notes.append(f'only {len(ants)} antenna found above y={cfg["ant_y"]}: the missing one stays hidden')
    for m in ants:
        rgba, x0, y0 = render_rigid(img, m.astype(np.float32), True, HEAD_SCALE, (511 - HERO_HEAD_C[0], HERO_HEAD_C[1]), RIG_HEAD_C)
        c = crop(rgba, x0, y0)
        if c is None:
            continue
        rgba, x0, y0 = c
        cx = x0 + rgba.shape[1] / 2
        side = 'L' if cx < RIG_HEAD_C[0] else 'R'
        name = 'antenna_' + side
        save(rgba, out_dir / f'{name}.png')
        rp = rig_parts[name]
        parts.append(dict(name=name, file=f'{name}.png', x0=x0, y0=y0, w=rgba.shape[1], h=rgba.shape[0], order=rp['order'] * 10,
                          bones=rp['bones']))

    # base worm regions (the same pose in every skin)
    base_a = base_img[..., 3] > 128
    base_ants = antennae(base_img, dict(DEFAULT, **HEROES['worm']))
    base_head = base_a & (YY < cfg['chin'])
    for m in base_ants:
        base_head &= ~ndi.binary_dilation(m, iterations=3)
    base_body = ndi.binary_dilation(base_a & (YY >= cfg['chin']), iterations=3)

    # head: everything above the chin that touches the base head (hat, helmet, hood), feathered at the cut
    cand = a & ~ant_all & (YY < cfg['chin'] + FEATHER)
    lab, n = ndi.label(cand)
    keep = np.unique(lab[base_head & cand])
    head_mask = np.isin(lab, keep[keep > 0])
    soft = head_mask.astype(np.float32) * np.clip((cfg['chin'] + FEATHER - YY) / (2 * FEATHER), 0, 1)
    rgba, x0, y0 = render_rigid(img, soft, True, HEAD_SCALE, (511 - HERO_HEAD_C[0], HERO_HEAD_C[1]), RIG_HEAD_C)
    rgba, x0, y0 = crop(rgba, x0, y0)
    save(rgba, out_dir / 'head.png')
    hp = rig_parts['head']
    parts.append(dict(name='head', file='head.png', x0=x0, y0=y0, w=rgba.shape[1], h=rgba.shape[0], order=hp['order'] * 10,
                      bones=hp['bones']))

    # costume and extras below the chin: every skin pixel that is not the worm's own pink skin or its outline (dark
    # pixels count only next to costume colour, so the worm's own outline strokes drop out). A blob is placed by one
    # similarity (its centroid carried along the centre lines, EXTRA_SCALE) and split there: the part on the worm
    # (armour, apron) bends with the body bones; each piece hanging off the worm (shield, cape, pet) rides rigidly on its
    # nearest bone, in front of the body on the worm's front (the skin faces left), behind it otherwise. At rest the
    # pieces meet; when the body bends, the seam between a bending and a rigid piece can open.
    colour = a & ~worm_skin(img) & ~dark(img) & ~ant_all & ~head_mask & (YY >= cfg['chin'] - 2)
    colour = ndi.binary_opening(colour, iterations=1)
    costume = colour | (dark(img) & ndi.binary_dilation(colour, iterations=4) & ~head_mask & ~ant_all & (YY >= cfg['chin'] - 2))
    costume = ndi.binary_closing(costume, iterations=2) & a & ~head_mask
    lab, n = ndi.label(costume)
    body_bones = ['hips', 'belly', 'chest', 'neck', 'tail1', 'tail2', 'tail3']
    k = 0

    def emit(m, c_skin, c_rig, bones_, order, note):
        nonlocal k
        soft = ndi.gaussian_filter(m.astype(np.float32), 0.6)
        rgba, x0, y0 = render_rigid(img, soft, False, EXTRA_SCALE, c_skin, tuple(c_rig))
        cr = crop(rgba, x0, y0)
        if cr is None:
            return
        rgba, x0, y0 = cr
        name = f'costume_{k}'
        k += 1
        save(rgba, out_dir / f'{name}.png')
        parts.append(dict(name=name, file=f'{name}.png', x0=x0, y0=y0, w=rgba.shape[1], h=rgba.shape[0], order=order,
                          bones=bones_))
        notes.append(f'{name}: {int(m.sum())} px, {note}')

    for i in range(1, n + 1):
        m = lab == i
        area = int(m.sum())
        if area < MIN_EXTRA:
            continue
        ys, xs = np.nonzero(m)
        c_skin = (float(xs.mean()), float(ys.mean()))
        c_rig = body_map.to_rig(*c_skin)
        on = m & base_body
        off = m & ~base_body
        olab, on_ = ndi.label(off)
        for j in range(1, on_ + 1):
            piece = olab == j
            if piece.sum() < MIN_EXTRA:
                on |= piece  # small fringes stay with the part on the body
                continue
            py, px = np.nonzero(piece)
            pc = (float(px.mean()), float(py.mean()))
            # where this piece sits in master px under the blob's similarity → its bone
            pr = (c_rig[0] + (pc[0] - c_skin[0]) * EXTRA_SCALE, c_rig[1] + (pc[1] - c_skin[1]) * EXTRA_SCALE)
            bone = nearest_bone(pr[0], pr[1], body_bones)
            front = pc[0] < 228
            emit(piece, c_skin, c_rig, [bone], 25 if front else 15,
                 f'off the body at skin ({pc[0]:.0f}, {pc[1]:.0f}) → rigid on {bone}, {"in front of" if front else "behind"} the body')
        if on.sum() >= MIN_EXTRA:
            py, px = np.nonzero(on)
            emit(on, c_skin, c_rig, body_bones, 22, f'on the body at skin ({px.mean():.0f}, {py.mean():.0f}) → bends with the body')
    meta = dict(hero=hero_id, face=False, parts=parts, notes=notes)
    (out_dir / 'hero_rig.json').write_text(json.dumps(meta, indent=1))
    print(hero_id, len(parts), 'parts;', '; '.join(notes))


def main():
    base_img = load(BASE)
    rig_body = load(RIG_DIR / 'Parts/body.png')
    bp = next(p for p in RIG['parts'] if p['name'] == 'body')
    rig_alpha = np.zeros((RIG['masterH'], RIG['masterW']), np.float32)
    rig_alpha[bp['y0']:bp['y0'] + bp['h'], bp['x0']:bp['x0'] + bp['w']] = rig_body[..., 3]
    body_map = BodyMap(base_img[..., 3], rig_alpha)
    ids = sys.argv[1:] or [p.stem[len('hero_'):] for p in sorted(SKINS.glob('hero_*.png'))]
    for hero_id in ids:
        path = BASE if hero_id == 'worm' else SKINS / f'hero_{hero_id}.png'
        build(hero_id, path, base_img, body_map, rig_body)


if __name__ == '__main__':
    main()
