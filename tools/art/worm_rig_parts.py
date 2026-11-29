"""Cut and correct the rigged worm's parts from the full character art (proof of concept, not the game's worm).

Source: ~/AI/assets-incoming/worm_rig_v3/master.png (never modified). Output: client/RogueStars/Assets/WormRig/Parts/*.png
plus Assets/WormRig/worm_rig.json (part crops, draw order, bone joints, all in master pixels, y down), which
Editor/WormRigBuilder.cs turns into skinned sprites, bones, clips and the showcase scene.

Corrections over ChatGPT's cut (worm_rig_v3/Parts): the body is cut from the whole silhouette (no hard neck slice, no stray
fringe pixels); the neck continues up under the head and the body is rebuilt behind both shoulder cuffs (its own outline,
side shading and belly stripe) so nothing gaps when the head or arms move; the head ends in a rounded, feathered chin; the
antenna stalks and the hands get rounded stubs that tuck under the head / wrist cuffs; each arm is ONE piece from shoulder
cuff to wrist cuff (it bends with two bones like a rubber hose instead of breaking at a cut).

Run: arch -arm64 ~/AI/ComfyUI/.venv/bin/python tools/art/worm_rig_parts.py [master.png] [out_dir]
"""
import json
import math
import pathlib
import sys

import numpy as np
from PIL import Image
from scipy import ndimage as ndi

SRC = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else pathlib.Path.home() / 'AI/assets-incoming/worm_rig_v3/master.png')
ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = pathlib.Path(sys.argv[2]) if len(sys.argv) > 2 else ROOT / 'client/RogueStars/Assets/WormRig'
PARTS = OUT / 'Parts'
PARTS.mkdir(parents=True, exist_ok=True)

im = np.array(Image.open(SRC).convert('RGBA')).astype(np.float32)
H, W = im.shape[:2]
alpha = im[..., 3]
alpha = np.where(alpha >= 248, 255.0, alpha)  # the source is ~253 inside; make it opaque
im[..., 3] = alpha
YY, XX = np.mgrid[0:H, 0:W]


def poly_mask(points):
    from PIL import ImageDraw
    m = Image.new('L', (W, H))
    ImageDraw.Draw(m).polygon(points, fill=255)
    return np.array(m) > 0


def component(mask, seed):
    lab, _ = ndi.label(mask)
    return lab == lab[seed[1], seed[0]]


def feather(mask, px):
    """Soft 0..1 version of a boolean mask, fading over px pixels inside its edge."""
    d = ndi.distance_transform_edt(mask)
    return np.clip(d / px, 0, 1)


solid = alpha > 24

# ---------------------------------------------------------------- arms (shoulder cuff + tube + wrist cuff) and hands
arm_poly = {
    'L': [(563, 553), (480, 549), (140, 590), (140, 860), (400, 860), (420, 762), (500, 700), (515, 690), (563, 689)],
    'R': [(698, 553), (800, 540), (1110, 590), (1110, 860), (930, 860), (840, 762), (760, 700), (740, 691), (698, 689)],
}
hand_seed = {'L': (230, 740), 'R': (1000, 740)}
wrist_box = {'L': (290, 640, 405, 780), 'R': (835, 640, 950, 785)}
wrist_c = {'L': (350, 708), 'R': (893, 712)}
shoulder_box = {'L': (428, 548, 568, 694), 'R': (694, 548, 800, 694)}

arm_masks, hand_masks = {}, {}
for s in 'LR':
    whole = component(solid & poly_mask(arm_poly[s]), hand_seed[s])
    whole = ndi.binary_dilation(whole, iterations=2) & (alpha > 0) & poly_mask(arm_poly[s])
    rgb = im[..., :3]
    sat = rgb.max(-1) - rgb.min(-1)
    x0, y0, x1, y1 = wrist_box[s]
    box = np.zeros_like(whole)
    box[y0:y1, x0:x1] = True
    metal = box & whole & (sat < 45) & (rgb.max(-1) > 70)
    metal = ndi.binary_closing(metal, iterations=4)
    metal = ndi.binary_fill_holes(metal)
    metal = component(metal, wrist_c[s]) if metal[wrist_c[s][1], wrist_c[s][0]] else metal
    cuff = ndi.binary_dilation(metal, iterations=9) & whole  # metal + its dark outline ring
    rest = whole & ~cuff
    hand = component(rest, hand_seed[s])
    hand = ndi.binary_dilation(hand, iterations=1) & whole  # keep the antialiased seam pixels on both sides
    # shoulder cuff (metal + outline ring); the tube leaves it away from the body, so anything else on the body side is body
    sx0, sy0, sx1, sy1 = shoulder_box[s]
    sbox = np.zeros_like(whole)
    sbox[sy0:sy1, sx0:sx1] = True
    smetal = ndi.binary_fill_holes(ndi.binary_closing(sbox & whole & (sat < 45) & (rgb.max(-1) > 70), iterations=4))
    scuff = ndi.binary_dilation(smetal, iterations=9) & whole
    away = (XX < 515) if s == 'L' else (XX > 714)
    arm_masks[s] = whole & ~(hand & ~cuff) & (scuff | away)
    hand_masks[s] = hand

