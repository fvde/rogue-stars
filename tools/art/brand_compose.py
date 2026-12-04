#!/usr/bin/env python3
"""App icon and loading screen with the REAL worm (owner request 2026-11-28 via gameplay): only the backgrounds are generated
(packages brand-icon-bg, brand-loading); the base worm (worm_still, the rig's rest pose) is placed on top, so the worm is exactly the game's worm.

Runs in the ComfyUI venv:
    brand_compose.py icon <icon_bg.png> <out_dir>      -> app_icon_full.png (1024), app_icon_fg.png (432, worm in the central
                                                          66% safe zone, transparent), app_icon_bg.png (432, the background)
    brand_compose.py loading <loading_bg.png> <out.png> -> 1080x2400: backdrop scaled to cover, worm in front of the portal in the
                                                          middle band, lower third left alone (progress bar and tips go there)
"""
import os, sys
import numpy as np
from PIL import Image

WORM = os.path.expanduser("~/Projects/rogue-stars/client/RogueStars/Assets/Art/Resources/Art/Hero/worm_still.png")


def worm(height):
    w = Image.open(WORM).convert("RGBA")
    a = np.asarray(w)[..., 3]; ys, xs = np.nonzero(a > 8)
    w = w.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
    s = height / w.height
    return w.resize((max(1, round(w.width * s)), height), Image.LANCZOS)


def cover(img, W, H, inset=0.02):
    """Scale to cover W x H, centred. inset crops a thin margin first: the generator leaves a light frame line at the
    edges of full-frame images."""
    dx, dy = round(img.width * inset), round(img.height * inset)
    img = img.crop((dx, dy, img.width - dx, img.height - dy))
    s = max(W / img.width, H / img.height)
    img = img.resize((round(img.width * s), round(img.height * s)), Image.LANCZOS)
    x, y = (img.width - W) // 2, (img.height - H) // 2
    return img.crop((x, y, x + W, y + H))


def head(width):
    """Close-up: the worm's head and antennae (top 68% of the sprite), scaled to the given width; the body runs off the
    bottom edge of the icon."""
    w = worm(1000); w = w.crop((0, 0, w.width, int(w.height * 0.68)))
    s = width / w.width
    return w.resize((width, round(w.height * s)), Image.LANCZOS)


