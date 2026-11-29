"""Measures the segments of kit v3 frames for KitSegmentedFrame (docs/design/ui-kit-v3.md "Segmented frames").

A frame is cut into a grid: per axis a list of segments, each either fixed (corners, centred ornaments, side ornaments: drawn
at one uniform scale, so they keep their pixel aspect) or stretchable (the plain connector strips between them). Measured on
the IMPORTED files (Assets/Art/Resources/Art/Ui/Kit3/<id>.png, i.e. the owner's remasters where they exist):

1. the face insets (where content sits clear of the frame): left / right from the middle rows, top / bottom from the columns
   at 20-30 % (profiles compared to the face centre);
2. connectors: maximal runs of columns (x) / rows (y) in which no frame pixel (everything outside the face insets) changes by
   more than TOL_STEP from one to the next (3x3 blurred): a stretched column is stretched in every row, so an edge, an
   ornament or a sparkle on the frame breaks the run; the face is a smooth fill and may stretch (a run shrinks by a 3 px safety margin; runs under MIN_RUN of the axis stay fixed).

Lengths are px of the measured file (the C# table scales them with the file's actual size, so a high-res remaster drops in).
The table per frame: the y segments (top first) and, per y segment, its own x segments (a top band with a centred ornament
has connectors left and right of it, the face band only its side walls). Usage: segments.py [--sheet] ; writes out/segments.json + out/segments.cs.txt (and, with --sheet, the stretch test sheet
to $KIT3_SHEET or out/stretch_segments.png: every frame at three aspect ratios, segment cuts marked on the source).
"""
import json, os, sys
import numpy as np
from PIL import Image, ImageDraw

here = os.path.dirname(os.path.abspath(__file__))
OUT = os.environ.get('KIT3_OUT', os.path.join(here, 'out'))
os.makedirs(OUT, exist_ok=True)
ART = os.path.normpath(os.path.join(here, '..', '..', '..', 'client', 'RogueStars', 'Assets', 'Art', 'Resources', 'Art', 'Ui', 'Kit3'))

FRAMES = ['05_panels/frame_gold', '05_panels/frame_portal', '05_panels/frame_blue', '05_panels/frame_plain', '05_panels/frame_octagonal',
          '05_panels/modal_standard', '05_panels/modal_premium', '05_panels/modal_warning', '05_panels/modal_reward'] + \
         ['02_shop/product_frame_' + c for c in ['gray', 'green', 'blue', 'purple', 'gold']]

TOL_BAND = 14.0   # face insets: mean abs (premultiplied RGBA, 0..255) a profile may differ from the face centre one
TOL_RUN = 10.0    # a connector's frame pixels may drift this far (mean) from its first profile (a bevel's gradient may not stretch)
TOL_STEP = 30.0   # a connector step: the largest per-pixel change (3x3 blurred, premultiplied) between neighbouring columns / rows
FACE_GUARD = 12   # px of the face next to the insets still checked (glows along the inner edge)
MIN_RUN = 0.03    # shortest connector (share of the axis)
MARGIN = 3

# measured runs that cut through art and are dropped (id -> axis -> list of (start, end) px of the measured file);
# none so far: every frame's connectors come out of the measurement as is
DROP = {}


def load(pid):
    im = np.array(Image.open(os.path.join(ART, pid + '.png')).convert('RGBA')).astype(np.float32)
    im[:, :, :3] *= im[:, :, 3:4] / 255.0
    return im


def band(profs, tol):
    """Grow from the centre profile while the profiles stay within tol: returns (start, end) of the face band."""
    n = profs.shape[0]
    c = n // 2
    ref = profs[c]
    a = c
    while a > 0 and np.abs(profs[a - 1] - ref).mean() < tol:
        a -= 1
    b = c
    while b < n - 1 and np.abs(profs[b + 1] - ref).mean() < tol:
        b += 1
    return a, b


def steps(profs, frame):
    """The largest change of any frame pixel (`frame`: True outside the face) from each profile to the next, and the
    profiles themselves masked to the frame (for the drift check)."""
    d = np.abs(profs[1:] - profs[:-1]).max(axis=2) * (frame[1:] | frame[:-1])
    return d.max(axis=1), profs * frame[:, :, None]


def drift(masked, a, b):
    """Mean change of the frame pixels from profile a to b (relative to the pixels that are frame in either)."""
    d = np.abs(masked[b] - masked[a]).max(axis=1)
    k = (np.abs(masked[a]).sum(axis=1) + np.abs(masked[b]).sum(axis=1)) > 0
    return d[k].mean() if k.any() else 0.0


