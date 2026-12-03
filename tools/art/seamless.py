"""Seamless ground textures (biome 3D packs: "terrain edges not corrected; seamless tiling not guaranteed").

Each tex_*.png: resized to 1024, then the border blended with the image rolled by half its size: the rolled copy's edges are
the original's middle (continuous across the wrap), the middle keeps the original; a smooth mask joins them.

uv run -q --with pillow --with numpy python -I tools/art/seamless.py <in.png> <out.png>
"""
import sys
import numpy as np
from PIL import Image

src, dst = sys.argv[1], sys.argv[2]
im = Image.open(src).convert("RGB").resize((1024, 1024), Image.LANCZOS)
a = np.asarray(im).astype(np.float32)
n = a.shape[0]
rolled = np.roll(np.roll(a, n // 2, axis=0), n // 2, axis=1)
# 1 in the middle, 0 at the border; smooth over the outer 30%
t = np.minimum(np.arange(n), n - 1 - np.arange(n)) / (n * 0.3)
w1 = np.clip(t, 0, 1); w1 = w1 * w1 * (3 - 2 * w1)
mask = np.minimum.outer(w1, w1)[..., None]
out = a * mask + rolled * (1 - mask)
Image.fromarray(out.clip(0, 255).astype(np.uint8)).save(dst)
