"""Mount seats (owner 2026-12-03): find each mount's seat cushion and cut its front layer.

For every mount PNG: the seat cushion is the largest saturated red-orange (Rift Racer: blue) region in the upper part of the
art; its lowest pixel per column is the front edge where the cockpit rim covers the seat. The front layer is every mount
pixel below that edge (the hull in front of a worm sitting in the seat): drawn over the worm, it cuts the worm off exactly
at the rim. Writes <id>.png and <id>_front.png (both trimmed to the art's box) and mount_seats.json (seat box, the edge's height at the seat's middle, in art pixels from
the top), and a contact sheet with the detections for review.

uv run -q --with pillow python -I tools/art/mount_seats.py <in dir> <out dir>
"""
import colorsys, json, os, sys
from collections import deque
from PIL import Image, ImageDraw

BLUE_SEATS = {"mount_rift_racer"}
# mounts with a bigger red part than the seat (the Aegis Walker's shield): the seat is the topmost large red region
TOPMOST = {"mount_aegis_walker"}


def seat_mask(im, blue):
    w, h = im.size
    px = im.load()
    m = bytearray(w * h)
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a < 200:
                continue
            hh, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            deg = hh * 360
            if blue:
                ok = 205 <= deg <= 240 and s > 0.45 and 0.25 < v < 0.75
            else:
                ok = (deg <= 22 or deg >= 345) and s > 0.45 and v > 0.5
            if ok:
                m[y * w + x] = 1
    return m


def components(m, w, h):
    seen = bytearray(w * h)
    out = []
    for i in range(w * h):
        if not m[i] or seen[i]:
            continue
        q = deque([i]); seen[i] = 1; pts = []
        while q:
            j = q.popleft(); pts.append(j)
            x, y = j % w, j // w
            for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if 0 <= nx < w and 0 <= ny < h:
                    k = ny * w + nx
                    if m[k] and not seen[k]:
                        seen[k] = 1; q.append(k)
        out.append(pts)
    return out


def main(src, dst):
    os.makedirs(dst, exist_ok=True)
    meta = {}
    sheet_cells = []
    for f in sorted(os.listdir(src)):
        if not f.endswith(".png") or f.endswith("_front.png"):
            continue
        mid = f[:-4]
        im = Image.open(os.path.join(src, f)).convert("RGBA")
        w, h = im.size
        small = im.resize((w // 4, h // 4), Image.NEAREST)  # detection on a quarter-size copy
        sw, sh = small.size
        m = seat_mask(small, mid in BLUE_SEATS)
        comps = components(m, sw, sh)
        alpha_bb = im.getchannel("A").getbbox()
        top_limit = (alpha_bb[1] + (alpha_bb[3] - alpha_bb[1]) * 0.7) / 4

        # the seat: the biggest region whose middle lies in the upper 70% of the art
        def score(c):
            ys = [j // sw for j in c]
            return len(c) if sum(ys) / len(ys) < top_limit else 0
        best = max(comps, key=score)
        if mid in TOPMOST:
            big = [c for c in comps if len(c) >= 0.3 * len(best)]
            best = min(big, key=lambda c: sum(j // sw for j in c) / len(c))
        xs = [j % sw for j in best]; ys = [j // sw for j in best]
        x0, x1, y0, y1 = min(xs) * 4, (max(xs) + 1) * 4, min(ys) * 4, (max(ys) + 1) * 4
        # the front edge: the cushion's lowest pixel per column (full-size), smoothed
        low = {}
        for j in best:
            x, y = j % sw, j // sw
            low[x] = max(low.get(x, -1), y)
        edge = []
        for x in range(w):
            sx = min(max(x // 4, min(low)), max(low))
            near = min(low, key=lambda k: abs(k - sx))
            edge.append(low[near] * 4 + 4)
        # smooth the edge (a 9-column running mean of the quarter samples)
        sm = [sum(edge[max(0, x - 18):x + 19]) / len(edge[max(0, x - 18):x + 19]) for x in range(w)]
        front = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        fp, ip = front.load(), im.load()
        for x in range(w):
            cut = int(round(sm[x]))
            for y in range(max(0, cut), h):
                fp[x, y] = ip[x, y]
        # both trimmed to the art's own box (the game shows them at the same rect): the metadata in that frame
        bx0, by0, bx1, by1 = alpha_bb
        im.crop(alpha_bb).save(os.path.join(dst, mid + ".png"))
        front.crop(alpha_bb).save(os.path.join(dst, mid + "_front.png"))
        mx = (x0 + x1) // 2
        meta[mid] = dict(w=bx1 - bx0, h=by1 - by0, seat=[x0 - bx0, y0 - by0, x1 - bx0, y1 - by0], seatMidX=mx - bx0,
                         rimY=round(sm[mx] - by0, 1))
        # review: the seat box and the edge on the art
        rv = im.copy(); d = ImageDraw.Draw(rv)
        d.rectangle([x0, y0, x1, y1], outline=(0, 255, 0, 255), width=5)
        d.line([(x, sm[x]) for x in range(0, w, 4)], fill=(255, 0, 255, 255), width=5)
        sheet_cells.append((mid, rv))
    json.dump({"mounts": [dict(id=k, **v) for k, v in meta.items()]}, open(os.path.join(dst, "mount_seats.json"), "w"), indent=1)
    cell = 420
    sheet = Image.new("RGBA", (3 * cell, ((len(sheet_cells) + 2) // 3) * (cell + 24)), (200, 205, 215, 255))
    d = ImageDraw.Draw(sheet)
    for i, (mid, rv) in enumerate(sheet_cells):
        rv.thumbnail((cell - 10, cell - 10))
        x, y = (i % 3) * cell, (i // 3) * (cell + 24)
        sheet.alpha_composite(rv, (x + 5, y + 5)); d.text((x + 8, y + cell + 2), mid, fill=(0, 0, 0, 255))
    sheet.convert("RGB").save(os.path.join(dst, "seats_review.png"))
    print(json.dumps(meta, indent=1))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
