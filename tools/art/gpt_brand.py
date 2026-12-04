#!/usr/bin/env python3
"""Title and logo package for an external generator (owner 2026-11-30: ChatGPT). Builds one ZIP:

    Instructions.md                  (tools/art/gpt_brand_instructions.md)
    manifest.json                    deliverables with exact specs, the owner's feedback so far, the game's essence
    references/style/                owner-approved target quality: base worm, hero skins, loading screen, battle key art
    references/characters/           the cast a logo can feature (aliens, bosses)
    previous/shortlist/              logo and title candidates still open (liked, asked for or unreviewed) (+ contact sheet)
    previous/rejected/               logo / app icon / emblem attempts the owner rejected (+ contact sheet)
    current_in_game/                 the app icon placeholders and the loading screen the logo sits on

Runs in the ComfyUI venv from the repo root:  gpt_brand.py <out.zip>
"""
import json, os, shutil, sys, tempfile, zipfile
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.abspath(__file__)); REPO = os.path.abspath(os.path.join(ROOT, "..", ".."))
H = os.path.expanduser
ASSETS = H("~/AI/assets"); PROC = H("~/AI/out/processed")
ART = os.path.join(REPO, "client/RogueStars/Assets/Art")
STATE = json.load(open(H("~/AI/out/art-state.json")))

STYLE = {"base_worm.png": os.path.expanduser("~/Projects/rogue-stars/client/RogueStars/Assets/Art/Resources/Art/Hero/worm_still.png"), "hero_star_knight.png": f"{ASSETS}/hero-skins/hero_star_knight/O_s1.png",
         "hero_void_pirate.png": f"{ASSETS}/hero-skins/hero_void_pirate/O_s1.png", "hero_sparkplug.png": f"{ASSETS}/hero-skins/hero_sparkplug/O_s1.png",
         "loading_screen.png": f"{ASSETS}/loading/loading_bg/O_s1.png", "keyart_battle_portrait.png": f"{ASSETS}/loading/keyart_battle_portrait/O_s1.png",
         "keyart_battle_landscape.png": f"{ASSETS}/loading/keyart_battle_landscape/O_s1.png"}
CAST = ["Aliens", "Bosses"]
CURRENT = {"app_icon_fg.png": f"{ART}/AppIcon/app_icon_fg.png", "app_icon_bg.png": f"{ART}/AppIcon/app_icon_bg.png",
           "app_icon_full.png": f"{ART}/AppIcon/app_icon_full.png", "loading_bg.png": f"{ART}/Resources/Art/Ui/Loading/loading_bg.png"}
NOTES = {  # what each shortlisted candidate shows and what the owner said about it
    "logo_peek_side__bubble__s9401": "bubble-letter wordmark, the worm peeks out from the side. Owner: this 'bubble' look (s9401) is the aesthetic to follow.",
    "logo_bubble_arc__N__s9502": "owner request: the arc layout of cosmic s9402 in the bubble s9401 look.",
    "logo_peek_side__cosmic__s9402": "cosmic wordmark in an arc, worm peeking from the side. Owner liked the layout, asked for it in the bubble look.",
    "mark_dice_ship__N__s9481": "text-free logo mark candidate (die + ship), not yet reviewed by the owner.",
    "mark_star_burst__N__s9481": "text-free logo mark candidate (star burst), not yet reviewed by the owner.",
    "mark_star_shield__N__s9481": "text-free logo mark candidate (star shield), not yet reviewed by the owner; close to the rejected badges.",
    "logo_worm_wrap__N__s9471": "the worm wraps around / forms part of the lettering (owner asked for the worm forming a letter).",
}
FEEDBACK = [
    "First round (wordmarks, emblems, app icons, calm loading backdrops): 'The titles are interesting. But everything else was poor.' "
    "'Do you know what a logo is? It needs to be a small icon, no background, that conveys the essence of the game.'",
    "Second round (wordmarks with the real worm composited in): 'These logos are getting pretty cool! Try several additional variations "
    "where the worm is part of the logo, looking out from behind it, or forming a letter.'",
    "On logo_peek_side cosmic s9402: 'Please generate this one but with the aesthetic of s9401' (the bubble lettering).",
    "Loading screen: it should show an epic space battle with the main characters (the worm, aliens, bosses). The owner made it with a cloud "
    "model; it is the quality bar for everything in this package (references/style/).",
    "The worm in the shortlist is an older render. The owner has since redrawn the worm (references/style/base_worm.png, same character, "
    "higher quality): every new design uses that one.",
    "Every app icon, emblem and star badge so far was rejected (previous/rejected/): generic stars, portals and badges say nothing about this game.",
]


