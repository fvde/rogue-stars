"""Stretch test of kit v3 9-slice pieces at their real UI sizes (board px), mirroring Kit3Fit's multiplier rule.
Writes ../stretch.png."""
import json, os, sys
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import borders as B
OUT = os.environ.get('KIT3_OUT', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out'))
os.makedirs(OUT, exist_ok=True)

here = os.path.dirname(os.path.abspath(__file__))
P = {p['id']: p for p in json.load(open(os.path.join(OUT, 'pieces.json')))['pieces']}
INV = {'01_banners': '01', '02_shop': '02', '03_icons': '03', '04_rewards': '04', '05_panels': '05', '06_controls': '06'}


def img(pid):
    pk, name = pid.split('/')
    return Image.fromarray(B.load(INV[pk], name, P[pid]['isolate']).astype(np.uint8), 'RGBA')


def mult(p, sw, sh, w, h):
    l, b, r, t = p['border']
    if p['mode'] == 'FitHeight':
        return max(sh / h, (l + r) / w if l + r else 0)
    if p['mode'] == 'FitWidth':
        return max(sw / w, (t + b) / h if t + b else 0)
    return max(p['scale'], (l + r) / w, (t + b) / h)


def slice9(pid, w, h):
    p = P[pid]
    im = img(pid)
    sw, sh = im.size
    l, b, r, t = p['border']
    m = mult(p, sw, sh, w, h)
    L, R, T, Bo = [int(round(v / m)) for v in (l, r, t, b)]
    out = Image.new('RGBA', (w, h))
    xs = [(0, l, 0, L), (l, sw - r, L, w - R), (sw - r, sw, w - R, w)]
    ys = [(0, t, 0, T), (t, sh - b, T, h - Bo), (sh - b, sh, h - Bo, h)]
    for sx0, sx1, dx0, dx1 in xs:
        for sy0, sy1, dy0, dy1 in ys:
            if sx1 <= sx0 or sy1 <= sy0 or dx1 <= dx0 or dy1 <= dy0:
                continue
            out.alpha_composite(im.crop((sx0, sy0, sx1, sy1)).resize((dx1 - dx0, dy1 - dy0), Image.BILINEAR), (dx0, dy0))
    return out


CASES = [
    ('05_panels/frame_plain', 1000, 600), ('05_panels/frame_plain', 1240, 320), ('05_panels/modal_standard', 940, 700),
    ('05_panels/panel_hologram', 1000, 96), ('05_panels/panel_hologram', 181, 900), ('05_panels/panel_hologram', 952, 171),
    ('05_panels/frame_blue', 1000, 164), ('05_panels/frame_blue', 210, 69), ('05_panels/frame_blue', 140, 44), ('05_panels/frame_blue', 600, 90),
    ('05_panels/frame_octagonal', 236, 260), ('05_panels/frame_octagonal', 210, 217), ('05_panels/slot_purple', 240, 249),
    ('05_panels/slot_purple', 236, 260), ('06_controls/button_rect_gold_normal', 420, 100), ('06_controls/button_rect_gold_pressed', 420, 100),
    ('06_controls/button_rect_blue_normal', 200, 90), ('06_controls/button_rect_red_normal', 300, 100), ('06_controls/button_rect_gray_disabled', 300, 100),
    ('06_controls/button_rect_gold_normal', 533, 208), ('06_controls/button_rect_blue_selected', 330, 104), ('06_controls/button_rect_gray_normal', 330, 104),
    ('02_shop/product_frame_blue', 160, 160), ('02_shop/product_frame_gold', 160, 160), ('05_panels/frame_hexagon', 112, 112),
    ('06_controls/dropdown_closed', 500, 80), ('05_panels/modal_premium', 940, 800),
]
pad = 16
rows = []
x = y = pad
rowh = 0
W = 2600
pos = []
for pid, w, h in CASES:
    if x + w + pad > W:
        x = pad; y += rowh + 40; rowh = 0
    pos.append((pid, w, h, x, y)); x += w + pad; rowh = max(rowh, h)
H = y + rowh + 40
sheet = Image.new('RGBA', (W, H), (60, 66, 90, 255))
d = ImageDraw.Draw(sheet)
for pid, w, h, x, y in pos:
    sheet.alpha_composite(slice9(pid, w, h), (x, y))
    d.text((x, y + h + 4), '%s %dx%d' % (pid.split('/')[1], w, h), fill=(255, 255, 255))
sheet.convert('RGB').save(os.path.join(OUT, 'stretch.png'))
