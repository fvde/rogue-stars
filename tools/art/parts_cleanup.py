#!/usr/bin/env python3
"""Parts v2 item icons (the owner's AI sheet crops, ~/AI/assets-incoming/parts-ai/parts/<id>.png): review sheets for the
import cleanup. The same rule as the importer's PartsImportRules.FragmentMask (client/RogueStars/Assets/Editor): a detached
piece is a neighbour-cell leftover when it is < 40 % of the main body, >= 10 px from it, and cut by the content box's edge
(>= 5 opaque pixels in the 2 px edge band) or a crumb (< 0.5 % of the body) in that band.

Writes into <out>:
  cleanup_before_after.png  every file the cleanup changes, original vs cleaned (removed bits boxed red), dark background
  clipped.md / clipped.png  items whose main body is cut flat by the source cell (>= 24 opaque px on a cell edge): regen list
Never writes to the source folder.

Runs in the ComfyUI venv:  arch -arm64 ~/AI/ComfyUI/.venv/bin/python tools/art/parts_cleanup.py <out dir>
"""
import glob, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as nd

SRC = os.environ.get('ROGUESTARS_PARTS_AI', os.path.expanduser('~/AI/assets-incoming/parts-ai')) + '/parts'
BAND, MIN_DIST, MAX_SHARE, MIN_CUT, CRUMB, CLIP_RUN = 2, 10, 0.4, 5, 0.005, 24
BG = (18, 20, 30)
TILE_BG = (32, 36, 52, 255)


def font(size):
    try:
        return ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial.ttf', size)
    except OSError:
        return None


def analyse(a):
    """(main mask, components to drop, content box) of an alpha channel."""
    m = a > 8
    lab, n = nd.label(m, structure=np.ones((3, 3)))
    sizes = nd.sum(m, lab, range(1, n + 1))
    main = int(np.argmax(sizes)) + 1
    ys, xs = np.nonzero(m)
    box = (xs.min(), ys.min(), xs.max(), ys.max())
    drop = []
    if n > 1:
        x0, y0, x1, y1 = box
        yy, xx = np.mgrid[0:a.shape[0], 0:a.shape[1]]
        band = (xx < x0 + BAND) | (xx > x1 - BAND) | (yy < y0 + BAND) | (yy > y1 - BAND)
        dt = nd.distance_transform_edt(lab != main)
        for k in range(1, n + 1):
            mk = lab == k
            s = sizes[k - 1]
            if k == main or s >= MAX_SHARE * sizes[main - 1] or dt[mk].min() < MIN_DIST:
                continue
            cut = int((mk & band & (a >= 200)).sum())
            if cut >= MIN_CUT or ((mk & band).any() and s < CRUMB * sizes[main - 1]):
                drop.append(mk)
    return lab == main, drop, box


def clip_edges(a, main, box):
    """Cell edges the main body is cut flat by: {edge: opaque px on that edge line}."""
    x0, y0, x1, y1 = box
    op = main & (a >= 200)
    r = {'left': int(op[:, x0].sum()), 'right': int(op[:, x1].sum()), 'top': int(op[y0, :].sum()), 'bottom': int(op[y1, :].sum())}
    return {k: v for k, v in r.items() if v >= CLIP_RUN}


def on_bg(im, s):
    bg = Image.new('RGBA', im.size, TILE_BG)
    bg.alpha_composite(im)
    return bg.convert('RGB').resize((s, s), Image.LANCZOS)


