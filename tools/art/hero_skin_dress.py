#!/usr/bin/env python3
"""Dress the base-worm hero skins with identity pieces (owner 2026-11-28): hats, capes, armour, eye pieces are generated as
SEPARATE assets (package hero-skin-accessories, cut out by the pipeline) and placed here, never painted into the image by
the model. The worm skin itself is untouched: back pieces go under it, front pieces over it, and the antennae can be redrawn
on top so they poke through a hat. Placement lives in tools/art/hero_skin_dress.json (512 px base-worm coordinates).

Runs in the ComfyUI venv:
    hero_skin_dress.py [--skin hero_chef] [--pieces-dir DIR] [--sheet PNG]
Writes ~/AI/out/processed/hero-skins-dressed/<skin>__D__s<seed>.png (one per skin version found in hero-skins-v2) and,
per skin, the placed pieces as separate 512 px layers in ~/AI/out/hero-skin-layers/<skin>/<piece>.png (for the client rig).
"""
import argparse, glob, json, os
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.expanduser("~/Projects/rogue-stars/client/RogueStars/Assets/Art/Resources/Art/Hero/worm_still.png")
SKINS = os.path.expanduser("~/AI/out/processed/hero-skins-v2")
PIECES = os.path.expanduser("~/AI/out/processed/hero-skin-accessories")
OUT = os.path.expanduser("~/AI/out/processed/hero-skins-dressed")
LAYERS = os.path.expanduser("~/AI/out/hero-skin-layers")
ANTENNA_Y = 138          # above this row the base worm is antennae only


def trim(im):
    a = np.asarray(im)[..., 3]; ys, xs = np.nonzero(a > 8)
    return im.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))


def place(piece, box, anchor):
    """The piece fitted into box (aspect kept) on a transparent 512 canvas."""
    x0, y0, x1, y1 = box; bw, bh = x1 - x0, y1 - y0
    p = trim(piece); s = min(bw / p.width, bh / p.height)
    p = p.resize((max(1, round(p.width * s)), max(1, round(p.height * s))), Image.LANCZOS)
    x = x0 + (bw - p.width) // 2
    y = {"bottom": y1 - p.height, "top": y0}.get(anchor, y0 + (bh - p.height) // 2)
    layer = Image.new("RGBA", (512, 512), (0, 0, 0, 0)); layer.alpha_composite(p, (x, y))
    return layer


def antennae(skin):
    a = np.asarray(skin).copy(); a[ANTENNA_Y:, :, 3] = 0
    return Image.fromarray(a, "RGBA")


def piece_file(name, pieces_dir):
    hits = sorted(glob.glob(os.path.join(pieces_dir, f"{name}__*.png")), key=os.path.getmtime)
    return hits[-1] if hits else None


def dress(skin_path, cfg, pieces_dir, layer_dir=None):
    skin = Image.open(skin_path).convert("RGBA")
    back = Image.new("RGBA", (512, 512), (0, 0, 0, 0)); front = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    for L in cfg["layers"]:
        f = piece_file(L["piece"], pieces_dir)
        if not f:
            raise SystemExit(f"no piece file for {L['piece']} in {pieces_dir}")
        lay = place(Image.open(f).convert("RGBA"), L["box"], L.get("anchor", "center"))
        (back if L["z"] == "back" else front).alpha_composite(lay)
        if layer_dir:
            os.makedirs(layer_dir, exist_ok=True); lay.save(os.path.join(layer_dir, L["piece"] + ".png"))
    out = back.copy(); out.alpha_composite(skin); out.alpha_composite(front)
    if cfg.get("antennae_over"):
        out.alpha_composite(antennae(skin))
    return out


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--skin"); ap.add_argument("--pieces-dir", default=PIECES)
    ap.add_argument("--sheet"); a = ap.parse_args()
    C = {k: v for k, v in json.load(open(os.path.join(ROOT, "hero_skin_dress.json"))).items() if not k.startswith("_")}
    os.makedirs(OUT, exist_ok=True); made = []
    for skin_id, cfg in C.items():
        if a.skin and skin_id != a.skin:
            continue
        for sp in sorted(glob.glob(os.path.join(SKINS, f"{skin_id}__B__s*.png"))):
            seed = sp.rsplit("__s", 1)[1][:-4]
            out = dress(sp, cfg, a.pieces_dir, os.path.join(LAYERS, skin_id))
            dst = os.path.join(OUT, f"{skin_id}__D__s{seed}.png"); out.save(dst); made.append((skin_id, sp, dst))
            print("dressed", os.path.basename(dst))
    if a.sheet and made:
        W = 3 * 520; sh = Image.new("RGBA", (len(made) * 260 + 20, 540), (236, 236, 242, 255)); x = 10
        for _sid, sp, dst in made:
            for i, f in enumerate((sp, dst)):
                im = Image.open(f).convert("RGBA").resize((250, 250), Image.LANCZOS)
                sh.alpha_composite(im, (x, 10 + i * 265))
            x += 260
        sh.save(os.path.expanduser(a.sheet)); print("sheet", a.sheet)


if __name__ == "__main__":
    main()
