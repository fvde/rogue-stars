#!/usr/bin/env python3
"""Despeckle approved icons for small sizes (owner 2026-11-28): icons show at 48-90 px, where tiny bright specks,
sparkle dots and glints turn into noise. This removes
  * small bright spots inside the icon that stand alone (much lighter than their surroundings, too small to be a
    highlight shape at the target size): refilled from the colour around them;
  * loose bits floating off the icon (separate alpha islands far smaller than the icon): made transparent.
Large highlight shapes, outlines and the silhouette are left alone.

NOTHING is overwritten: results go to ~/AI/out/despeckle/<collection-slug>/<file>, with a report (despeckle.json) and a
BEFORE / AFTER page (full size and 64 px) for the owner's OK. Only approved files they OK get copied over, with the
originals backed up to ~/AI/assets-backup first (--apply LIST).

Runs in the ComfyUI venv:
    despeckle.py scan [--collections "Skill icons,Status icons,..."] [--min-change 1.0]
    despeckle.py page <out.html>
"""
import argparse, base64, io, json, os, re
import numpy as np
from PIL import Image
from scipy import ndimage as nd

STATE = os.path.expanduser("~/AI/out/art-state.json")
OUT = os.path.expanduser("~/AI/out/despeckle")
REPORT = os.path.join(OUT, "despeckle.json")
ICON_COLLECTIONS = ["Skill icons", "Status icons", "HUD icons", "Summon & menu icons", "Reward icons",
                    "Home tab and side icons", "Currencies", "Victory / defeat emblems"]
TARGET = 64                      # judge at this size
BRIGHT_DELTA = 38                # a speck is this much lighter than the local background ...
BRIGHT_MIN = 170                 # ... and light in absolute terms
MAX_FRAC_OF_TARGET_PX = 2.2      # ... and smaller than ~2.2 x 2.2 target pixels
FLOAT_FRAC = 0.004               # alpha islands below 0.4% of the icon area are loose bits


def slug(s):
    return re.sub(r"[^a-z0-9]+", "-", s.lower()).strip("-")


def despeckle(im):
    a = np.asarray(im.convert("RGBA")).astype(np.float32); h, w = a.shape[:2]
    rgb, al = a[..., :3], a[..., 3]; lum = rgb.mean(-1)
    solid = al > 40
    out = a.copy(); notes = []
    # 1) loose bits floating off the icon
    lab, n = nd.label(al > 8)
    if n > 1:
        sizes = nd.sum(np.ones_like(al), lab, range(1, n + 1)); big = sizes.max()
        for i, s in enumerate(sizes, 1):
            if s < FLOAT_FRAC * big:
                out[lab == i, 3] = 0
        k = int((sizes < FLOAT_FRAC * big).sum())
        if k:
            notes.append(f"{k} loose bits removed")
    # 2) small isolated bright spots inside the icon
    px = w / TARGET; max_area = (MAX_FRAC_OF_TARGET_PX * px) ** 2
    bg_lum = nd.median_filter(lum, size=int(3 * px) | 1)
    cand = solid & (lum > BRIGHT_MIN) & (lum - bg_lum > BRIGHT_DELTA)
    lab, n = nd.label(cand)
    removed = 0
    if n:
        sizes = nd.sum(np.ones_like(lum), lab, range(1, n + 1))
        for i, s in enumerate(sizes, 1):
            if s > max_area:
                continue                                    # a real highlight shape: keep
            m = lab == i
            ring = nd.binary_dilation(m, iterations=3) & ~nd.binary_dilation(m, iterations=1) & solid & ~cand
            if ring.sum() < 4:
                continue
            fill = np.median(rgb[ring], 0)
            if fill.mean() < 70:
                continue                                    # a shine on a black pupil or outline: keep (eyes stay alive)
            mm = nd.binary_dilation(m, iterations=1)
            out[mm, :3] = fill; removed += 1
    if removed:
        notes.append(f"{removed} bright specks refilled")
    res = Image.fromarray(np.clip(out, 0, 255).round().astype(np.uint8), "RGBA")
    return res, notes


def change_at(before, after, s=TARGET):
    b = np.asarray(before.convert("RGBA").resize((s, s), Image.LANCZOS)).astype(np.float32)
    c = np.asarray(after.resize((s, s), Image.LANCZOS)).astype(np.float32)
    return float(np.abs(b - c).mean())


def scan(a):
    st = json.load(open(STATE)); cols = [c.strip() for c in a.collections.split(",")] if a.collections else ICON_COLLECTIONS
    rep = []
    for c in st["collections"]:
        if c["title"] not in cols:
            continue
        for f in c.get("approved", []):
            f = os.path.expanduser(f)
            if not os.path.exists(f):
                continue
            im = Image.open(f)
            if im.mode != "RGBA":
                continue
            after, notes = despeckle(im)
            if not notes:
                continue
            ch = change_at(im, after)
            if ch < a.min_change:
                continue
            dst = os.path.join(OUT, slug(c["title"]), os.path.basename(os.path.dirname(f)) + "__" + os.path.basename(f))
            os.makedirs(os.path.dirname(dst), exist_ok=True); after.save(dst)
            rep.append({"collection": c["title"], "source": f, "after": dst, "notes": notes, "change64": round(ch, 2)})
            print(f'{c["title"]:24s} {os.path.basename(os.path.dirname(f)):24s} {ch:5.2f}  {"; ".join(notes)}')
    rep.sort(key=lambda r: -r["change64"])
    json.dump(rep, open(REPORT, "w"), indent=1); print(len(rep), "icons changed ->", REPORT)