arms_all = arm_masks['L'] | arm_masks['R'] | hand_masks['L'] | hand_masks['R']

# ---------------------------------------------------------------- head / antennae
HEAD_C, HEAD_A, HEAD_B = (614, 478), 150, 92  # chin arc: lower half of this ellipse


def chin_y(x):
    dx = (x - HEAD_C[0]) / HEAD_A
    return np.where(np.abs(dx) < 1, HEAD_C[1] + HEAD_B * np.sqrt(np.clip(1 - dx * dx, 0, 1)), 560)


chin = chin_y(XX)
ant_poly = {
    'L': [(380, 0), (645, 0), (645, 150), (631, 188), (631, 213), (569, 213), (569, 188), (380, 175)],
    'R': [(668, 0), (930, 0), (930, 175), (741, 180), (741, 217), (681, 204), (679, 188), (668, 150)],
}
ant_seed = {'L': (477, 72), 'R': (845, 98)}
ant_masks = {s: component(solid & poly_mask(ant_poly[s]), ant_seed[s]) for s in 'LR'}
for s in 'LR':
    ant_masks[s] = ndi.binary_dilation(ant_masks[s], iterations=2) & (alpha > 0) & poly_mask(ant_poly[s])
head_region = (YY < chin) & ~ant_masks['L'] & ~ant_masks['R'] & ~arms_all & (YY > 150)
head_mask = component(solid & head_region, (614, 350))
head_mask = ndi.binary_dilation(head_mask, iterations=2) & head_region & (alpha > 0)

# ---------------------------------------------------------------- body
body_visible = (alpha > 0) & ~ndi.binary_dilation(arms_all, iterations=4) & ~head_mask & ~ant_masks['L'] & ~ant_masks['R']
body_visible &= YY > 420

# Reference cross-section of the worm (outline, side shading, belly stripe), median of clean rows so segment lines vanish.
REF_ROWS = range(700, 785)
NU = 400


body_solid = component(solid & ~ndi.binary_dilation(arms_all, iterations=3) & ~head_mask & (YY > 420), (600, 900))


def row_edges(y, xs=(430, 760)):
    a = body_solid[y, xs[0]:xs[1]]
    idx = np.nonzero(a)[0]
    return xs[0] + idx[0], xs[0] + idx[-1]


profiles = []
for y in REF_ROWS:
    l, r = row_edges(y)
    l -= 4
    r += 4
    xs = np.linspace(l, r, NU)
    profiles.append(np.stack([np.interp(xs, np.arange(W), im[y, :, c]) for c in range(4)], -1))
profile = np.median(np.stack(profiles), axis=0)  # NU x 4


def edges_at(y):
    """Body silhouette edges where they are hidden (under the head and both shoulder cuffs)."""
    # measured visible edges: neck top at 556 (520/704), under the cuffs ~(518/712), below the cuffs at 700 (row_edges)
    lb, rb = row_edges(700)
    t = np.clip((y - 556) / (700 - 556), 0, 1)
    t = t * t * (3 - 2 * t)
    return 522 + (lb - 522) * t, 706 + (rb - 706) * t


synth = np.zeros_like(im)
for y in range(400, 702):
    l, r = edges_at(y)
    l -= 4
    r += 4
    x = np.arange(int(l) - 2, int(r) + 3)
    u = (x - l) / (r - l) * (NU - 1)
    for c in range(4):
        synth[y, x, c] = np.interp(u, np.arange(NU), profile[:, c], left=0, right=0)

# composite: original visible body over the rebuilt cross-section, crossfaded over 6 px at the cut edges
removed = (alpha > 0) & ~body_visible & (YY > 400)
w_cut = np.clip(ndi.distance_transform_edt(~removed) / 6.0, 0, 1) * body_visible
w_orig = np.where(synth[..., 3] > 0, w_cut, body_visible.astype(np.float32))[..., None]
body = synth.copy()
body[..., :3] = im[..., :3] * w_orig + synth[..., :3] * (1 - w_orig)
body[..., 3] = np.maximum(im[..., 3] * body_visible, synth[..., 3] * (1 - w_orig[..., 0]))
body[..., 3] = np.where(YY >= 702, im[..., 3] * body_visible, body[..., 3])
lab, n = ndi.label(body[..., 3] > 24)
keep = lab == lab[900, 600]
body[..., 3] *= ndi.binary_dilation(keep, iterations=2)