def icon(bg_path, out_dir, closeup=False):
    os.makedirs(out_dir, exist_ok=True)
    bg = cover(Image.open(bg_path).convert("RGBA"), 1024, 1024)
    full = bg.copy()
    if closeup:                                               # head fills the icon, cut edge sits on the bottom edge
        hd = head(760)
        face_x = 0.31 * hd.width                              # the face sits left of the sprite's centre (eyes ~x 190 of 512)
        full.alpha_composite(hd, (round(512 - face_x), 1024 - hd.height))
    else:
        wm = worm(700)                                        # worm ~68% of the icon height, centred a touch low
        full.alpha_composite(wm, ((1024 - wm.width) // 2, (1024 - wm.height) // 2 + 30))
    full.convert("RGB").save(os.path.join(out_dir, "app_icon_full.png"))
    fg = Image.new("RGBA", (432, 432), (0, 0, 0, 0)); safe = 432 * 0.66
    ref = worm(1000); diag = (ref.width ** 2 + ref.height ** 2) ** 0.5
    wf = worm(int(1000 * safe / diag))                        # whole bounding box inside the 66% safe CIRCLE (launcher masks)
    fg.alpha_composite(wf, ((432 - wf.width) // 2, (432 - wf.height) // 2))
    fg.save(os.path.join(out_dir, "app_icon_fg.png"))
    cover(Image.open(bg_path).convert("RGBA"), 432, 432).convert("RGB").save(os.path.join(out_dir, "app_icon_bg.png"))
    print("icon ->", out_dir)


def loading(bg_path, out):
    bg = cover(Image.open(bg_path).convert("RGBA"), 1080, 2400)
    wm = worm(560)                                            # worm stands in the middle band, feet above the lower third
    bg.alpha_composite(wm, ((1080 - wm.width) // 2, 1560 - wm.height))
    bg.convert("RGB").save(out); print("loading ->", out)


def logo_peek(logo_path, out, mode="top"):
    """Owner 2026-11-28: the worm as part of the logo. The real worm sprite sits BEHIND the wordmark so only part of it
    shows: mode 'top' = head and antennae peeking over the top line near its right end; 'side' = the worm leaning out
    from behind the right edge. The result is trimmed and scaled to the logo spec (long side 900, transparent)."""
    lg = Image.open(logo_path).convert("RGBA"); a = np.asarray(lg)[..., 3]; ys, xs = np.nonzero(a > 8)
    lg = lg.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)); W, H = lg.size
    pad = int(H * 0.9); can = Image.new("RGBA", (W + pad * 2, H + pad * 2), (0, 0, 0, 0))
    if mode == "top":
        hd = head(int(W * 0.30))                              # head + antennae, ~30 % of the logo width
        cx = int(W * 0.70)                                    # the face column, over the right part of the top line
        col = a[ys.min():ys.max() + 1, xs.min():xs.max() + 1][:, max(cx - 30, 0):cx + 30] > 128
        letters_top = int(np.argmax(col.any(1)))              # where the lettering actually starts under the face
        x = pad + cx - int(0.31 * hd.width); y = pad + letters_top - int(hd.height * 0.80)
        can.alpha_composite(hd, (x, y))                       # eyes and cheeks clear the letters, the rest hides behind
    else:
        from PIL import ImageOps
        wm = ImageOps.mirror(worm(int(H * 1.05)))             # mirrored: the face sits on the outside, looking out
        x = pad + W - int(wm.width * 0.45); y = pad + H - wm.height
        can.alpha_composite(wm, (x, y))                       # body behind the right end, face and antennae outside it
    can.alpha_composite(lg, (pad, pad))
    a = np.asarray(can)[..., 3]; ys, xs = np.nonzero(a > 0)
    can = can.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
    s = 900 / max(can.size)                                   # logo spec: the art's long side is 900, then a 4 px margin
    can = can.resize((round(can.width * s), round(can.height * s)), Image.LANCZOS)
    o = Image.new("RGBA", (can.width + 8, can.height + 8), (0, 0, 0, 0)); o.alpha_composite(can, (4, 4))
    o.save(out); print("logo ->", out)


def sprite(path, height, flip=False):
    from PIL import ImageOps
    im = Image.open(os.path.expanduser(path)).convert("RGBA"); a = np.asarray(im)[..., 3]; ys, xs = np.nonzero(a > 8)
    im = im.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)); s = height / im.height
    im = im.resize((round(im.width * s), height), Image.LANCZOS)
    return ImageOps.mirror(im) if flip else im


def glow(size, color, alpha):
    """Soft radial light, used behind the hero and to rim the boss into the scene."""
    w, h = size; yy, xx = np.mgrid[0:h, 0:w]
    d = np.sqrt(((xx - w / 2) / (w / 2)) ** 2 + ((yy - h / 2) / (h / 2)) ** 2)
    a = np.clip(1 - d, 0, 1) ** 2 * alpha
    out = np.zeros((h, w, 4), np.uint8); out[..., :3] = color; out[..., 3] = (a * 255).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def battle(bg_path, out, boss, allies):
    """Owner 2026-11-28: loading screens = an epic space battle with the main characters. Generated battle backdrop,
    then the REAL sprites: a boss looming behind (slightly darkened, rim-lit), the worm front and centre with a hero glow,
    allies on both sides. 1080x2400; characters stay in the middle band (y 760-1620), the lower third stays clear."""
    from PIL import ImageEnhance
    W, H = 1080, 2400
    can = cover(Image.open(bg_path).convert("RGBA"), W, H)
    b = sprite(boss, 860)
    b = ImageEnhance.Brightness(b).enhance(0.82)
    can.alpha_composite(glow((b.width + 260, b.height + 260), (255, 120, 60), 0.35), ((W - b.width) // 2 - 130, 700 - 130))
    can.alpha_composite(b, ((W - b.width) // 2, 700))
    pos = [(250, 1560, 360, False), (840, 1560, 360, True), (860, 1080, 300, True)]   # (centre x, feet y, height, mirror)
    for (cx, fy, h, fl), path in zip(pos, allies):
        a = sprite(path, h, fl); can.alpha_composite(a, (cx - a.width // 2, fy - a.height))
    wm = worm(560)
    can.alpha_composite(glow((wm.width + 360, wm.height + 300), (255, 230, 160), 0.55), ((W - wm.width) // 2 - 180, 1620 - wm.height - 150))
    can.alpha_composite(wm, ((W - wm.width) // 2, 1620 - wm.height))
    can.convert("RGB").save(out); print("battle ->", out)


if __name__ == "__main__":
    if len(sys.argv) >= 5 and sys.argv[1] == "battle":
        battle(sys.argv[2], sys.argv[3], sys.argv[4], sys.argv[5:]); sys.exit()
    if len(sys.argv) == 5 and sys.argv[1] == "logo":
        logo_peek(sys.argv[2], sys.argv[3], sys.argv[4]); sys.exit()
    args = [x for x in sys.argv[1:] if x != "--closeup"]
    if len(args) != 3 or args[0] not in ("icon", "loading"):
        sys.exit(__doc__)
    if args[0] == "icon":
        icon(args[1], args[2], closeup="--closeup" in sys.argv)
    else:
        loading(args[1], args[2])
