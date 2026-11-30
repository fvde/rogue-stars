"""Hero costumes for the rigged worm (Assets/WormRig): the owner's costume layers (head / body / back / props, drawn tightly
cropped, not on the rig's canvases) are fitted onto the rig as data, never repainted.

  import <dir>   copies <dir>/<hero_id>/<hero_id>_<layer>.png into Assets/WormRig/Heroes/<hero_id>/<layer>.png. Only two
                 kinds of split, no pixel edits: stray scraps of neighbouring pieces at the left/right crop edge (small
                 components not connected to the piece) are dropped, and hoods (HOODS) are split into head_back.png (the dark
                 interior, drawn behind the worm's head so the face shows) and head_front.png (the shell, in front).
  preview [out]  composites every hero's rest pose (base parts + costume layers placed by costumes.json) into one sheet,
                 for quick fitting without Unity (Editor/WormHeroSkins renders the real clips).

Placement (Assets/WormRig/Heroes/costumes.json, read by Editor/WormHeroSkins): per layer the piece's centre x, y in rig
master px (worm_rig.json, y down), scale (master px per source px), rot (degrees, counter-clockwise), sorting order
(base parts: antennae 0/10, body 20, hand_R 30, arm_R 40, hand_L 50, arm_L 60, head 70, face 71-73) and how it rides the
rig: rigid on a bone, skinned on body bones (bends with the body), spring (a cape swinging from a hinge on a bone) or float
(a prop bobbing beside the worm).

Run: arch -arm64 ~/AI/ComfyUI/.venv/bin/python tools/art/worm_hero_costumes.py import <dir> | preview [out.png]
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
            Image.fromarray(rgba).save(dst / f'{layer}.png')
            print(hero, layer)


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
        layers += [placed(l, hero) for l in cfg[hero]['layers']]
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
    elif len(sys.argv) >= 2 and sys.argv[1] == 'preview':
        preview(sys.argv[2] if len(sys.argv) > 2 else '/tmp/worm_costumes.png', sys.argv[3:])
    else:
        print(__doc__)