# ---------------------------------------------------------------- head: feathered chin
head = im.copy()
head[..., 3] *= head_mask
chin_soft = np.clip((chin - YY) / 12.0, 0, 1)  # fade the last 12 px of the chin into the neck
head[..., 3] *= np.where((XX > 528) & (XX < 700), chin_soft, 1)


# ---------------------------------------------------------------- antennae: stalk continues under the head, round end
def extend_stalk(img, mask, base_y, length, cx_hint):
    """Replace the stalk's messy last rows with a clean vertical tube that continues behind the head, round end."""
    out = img.copy()
    out[..., 3] *= mask
    row = base_y - 14
    run = (img[row, :, 3] > 40) & mask[row]
    l = r = cx_hint
    while run[l - 1]:
        l -= 1
    while run[r + 1]:
        r += 1
    c, rad = (l + r) / 2, (r - l) / 2 + 1
    total = 14 + length
    for dy in range(1, total):
        y = row + dy
        out[y, l - 3:r + 4, 3] = 0
        cut = rad if dy < total - rad else math.sqrt(max(rad * rad - (dy - (total - rad)) ** 2, 0))
        for x in range(l - 2, r + 3):
            if abs(x - c) <= cut + 0.5:
                out[y, x, :3] = img[row, min(max(x, l), r), :3]
                out[y, x, 3] = 255 * min(1, cut - abs(x - c) + 0.5)
    return out


def close_head_top(head, xl, xr, cut_l, cut_r):
    """Paint the head's dome (outline + skin) across the hole the antenna stalk leaves, from the columns beside it."""
    a = head[..., 3]

    def top(x):
        return int(np.nonzero(a[150:320, x] > 128)[0][0]) + 150

    tl, tr = top(xl), top(xr)
    for x in range(xl + 1, xr):
        t = (x - xl) / (xr - xl)
        ty = tl + (tr - tl) * t
        cy = cut_l + (cut_r - cut_l) * t
        for dy in range(-5, int(cy - ty) + 9):
            y = int(round(ty)) + dy
            src = (1 - t) * head[tl + dy, xl] + t * head[tr + dy, xr]
            k = np.clip((cy + 8 - y) / 6.0, 0, 1) if a[y, x] > 0 else 1.0
            head[y, x] = src * k + head[y, x] * (1 - k)


ant = {
    'L': extend_stalk(im, ant_masks['L'], 213, 40, 601),
    'R': extend_stalk(im, ant_masks['R'], 206, 40, 709),
}


# ---------------------------------------------------------------- hands: rounded wrist stub under the cuff
def hand_with_stub(s):
    out = im.copy()
    out[..., 3] *= hand_masks[s]
    hm = hand_masks[s] & solid
    cx, cy = wrist_c[s]
    d = np.hypot(XX - cx, YY - cy)
    near = hm & (d < 95)
    skin = np.median(im[near & (im[..., :3].mean(-1) > 120)][:, :3], axis=0)
    line = np.median(im[near & (im[..., :3].mean(-1) < 70)][:, :3], axis=0)
    stub_r = 40
    stub = (d < stub_r) & ~hm
    ring = stub & (d > stub_r - 7)
    out[stub, :3] = skin
    out[ring, :3] = line
    out[stub, 3] = 255 * np.clip(stub_r - d[stub], 0, 1)
    return out


hands = {s: hand_with_stub(s) for s in 'LR'}
close_head_top(head, 566, 636, 213, 213)
close_head_top(head, 676, 745, 204, 217)
arms = {}
for s in 'LR':
    a = im.copy()
    a[..., 3] *= arm_masks[s]
    arms[s] = a