def runs(st, n):
    """Maximal runs of profiles changing by less than TOL_STEP from one to the next (an edge, a shape or a sparkle on the
    frame crossing the run breaks it; a flat strip or a smooth gradient does not; the face inside the insets may stretch).
    A run also ends where its frame pixels drift more than TOL_RUN (mean) from its first profile: a bevel's smooth gradient
    keeps its width. A band without any run gets one forced connector each side of its centre: the calmest window."""
    step, masked = st
    raw = []  # [start, end] inclusive; a drift split starts the next run right away
    x = 0
    while x < n:
        s = x
        while x + 1 < n and step[x] < TOL_STEP and drift(masked, s, x + 1) < TOL_RUN:
            x += 1
        raw.append([s, x])
        x += 1
    long_ = [r for r in raw if r[1] - r[0] + 1 >= MIN_RUN * n]
    merged = []
    for r in long_:
        if merged and merged[-1][1] + 1 == r[0]:
            merged[-1][1] = r[1]
        else:
            merged.append(list(r))
    out = [(a + MARGIN, b - MARGIN + 1) for a, b in merged if b - a > 2 * MARGIN]
    if out:
        return out, False
    k = max(8, int(MIN_RUN * n))
    win = np.array([step[i:i + k].max() for i in range(n - k)])
    best = []
    for lo, hi in ((int(n * 0.1), n // 2 - k), (n // 2, int(n * 0.9) - k)):
        i = lo + int(np.argmin(win[lo:hi]))
        best.append((i, i + k))
    return best, True


def clear(rs, profs):
    """Drops runs over empty margin (no pixel above alpha 64): stretching the transparent edge would push the frame inward."""
    return [(a, b) for a, b in rs if profs[a:b, :, 3].max() >= 64]


def symmetric(rs, n):
    """The runs that also have a mirror run (intersected with it): a centred ornament stays centred however wide the frame
    gets. When nothing pairs up (the art is a little off-symmetric, e.g. modal_premium's halo), the runs get their mirror
    added instead."""
    out = []
    for a, b in rs:
        for c, d in rs:
            lo, hi = max(a, n - d), min(b, n - c)
            if hi - lo >= max(8, MIN_RUN * n * 0.5):
                out.append((lo, hi))
    out = sorted(set(out)) or sorted(set(rs) | {(n - b, n - a) for a, b in rs})
    merged = []
    for a, b in out:
        if merged and a <= merged[-1][1]:
            merged[-1] = (merged[-1][0], max(merged[-1][1], b))
        else:
            merged.append((a, b))
    return merged


def segments(n, stretch):
    """Segment list [(length, stretch)] covering 0..n from the stretch runs."""
    seg, x = [], 0
    for a, b in stretch:
        if a > x:
            seg.append((a - x, False))
        seg.append((b - a, True))
        x = b
    if x < n:
        seg.append((n - x, False))
    return seg


def blur(im):
    """3x3 box blur (the art's texture noise is not a feature)."""
    p = np.pad(im, ((1, 1), (1, 1), (0, 0)), mode='edge')
    return sum(p[dy:dy + im.shape[0], dx:dx + im.shape[1]] for dy in range(3) for dx in range(3)) / 9.0


def measure(pid):
    im = load(pid)
    h, w = im.shape[:2]
    # face insets (where content may sit inside the frame): left / right from the middle rows, top / bottom from the columns
    # at 20-30 % (clear of a centred ornament)
    l0, r0 = band(im[int(h * 0.35):int(h * 0.65)].transpose(1, 0, 2), TOL_BAND)
    t0, b0 = band(im[:, int(w * 0.2):int(w * 0.3)], TOL_BAND)
    L, R, T, B = l0, w - 1 - r0, t0, h - 1 - b0
    # connectors: a column is stretched over the whole height (every cell of a stretched column is stretched), a row over
    # the whole width; only the frame (outside the face insets) must stay put, the face is a smooth fill
    bl = blur(im)
    frame = np.ones((h, w), bool)
    g = FACE_GUARD
    frame[T + g:h - B - g, L + g:w - R - g] = False
    # rows: one y segmentation over the whole width; columns: an x segmentation per y segment (the top band's ornament and
    # the bottom band's plate have their own connectors), measured over that segment's rows
    ys, forced_y = runs(steps(bl, frame), h)
    ys = clear(ys, im)
    yseg = segments(h, ys)
    xsegs, forced = [], []
    y0 = 0
    for ln, _ in yseg:
        xs, f = runs(steps(bl[y0:y0 + ln].transpose(1, 0, 2), frame[y0:y0 + ln].T), w)
        xs = symmetric(clear(xs, im[y0:y0 + ln].transpose(1, 0, 2)), w)
        xsegs.append([(int(a), bool(st)) for a, st in segments(w, xs)])
        if f:
            forced.append(y0)
        y0 += ln
    if forced_y or forced:
        print('  forced connectors:', pid, 'y' if forced_y else '', 'x in bands at', forced)
    return dict(id=pid, size=[w, h], face=[int(L), int(B), int(R), int(T)], y=[(int(a), bool(st)) for a, st in yseg], x=xsegs)


def spec(seg):
    return ','.join(('s%d' if s else '%d') % a for a, s in seg)


def layout(seg, size, m):
    """Mirror of KitSegmentedFrame.Layout: fixed segments at px / m, the rest shared by the stretch ones by their length."""
    fixed = sum(a for a, s in seg if not s) / m
    st = sum(a for a, s in seg if s)
    free = max(0.0, size - fixed)
    out, x = [], 0.0
    for a, s in seg:
        d = (free * a / st) if s else (a / m if st > 0 else a * size / sum(b for b, _ in seg))
        out.append((x, x + d))
        x += d
    return out


def render(p, rw, rh, im=None):
    """Draws frame p segmented into an rw x rh image at the uniform scale (KitSegmentedFrame: native m, raised until the fixed parts fit)."""
    src = im or Image.open(os.path.join(ART, p['id'] + '.png')).convert('RGBA')
    w, h = p['size']
    fx = max(sum(a for a, s in xs if not s) for xs in p['x'])
    fy = sum(a for a, s in p['y'] if not s)
    m = max(w / float(rw) * 0.75, fx / float(rw), fy / float(rh))
    out = Image.new('RGBA', (rw, rh))
    sy = np.cumsum([0] + [a for a, _ in p['y']])
    dy = layout(p['y'], rh, m)
    for j, xs in enumerate(p['x']):
        sx = np.cumsum([0] + [a for a, _ in xs])
        dx = layout(xs, rw, m)
        for i in range(len(xs)):
            x0, x1 = int(round(dx[i][0])), int(round(dx[i][1]))
            y0, y1 = int(round(dy[j][0])), int(round(dy[j][1]))
            if x1 <= x0 or y1 <= y0:
                continue
            out.alpha_composite(src.crop((int(sx[i]), int(sy[j]), int(sx[i + 1]), int(sy[j + 1]))).resize((x1 - x0, y1 - y0), Image.LANCZOS), (x0, y0))
    return out


def sheet(table, path):
    """Each frame: the source with its cuts (stretch strips tinted), then 2:1, 4:1 and 1:1.6 renders."""
    cases = [(560, 280), (840, 210), (260, 416)]
    pad, label = 14, 22
    rows = []
    for p in table:
        src = Image.open(os.path.join(ART, p['id'] + '.png')).convert('RGBA')
        k = 280.0 / src.height
        prev = src.resize((int(src.width * k), 280), Image.LANCZOS)
        ov = Image.new('RGBA', prev.size)
        d = ImageDraw.Draw(ov)
        y = 0
        for (a, s), xs in zip(p['y'], p['x']):
            if s:
                d.rectangle([0, y * k, prev.width, (y + a) * k], fill=(255, 0, 200, 60))
            x = 0
            for b, t in xs:
                if t:
                    d.rectangle([x * k, y * k, (x + b) * k, (y + a) * k], fill=(0, 255, 120, 70))
                x += b
            y += a
        prev.alpha_composite(ov)
        tiles = [prev] + [render(p, w, h, src) for w, h in cases]
        rw = sum(t.width for t in tiles) + pad * (len(tiles) + 1)
        rh = max(t.height for t in tiles) + pad * 2 + label
        row = Image.new('RGBA', (rw, rh), (24, 26, 34, 255))
        ImageDraw.Draw(row).text((pad, 4), p['id'] + '   y ' + spec(p['y']), fill=(230, 230, 230, 255))
        x = pad
        for t in tiles:
            row.alpha_composite(t, (x, pad + label))
            x += t.width + pad
        rows.append(row)
    W = max(r.width for r in rows)
    out = Image.new('RGBA', (W, sum(r.height for r in rows)), (24, 26, 34, 255))
    y = 0
    for r in rows:
        out.alpha_composite(r, (0, y))
        y += r.height
    out.convert('RGB').save(path)
    print('sheet', path)


if __name__ == '__main__':
    table = [measure(pid) for pid in FRAMES]
    json.dump(table, open(os.path.join(OUT, 'segments.json'), 'w'), indent=1)
    lines = []
    for p in table:
        l, b, r, t = p['face']
        lines.append('            S("%s", %d, %d, %d, %d, %d, %d, "%s",\n                "%s"),' % (p['id'], p['size'][0], p['size'][1], l, b, r, t, spec(p['y']),
                                                                         ' | '.join(spec(xs) for xs in p['x'])))
        print(lines[-1].strip())
    open(os.path.join(OUT, 'segments.cs.txt'), 'w').write('\n'.join(lines) + '\n')
    if '--sheet' in sys.argv:
        sheet(table, os.environ.get('KIT3_SHEET', os.path.join(OUT, 'stretch_segments.png')))