def sheet(files, path, cell=230, cols=4):
    if not files:
        return
    rows = (len(files) + cols - 1) // cols
    im = Image.new("RGBA", (cols * cell, rows * (cell + 22)), (40, 37, 72, 255)); d = ImageDraw.Draw(im)
    for i, f in enumerate(files):
        t = Image.open(f).convert("RGBA"); t.thumbnail((cell - 12, cell - 12)); x = (i % cols) * cell; y = (i // cols) * (cell + 22)
        im.alpha_composite(t, (x + (cell - t.width) // 2, y + (cell - t.height) // 2))
        d.text((x + 4, y + cell + 4), os.path.basename(f)[:34], fill=(235, 235, 245, 255))
    im.convert("RGB").save(path)


def copy(src, dst):
    os.makedirs(os.path.dirname(dst), exist_ok=True); shutil.copy(src, dst); return dst


def main(out):
    tmp = tempfile.mkdtemp(); base = os.path.join(tmp, "rogue-stars-title-logo")
    for n, p in STYLE.items():
        if os.path.exists(p):
            copy(p, f"{base}/references/style/{n}")
    for title in CAST:
        c = next(c for c in STATE["collections"] if c["title"].startswith(title))
        for f in c["approved"][:5]:
            f = H(f)
            if os.path.exists(f):
                copy(f, f"{base}/references/characters/{os.path.basename(os.path.dirname(f))}.png")
    for n, p in CURRENT.items():
        copy(p, f"{base}/current_in_game/{n}")

    lb = next(c for c in STATE["collections"] if c["title"] == "Loading and brand")
    short = [copy(H(f), f"{base}/previous/shortlist/{os.path.basename(f)}") for f in lb["candidates"] if os.path.exists(H(f))]
    rej = [copy(H(f), f"{base}/previous/rejected/{os.path.basename(f)}") for f in lb["rejected"]
           if os.path.exists(H(f)) and any(k in f for k in ("app_icon", "icon_bg", "emblem", "logo", "mark_"))]
    sheet(short, f"{base}/previous/shortlist/contact_sheet.png"); sheet(rej, f"{base}/previous/rejected/contact_sheet.png")

    manifest = {
        "project": "Rogue Stars", "title_text": "ROGUE STARS",
        "game": "A mobile roguelike (Android, portrait). Raise a tiny pink worm into a mech-enhanced god-worm who leads an alien civilization: "
                "dice-board roguelike runs across alien biomes, auto-battles against monsters and bosses, a city of blueprint buildings staffed "
                "by breedable cute aliens. Tone: funny, bold, colourful cartoon space adventure, not grim.",
        "hero": "The pink worm (references/style/base_worm.png) is the face of the game. Heroes are skins on it (star knight, void pirate, sparkplug ...).",
        "owner_feedback_so_far": FEEDBACK,
        "shortlist_notes": {os.path.basename(f): NOTES.get(os.path.splitext(os.path.basename(f))[0], "") for f in short},
        "deliverables": [
            {"id": "title_wordmark", "output": "final/title_wordmark.png", "size": [1800, 800], "background": "transparent",
             "use": "loading screen, upper third, over the busy battle art (current_in_game/loading_bg.png); fitted into a ~900x400 box",
             "notes": "The text 'ROGUE STARS', spelled exactly. Bubble-lettering direction (shortlist s9401). Thick navy outline so it reads over any art."},
            {"id": "title_wordmark_worm", "output": "final/title_wordmark_worm.png", "size": [1800, 800], "background": "transparent",
             "use": "the hero version of the title: loading screen, store graphics", "notes": "The pink worm is part of the title: peeking out from behind it, or forming a letter (O, S or a wrap). Use the real worm design."},
            {"id": "logo_mark", "output": "final/logo_mark.png", "size": [1024, 1024], "background": "transparent",
             "use": "the game's symbol: splash, small brand spots, social avatar", "notes": "NO text. A small icon that conveys the essence of the game; must read at 48 px."},
            {"id": "app_icon_full", "output": "final/app_icon_full.png", "size": [1024, 1024], "background": "opaque, full bleed",
             "use": "launcher icon and Play Store listing icon (also delivered at 512x512 as app_icon_full_512.png)", "notes": "Built on logo_mark. No text. Readable at 48 px."},
            {"id": "app_icon_fg", "output": "final/app_icon_fg.png", "size": [432, 432], "background": "transparent",
             "use": "Android adaptive icon foreground and Android 12 splash icon", "notes": "The motif must sit inside the central 288x288 px (safe zone); the launcher crops the rest."},
            {"id": "app_icon_bg", "output": "final/app_icon_bg.png", "size": [432, 432], "background": "opaque, full bleed",
             "use": "Android adaptive icon background", "notes": "Simple and calm, no motif (the launcher masks it to a circle / squircle and may move it)."},
            {"id": "logo_lockup", "output": "final/logo_lockup.png", "size": [2048, 1024], "background": "transparent",
             "use": "store feature graphic, trailer end card", "notes": "logo_mark next to or above title_wordmark, balanced as one unit."},
        ],
        "palette": {"outline_navy": "#1d1b33", "worm_pink": "taken from base_worm.png", "app_splash_background": "#1d1b33"},
    }
    json.dump(manifest, open(f"{base}/manifest.json", "w"), indent=2, ensure_ascii=False)
    shutil.copy(os.path.join(ROOT, "gpt_brand_instructions.md"), f"{base}/Instructions.md")
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
        for r, _, fs in os.walk(base):
            for n in sorted(fs):
                z.write(os.path.join(r, n), os.path.relpath(os.path.join(r, n), tmp))
    shutil.rmtree(tmp)
    print(out, "shortlist", len(short), "rejected", len(rej), os.path.getsize(out) // 1024, "KB")


if __name__ == "__main__":
    main(sys.argv[1])