# ---------------------------------------------------------------- fx: soft ground shadow and a cast glow
def make_fx():
    n = 256
    yy, xx = np.mgrid[0:n, 0:n] / (n - 1) * 2 - 1
    r = np.hypot(xx, yy)
    shadow = np.zeros((n, n, 4), np.uint8)
    shadow[..., :3] = (22, 12, 30)
    shadow[..., 3] = (np.clip(1 - r, 0, 1) ** 0.8 * 150).astype(np.uint8)
    Image.fromarray(shadow, 'RGBA').save(OUT / 'Fx' / 'shadow.png')
    glow = np.zeros((n, n, 4), np.uint8)
    core = np.clip(1 - r / 0.35, 0, 1) ** 2
    halo = np.clip(1 - r, 0, 1) ** 2.2
    glow[..., 0] = 255
    glow[..., 1] = (190 + 65 * core).astype(np.uint8)
    glow[..., 2] = (235 + 20 * core).astype(np.uint8)
    glow[..., 3] = (np.clip(halo * 0.75 + core, 0, 1) * 255).astype(np.uint8)
    Image.fromarray(glow, 'RGBA').save(OUT / 'Fx' / 'glow.png')


(OUT / 'Fx').mkdir(exist_ok=True)

# ---------------------------------------------------------------- write parts + rig
GROUND = (600, 1136)
parts = {
    'antenna_L': ant['L'], 'antenna_R': ant['R'], 'body': body, 'hand_L': hands['L'], 'hand_R': hands['R'],
    'arm_L': arms['L'], 'arm_R': arms['R'], 'head': head,
}
order = ['antenna_L', 'antenna_R', 'body', 'hand_R', 'arm_R', 'hand_L', 'arm_L', 'head']
part_bones = {
    'body': ['hips', 'belly', 'chest', 'neck', 'head', 'tail1', 'tail2', 'tail3'],
    'head': ['head'], 'antenna_L': ['antL1', 'antL2'], 'antenna_R': ['antR1', 'antR2'],
    'arm_L': ['upper_L', 'fore_L'], 'arm_R': ['upper_R', 'fore_R'], 'hand_L': ['hand_L'], 'hand_R': ['hand_R'],
}
bones = {  # joint positions in master pixels (y down): head -> tail of each bone
    'hips': (None, (578, 1078), (560, 935)),
    'belly': ('hips', (560, 935), (584, 790)),
    'chest': ('belly', (584, 790), (606, 632)),
    'neck': ('chest', (606, 632), (614, 512)),
    'head': ('neck', (614, 512), (614, 300)),
    'antL1': ('head', (605, 236), (575, 132)),
    'antL2': ('antL1', (575, 132), (478, 72)),
    'antR1': ('head', (705, 228), (732, 128)),
    'antR2': ('antR1', (732, 128), (845, 98)),
    'upper_L': ('chest', (500, 620), (424, 664)),
    'fore_L': ('upper_L', (424, 664), (350, 708)),
    'hand_L': ('fore_L', (350, 708), (232, 742)),
    'upper_R': ('chest', (744, 622), (818, 667)),
    'fore_R': ('upper_R', (818, 667), (893, 712)),
    'hand_R': ('fore_R', (893, 712), (1010, 742)),
    'tail1': ('hips', (600, 1086), (800, 1072)),
    'tail2': ('tail1', (800, 1072), (928, 950)),
    'tail3': ('tail2', (928, 950), (800, 868)),
}
rig = {'masterW': W, 'masterH': H, 'groundX': GROUND[0], 'groundY': GROUND[1], 'ppu': 400, 'parts': [], 'bones': []}
for name, img in parts.items():
    a = img[..., 3]
    a = np.where(a < 3, 0, a)
    lab, n = ndi.label(a > 0)
    sizes = ndi.sum(np.ones_like(a), lab, range(1, n + 1))
    img[..., 3] = a * np.isin(lab, 1 + np.nonzero(sizes >= 400)[0])  # drop stray fringe specks
    ys, xs = np.nonzero(img[..., 3] > 0)
    pad = 6
    x0, y0 = max(xs.min() - pad, 0), max(ys.min() - pad, 0)
    x1, y1 = min(xs.max() + pad + 1, W), min(ys.max() + pad + 1, H)
    crop = np.clip(img[y0:y1, x0:x1], 0, 255).astype(np.uint8)
    crop[crop[..., 3] == 0, :3] = 0
    Image.fromarray(crop, 'RGBA').save(PARTS / f'{name}.png', optimize=True)
    rig['parts'].append({'name': name, 'file': f'Parts/{name}.png', 'x0': int(x0), 'y0': int(y0), 'w': int(x1 - x0),
                         'h': int(y1 - y0), 'order': order.index(name), 'bones': part_bones[name]})
for name, (parent, a, b) in bones.items():
    rig['bones'].append({'name': name, 'parent': parent or '', 'hx': a[0], 'hy': a[1], 'tx': b[0], 'ty': b[1]})
(OUT / 'worm_rig.json').write_text(json.dumps(rig, indent=1) + '\n')
make_fx()
print('wrote', sorted(parts), '->', OUT)
