#!/usr/bin/env python3
"""Asset batch for an external generator (owner 2026-11-28: ChatGPT Plus). Builds one ZIP:

    Instructions.md                    (tools/art/gpt_batch_instructions.md)
    manifest.json                      every asset: id, output file, reference, size, kind, 9-slice, notes
    references/style/                  the owner-approved target quality (hero skins, loading screen, base worm)
    batch1_skill_icons/current/*.png   30 current approved skill icons (spread over all skill families)
    batch1_skill_icons/contact_sheet.png
    batch2_ui_kit/current/*.png        every approved UI kit v2 piece at its game size
    batch2_ui_kit/contact_sheet.png

Runs in the ComfyUI venv from the repo root:  gpt_batch.py <out.zip> [--skills 30]
"""
import argparse, colorsys, io, json, os, re, shutil, tempfile, zipfile
import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.abspath(__file__)); REPO = os.path.abspath(os.path.join(ROOT, "..", ".."))
STATE = os.path.expanduser("~/AI/out/art-state.json")
SKILLS_CS = os.path.join(REPO, "shared/RogueStars.Rules/Content/ContentDb.Skills.cs")
KIT_DOC = os.path.join(REPO, "docs/design/ui-kit-v2.md")
STYLE_REFS = {"base_worm.png": "~/Projects/rogue-stars/client/RogueStars/Assets/Art/Resources/Art/Hero/worm_still.png",
              "hero_star_knight.png": "~/AI/assets/hero-skins/hero_star_knight/O_s1.png",
              "hero_void_pirate.png": "~/AI/assets/hero-skins/hero_void_pirate/O_s1.png",
              "hero_sparkplug.png": "~/AI/assets/hero-skins/hero_sparkplug/O_s1.png",
              "loading_screen.png": "~/AI/assets/loading/loading_bg/O_s1.png"}


def skills():
    src = open(SKILLS_CS).read(); out = {}
    for m in re.finditer(r'RunSkill\("([a-z0-9_]+)",\s*"([^"]+)",\s*SkillFamily\.(\w+),\s*Rarity\.(\w+)\)(?:\.Desc\("([^"]*)"\))?', src):
        out[m.group(1)] = {"name": m.group(2), "family": m.group(3), "rarity": m.group(4), "effect": m.group(5) or ""}
    return out


def kit_spec():
    spec = {}
    for line in open(KIT_DOC):
        if not line.startswith("| ") or "`" not in line:
            continue
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        if len(cells) < 5 or "~~" in cells[1]:
            continue
        ids = re.findall(r"`([a-z0-9_]+)`", cells[1]); size = re.search(r"(\d+)\s*x\s*(\d+)", cells[3])
        nine = re.search(r"9-slice (\d+)", cells[3])
        for i in ids:
            spec[i] = {"where": cells[2], "size": [int(size.group(1)), int(size.group(2))] if size else None,
                       "nine_slice": int(nine.group(1)) if nine else None, "notes": cells[4]}
    return spec


def accent(path):
    """The icon's dominant saturated colour (hue of its most saturated quarter), as hex."""
    a = np.asarray(Image.open(path).convert("RGBA").resize((128, 128))).astype(float) / 255
    m = a[..., 3] > 0.5; px = a[m][:, :3]
    if not len(px):
        return None
    hsv = np.array([colorsys.rgb_to_hsv(*p) for p in px[::2]])
    vivid = hsv[(hsv[:, 1] > 0.45) & (hsv[:, 2] > 0.45)]           # bright, saturated pixels only (not outline, not white)
    if len(vivid) < 20:
        return None
    hist, edges = np.histogram(vivid[:, 0], bins=36, range=(0, 1))
    h = (edges[hist.argmax()] + edges[hist.argmax() + 1]) / 2       # the most common hue
    r, g, b = colorsys.hsv_to_rgb(h, 0.75, 0.92)
    return "#%02x%02x%02x" % (int(r * 255), int(g * 255), int(b * 255))