def main():
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    changed, clipped = [], []
    for f in sorted(glob.glob(SRC + '/*.png')):
        pid = os.path.basename(f)[:-4]
        im = Image.open(f).convert('RGBA')
        a = np.array(im)[:, :, 3]
        mainmask, drop, box = analyse(a)
        c = np.array(im)
        removed = np.zeros(a.shape, bool)
        for mk in drop:
            c[mk] = 0
            removed |= mk
        cleaned = Image.fromarray(c)
        if drop:
            changed.append((pid, im, cleaned, removed))
        e = clip_edges(a, mainmask, box)
        if e:
            clipped.append((pid, cleaned, box, e))

    # before / after
    S, C, G, L = 200, 4, 14, 24
    cw = 2 * S + 6 + G
    rows = (len(changed) + C - 1) // C
    sheet = Image.new('RGB', (C * cw + G, 44 + rows * (S + L + G) + G), BG)
    d = ImageDraw.Draw(sheet)
    d.text((G, 12), 'Parts icons, import cleanup (neighbour-cell bits removed): BEFORE (removed bits boxed red) | AFTER  -  %d of 150 files changed' % len(changed), fill=(255, 255, 255), font=font(18))
    k = S / 512
    for i, (pid, before, after, removed) in enumerate(changed):
        x, y = G + (i % C) * cw, 44 + (i // C) * (S + L + G)
        b = on_bg(before, S)
        bd = ImageDraw.Draw(b)
        lab, _ = nd.label(removed, structure=np.ones((3, 3)))
        for sl in nd.find_objects(lab):
            bd.rectangle([sl[1].start * k - 3, sl[0].start * k - 3, sl[1].stop * k + 3, sl[0].stop * k + 3], outline=(255, 60, 60), width=2)
        sheet.paste(b, (x, y))
        sheet.paste(on_bg(after, S), (x + S + 6, y))
        d.text((x, y + S + 4), pid + '   before | after', fill=(230, 230, 240), font=font(14))
    sheet.save(os.path.join(out, 'cleanup_before_after.png'))

    # clipped
    S, C = 180, 6
    rows = (len(clipped) + C - 1) // C
    sheet = Image.new('RGB', (C * (S + G) + G, 44 + rows * (S + L + 14 + G) + G), BG)
    d = ImageDraw.Draw(sheet)
    d.text((G, 12), 'Parts icons cut flat by the source sheet cell (red = the cut edge)  -  %d items, regen candidates' % len(clipped), fill=(255, 255, 255), font=font(18))
    k = S / 512
    for i, (pid, im, box, e) in enumerate(clipped):
        x, y = G + (i % C) * (S + G), 44 + (i // C) * (S + L + 14 + G)
        t = on_bg(im, S)
        td = ImageDraw.Draw(t)
        x0, y0, x1, y1 = [v * k for v in box]
        for edge in e:
            line = {'left': [x0, y0, x0, y1], 'right': [x1, y0, x1, y1], 'top': [x0, y0, x1, y0], 'bottom': [x0, y1, x1, y1]}[edge]
            td.line(line, fill=(255, 60, 60), width=3)
        sheet.paste(t, (x, y))
        d.text((x, y + S + 3), pid, fill=(230, 230, 240), font=font(14))
        d.text((x, y + S + 20), ', '.join('%s %d px' % kv for kv in e.items()), fill=(255, 150, 150), font=font(12))
    sheet.save(os.path.join(out, 'clipped.png'))

    with open(os.path.join(out, 'clipped.md'), 'w') as fh:
        fh.write('# Parts icons clipped by the source sheet cell\n\n')
        fh.write('%d of 150 icons have their main body cut flat where the source sheet cell ended (an opaque run of >= %d px on a cell edge, '
                 'measured on the 512 px file). Import cannot restore the missing art: these need a regen. Sheet: `clipped.png` '
                 '(red line = the cut edge). The px value is the length of the straight cut (the canvas fits the art into 454 px).\n\n' % (len(clipped), CLIP_RUN))
        fh.write('| id | cut edge(s) |\n|---|---|\n')
        for pid, _, _, e in clipped:
            fh.write('| `%s` | %s |\n' % (pid, ', '.join('%s (%d px)' % kv for kv in e.items())))
    print('changed %d, clipped %d' % (len(changed), len(clipped)))
    for pid, *_ in changed:
        print('changed', pid)


if __name__ == '__main__':
    main()
