#!/usr/bin/env python3
"""Measures the foundation plate of every City building PNG and prints the C# table for CityPlates.cs (docs/design/city.md
"Plates and the city projection"):

    arch -arm64 ~/AI/ComfyUI/.venv/bin/python tools/art/city_plates.py            # print the table
    arch -arm64 ~/AI/ComfyUI/.venv/bin/python tools/art/city_plates.py --sheet out.png   # + every plate outlined

Every building stands on an iso plate whose bottom face touches the ground. Walking up from the lowest solid row, the
silhouette's left and right edges run outwards along the plate's two lower edges until they turn into the plate's vertical
side walls. A robust line fit over the middle of each lower edge gives the edge; the bottom vertex is the two lines'
intersection, the left / right corners are where each line meets the silhouette's outermost column. Coordinates are file
pixels with a bottom-left origin (Unity's sprite rect convention); the client scales them by the sprite's rect / file size.
"""
import argparse, glob, os, sys

import numpy as np
from PIL import Image, ImageDraw

SRC = "client/RogueStars/Assets/Art/Resources/Art/City/Buildings"


def fit(ys, xs):
    ys = np.array(ys, float); xs = np.array(xs, float)
    keep = np.ones(len(ys), bool)
    for _ in range(4):
        a = np.vstack([ys[keep], np.ones(keep.sum())]).T
        s, c = np.linalg.lstsq(a, xs[keep], rcond=None)[0]
        r = np.abs(xs - (s * ys + c))
        keep = r < max(2.0, np.median(r[keep]) * 2.5)
    return s, c


def plate(path):
    im = Image.open(path).convert("RGBA")
    w, h = im.size
    solid = np.array(im)[:, :, 3] > 128
    cnt = solid.sum(1)
    mins = np.where(cnt > 0, solid.argmax(1), w)
    maxs = np.where(cnt > 0, w - 1 - solid[:, ::-1].argmax(1), -1)
    need = max(2, int(w * 0.005))
    bot = max(y for y in range(h) if cnt[y] >= need)
    left, right, ly, ry, dl, dr = mins[bot], maxs[bot], bot, bot, False, False
    for y in range(bot, -1, -1):  # image rows, top = 0: walk up
        if cnt[y] == 0:
            continue
        if not dl:
            if mins[y] < left: left, ly = mins[y], y
            elif mins[y] > left + 4 and ly - y > 2: dl = True
        if not dr:
            if maxs[y] > right: right, ry = maxs[y], y
            elif maxs[y] < right - 4 and ry - y > 2: dr = True
        if dl and dr:
            break
    bx = (mins[bot] + maxs[bot]) / 2
    ys = [y for y in range(ly, bot + 1) if left + 0.2 * (bx - left) < mins[y] < left + 0.85 * (bx - left)]
    sl, cl = fit(ys, [mins[y] for y in ys])
    ys = [y for y in range(ry, bot + 1) if bx + 0.15 * (right - bx) < maxs[y] < right - 0.2 * (right - bx)]
    sr, cr = fit(ys, [maxs[y] for y in ys])
    yb = (cr - cl) / (sl - sr)
    xb = sl * yb + cl
    lc = (float(left), (left - cl) / sl)
    rc = (float(right + 1), (right + 1 - cr) / sr)
    # image rows (top-down) -> bottom-left origin
    return im, (w, h), (lc[0], h - lc[1]), (rc[0], h - rc[1]), (xb, h - yb)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", default=SRC)
    ap.add_argument("--sheet")
    a = ap.parse_args()
    tiles = []
    for f in sorted(glob.glob(os.path.join(a.src, "*.png"))):
        name = os.path.basename(f)[:-4]
        im, (w, h), l, r, b = plate(f)
        print(f'            ["{name}"] = new CityPlate({w}, {h}, {l[0]:.1f}f, {l[1]:.1f}f, {r[0]:.1f}f, {r[1]:.1f}f, {b[0]:.1f}f, {b[1]:.1f}f),')
        if a.sheet:
            d = ImageDraw.Draw(im)
            L, R, B = (l[0], h - l[1]), (r[0], h - r[1]), (b[0], h - b[1])
            T = (L[0] + R[0] - B[0], L[1] + R[1] - B[1])
            d.line([L, B, R, T, L], fill=(255, 0, 60, 255), width=5)
            tiles.append((name, im))
    if a.sheet and tiles:
        t, cols = 320, 5
        rows = (len(tiles) + cols - 1) // cols
        sheet = Image.new("RGB", (cols * t, rows * (t + 20)), (60, 60, 80))
        d = ImageDraw.Draw(sheet)
        for i, (n, im) in enumerate(tiles):
            im.thumbnail((t, t))
            x, y = (i % cols) * t, (i // cols) * (t + 20)
            sheet.paste(im, (x, y + 20), im)
            d.text((x + 3, y + 3), n, fill=(255, 255, 255))
        sheet.save(a.sheet)


if __name__ == "__main__":
    sys.exit(main())
