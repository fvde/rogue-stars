#!/usr/bin/env python3
"""Audits how precisely every City building's foundation plate fits the game's 2 : 1 iso foundation block (owner 2026-12-05:
"almost all scalings are bad, measure corner precision and being precisely parallel to the foundation edges").

    arch -arm64 ~/AI/ComfyUI/.venv/bin/python tools/art/plate_audit.py --footprints bps.txt --out DIR

The game (CityWorld.FitBuilding + CityPlates) scales an art uniformly so its plate's left-to-right corners span the foundation
diamond's width, and puts the plate's centre on the footprint centre. The art fits only if, at that scale:
  - both lower plate edges run at the iso slope (26.565°, rise / run = 0.5) and are straight;
  - the bottom (front) corner sits where the footprint puts it (w / (w + h) of the width from the left corner);
  - the left and right corners rise over the bottom corner by the footprint's sides (h · ½, w · ½ in steps).
Per art: the edges' angles and straightness, each corner's error in % of the plate width and in pixels on a 1024-wide
canvas; an overlay (the art, the game's diamond in green, the art's own plate edges in red) and a CSV / Markdown report.
--footprints: lines "BP <id> <rarity> <width> <height>" (the blueprints' footprints from the rules).
"""
import argparse, csv, math, os, re

import numpy as np
from PIL import Image, ImageDraw

SRC = "client/RogueStars/Assets/Art/Resources/Art/City/Buildings"
ISO = math.degrees(math.atan(0.5))


def robust_line(xs, ys):
    """y = a x + b over the points, refitted without outliers; returns a, b and the RMS of the kept residuals."""
    xs = np.array(xs, float); ys = np.array(ys, float)
    keep = np.ones(len(xs), bool)
    for _ in range(4):
        a, b = np.polyfit(xs[keep], ys[keep], 1)
        r = np.abs(ys - (a * xs + b))
        keep = r < max(1.5, np.median(r[keep]) * 2.5)
    a, b = np.polyfit(xs[keep], ys[keep], 1)
    rms = float(np.sqrt(np.mean((ys[keep] - (a * xs[keep] + b)) ** 2)))
    return a, b, rms


def measure(path):
    """The plate's lower outline (y up, file px): the lowest solid pixel per column, split at its lowest point into the
    left and right lower edges; each fitted over its middle 70 %; the corners where the edges meet the silhouette's
    outermost columns, the bottom corner where they cross."""
    im = Image.open(path).convert("RGBA")
    w, h = im.size
    solid = np.array(im)[:, :, 3] > 128
    # the building only: its largest connected piece (a loose fragment — a cut-off glow, a stray speck — is reported, not measured)
    from scipy import ndimage
    lab, n = ndimage.label(solid)
    stray = 0
    if n > 1:
        sizes = ndimage.sum(solid, lab, range(1, n + 1))
        keep = 1 + int(np.argmax(sizes))
        stray = int(sizes.sum() - sizes.max())
        solid = lab == keep
    cols = np.where(solid.any(0))[0]
    x0, x1 = int(cols.min()), int(cols.max())
    low = {}
    for x in range(x0, x1 + 1):
        rows = np.where(solid[:, x])[0]
        if len(rows): low[x] = h - 1 - int(rows.max())  # y up
    xs = np.array(sorted(low)); ys = np.array([low[x] for x in xs])
    xb = int(xs[np.argmin(ys)])
    def side(lo, hi):
        sel = (xs >= lo) & (xs <= hi)
        return xs[sel], ys[sel]
    span_l, span_r = xb - x0, x1 - xb
    lx, ly = side(x0 + span_l * 0.15, xb - span_l * 0.15)
    rx, ry = side(xb + span_r * 0.15, x1 - span_r * 0.15)
    al, bl, rmsl = robust_line(lx, ly)
    ar, br, rmsr = robust_line(rx, ry)
    bx = (br - bl) / (al - ar) if abs(al - ar) > 1e-6 else xb
    by = al * bx + bl
    left = (x0, al * x0 + bl); right = (x1, ar * x1 + br); bottom = (bx, by)
    return dict(stray_px=stray, w=w, h=h, left=left, right=right, bottom=bottom, slope_l=-al, slope_r=ar, rms_l=rmsl, rms_r=rmsr, im=im)


def audit(m, fw, fh):
    """Errors at the game's fit (uniform scale: the plate's width = the diamond's). The art may be drawn for w × h or
    h × w (mirrored in game): the closer one is taken."""
    L, R, B = m["left"], m["right"], m["bottom"]
    W = R[0] - L[0]
    best = None
    for a, b in ((fw, fh), (fh, fw)):  # a: the side running right of the bottom corner, b: the left one
        exp_bx = b / (a + b)
        exp_rl = 0.5 * b / (a + b)
        exp_rr = 0.5 * a / (a + b)
        e = dict(bottom_x=(B[0] - L[0]) / W - exp_bx, left_rise=(L[1] - B[1]) / W - exp_rl, right_rise=(R[1] - B[1]) / W - exp_rr, sides=(a, b))
        score = abs(e["bottom_x"]) + abs(e["left_rise"]) + abs(e["right_rise"])
        if best is None or score < best[0]: best = (score, e)
    e = best[1]
    e["angle_l"] = math.degrees(math.atan(m["slope_l"])) - ISO
    e["angle_r"] = math.degrees(math.atan(m["slope_r"])) - ISO
    e["aspect"] = W / max(1e-6, (L[1] - B[1]) + (R[1] - B[1]))
    e["worst_px"] = max(abs(e["bottom_x"]), abs(e["left_rise"]), abs(e["right_rise"])) * 1024  # on a 1024-wide plate
    return e