def sheet(items, path, cell=168, cols=6, label=lambda k: k):
    rows = (len(items) + cols - 1) // cols
    im = Image.new("RGBA", (cols * cell, rows * (cell + 22)), (40, 37, 72, 255)); d = ImageDraw.Draw(im)
    for i, (k, f) in enumerate(items):
        t = Image.open(f).convert("RGBA"); t.thumbnail((cell - 12, cell - 12))
        x = (i % cols) * cell; y = (i // cols) * (cell + 22)
        im.alpha_composite(t, (x + (cell - t.width) // 2, y + (cell - t.height) // 2))
        d.text((x + 4, y + cell + 4), label(k)[:26], fill=(235, 235, 245, 255))
    im.convert("RGB").save(path)


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("out"); ap.add_argument("--skills", type=int, default=30); a = ap.parse_args()
    st = json.load(open(STATE)); S = skills(); K = kit_spec()
    tmp = tempfile.mkdtemp(); base = os.path.join(tmp, "rogue-stars-asset-batch")
    for d in ("references/style", "batch1_skill_icons/current", "batch2_ui_kit/current"):
        os.makedirs(os.path.join(base, d))
    for n, p in STYLE_REFS.items():
        if os.path.exists(os.path.expanduser(p)):
            shutil.copy(os.path.expanduser(p), os.path.join(base, "references/style", n))

    # ---- batch 1: skill icons, spread over the families (round robin), mythics included
    coll = next(c for c in st["collections"] if c["title"] == "Skill icons")
    by_fam = {}
    for f in coll["approved"]:
        f = os.path.expanduser(f); sub = os.path.basename(os.path.dirname(f))
        sid = sub if sub in S else re.sub(r"_(ribbon|fists|v\d+)$", "", sub)
        if sid in S and os.path.exists(f):
            by_fam.setdefault(S[sid]["family"], {}).setdefault(sid, f)
    picked = []; fams = sorted(by_fam)
    while len(picked) < a.skills and any(by_fam.values()):
        for fam in fams:
            if by_fam[fam] and len(picked) < a.skills:
                sid, f = by_fam[fam].popitem(); picked.append((sid, f))
    fam_col = {}
    for sid, f in picked:
        fam_col.setdefault(S[sid]["family"], []).append(accent(f))
    fam_accent = {("General" if k == "None" else k): max(set(x for x in v if x), key=[x for x in v if x].count) for k, v in fam_col.items() if any(v)}
    fam_accent["General"] = "varied (general skills: no single family colour)"
    b1 = []
    for sid, f in sorted(picked, key=lambda x: (S[x[0]]["family"], x[0])):
        shutil.copy(f, os.path.join(base, "batch1_skill_icons/current", sid + ".png"))
        s = S[sid]
        b1.append({"id": sid, "name": s["name"], "family": "General" if s["family"] == "None" else s["family"], "rarity": s["rarity"], "effect": s["effect"],
                   "family_accent": fam_accent.get("General" if s["family"] == "None" else s["family"]), "kind": "icon", "size": [512, 512],
                   "subject_long_side": 440, "anchor": "center", "generation": "sheet",
                   "reference": f"batch1_skill_icons/current/{sid}.png", "output": f"batch1_skill_icons/{sid}.png"})
    sheet([(x["id"], os.path.join(base, x["reference"])) for x in b1], os.path.join(base, "batch1_skill_icons/contact_sheet.png"))

    # ---- batch 2: every approved UI kit v2 piece
    kc = next(c for c in st["collections"] if c["title"] == "UI kit v2"); b2 = []
    for f in sorted(kc["approved"]):
        f = os.path.expanduser(f)
        if not os.path.exists(f):
            continue
        kid = os.path.basename(os.path.dirname(f)); kid = {"power_fist": "power_icon", "icon_growth_fund": "icon_growth_fund"}.get(kid, kid)
        im = Image.open(f); sp = K.get(kid, {})
        size = sp.get("size") or list(im.size)
        icon_like = kid.startswith(("icon_", "slot_glyph", "power_icon", "pip_lock", "map_node"))
        shutil.copy(f, os.path.join(base, "batch2_ui_kit/current", kid + ".png"))
        b2.append({"id": kid, "kind": "icon" if icon_like else ("frame_9slice" if sp.get("nine_slice") else "fixed_piece"),
                   "where": sp.get("where", ""), "size": size if not icon_like else [512, 512],
                   "nine_slice_border_px": sp.get("nine_slice"), "notes": sp.get("notes", ""),
                   "generation": "individual" if icon_like else "sheet",
                   "reference": f"batch2_ui_kit/current/{kid}.png", "output": f"batch2_ui_kit/{kid}.png"})
    sheet([(x["id"], os.path.join(base, x["reference"])) for x in b2], os.path.join(base, "batch2_ui_kit/contact_sheet.png"))

    manifest = {"project": "Rogue Stars", "purpose": "Unify and upgrade the skill icons and the UI kit into one consistent, higher-quality set for a mobile game (Unity, portrait 1080 px wide screens).",
                "style_references": sorted(os.listdir(os.path.join(base, "references/style"))),
                "palette": {"outline_navy": "#1d1b33", "family_accents": fam_accent},
                "batches": [{"id": "batch1_skill_icons", "count": len(b1), "assets": b1},
                            {"id": "batch2_ui_kit", "count": len(b2), "assets": b2}]}
    json.dump(manifest, open(os.path.join(base, "manifest.json"), "w"), indent=2)
    shutil.copy(os.path.join(ROOT, "gpt_batch_instructions.md"), os.path.join(base, "Instructions.md"))
    with zipfile.ZipFile(a.out, "w", zipfile.ZIP_DEFLATED) as z:
        for r, _, fs in os.walk(base):
            for n in fs:
                z.write(os.path.join(r, n), os.path.relpath(os.path.join(r, n), tmp))
    print(a.out, len(b1), "skill icons,", len(b2), "kit pieces, families:", fam_accent)


if __name__ == "__main__":
    main()
