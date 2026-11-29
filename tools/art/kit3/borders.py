"""Measures 9-slice borders of kit v3 pieces (on the import-trimmed image: alpha > 8 bbox + 2 px, after isolation).

Per axis the stretch band is grown outward from a centre line while each profile (a column for x, a row for y, alpha
premultiplied) stays within `tol` of the centre profile; borders = what lies outside the band plus a 3 px safety margin.
Usage: borders.py [--tol N] id... ; id = "<pack nn>/<name>[@fx,fy]" (fx/fy = where the centre line sits, default 0.5).
Writes borders.json {id: [l, b, r, t, w, h, stretchFracX, stretchFracY]}.
"""
import json, os, sys
import numpy as np
from PIL import Image
from scipy import ndimage
OUT = os.environ.get('KIT3_OUT', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out'))
os.makedirs(OUT, exist_ok=True)

here = os.path.dirname(os.path.abspath(__file__))
root = os.path.expanduser('~/AI/assets-incoming/uikit3')
packs = {p[12:14]: p for p in os.listdir(root)}


def load(pk, name, isolate=False):
    im = np.array(Image.open(os.path.join(root, packs[pk], 'sprites', name + '.png')).convert('RGBA')).astype(np.int32)
    a = im[:, :, 3] > 8
    if isolate:
        lab, n = ndimage.label(a, structure=np.ones((3, 3)))
        if n > 1:
            sizes = ndimage.sum(a, lab, range(1, n + 1))
            main = int(np.argmax(sizes)) + 1
            ys, xs = np.where(lab == main)
            mx0, my0, mx1, my1 = xs.min(), ys.min(), xs.max(), ys.max()
            # the main silhouette (holes filled) grown by 2 px: small bits away from it are neighbour crumbs
            near = ndimage.binary_dilation(ndimage.binary_fill_holes(lab == main), structure=np.ones((5, 5)))
            for i in range(1, n + 1):
                if i == main:
                    continue
                comp = lab == i
                yy, xx = np.where(comp)
                inside = ((xx >= mx0) & (xx <= mx1) & (yy >= my0) & (yy <= my1)).mean()
                crumb = sizes[i - 1] < 0.01 * sizes[main - 1] and not near[comp].any()
                if inside < 0.5 or crumb:
                    im[comp] = 0
            a = im[:, :, 3] > 8
    ys, xs = np.where(a)
    h, w = a.shape
    x0, y0 = max(0, xs.min() - 2), max(0, ys.min() - 2)
    x1, y1 = min(w - 1, xs.max() + 2), min(h - 1, ys.max() + 2)
    return im[y0:y1 + 1, x0:x1 + 1]


def centre_axis(im, axis, tol, frac):
    pm = im.astype(np.float32).copy()
    pm[:, :, :3] *= pm[:, :, 3:4] / 255.0
    profs = pm.transpose(1, 0, 2) if axis == 1 else pm
    n = profs.shape[0]
    c = int(n * frac)
    ref = profs[c]
    a = c
    while a > 0 and np.abs(profs[a - 1] - ref).mean() < tol:
        a -= 1
    b = c
    while b < n - 1 and np.abs(profs[b + 1] - ref).mean() < tol:
        b += 1
    m = 3
    lo, hi = a + m, b - m
    if hi <= lo:
        return c, n - c, 0.0
    return lo, n - hi, (hi - lo) / n


def measure(pk, name, isolate=False, tol=14.0, fx=0.5, fy=0.5):
    im = load(pk, name, isolate)
    h, w = im.shape[:2]
    l, r, sx = centre_axis(im, 1, tol, fx)
    t, b, sy = centre_axis(im, 0, tol, fy)
    return [int(l), int(b), int(r), int(t), w, h, round(sx, 3), round(sy, 3)]


if __name__ == '__main__':
    args = sys.argv[1:]
    tol = 14.0
    if args and args[0] == '--tol':
        tol = float(args[1]); args = args[2:]
    iso = set(json.load(open(os.path.join(here, 'isolate.json'))))
    out = {}
    for k in args:
        fx = fy = 0.5
        if '@' in k:
            k, f = k.split('@'); fx, fy = map(float, f.split(','))
        pk, name = k.split('/')
        out[k] = measure(pk, name, k in iso, tol, fx, fy)
        print(k, out[k])
    json.dump(out, open(os.path.join(OUT, 'borders.json'), 'w'), indent=1)