def overlay(m, e, path):
    im = m["im"].copy()
    W, H = im.size
    d = ImageDraw.Draw(im, "RGBA")
    L, R, B = m["left"], m["right"], m["bottom"]
    def P(p): return (p[0], H - 1 - p[1])
    # the art's own lower edges (red), the game's diamond at its fit (green): left / right corners fixed, the bottom and back
    # corners where the footprint puts them
    d.line([P(L), P(B), P(R)], fill=(255, 40, 40, 230), width=max(2, W // 300))
    # the game's diamond at its fit: the art's left / right corners span it; the bottom corner w / (w + h) along, the corners
    # rising b / 2 and a / 2 steps over it (2 : 1); its height placed so the two corners' mean height is the art's
    a, b = e["sides"]; Wd = R[0] - L[0]
    gbx = L[0] + Wd * b / (a + b)
    rise_l, rise_r = 0.5 * Wd * b / (a + b), 0.5 * Wd * a / (a + b)
    gbot_y = (L[1] + R[1]) / 2 - (rise_l + rise_r) / 2
    gl = (L[0], gbot_y + rise_l); gr = (R[0], gbot_y + rise_r)
    gtop = (gl[0] + (gr[0] - gbx), gl[1] + (gr[1] - gbot_y))
    d.line([P(gl), P((gbx, gbot_y)), P(gr), P(gtop), P(gl)], fill=(40, 230, 90, 230), width=max(2, W // 300))
    im.save(path)
    # the target alone (a layer to align the art to): the diamond the plate's bottom face must match, on the art's canvas
    t = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    dt = ImageDraw.Draw(t, "RGBA")
    poly = [P(gl), P((gbx, gbot_y)), P(gr), P(gtop)]
    dt.polygon(poly, fill=(40, 230, 90, 60))
    dt.line(poly + [poly[0]], fill=(40, 230, 90, 255), width=max(2, W // 400))
    t.save(path.replace(os.sep + "overlays" + os.sep, os.sep + "targets" + os.sep))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--footprints", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--src", default=SRC, help="the folder of building PNGs (default: the game's)")
    args = ap.parse_args()
    fp = {}
    for line in open(args.footprints):
        p = line.split()
        if len(p) >= 5 and p[0] == "BP": fp[p[1]] = (int(p[3]), int(p[4]), p[2])
    os.makedirs(os.path.join(args.out, "overlays"), exist_ok=True)
    os.makedirs(os.path.join(args.out, "targets"), exist_ok=True)
    os.makedirs(os.path.join(args.out, "originals"), exist_ok=True)
    rows = []
    src = args.src
    for f in sorted(os.listdir(src)):
        if not f.endswith(".png"): continue
        bid = f[:-4]
        if bid not in fp: continue
        fw, fh, rarity = fp[bid]
        import shutil; shutil.copy(os.path.join(src, f), os.path.join(args.out, "originals", f))
        m = measure(os.path.join(src, f))
        e = audit(m, fw, fh)
        ok = abs(e["angle_l"]) <= 1 and abs(e["angle_r"]) <= 1 and e["worst_px"] <= 6
        overlay(m, e, os.path.join(args.out, "overlays", bid + ".png"))
        rows.append(dict(id=bid, rarity=rarity, footprint=f"{fw}x{fh}", drawn_for=f"{e['sides'][0]}x{e['sides'][1]}", file=f"{m['w']}x{m['h']}",
                         angle_left=round(e["angle_l"], 2), angle_right=round(e["angle_r"], 2), straight_left_px=round(m["rms_l"], 1), straight_right_px=round(m["rms_r"], 1),
                         aspect=round(e["aspect"], 3), bottom_corner_x_pct=round(100 * e["bottom_x"], 2), left_corner_rise_pct=round(100 * e["left_rise"], 2),
                         right_corner_rise_pct=round(100 * e["right_rise"], 2), worst_corner_px_at_1024=round(e["worst_px"], 1), stray_px=m["stray_px"], ok="yes" if ok and m["stray_px"] < 50 else "NO"))
    with open(os.path.join(args.out, "plate_audit.csv"), "w", newline="") as fh:
        wr = csv.DictWriter(fh, fieldnames=list(rows[0])); wr.writeheader(); wr.writerows(rows)
    with open(os.path.join(args.out, "plate_audit.md"), "w") as fh:
        fh.write("| " + " | ".join(rows[0]) + " |\n|" + "---|" * len(rows[0]) + "\n")
        for r in rows: fh.write("| " + " | ".join(str(v) for v in r.values()) + " |\n")
    bad = sum(r["ok"] == "NO" for r in rows)
    print(f"{len(rows)} arts, {bad} off (an edge > 1° off the iso slope or a corner > 6 px on a 1024 plate)")
    for r in rows: print(r["id"], r["drawn_for"], r["angle_left"], r["angle_right"], r["aspect"], r["bottom_corner_x_pct"], r["left_corner_rise_pct"], r["right_corner_rise_pct"], r["worst_corner_px_at_1024"], "stray", r["stray_px"], r["ok"])


if __name__ == "__main__":
    main()