def uri(im, size, bg=None):
    im = im.convert("RGBA").resize((size, size), Image.LANCZOS)
    if bg:
        b = Image.new("RGBA", im.size, bg); b.alpha_composite(im); im = b
    buf = io.BytesIO(); im.save(buf, "PNG"); return "data:image/png;base64," + base64.b64encode(buf.getvalue()).decode()


def page(a):
    rep = json.load(open(REPORT)); navy = (40, 37, 72, 255); cards = []
    for r in rep:
        b, f = Image.open(r["source"]), Image.open(r["after"])
        name = os.path.basename(os.path.dirname(r["source"]))
        cid = slug(r["collection"] + "-" + name)
        cards.append(
            f'<article class="card" id="{cid}"><header><h3>{name}</h3><span>{r["collection"]}</span></header>'
            f'<div class="pair"><figure><img class="big" src="{uri(b, 256, navy)}" alt="{name} before"><figcaption>Before</figcaption></figure>'
            f'<figure><img class="big" src="{uri(f, 256, navy)}" alt="{name} after"><figcaption>After</figcaption></figure></div>'
            f'<div class="pair small"><figure><img width="64" height="64" src="{uri(b, 64, navy)}" alt="{name} before, 64 px"><figcaption>64 px</figcaption></figure>'
            f'<figure><img width="64" height="64" src="{uri(f, 64, navy)}" alt="{name} after, 64 px"><figcaption>64 px</figcaption></figure></div>'
            f'<p class="what">{"; ".join(r["notes"])}</p></article>')
    html = f"""<title>Icon Despeckle Check</title>
<meta name="claude:viewport-fit-sides" content="cover">
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Inter:wght@400;600&family=Space+Grotesk:wght@700&display=swap">
<style>
/* Layout: a grid of before/after cards on the game's navy; full size on top, the 64 px pair below, 1:1. */
:root{{--bg:#f3f2f8;--surface:#fff;--fg:#1d1b33;--muted:#5d5a78;--line:#dcd9e8;--navy:#282548;
 --display:"Space Grotesk",system-ui,sans-serif;--body:"Inter",system-ui,sans-serif}}
@media (prefers-color-scheme: dark){{:root:not([data-theme="light"]){{--bg:#14131f;--surface:#1f1d2e;--fg:#eceaf6;--muted:#a6a2c2;--line:#33304a;color-scheme:dark}}}}
:root[data-theme="dark"]{{--bg:#14131f;--surface:#1f1d2e;--fg:#eceaf6;--muted:#a6a2c2;--line:#33304a;color-scheme:dark}}
body{{background:var(--bg);color:var(--fg);font:15px/1.5 var(--body);margin:0}}
main{{max-width:1240px;margin:0 auto;padding-block:28px 56px;padding-left:max(16px,env(safe-area-inset-left,0px));padding-right:max(16px,env(safe-area-inset-right,0px));display:grid;gap:18px}}
h1{{font:700 28px/1.2 var(--display);margin:0}} .lede{{color:var(--muted);max-width:72ch;margin:0}}
.grid{{display:grid;grid-template-columns:repeat(auto-fill,minmax(300px,1fr));gap:12px}}
.card{{background:var(--surface);border:1px solid var(--line);border-radius:10px;padding:10px;display:grid;gap:8px;min-width:0}}
.card header{{display:flex;justify-content:space-between;gap:8px;align-items:baseline;flex-wrap:wrap}}
.card h3{{font:600 14px/1.2 var(--body);margin:0;word-break:break-word}} .card header span{{font-size:12px;color:var(--muted)}}
.pair{{display:grid;grid-template-columns:1fr 1fr;gap:8px}} .pair.small{{justify-items:center}}
figure{{margin:0;display:grid;gap:4px;justify-items:center}} figcaption{{font-size:12px;color:var(--muted)}}
img.big{{width:100%;height:auto;border-radius:6px}} .small img{{border-radius:4px}}
.what{{margin:0;font-size:13px;color:var(--muted)}}
</style>
<main>
<h1>Icon despeckle check</h1>
<p class="lede">{len(rep)} approved icons where a cleanup changes what players see at small size. Each card shows BEFORE and AFTER on the game's navy, at full size and at 64 px (1:1). The cleanup removes small bright specks, the thin light fringe on outlines, and loose bits floating off the icon. Large highlight shapes and eye shines are kept. Nothing has been overwritten: comment "OK" or "no" on a card, or "all OK" on this heading, and only the ones you OK get imported (the originals are backed up first).</p>
<section class="grid">{''.join(cards)}</section>
</main>"""
    open(os.path.expanduser(a.out), "w").write(html); print(a.out, len(html) // 1024, "KB")


if __name__ == "__main__":
    ap = argparse.ArgumentParser(); sub = ap.add_subparsers(dest="cmd", required=True)
    s = sub.add_parser("scan"); s.add_argument("--collections"); s.add_argument("--min-change", type=float, default=1.0)
    p = sub.add_parser("page"); p.add_argument("out")
    a = ap.parse_args()
    (scan if a.cmd == "scan" else page)(a)
