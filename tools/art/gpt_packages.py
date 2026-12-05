#!/usr/bin/env python3
"""Per-category asset packages for an external generator (owner 2026-11-29: ChatGPT, no API). One ZIP per category:

    <cat>/Instructions.md         rework the samples, then extrapolate the style to every requested asset
    <cat>/manifest.json           every requested asset: id, name, what it is / does, visual notes, output spec
    <cat>/samples/*.png           up to 10 approved assets of this category (+ contact_sheet.png)
    <cat>/references/style/*.png  the owner-approved target quality (hero skins, base worm, loading screen)

Sources: the game data (shared/RogueStars.Rules/Content), the biome design data (docs/design/biomes/data.py), the
art packages' subject descriptions (tools/art/packages) and the approved art (~/AI/out/art-state.json).
Runs in the ComfyUI venv from the repo root:  gpt_packages.py <out_dir> [category ...]
"""
import importlib.util, json, os, re, shutil, sys, tempfile, zipfile
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.abspath(__file__)); REPO = os.path.abspath(os.path.join(ROOT, "..", ".."))
CONTENT = os.path.join(REPO, "shared/RogueStars.Rules/Content")
PKG = os.path.join(ROOT, "packages")
STATE = json.load(open(os.path.expanduser("~/AI/out/art-state.json")))
STYLE = {"base_worm.png": "~/Projects/rogue-stars/client/RogueStars/Assets/Art/Resources/Art/Hero/worm_still.png", "hero_star_knight.png": "~/AI/assets/hero-skins/hero_star_knight/O_s1.png",
         "hero_beast_tamer.png": "~/AI/assets/hero-skins/hero_beast_tamer/O_s1.png", "loading_screen.png": "~/AI/assets/loading/loading_bg/O_s1.png",
         "keyart_battle.png": "~/AI/assets/loading/keyart_battle_portrait/O_s1.png"}

spec = importlib.util.spec_from_file_location("biomes", os.path.join(REPO, "docs/design/biomes/data.py"))
BIO = importlib.util.module_from_spec(spec); spec.loader.exec_module(BIO)


def slug(s):
    return re.sub(r"[^a-z0-9]+", "_", s.lower()).strip("_")


def subjects(*pkgs):
    out = {}
    for p in pkgs:
        f = os.path.join(PKG, p + ".json")
        if os.path.exists(f):
            out.update(json.load(open(f)).get("subjects", {}))
    return out


def visual(subj, *keys):
    for k in keys:
        if k in subj:
            return subj[k].split(", bold comic")[0].split(", 2D cartoon")[0]
    return ""


def approved(title_prefix, filt=lambda f: True):
    for c in STATE["collections"]:
        if c["title"].startswith(title_prefix):
            return [os.path.expanduser(f) for f in c.get("approved", []) if os.path.exists(os.path.expanduser(f)) and filt(f)]
    return []


def sid_of(f):
    s = re.sub(r"_\d$", "", os.path.splitext(os.path.basename(f))[0]) if "/Art/Resources/" in f else os.path.basename(os.path.dirname(f))
    return re.sub(r"(_v\d+|__alt|_ribbon|_fists)$", "", s)


def uniq(files, n):
    out, seen = [], set()
    for f in files:
        if sid_of(f) not in seen:
            seen.add(sid_of(f)); out.append(f)
    return out[:n]


def biome_ctx(b):
    return {"biome": b["name"], "biome_fantasy": b["fantasy"], "biome_palette": b["palette"]}


# ---------------------------------------------------------------- requested assets per category
def req_aliens():
    src = open(os.path.join(CONTENT, "ContentDb.Aliens.cs")).read(); vis = subjects("aliens3", "aliens")
    out = []
    for m in re.finditer(r'AlienSpecies\("(alien_[a-z0-9_]+)",\s*"([^"]+)",\s*Rarity\.(\w+),[^"]*"([^"]+)",\s*"([^"]*)"(?:,\s*new\[\]\s*\{([^}]*)\})?', src):
        fam = [x.strip().replace("SkillFamily.", "") for x in (m.group(6) or "").split(",") if x.strip()]
        out.append({"id": m.group(1), "name": m.group(2), "rarity": m.group(3), "ability": m.group(4), "role": m.group(5),
                    "families": fam, "visual": visual(vis, m.group(1))})
    return out


def req_creatures(kind):
    vis = subjects("biome-live-creatures", *[f"biome-{b['id']}" for b in BIO.BIOMES], "enemies3", "enemies-elites2", "bosses")
    out = []
    for b in BIO.BIOMES:
        for name, status, ability in b[kind]:
            sid = slug(name); pre = {"elites": "elite_", "bosses": "boss_"}.get(kind, "")
            out.append({"id": pre + sid, "name": name, "ability": ability, "family": BIO.FAMILIES.get(b["family"], ("",))[0],
                        **biome_ctx(b), "visual": visual(vis, sid, pre + sid, "elite_" + sid, "boss_" + sid),
                        "has_approved_art": status in ("art", "artonly")})
    return out


def req_mounts():
    src = open(os.path.join(CONTENT, "ContentDb.Mounts.cs")).read(); vis = subjects("mounts", "mounts-redo")
    return [{"id": i, "name": n, "role": d, "visual": visual(vis, i),
             "rider": "the worm hero rides in an open seat on top (it is NOT drawn in; leave the seat empty)"}
            for i, n, d in re.findall(r'NewMount\("(mount_[a-z0-9_]+)",\s*"([^"]+)",\s*"([^"]*)"', src)]


def req_buildings():
    src = open(os.path.join(CONTENT, "ContentDb.City.cs")).read(); vis = subjects("buildings", "buildings-redo")
    names = dict(re.findall(r'"(bp_[a-z0-9_]+)",\s*"([^"]+)"', src))
    out = [{"id": i, "name": names.get(i, i[3:].replace("_", " ").title()), "visual": d, "kind": "building"} for i, d in vis.items()]
    for i, d in [("city_scaffold", "construction scaffold shown while a building is being built"), ("city_street_tile", "a street / road tile"),
                 ("city_lamp", "a small street lamp"), ("city_drill_bot", "a little mining drill robot"), ("city_hut", "a small worker hut")]:
        out.append({"id": i, "name": i[5:].replace("_", " ").title(), "visual": d, "kind": "city prop"})
    return out


def req_level_backgrounds():
    out = []
    for b in BIO.BIOMES:
        for pid, name, desc in b["props"]:
            out.append({"id": f"{b['id']}__{pid}", "name": name, "visual": desc, "kind": "board set piece", **biome_ctx(b)})
        for g in ("ground_large", "ground_long", "ground_corner", "ground_small"):
            out.append({"id": f"{b['id']}__{g}", "name": g.replace("_", " "), "kind": "board ground chunk",
                        "visual": f"an isometric chunk of {b['name']} ground ({g.split('_')[1]} shape), top surface only, no props", **biome_ctx(b)})
        for s in ("scatter_rock", "scatter_plant", "scatter_crystal", "scatter_small"):
            out.append({"id": f"{b['id']}__{s}", "name": s.replace("_", " "), "kind": "board scatter prop",
                        "visual": f"a small {s.split('_')[1]} scatter prop that belongs to {b['name']}", **biome_ctx(b)})
    return out


def req_level_icons():
    out = []
    marks = subjects("slice-markers", "slice-markers2", "slice-markers4", "slice-markers6")
    for m in ("enemy", "elite", "boss", "event", "mystery", "chest", "rest", "shop", "minigame", "reward", "portal"):
        out.append({"id": f"marker_{m}", "name": f"{m} tile marker", "kind": "board tile marker", "sample_id": m,
                    "visual": visual(marks, m) or f"the board marker for a {m} tile, readable at a glance"})
    for b in BIO.BIOMES:
        for e in b["events"]:
            title, scene, art = e[0], e[1], e[2]
            out.append({"id": f"event_{b['id']}__{slug(title)}", "name": title, "kind": "event illustration",
                        "visual": scene, "art_key": art, "options": [o[0] for o in e[3]] if len(e) > 3 else [], **biome_ctx(b)})
    return out


def req_currencies():
    C = [("stamina", "Stamina", "energy spent to start runs (approved: a blue lightning bolt)"), ("diamonds", "Diamonds", "premium currency"),
         ("ore", "Ore", "upgrades parts (approved: one chunky ore lump)"), ("biomass", "Biomass", "City and worm growth resource"),
         ("metal", "Metal", "City building resource"), ("grain", "Grain", "feeds and levels Aliens"), ("data", "Data", "Laboratory research"),
         ("hero_xp", "Hero XP", "levels heroes"), ("gear_cores", "Gear Cores", "part upgrades"), ("arena_medals", "Arena Medals", "Arena shop"),
         ("guild_marks", "Guild Marks", "Guild shop"), ("signals", "Signals", "pays for Alien pulls in the shop"),
         ("schematics", "Schematics", "pays for Blueprint pulls"), ("crates", "Crates", "pays for Part pulls"), ("crests", "Crests", "hero shards"),
         ("saddles", "Saddles", "mount shards"), ("hangar_bolts", "Hangar Bolts", "mount upgrades"), ("star_sigils", "Star Sigils", "hero pulls"),
         ("awaken_cores", "Awaken Cores", "awakening"), ("fuel", "Fuel", "mount fuel level"), ("run_coins", "Run Coins", "currency inside a run"),
         ("burrow_keys", "Burrow Keys", "open the Dark Side mode"), ("hero_ticket", "Hero Ticket", "summon a hero"),
         ("mount_ticket", "Mount Ticket", "summon a mount"), ("arena_ticket", "Arena Ticket", "enter an arena fight"), ("luck_gem", "Luck Gem", "raises pull luck")]
    alias = {"stamina": "stamina_bolt_core", "ore": "ore_lump", "awaken_cores": "awaken_core"}
    return [{"id": i, "name": n, "used_for": u, "kind": "currency icon", **({"sample_id": alias[i]} if i in alias else {})} for i, n, u in C]


def req_backgrounds():
    out = [{"id": i, "name": n, "kind": "menu backdrop", "visual": v} for i, n, v in [
        ("backdrop_menu", "Menu backdrop", "behind all secondary menu screens, calm, low contrast"), ("backdrop_worm", "Worm screen backdrop", "behind the worm / parts screen"),
        ("backdrop_aliens", "Aliens screen backdrop", "behind the Aliens screen"), ("backdrop_lab", "Laboratory backdrop", "behind the Laboratory research tree"),
        ("backdrop_hero_summon", "Hero summon backdrop", "summon event stage for heroes"), ("backdrop_mount_summon", "Mount summon backdrop", "summon event stage for mounts"),
        ("space_day", "Home sky: day", "home screen space backdrop, friendly"), ("space_night", "Home sky: night", "home screen space backdrop, starry"),
        ("space_event", "Home sky: event", "home screen backdrop during events"), ("space_invasion", "Home sky: invasion", "home screen backdrop during an invasion")]]
    for b in BIO.BIOMES:
        out.append({"id": f"battle_{b['id']}", "name": f"{b['name']} battle background", "kind": "battle background",
                    "visual": f"the battle arena of {b['name']}: {b['fantasy']}", **biome_ctx(b)})
    return out


def req_home_planet():
    vis = subjects("hub-planet", "hub-planet2")
    out = [{"id": f"planet_stage{i}", "name": f"Home planet, stage {i}", "kind": "home planet",
            "visual": visual(vis, f"planet_stage{i}") or f"the player's home planet at growth stage {i} of 4, more built up than stage {i - 1}"} for i in range(1, 5)]
    out += [{"id": "planet_ship_" + s, "name": s.replace("_", " "), "kind": "planet eye candy", "visual": f"a small {s.replace('_', ' ')} flying around the home planet"}
            for s in ("cargo_ship", "scout_ship", "satellite")]
    return out


def req_parts():
    vis = subjects("parts-v2", "parts-v2-mythic")
    return [{"id": i, "name": d.split(":")[0], "visual": d, "kind": "part item icon"} for i, d in vis.items()]


def skill_db():
    src = open(os.path.join(CONTENT, "ContentDb.Skills.cs")).read()
    out = {}
    for chunk in src.split("RunSkill(")[1:]:
        m = re.match(r'"([a-z0-9_]+)",\s*"([^"]+)",\s*SkillFamily\.(\w+),\s*Rarity\.(\w+)\)', chunk)
        if not m:
            continue
        body = chunk.split(";")[0]; d = re.search(r'\.Desc\("([^"]*)"\)', body); t = re.search(r'\.Text\("([^"]*)"\)', body)
        out[m.group(1)] = {"id": m.group(1), "name": m.group(2), "family": "General" if m.group(3) == "None" else m.group(3), "rarity": m.group(4),
                           "effect": d.group(1) if d else "", "rules_text": t.group(1) if t else "", "kind": "skill icon"}
    return out


def req_skills():
    have = {sid_of(f) for f in approved("Skill icons")}
    return [dict(v, has_current_icon=k in have) for k, v in skill_db().items()]


def skill_samples():
    """10 approved skill icons, one family at a time (round robin), so every family's colour is shown."""
    S = skill_db(); by_fam = {}
    for f in approved("Skill icons"):
        i = sid_of(f)
        if i in S:
            by_fam.setdefault(S[i]["family"], []).append(f)
    out = []
    while len(out) < 10 and any(by_fam.values()):
        for fam in sorted(by_fam):
            if by_fam[fam] and len(out) < 10:
                out.append(by_fam[fam].pop(0))
    return out


def req_menu_icons():
    L = [("icon_quests", "Quests", "daily and weekly quests (side button on home)"), ("icon_guild", "Guild", "the guild screen: members, guild shop, guild boss"),
         ("icon_modes", "Game modes", "picks between campaign, dark side, trials, arena"), ("icon_city", "City tab", "bottom nav tab to the player's alien city"),
         ("icon_arena", "Arena tab", "bottom nav tab to PvP arena"), ("icon_talents", "Talents", "permanent talent tree of the worm"),
         ("icon_runes", "Runes", "rune sockets that boost the worm"), ("icon_laboratory", "Laboratory", "research tree that uses Data"),
         ("icon_mounts", "Mounts menu", "the mount garage"), ("icon_hero_event", "Hero / mount event", "limited-time summon event for heroes and mounts"),
         ("icon_atk", "Attack stat", "attack power number next to it"), ("icon_def", "Defence stat", "defence number next to it"),
         ("icon_more", "More menu", "opens settings, mail, friends"), ("icon_lock", "Locked", "feature or item not unlocked yet"),
         ("icon_check", "Done / claimed", "a finished quest or claimed reward"), ("icon_leave", "Leave / walk away", "skip an event or leave a run screen"),
         ("icon_fight", "Fight", "start a battle"), ("slot_glyph_arm", "Arm slot glyph", "empty arm part slot; one flat colour, the game tints it"),
         ("icon_back", "Back arrow", "back to the previous screen"), ("icon_help", "Help / info", "opens a rules / help popup")]
    return [{"id": i, "name": n, "used_for": u, "kind": "menu icon"} for i, n, u in L]


MEANING = {"bleed": "status: takes damage each turn, stacks", "charm": "status: fights for the other side for a turn", "chill": "status: slowed, stacks into Freeze",
    "delay": "status: its next action comes later", "exposed": "status: takes extra damage", "freeze": "status: frozen solid, skips its turn",
    "heat": "status: builds up, burns at high stacks", "radiation": "status: damage that grows each turn", "stun": "status: skips its next action",
    "guard": "status: a shield that blocks damage", "shock": "status: chained lightning damage on hit",
    "blessing": "run reward: a positive blessing", "coins_big": "run reward: a big pile of run coins", "coins_small": "run reward: a few run coins",
    "curse": "run event: a curse (negative effect)", "heal": "run reward: heal HP", "max_hp": "run reward: raise max HP", "reroll": "run shop: reroll offers",
    "sale_tag": "run shop: discounted item", "skill_book": "run reward: learn a new skill", "upgrade": "run reward: upgrade a skill", "tombstone": "run: defeat / death marker",
    "skull": "HUD: enemies left", "heart": "HUD: hit points", "coin": "HUD: run coins", "book": "HUD: skills owned", "exp": "HUD: experience bar",
    "dice": "HUD: dice roll / luck", "pedestal": "HUD: item pedestal", "boss_rail_top": "HUD: boss progress rail end cap", "cog": "HUD: settings"}


def req_status_run():
    out = []
    for f in approved("Status icons") + approved("Reward icons") + approved("HUD icons"):
        i = sid_of(f)
        out.append({"id": i, "name": i.replace("_", " "), "used_for": MEANING.get(i, ""), "kind": "rework of an existing icon"})
    return out


def req_missing_icons():
    """Icons the client asks for (SideTabs.Icon / KitArt.Get) that have no art yet: it falls back to a stand-in (owner 2026-12-02)."""
    L = [("icon_quests_weekly", "Weekly quests", "side-rail tab of the quests screen: the week's quests (daily quests use icon_quests)"),
         ("icon_achievements", "Achievements", "side-rail tab of the quests screen: lifetime achievements with milestone rewards"),
         ("icon_login", "Login rewards", "side-rail tab of the quests screen: the daily login calendar gift"),
         ("icon_newbie", "Newbie days", "side-rail tab of the quests screen: the first-week beginner tasks and rewards"),
         ("icon_leaderboard", "Arena ranking", "side-rail tab of the arena: the PvP leaderboard / ranking"),
         ("icon_lab_status", "Laboratory status", "side-rail tab of the laboratory: what is researching now, queue and boosts")]
    return [{"id": i, "name": n, "used_for": u, "kind": "side-rail tab icon"} for i, n, u in L]


def in_game_skill_icons(n):
    """The skill icons the game uses now (client Art/Skills): never older, replaced versions from the art store (owner 2026-12-02)."""
    d = os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art/Skills")
    pick = ["gen_cull", "gen_overclocked", "fire_ember", "ice_shard", "bleed_serrated", "combo_flurry", "counter_spiked", "mythic_loop", "time_paradox", "alien_bond"]
    return [os.path.join(d, i + ".png") for i in pick if os.path.exists(os.path.join(d, i + ".png"))][:n]


def in_game_sprites(folder, ids=None):
    """Sprites the game uses now (client Art/<folder>): never older, replaced versions from the art store (owner 2026-12-02)."""
    d = os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art", folder)
    names = ids if ids is not None else sorted(f[:-4] for f in os.listdir(d) if f.endswith(".png"))
    return [os.path.join(d, i + ".png") for i in names if os.path.exists(os.path.join(d, i + ".png"))]


def in_game_kit_icons(ids):
    """Kit icons the game uses now (client Art/Ui/Kit): never older, replaced versions from the art store (owner 2026-12-02)."""
    d = os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art/Ui/Kit")
    return [os.path.join(d, i + ".png") for i in ids if os.path.exists(os.path.join(d, i + ".png"))]


def req_missing_skill_icons():
    """Skills without an icon of their own (the game shows a fallback until the owner delivers; never a replaced older icon)."""
    L = [("gen_pain_fuel", "Pain Fuel", "Legendary run skill (any synergy): each time the worm is hit it gains 10 rage, so getting hurt fills its rage attack faster"),
         # owner 2026-12-02: the Laboratory run skills (one icon per skill, every level uses it) and the Ice signature never had icons
         ('lab_bloodletting', 'Bloodletting', 'Common Laboratory run skill (Bleed): On rage attack: deal 50% ATK damage to the enemy. On rage attack: apply Bleed ×2 to the enemy.'),
         ('lab_bulwark', 'Bulwark Protocol', 'Legendary Laboratory run skill (Counter): Battle start: gain a shield of 10% of max HP. On counter: 50% chance to gain a shield of 2% of max HP.'),
         ('lab_burning_soul', 'Burning Soul', 'Legendary Laboratory run skill (Fire): Battle start: apply Heat ×2 to all enemies.'),
         ('lab_chain_strikes', 'Chain Strikes', 'Common Laboratory run skill (Combo): +10% combo chance.'),
         ('lab_eagle_eye', 'Eagle Eye', 'Common Laboratory run skill (Generic): +10% crit chance. +15% crit damage.'),
         ('lab_elemental_storm', 'Elemental Storm', 'Legendary Laboratory run skill (Generic): Each round: 40% chance to apply Heat to all enemies. Each round: 40% chance to apply Shock to all enemies. Each round: 40% chance to apply Radiation to all enemies.'),
         ('lab_frost_nova', 'Frost Nova', 'Legendary Laboratory run skill (Ice): If your rage attack crits, cast Frost Nova: Freeze all enemies and deal 60% ATK to each.'),
         ('lab_lucky_dice', 'Lucky Dice', 'Legendary Laboratory run skill (Generic): Each roll: 20% chance to roll 1 extra die next roll.'),
         ('lab_overload', 'Overload', 'Legendary Laboratory run skill (Lightning): On crit: 50% chance to apply Shock to all enemies.'),
         ('lab_pack_tactics', 'Pack Tactics', 'Legendary Laboratory run skill (Alien): +15% alien power. When an alien acts: the worm gain 10 rage.'),
         ('lab_plague', 'Plague', 'Mythic Laboratory run skill (Generic): Every 20 stacks of a status you inflict: later enemies of this run begin with 1 more stack of it.'),
         ('lab_retaliation', 'Knockout', 'Common Laboratory run skill (Counter): Counterattacks: 10% chance to stun.'),
         ('lab_second_wind', 'Second Wind', 'Common Laboratory run skill (Generic): Below 30% HP: heal 25% of max HP (overheal becomes a shield).'),
         ('lab_shatter', 'Shatter', 'Mythic Laboratory run skill (Ice): Each hit by you or an alien on a frozen enemy: +10% ATK this battle (max 15 stacks).'),
         ('lab_toxic_cloud', 'Fallout Cloud', 'Common Laboratory run skill (Radiation): +3% dodge. On dodge: apply Radiation to all enemies.'),
         ('sig_ice', 'Chill', 'Common signature (Ice): On hit: apply Chill to the enemy.')]
    return [{"id": i, "name": n, "used_for": u, "kind": "skill icon"} for i, n, u in L]


def req_all_creatures():
    """Owner 2026-12-03: every creature of the biome design (regular, elite, boss) in one package: refine the ones the game shows
    now (their in-game sprite is the sample), design the missing ones; the biome's family / palette keeps one biome together."""
    out, seen = [], set()
    for kind, label in (("enemies", "regular enemy"), ("elites", "elite (miniboss)"), ("bosses", "boss")):
        for r in req_creatures(kind):
            if r["id"] in seen:  # a creature two biomes share: once (its first biome)
                continue
            seen.add(r["id"])
            r["kind"] = label
            r["task"] = "refine the in-game sprite (samples/)" if os.path.exists(os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art/Enemies", r["id"] + ".png")) else "new design"
            out.append(r)
    return out


def req_missing_creatures():
    """Owner 2026-12-04: the enemies, elites and bosses still without their own sprite (they borrow a family member's)."""
    enemies = os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art/Enemies")
    import glob as _glob, re as _re
    game = set()  # the game's own enemy ids (a design name can differ: "Storm Hive Queen" is boss_storm_hive)
    for f in _glob.glob(os.path.join(REPO, "shared/RogueStars.Rules/Content/*.cs")):
        game |= set(_re.findall(r'RunEnemy\("([a-z0-9_]+)"', open(f).read()))
    out = [r for r in req_all_creatures() if r["id"] in game and not os.path.exists(os.path.join(enemies, r["id"] + ".png"))]
    for r in out: r["task"] = "new design"
    return out


def missing_creature_samples():
    """Approved sprites of the missing ones' biomes (the style and each biome's look)."""
    enemies = os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art/Enemies")
    want = {r["biome_id"] if "biome_id" in r else r.get("biome") for r in req_missing_creatures()}
    files = []
    for b in BIO.BIOMES:
        if b["id"] not in want and b.get("name") not in want: continue
        for kind, pre in (("enemies", ""), ("elites", "elite_"), ("bosses", "boss_")):
            for name, _, _ in b[kind]:
                f = os.path.join(enemies, pre + slug(name) + ".png")
                if os.path.exists(f) and f not in files: files.append(f)
    return files


def req_all_mounts():
    out = req_mounts()
    for r in out:
        r["task"] = "refine the in-game sprite (samples/)" if os.path.exists(os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art/Slice/Mounts", r["id"] + ".png")) else "new design"
    return out


def req_lava_3d():
    """Owner 2026-12-03: the 3D run testbed, the Lava Fields level: every asset the 3D planet board needs (textures for the generated
    surface, decals, standing props, living creatures in parts for code animation, particles, sky, a target-look concept)."""
    T, D, P, L, F = "ground texture", "decal", "standing prop", "living creature part", "particle texture"
    tex = "seamless TILEABLE square texture seen straight from above (orthographic), soft even light, no baked shadows, no objects"
    dec = "seen straight from above, transparent edges that fade into the ground (it is laid onto the generated surface)"
    prop = "standing 2D cut-out, transparent background, seen in a three-quarter view from about 30° above (like the board sprites in samples/), feet / base at the bottom centre"
    part = "a separate cut-out part on its own transparent canvas, three-quarter side view facing RIGHT, so code can chain and animate the parts"
    fx = "soft particle sprite, transparent background, centred, mostly white / greyscale so the game can tint it (unless a colour is named)"
    L_ = [
        ("tex_basalt", "Basalt ground", T, [1024, 1024], "the main ground: black basalt rock with fine cracks and a little grit. " + tex),
        ("tex_ash", "Ash fields", T, [1024, 1024], "grey-black volcanic ash with soft ripples and small pebbles. " + tex),
        ("tex_crust", "Glowing crust", T, [1024, 1024], "black-glass lava crust broken into plates, thin glowing orange-red cracks between them. " + tex),
        ("tex_lava", "Molten lava", T, [1024, 1024], "flowing molten lava, bright orange and ember yellow with darker cooling streaks. " + tex),
        ("tex_path", "Path stone", T, [1024, 1024], "the run path's surface: warm, worn, lighter stone slabs (clearly readable against the dark ground). " + tex),
        ("tex_cliff", "Cliff rock", T, [1024, 1024], "a steep basalt cliff face with vertical columns, for slopes and crater walls. " + tex),
        ("decal_crater", "Crater", D, [1024, 1024], "a round impact crater with a ring of pale ash. " + dec),
        ("decal_lava_pool", "Lava pool", D, [1024, 1024], "a round pool of molten lava with a crusty black rim. " + dec),
        ("decal_fissure", "Lava fissure", D, [1024, 512], "a long glowing fissure in the ground, lava visible deep inside. " + dec),
        ("prop_volcano_small", "Little volcano", P, [1024, 1024], "a little cone volcano, glowing crater on top, lava trickles down one side; NO smoke (the game adds the smoke particles). " + prop),
        ("prop_volcano_backdrop", "Volcano range", P, [2048, 1024], "a wide range of big volcanoes for the horizon behind the planet's curve, one erupting softly; NO smoke. " + prop),
        ("prop_basalt_columns", "Basalt columns", P, [1024, 1024], "a cluster of hexagonal basalt columns of different heights. " + prop),
        ("prop_boulder_a", "Boulder", P, [512, 512], "a single black boulder with a glowing orange vein. " + prop),
        ("prop_boulder_b", "Rock pile", P, [512, 512], "a small pile of three basalt rocks. " + prop),
        ("prop_obsidian_shards", "Obsidian shards", P, [512, 512], "sharp black-glass obsidian shards sticking out of the ground, glossy highlights. " + prop),
        ("prop_charred_tree", "Charred tree", P, [1024, 1024], "a dead charred tree, glowing embers in its cracks. " + prop),
        ("prop_ore_geyser", "Ore geyser", P, [1024, 1024], "a small lava geyser vent with glowing orange ore nuggets around it (the spurt itself is a particle). " + prop),
        ("prop_magma_forge", "Magma forge", P, [1024, 1024], "an abandoned stone forge with a lava-filled basin and leather bellows. " + prop),
        ("prop_fossil_ribs", "Fossil ribs", P, [1024, 1024], "the giant blackened rib cage of an ancient beast half buried in ash. " + prop),
        ("prop_steam_vent", "Steam vent", P, [512, 512], "a small cracked vent in the ground with a glowing mouth (the steam is a particle). " + prop),
        ("prop_fire_crystal", "Fire crystal", P, [512, 512], "a glowing orange-red crystal cluster, a light source in the night. " + prop),
        ("worm_head", "Fire worm: head", L, [512, 512], "the head of a long fire worm crawling across the lava fields: cute but wild, ember eyes, a flaming crest. " + part),
        ("worm_segment", "Fire worm: body segment", L, [512, 512], "one round body segment of the same fire worm (repeated 5–8 times by the game), glowing seams. " + part),
        ("worm_tail", "Fire worm: tail", L, [512, 512], "the tail end of the same fire worm, a little flame at the tip. " + part),
        ("worm_preview", "Fire worm: assembled", L, [1024, 512], "the whole fire worm assembled from the head, 6 segments and the tail, crawling in a gentle S-curve (for review only). " + part),
        ("bat_wings_up", "Ember bat: wings up", L, [512, 512], "a small ember bat flying, wings up. Same bat as wings down. " + part),
        ("bat_wings_down", "Ember bat: wings down", L, [512, 512], "the same ember bat, wings down (the game swaps the two). " + part),
        ("crab_step_a", "Obsidian crab: step A", L, [512, 512], "a small black-glass crab walking, left legs forward (an ambient critter). " + part),
        ("crab_step_b", "Obsidian crab: step B", L, [512, 512], "the same crab, right legs forward (the game swaps the two). " + part),
        ("fx_smoke", "Smoke puff", F, [256, 256], "one soft, round smoke puff. " + fx),
        ("fx_ember", "Ember spark", F, [128, 128], "a tiny glowing ember spark, orange-yellow core. " + fx),
        ("fx_flame", "Flame", F, [256, 256], "a single flame tongue. " + fx),
        ("fx_glow", "Soft glow", F, [256, 256], "a soft round glow fading to transparent at the edges. " + fx),
        ("fx_ash", "Ash flake", F, [128, 128], "a small falling ash flake. " + fx),
        ("fx_lava_splash", "Lava splash", F, [256, 256], "a small splash of molten lava droplets, orange. " + fx),
        ("sky_lava", "Lava sky", "sky", [2048, 1024], "the space sky above the lava planet: dark with a red-orange nebula glow and stars, seamless left to right (it wraps around)."),
        ("atmosphere_rim", "Atmosphere rim", "sky", [1024, 1024], "the planet's hot atmosphere seen at its edge: a soft orange-red ring glow on transparent (drawn around the planet's horizon)."),
        ("concept_lava_level", "Concept: the 3D lava level", "concept", [1080, 2400],
         "the TARGET LOOK, portrait 1080×2400, no UI: the game camera looks down at about 45° along the run path that winds over the curved "
         "lava planet; the worm hero on the light stone path, basalt ground, glowing cracks and lava rivers beside the path, a little volcano "
         "smoking, the fire worm crawling, embers drifting; the planet's curve and the volcano range at the top against the nebula sky; warm "
         "rim light from the lava, cool blue from space. Lower third darker (the game's UI covers it)."),
    ]
    b = next(x for x in BIO.BIOMES if x["id"] == "lava")
    return [{"id": i, "name": n, "kind": k, "size": sz, "visual": v, **biome_ctx(b)} for i, n, k, sz, v in L_]


def lava_samples():
    art = os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art")
    files = ["Slice/Battle/battle_lava_side.png", "Slice/Battle/battle_lava_boss.png", "Boards/lava/background.png", "Board/Tiles/lava_01.png",
             "Board/Tiles/lava_05.png", "Board/Tiles/lava_09.png", "Run/Props/lava_bridge.png", "Enemies/ember_imp.png", "Enemies/magma_slug.png",
             "Enemies/cinder_hound.png", "Enemies/boss_magma_tyrant.png"]
    return [os.path.join(art, f) for f in files if os.path.exists(os.path.join(art, f))]


# ---------------------------------------------------------------- 3D biome levels (the lava template, owner 2026-12-03)
# What the 3D board uses, learned from the lava pack: 6 ground textures (the terrain shader blends them by masks), 3 flat decals,
# standing props in groups (several variants each), a lit landmark, critters as ONE pose each (code animates them; say which way
# the art faces), particle sprites (the glow ROUND and soft, never a star), the sky. No body-part chains, no animation frame pairs,
# no horizon backdrops (the generated terrain and its volcanoes / landmarks make the horizon).
BIOME_3D = {
    "toxic_swamp": dict(
        tex=dict(ground="dark bog mud with wet sheen, roots and small puddles", ground2="mossy peat with clumps of sickly green moss",
                 crust="cracked dried-out mud with thin toxic-green cracks glowing faintly", liquid="bubbling toxic green slime, glowing, with darker swirls",
                 path="the run path's surface: old wooden boardwalk planks lashed together, lighter and readable against the mud",
                 cliff="a steep wall of packed peat and roots with green drips, for slopes and bank walls"),
        decals=[("decal_bog_hole", "a round bog hole with murky water and a ring of reeds"), ("decal_slime_pool", "a round pool of bubbling toxic green slime with a muddy rim"),
                ("decal_toxic_crack", "a long crack in the mud oozing glowing green slime")],
        props=[("boulder", 6, "a mossy swamp rock (variant {k})"), ("light", 6, "a cluster of glowing toxic mushrooms, bright green caps (variant {k}): a light source"),
               ("vent", 4, "a bubbling gas vent in the mud with a glowing green mouth (variant {k}; the gas is a particle)"),
               ("flora", 6, "a swamp plant: cattails, poison flowers, carnivorous pods, hanging moss (variant {k})"),
               ("shards", 3, "a cluster of rotten twisted roots sticking out of the mud (variant {k})"),
               ("columns", 2, "a group of old dead tree stumps of different heights (variant {k})"),
               ("tree", 2, "a dead swamp tree with hanging moss and glowing fungus (variant {k})"),
               ("landmark", 1, "a small rotting witch hut on stilts with a glowing green window (the landmark the player sees from afar)")],
        critters=[("frog", "side", "a big toxic frog, warts glowing"), ("slug", "side", "a slimy poison slug"), ("dragonfly", "front", "a big swamp dragonfly flying, wings spread"),
                  ("leech", "side", "a fat swamp leech"), ("beetle", "front", "a mossy swamp beetle"), ("snake", "side", "a small swamp snake, coiled to move"),
                  ("bat", "front", "a swamp bat flying, wings spread"), ("crab", "front", "a mud crab")],
        fx=dict(smoke="a soft round puff of green-grey swamp gas", spark="a tiny glowing green spore", ash="a small drifting spore fluff",
                splash="a small splash of green slime droplets", flame="a small green will-o'-wisp flame"),
        sky="the sky above the swamp planet: dark violet with a green-tinted nebula and stars",
        light="the swamp's own lights are sickly green (slime pools, mushrooms, the hut's window); the dawn before a boss is acid green-yellow"),
    "shipwreck": dict(
        tex=dict(ground="rusty scrap metal plates and sand, scattered bolts", ground2="grey dust with half-buried cables and debris",
                 crust="scorched hull plating with glowing purple cracks", liquid="leaking purple reactor coolant, glowing, swirling",
                 path="the run path's surface: walkable steel deck plates with yellow hazard stripes at the edges, lighter than the ground",
                 cliff="a wall of stacked torn hull plates and girders, for slopes and crater walls"),
        decals=[("decal_impact", "a round impact crater in the metal plates, burnt edges"), ("decal_coolant_pool", "a round pool of glowing purple coolant with a rusty rim"),
                ("decal_hull_crack", "a long torn crack in the deck plating, purple glow deep inside")],
        props=[("boulder", 6, "a chunk of wrecked starship debris, rusty (variant {k})"), ("light", 6, "a cracked reactor core / power cell glowing purple (variant {k}): a light source"),
               ("vent", 4, "a broken pipe venting steam out of the ground (variant {k}; the steam is a particle)"),
               ("flora", 6, "alien weeds and purple glowing fungus growing out of the scrap (variant {k})"),
               ("shards", 3, "sharp torn metal sheets sticking out of the ground (variant {k})"),
               ("columns", 2, "a cluster of broken antenna masts and pylons (variant {k})"),
               ("tree", 2, "a tall bent crane arm or a broken satellite dish (variant {k})"),
               ("landmark", 1, "the half-buried bow of a giant crashed starship with blinking lights (the landmark the player sees from afar)")],
        critters=[("scrap_rat", "side", "a scrap rat with a metal tail"), ("drone", "front", "a small broken scout drone hovering, one blinking eye"),
                  ("crab", "front", "a hermit crab living in a tin can"), ("spider_bot", "front", "a small spider robot"), ("beetle", "front", "a rust beetle"),
                  ("worm", "side", "a metal-eating worm poking out of the ground"), ("moth", "front", "a purple glowing moth flying"), ("lizard", "side", "a scavenger lizard")],
        fx=dict(smoke="a soft round puff of grey steam", spark="a tiny bright electric spark, purple-white", ash="a small drifting rust flake",
                splash="a small splash of purple coolant droplets", flame="a small purple electric arc"),
        sky="the sky above the starship graveyard: dark blue-black, a purple nebula, distant wreck silhouettes, stars",
        light="purple reactor glows and blinking warning lights; the dawn before a boss is a sickly purple"),
    "gas_giant": dict(
        tex=dict(ground="dense cream-and-amber cloud tops seen from above, soft billows (the ground of floating rigs)", ground2="rust-orange storm cloud bands, swirls",
                 crust="riveted steel rig decking with rust streaks", liquid="the deep amber gas storm far below, glowing, swirling",
                 path="the run path's surface: steel catwalk grating with railings' feet at the edges, lighter than the clouds",
                 cliff="the side of a refinery platform: girders, pipes and riveted panels, for slopes"),
        decals=[("decal_cloud_hole", "a round hole in the clouds showing the glowing storm below"), ("decal_fuel_pool", "a round puddle of spilled glowing fuel on decking"),
                ("decal_lightning_scar", "a long scorched lightning scar across the deck")],
        props=[("boulder", 6, "a cluster of fuel barrels and crates (variant {k})"), ("light", 6, "a glowing amber gas lamp / beacon (variant {k}): a light source"),
               ("vent", 4, "a gas exhaust chimney puffing (variant {k}; the smoke is a particle)"),
               ("flora", 6, "floating gas-plant bladders and balloon pods tethered to the deck (variant {k})"),
               ("shards", 3, "a tangle of bent pipes (variant {k})"), ("columns", 2, "a cluster of refinery towers of different heights (variant {k})"),
               ("tree", 2, "a tall derrick crane (variant {k})"),
               ("landmark", 1, "a big floating refinery rig on balloons with flames on its stacks (the landmark the player sees from afar)")],
        critters=[("sky_ray", "front", "a manta-like sky ray gliding, wings spread"), ("puffer", "front", "a floating gas puffer creature"), ("gull", "front", "a rig gull flying"),
                  ("mechanic_bot", "side", "a small mechanic robot rolling on one wheel"), ("rat", "side", "a deck rat"), ("jelly", "front", "a floating sky jellyfish, glowing"),
                  ("beetle", "front", "a brass beetle"), ("drone", "front", "a cargo drone hovering")],
        fx=dict(smoke="a soft round puff of amber gas", spark="a tiny glowing amber ember", ash="a small drifting cloud wisp",
                splash="a small burst of glowing fuel droplets", flame="a small gas flame"),
        sky="the sky above the gas giant: amber and rust bands on the horizon, the giant's rings, stars above",
        light="warm amber lamps and gas flames; the dawn before a boss is a burning storm orange"),
    "cloud_islands": dict(
        tex=dict(ground="short frosty grass with small white flowers, seen from above", ground2="soft white cloud fluff and snow drift",
                 crust="pale blue-white ice with fine cracks", liquid="a deep sea of white cloud far below, sunlit, slowly rolling",
                 path="the run path's surface: pale gold stone tiles, worn, lighter than the grass",
                 cliff="the rocky cliff side of a floating island with hanging roots and ice, for slopes"),
        decals=[("decal_cloud_hole", "a round gap in the island ground showing clouds far below"), ("decal_frost_pond", "a round frozen pond, light blue ice"),
                ("decal_wind_cracks", "a long crack in the ground with frost crystals")],
        props=[("boulder", 6, "a pale rock with frost (variant {k})"), ("light", 6, "a glowing ice crystal cluster, pale blue (variant {k}): a light source"),
               ("vent", 4, "a small wind spout blowing up from a crack (variant {k}; the wind is a particle)"),
               ("flora", 6, "sky flowers, frosty shrubs, wind chime plants (variant {k})"),
               ("shards", 3, "sharp ice shards (variant {k})"), ("columns", 2, "ancient pale gold stone pillars, some broken (variant {k})"),
               ("tree", 2, "a windswept pine with frost (variant {k})"),
               ("landmark", 1, "a floating rock island held by frozen chains, a little temple on top (the landmark the player sees from afar)")],
        critters=[("sky_whale", "side", "a small cloud whale floating"), ("bird", "front", "a sky bird flying, wings spread"), ("bunny", "side", "a fluffy cloud bunny"),
                  ("goat", "side", "a mountain goat with icy horns"), ("butterfly", "front", "a frost butterfly flying"), ("penguin", "side", "a sky penguin waddling"),
                  ("beetle", "front", "a crystal beetle"), ("fox", "side", "a white snow fox")],
        fx=dict(smoke="a soft round puff of white mist", spark="a tiny glittering frost sparkle", ash="a small snowflake",
                splash="a small burst of snow powder", flame="a small pale blue spirit flame"),
        sky="the bright sky above the cloud isles: pale blue, soft clouds, a pale sun, faint stars at the top",
        light="cool, bright, pale gold sun; ice crystals glow pale blue; the dawn before a boss is a cold pink-gold"),
}


def req_biome_3d(biome_id):
    """A 3D run biome's whole pack in the lava template (owner 2026-12-03: build the first five biomes fully)."""
    d = BIOME_3D[biome_id]
    T, D, P, L, F = "ground texture", "decal", "standing prop", "creature (one pose)", "particle texture"
    tex = "seamless TILEABLE square texture seen straight from above (orthographic), soft even light, no baked shadows, no objects"
    dec = "seen straight from above, transparent edges that fade into the ground (it is laid onto the generated surface)"
    prop = "standing 2D cut-out, transparent background, seen in a three-quarter view from about 30° above (like the board sprites in samples/), base at the bottom centre"
    fxs = "soft particle sprite, transparent background, centred, mostly light / greyscale so the game can tint it (unless a colour is named)"
    out = []
    names = dict(ground="Ground", ground2="Ground variation", crust="Accent ground", liquid="Hazard liquid", path="Path surface", cliff="Cliff rock")
    for k, v in d["tex"].items():
        out.append(("tex_" + k, names[k], T, [1024, 1024], v + ". " + tex))
    for i, v in d["decals"]:
        out.append((i, i.replace("decal_", "").replace("_", " ").title(), D, [1024, 1024] if "crack" not in i and "scar" not in i else [1024, 512], v + ". " + dec))
    for g, n, v in d["props"]:
        for k in range(1, n + 1):
            out.append(("prop_%s_%d" % (g, k) if n > 1 else "prop_" + g, "%s %d" % (g.title(), k), P, [512, 512] if g in ("boulder", "shards", "flora", "vent", "light") else [1024, 1024],
                        v.format(k=k) + ". Each variant clearly different in shape. " + prop))
    for i, view, v in d["critters"]:
        facing = "SIDE view, facing RIGHT (head to the right)" if view == "side" else "FRONT three-quarter view, facing the camera"
        out.append(("creature_" + i, i.replace("_", " ").title(), L, [512, 512], v + ": an ambient critter, small and cute but of this world; " + facing +
                    "; ONE pose (the game animates it in code: bounce, squash, flips it when it walks left). Transparent background, base at the bottom centre."))
    out += [("fx_smoke", "Smoke puff", F, [256, 256], d["fx"]["smoke"] + ". " + fxs), ("fx_spark", "Spark", F, [128, 128], d["fx"]["spark"] + ". " + fxs),
            ("fx_glow", "Soft glow", F, [256, 256], "a soft ROUND glow, brightest in the middle, fading evenly to fully transparent at the edges; a disc, NOT a star or sparkle. " + fxs),
            ("fx_drift", "Drifting flake", F, [128, 128], d["fx"]["ash"] + ". " + fxs), ("fx_splash", "Splash", F, [256, 256], d["fx"]["splash"] + ". " + fxs),
            ("fx_flame", "Flame", F, [256, 256], d["fx"]["flame"] + ". " + fxs),
            # the zone system (owner 2026-12-04): the fluid's own particles and a second ground for the feature zones
            ("fx_bubble", "Fluid bubble", F, [256, 256], "a bubble or burst rising out of the biome's liquid (" + d["tex"]["liquid"] + "), popping. " + fxs),
            ("fx_vapour", "Fluid vapour", F, [256, 256], "a soft wisp of the vapour, mist or haze hanging over the biome's liquid. " + fxs),
            ("tex_zone", "Zone ground", T, [1024, 1024], "a second ground for the biome's feature zones, clearly different from tex_ground but of the same world. " + tex),
            ("sky_" + biome_id, "Sky", "sky", [1080, 2400], d["sky"] + "; portrait, the lower half fading darker (the planet covers it)."),
            ("concept_" + biome_id + "_level", "Concept: the 3D level", "concept", [1080, 2400],
             "the TARGET LOOK, portrait 1080×2400, no UI: the game camera looks down at about 45° along the run path winding over the gently "
             "curved planet; the worm hero on the path, the ground and its hazards beside the path, props, critters, the landmark in the "
             "distance, the sky above the horizon at the top fifth. Lighting: " + d["light"] + ". Lower third darker (the game's UI covers it).")]
    b = next(x for x in BIO.BIOMES if x["id"] == biome_id)
    # the zone plan (docs/biome-3d-pipeline.md step 0): which zone each asset serves, so nothing arrives without a zone and no
    # zone stays bare; the defining landmark must be TALL (it looms on the horizon ~130 units out)
    plan = d.get("zones")
    extra = {"zone_plan": plan} if plan else {}
    return [{"id": i, "name": n, "kind": k, "size": sz, "visual": v, **biome_ctx(b), **extra} for i, n, k, sz, v in out]


def biome_samples(biome_id):
    art = os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art")
    files = ["Lava3D/creature_boar.png", "Lava3D/creature_beetle.png", "Lava3D/fire_crystal_1.png", "Lava3D/vent_04.png", "Lava3D/flora_2.png",
             "Lava3D/boulder_05.png", "Lava3D/decal_lava_pool.png", "Lava3D/prop_volcano_small.png",
             "Slice/Battle/battle_%s_side.png" % biome_id, "Boards/%s/background.png" % biome_id]
    b = next(x for x in BIO.BIOMES if x["id"] == biome_id)
    for e in (b.get("enemies") or [])[:6]:
        eid = slug(e if isinstance(e, str) else e[0])
        files.append("Enemies/%s.png" % eid)
    return [os.path.join(art, f) for f in files if os.path.exists(os.path.join(art, f))]


def biome_3d_cat(biome_id):
    b = next(x for x in BIO.BIOMES if x["id"] == biome_id)
    return dict(title="3D run level: %s (all assets)" % b["name"], samples=lambda: biome_samples(biome_id), max_samples=20, req=lambda: req_biome_3d(biome_id),
        size=[1024, 1024], anchor="per asset (see kind)", refs=lambda: [os.path.join(ROOT, "refs/lava_3d_approved.png")] if os.path.exists(os.path.join(ROOT, "refs/lava_3d_approved.png")) else [],
        rework=False,
        notes="A biome of the 3D run, made exactly like the approved Lava Fields pack (samples/Lava3D/* and references/style/lava_3d_approved.png show "
              "it in the game): the run board lies on a gently curved 3D planet the camera looks down on at about 45°. The ground is a generated "
              "3D surface the game textures with the 6 ground textures (seamless, straight from above, fully opaque); decals lie flat on it and fade "
              "at their edges. Props and critters are 2D cut-outs standing upright on the surface, drawn in the three-quarter view of the samples, "
              "base at the bottom centre, each variant clearly different. Critters are ONE pose each; say nothing about frames. Particles are soft "
              "sprites the game tints; the glow is a ROUND soft disc (never a star). The game lights everything with a real moving sun and the "
              "biome's own light sources (" + BIOME_3D[biome_id]["light"] + "). Biome: " + b["fantasy"] + " Palette: " + b["palette"] + ". Match the "
              "cartoon style and outline of samples/. Every asset has its own canvas size in manifest.json.")


def req_zone_fluid():
    """Zone ground textures and fluid particles for the 3D run biomes (owner 2026-12-04: zones need their own ground, fluids need life)."""
    tex = "seamless TILEABLE square texture seen straight from above (orthographic), soft even light, no baked shadows, no objects, fully opaque"
    fxs = "particle sprite, transparent background, centred, in full colour as named (the game does not tint it)"
    out = [
        ("Lava3D/tex_obsidian", "Obsidian ground", "ground texture", [1024, 1024],
         "glossy black volcanic glass ground: broken obsidian plates with sharp conchoidal fractures, faint purple and deep red reflections on the "
         "glassy faces, thin dark seams between plates. " + tex),
        ("ToxicSwamp3D/tex_wet_mud", "Wet mud", "ground texture", [1024, 1024],
         "wet glistening swamp mud: dark brown-olive mud with shallow water puddles that catch a soft green sheen, small footprints of ooze, "
         "a few flattened reed stalks pressed into it. " + tex),
        ("Lava3D/fx_lava_bubble", "Lava bubble", "particle texture", [256, 256],
         "a single bubble of molten lava bursting on a lava lake's surface, seen from about 45° above: a glowing orange-yellow dome splitting open, "
         "a few bright droplets flying up. " + fxs),
        ("Lava3D/fx_crust_plate", "Floating crust plate", "particle texture", [256, 256],
         "a flat plate of cooling dark lava crust floating on molten lava, seen straight from above: dark grey-black, irregular rounded outline, "
         "thin glowing orange cracks across it, soft transparent edge. " + fxs),
        ("Lava3D/fx_heat", "Heat shimmer", "particle texture", [256, 256],
         "a soft wavy wisp of rising heat haze over lava: very faint warm orange, mostly transparent, vertical and wavy, no hard edges. " + fxs),
        ("ToxicSwamp3D/fx_slime_bubble", "Slime bubble", "particle texture", [256, 256],
         "a single thick bubble of toxic green slime swelling and popping on a bog, seen from about 45° above: glossy lime-green dome with a "
         "highlight, a few slime droplets. " + fxs),
        ("ToxicSwamp3D/fx_mist", "Bog mist", "particle texture", [512, 256],
         "a low, wide, soft wisp of pale greenish mist drifting over a swamp: very soft, mostly transparent, horizontal, no hard edges. " + fxs),
        ("Shipwreck3D/fx_plasma_bubble", "Plasma bubble", "particle texture", [256, 256],
         "a single glowing bubble of violet plasma bursting on a plasma pool, seen from about 45° above: bright purple-pink dome splitting open, "
         "tiny bright sparks. " + fxs),
        ("Shipwreck3D/fx_arc", "Plasma arc", "particle texture", [256, 256],
         "a small crackling electric arc jumping just above a plasma pool's surface: a short bright violet-white zigzag with a soft purple glow "
         "around it. " + fxs),
    ]
    return [{"id": i, "name": n, "kind": k, "size": sz, "visual": v} for i, n, k, sz, v in out]


def req_minigames():
    """The run mini-games' art (owner 2026-12-05: "mini games are fun, request art package to make them look good"). Today every game
    is drawn from flat shapes (circles, rounded boxes, rings). Per game: its arena background and its pieces; the game places,
    scales, turns and animates them. The worm and the aliens come from the game's existing art."""
    bg = ("portrait mini-game arena background, 900 × 1100, fully opaque, no characters, no text, no UI; calm in the middle "
          "where the game plays, detail towards the edges")
    pc = "single game piece on a transparent background, centred, no text, no shadow on the ground"
    G = [
        ("portal_slip", "Portal Slip", "a portal ring pulses open and shut; the player taps while it is fully open to slip the worm through",
         [("portal_ring", "portal ring, fully open: a glowing round space portal with a bright outline and swirling inside", [512, 512])]),
        ("comet_catch", "Comet Catch", "comets streak down across the sky; the worm moves along the ground to eat the icy ones and dodge the fiery ones",
         [("comet_icy", "icy comet: a light blue ice rock with a short frosty tail pointing up", [256, 256]),
          ("comet_fiery", "fiery comet: an orange-red burning rock with a short fiery tail pointing up", [256, 256])]),
        ("saucer_landing", "Saucer Landing", "the player drags a wobbling saucer onto a landing pad while solar wind pushes it sideways",
         [("saucer", "small flying saucer seen from the side", [384, 256]), ("landing_pad", "landing pad seen from the side, flat top", [512, 192])]),
        ("clock_stopper", "Clock Stopper", "a broken time-clock spins its hand; the player taps to stop it on the glowing target hour",
         [("clock_face", "round clock face with 12 hour marks, slightly broken and cracked, no hand", [768, 768]),
          ("clock_hand", "single clock hand pointing straight up, its pivot at the bottom centre of the canvas", [128, 512])]),
        ("wormhole_dash", "Wormhole Dash", "the worm races down a wormhole with two lanes, grabbing coins and dodging asteroids",
         [("asteroid", "asteroid: a grey-brown space rock", [256, 256])]),
        ("shield_parry", "Shield Parry", "coloured alien shots fly at the worm; the player taps the shield of the same colour as the shot",
         [("shield_red", "red energy shield button, wide rounded", [256, 160]), ("shield_cyan", "cyan energy shield button, wide rounded", [256, 160]),
          ("shield_gold", "gold energy shield button, wide rounded", [256, 160]),
          ("shot_red", "red alien energy shot", [128, 128]), ("shot_cyan", "cyan alien energy shot", [128, 128]), ("shot_gold", "gold alien energy shot", [128, 128])]),
        ("slingshot_spore", "Slingshot Spore", "the player pulls a spore back in a slingshot and flings it at aliens on floating platforms",
         [("slingshot", "wooden slingshot standing upright, empty", [256, 384]), ("spore", "round spore ball", [128, 128]),
          ("platform", "small floating rock platform, flat top", [384, 160])]),
        ("asteroid_slice", "Asteroid Slice", "rocks are hurled up through the frame; the player swipes to slice them",
         [("rock", "space rock, whole", [256, 256]), ("rock_half_left", "left half of the same rock, cut straight", [256, 256]),
          ("rock_half_right", "right half of the same rock, cut straight", [256, 256])]),
        ("jelly_stack", "Jelly Stack", "an alien jelly block swings above a tower; the player drops it to stack the tower",
         [("jelly_block", "rectangular jelly block, wide and flat, translucent, the game stretches it horizontally", [512, 160]),
          ("tower_base", "tower base the first block stands on", [512, 192])]),
        ("signal_echo", "Signal Echo", "four aliens blink a signal; the player taps them back in the same order",
         [("pad_green", "round glowing floor pad, green", [384, 384]), ("pad_pink", "round glowing floor pad, pink", [384, 384]),
          ("pad_cyan", "round glowing floor pad, cyan", [384, 384]), ("pad_gold", "round glowing floor pad, gold", [384, 384])]),
        ("fossil_flip", "Fossil Flip", "16 cards from a time rift hide 8 pairs of prehistoric fossils; the player flips two at a time",
         [("card_back", "card back with a time-rift swirl", [256, 320])] +
         [("fossil_%d" % i, "card front: a prehistoric fossil (each of the 8 fronts a different fossil)", [256, 320]) for i in range(1, 9)]),
        ("codebreaker_hatch", "Codebreaker Hatch", "the player cracks a vault hatch's 4-colour code with colour pegs",
         [("hatch", "round vault hatch, closed", [768, 768])] +
         [("peg_%s" % c, "%s code peg, round gem" % c, [128, 128]) for c in ("red", "gold", "green", "cyan", "purple", "pink")]),
        ("odd_alien_out", "Odd Alien Out", "a grid of near-identical aliens, one different; the player taps the odd one",
         []),
        ("slot_pod", "Slot Pod", "an alien slot pod with 3 reels and 6 symbols; the player stops each reel",
         [("slot_machine", "alien slot machine with 3 empty reel windows, front view", [768, 768])] +
         [("symbol_%d" % i, "slot symbol (each of the 6 different, alien themed)", [192, 192]) for i in range(1, 7)]),
    ]
    out = []
    for gid, name, what, pieces in G:
        out.append({"id": gid + "_bg", "name": name + " background", "kind": "arena background", "size": [900, 1100],
                    "visual": "%s. The game: %s. %s" % (name, what, bg), "game_path": "Minigames/%s/bg" % gid})
        for pid, v, sz in pieces:
            out.append({"id": gid + "_" + pid, "name": name + ": " + pid.replace("_", " "), "kind": "game piece", "size": sz,
                        "visual": "%s for %s. %s" % (v, name, pc), "game_path": "Minigames/%s/%s" % (gid, pid)})
    return out


def minigame_samples():
    art = os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art")
    fs = ["Hero/worm_still.png", "Run/Props/campfire_big.png"] + ["Aliens/" + f for f in sorted(os.listdir(os.path.join(art, "Aliens")))[:4] if f.endswith(".png")]
    return [os.path.join(art, f) for f in fs if os.path.exists(os.path.join(art, f))]


def req_city_3d():
    """The City as a 3D planet (owner 2026-12-03): a flat, raw planet like the cutscenes; kept simple, the buildings carry the look."""
    T, D, P, F = "ground texture", "decal", "standing prop", "particle texture"
    tex = "seamless TILEABLE square texture seen straight from above (orthographic), soft even light, no baked shadows, no objects"
    dec = "seen straight from above, transparent edges that fade into the ground (it is laid onto the planet surface)"
    prop = "standing 2D cut-out, transparent background, seen in a three-quarter view from about 30° above, base at the bottom centre"
    fxs = "soft particle sprite, transparent background, centred, mostly light / greyscale so the game can tint it"
    out = [
        ("tex_ground", "Raw planet ground", T, [1024, 1024], "the raw ground of the home planet as in the cutscenes (references/): dusty ochre-violet soil with small pebbles, flat and calm. " + tex),
        ("tex_ground2", "Ground variation", T, [1024, 1024], "the same raw ground with darker patches, fine cracks and scattered small stones, to break up the repeat. " + tex),
        ("tex_land", "Settled land", T, [1024, 1024], "the city's built-up land: packed, levelled earth with faint tyre and footprint marks, a little lighter and tidier than the raw ground (buildings stand on it). " + tex),
        ("tex_street", "Street", T, [1024, 1024], "the city's streets and paths: worn flagstones / packed gravel the aliens walk on, readable against the settled land. " + tex),
        ("tex_wild", "Unopened land", T, [1024, 1024], "the land around the city not yet opened for building: rough rubble, boulders half buried, darker and wilder (it reads as \"not yours yet\"). " + tex),
        ("tex_cliff", "Rock wall", T, [1024, 1024], "a low rock wall / crater rim of the raw planet, for slopes. " + tex),
        ("decal_crater", "Crater", D, [1024, 1024], "a shallow round impact crater with a raised rim. " + dec),
        ("decal_scorch", "Scorch", D, [1024, 1024], "a scorched burn mark on the ground (the crash). " + dec),
    ]
    for k in range(1, 5):
        out.append(("prop_rock_%d" % k, "Rock %d" % k, P, [512, 512], "a raw planet rock or boulder (variant %d, each clearly different), the same ochre-violet stone. " % k + prop))
    for k in range(1, 3):
        out.append(("prop_spire_%d" % k, "Rock spire %d" % k, P, [1024, 1024], "a tall thin rock spire on the planet's edge (variant %d). " % k + prop))
    for k in range(1, 3):
        out.append(("prop_crystal_%d" % k, "Glow crystal %d" % k, P, [512, 512], "a small cluster of softly glowing cyan crystals growing from the ground (variant %d): a light source at night. " % k + prop))
    out += [("fx_dust", "Dust puff", F, [256, 256], "a soft round puff of dust. " + fxs),
            ("fx_glow", "Soft glow", F, [256, 256], "a soft ROUND glow, brightest in the middle, fading evenly to fully transparent at the edges; a disc, NOT a star or sparkle. " + fxs),
            ("sky_city", "Sky", "sky", [1080, 2400], "the sky above the home planet: deep violet with a soft nebula and stars, a moon; portrait, the lower half fading darker (the planet covers it)."),
            ("concept_city_planet", "Concept: the 3D City", "concept", [1080, 2400],
             "the TARGET LOOK, portrait 1080×2400, no UI: the camera looks down at about 45° at the City on the gently curved, flat raw planet: "
             "the plaza with the crashed saucer and campfire in the middle, buildings (samples/) standing on the settled land, streets between "
             "them, aliens walking, the rough unopened land around, rocks and a spire at the edge, the sky above the horizon at the top fifth. "
             "Real lighting: a warm sun with long soft shadows; windows and crystals glow. Lower third darker (the game's UI covers it).")]
    return [{"id": i, "name": n, "kind": k, "size": sz, "visual": v} for i, n, k, sz, v in out]


def city_3d_samples():
    art = os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art")
    files = ["City/Buildings/bp_city_plaza.png", "City/Buildings/bp_laboratory.png", "City/Buildings/bp_biomass_farm.png", "City/Buildings/bp_forge.png",
             "City/Buildings/bp_grain_farm.png", "City/Buildings/bp_command_spire.png", "Story/Crash/pod_relaxed.png", "Lava3D/boulder_05.png",
             "Lava3D/decal_lava_pool.png", "Aliens/alien_blorp.png"]
    return [os.path.join(art, f) for f in files if os.path.exists(os.path.join(art, f))]


def city_3d_refs():
    art = os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art")
    refs = [os.path.join(art, "Story/Crash/ground.png"), os.path.join(art, "Story/City/valley.png"), os.path.join(ROOT, "refs/lava_3d_approved.png")]
    return [r for r in refs if os.path.exists(r)]


# ---------------------------------------------------------------- categories

# ---- legacy art refresh (owner 2026-12-04, review of the legacy art page: "queue for a chatgpt refresh") ----------------------------
# Every asset still in its pre-ChatGPT version that the game uses, except what already has a high-quality replacement (kit v3 / the
# modular tiles and bars / the v2 kit pieces mapped to v3) and the loading background. Each item's own sprite is its sample: redraw it.
LEGACY_REFRESH = {
    # owner 2026-12-04: Burrow Horror, Grub Mother and Null Wraith delivered (approved batch 01), Rift Echo confirmed as it is
    # owner 2026-12-05: Stalker Prime delivered (approved batch 04)
    "legacy_creatures": [("Sidekicks", "sk_drone", "sidekick drone (flies beside the worm in battle)"),
        ("Run/Characters", "black_marketeer", "run event character: the black-market trader"), ("Run/Characters", "camp_cook", "run event character: the campfire cook"),
        ("Run/Characters", "cursed_vendor", "run event character: the cursed vendor"), ("Run/Characters", "shopkeeper", "run shop: the shopkeeper behind the counter")],
    "legacy_props": [("Run/Props", "abandoned_cart", "run board event prop"), ("Run/Props", "campfire_big", "run board campfire"),
        ("Run/Props", "event_shrine", "run board event marker: a shrine"), ("Run/Props", "event_wreck", "run board event marker: a wreck")] +
        [("Slice/SetPieces", n, "large set piece standing inside a loop of the run path") for n in
         ("alien_tree", "burrow_mound", "burrow_mound_2", "burrow_mound_3", "crashed_saucer", "crashed_saucer_2", "crystal_spire", "crystal_spire_2",
          "giant_mushroom", "giant_mushroom_2", "giant_mushroom_3", "portal_well", "ruined_arch", "ruined_arch_2", "time_clock", "time_clock_2")],
    "legacy_icons": [("Hub/Icons", n, "hub button icon") for n in ("challenges", "invasion", "observatory")] +
        [("Run/Icons", n, "run reward / option icon") for n in ("blessing", "coins_big", "coins_small", "curse", "heal", "max_hp", "reroll", "sale_tag", "skill_book", "tombstone")] +
        [("Summon/Icons", n, "summon event tab / reward icon") for n in ("exchange", "packs", "pass", "reactor", "shards", "star", "tasks")] +
        [("Skills", n, "run skill icon") for n in ("crit_keen", "gen_power", "gen_vitality", "sig_alien", "sig_bleed", "sig_combo", "sig_counter", "sig_fire", "sig_lightning", "sig_radiation", "sig_time")] +
        [("Status", n, "battle status effect icon") for n in ("bleed", "charm", "chill", "delay", "exposed", "freeze", "guard", "heat", "radiation", "shock", "stun")] +
        [("Slice/Hud", n, "run HUD icon") for n in ("book", "boss_rail_top", "coin", "dice", "exp", "heart", "pedestal", "skull")],
    "legacy_ui": [("Result", n, "run result screen") for n in ("banner", "crest_broken", "crown")] +
        [("Hub/Scene", n, "home screen sky behind the planet") for n in ("sky_day", "sky_night")] +
        [("Ui/Kit", n, "UI kit piece") for n in ("backdrop_aliens", "backdrop_lab", "backdrop_menu", "backdrop_worm", "icon_exp", "icon_growth_fund", "icon_hp",
            "list_button", "map_node_next", "pip_gem_blue", "pip_gem_gold", "pip_gem_purple", "pip_strip", "power_plate", "slot_badge", "slot_glyph_body",
            "slot_glyph_head", "slot_glyph_legs", "slot_glyph_tail", "speed_button")],
}

ART = os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art")


def legacy_files(cat):
    """Each item's own sprite as its sample, under its full id (variants like crashed_saucer_2 are separate samples: copied to
    <tmp>/<id>/<id>.png, where sid_of keeps the whole id)."""
    tmp = tempfile.mkdtemp(prefix="legacy_")
    out = []
    for f, n, _ in LEGACY_REFRESH[cat]:
        src = os.path.join(ART, f, n + ".png")
        if not os.path.exists(src): continue
        os.makedirs(os.path.join(tmp, n), exist_ok=True)
        dst = os.path.join(tmp, n, n + ".png"); shutil.copy(src, dst); out.append(dst)
    return out


def legacy_req(cat):
    out = []
    for f, n, used in LEGACY_REFRESH[cat]:
        p = os.path.join(ART, f, n + ".png")
        if not os.path.exists(p): continue
        out.append({"id": n, "name": n.replace("_", " "), "used_for": used, "game_path": f + "/" + n, "size": list(Image.open(p).size),
                    "task": "redraw this legacy (pre-ChatGPT) art in the current quality: same subject, silhouette, framing and canvas size"})
    return out


def legacy_cat(cat, title, notes, refs):
    # rework mode: the samples ARE the legacy art to redraw (each requested item points at its own sample)
    return dict(title=title, samples=lambda: legacy_files(cat), max_samples=200, req=lambda: legacy_req(cat), size=None, anchor="as its sample",
                refs=refs, notes=notes)

CATS = {
    "city_3d_planet": dict(title="The City as a 3D planet (ground and a few props)", samples=city_3d_samples, max_samples=12, req=req_city_3d,
        size=[1024, 1024], anchor="per asset (see kind)", refs=city_3d_refs, rework=False,
        notes="The City becomes a 3D planet like the run levels (references/style/lava_3d_approved.png shows a run level in the game): the camera "
              "looks down at about 45° at a gently curved planet, real moving sun, real shadows. It is a FLAT, RAW planet like the cutscene grounds "
              "(references/style/ground.png, valley.png), calm and simple: most of the look comes from the buildings (samples/), which stand on it "
              "as 2D cut-outs. Ground textures are seamless, straight from above, fully OPAQUE; decals lie flat and fade at their edges; props "
              "stand upright, three-quarter view, base at the bottom centre. Particles are soft sprites the game tints; the glow is a ROUND disc. "
              "Match the cartoon style and outline of samples/. Every asset has its own canvas size in manifest.json."),
    **{"%s_3d_level" % b: biome_3d_cat(b) for b in ("toxic_swamp", "shipwreck", "gas_giant", "cloud_islands")},
    "minigames": dict(title="Run mini-games: arena backgrounds and game pieces (14 games)", samples=minigame_samples, max_samples=8, req=req_minigames,
        size=[512, 512], anchor="per asset (see kind)", rework=False,
        notes="The run's 14 mini-games are fun but drawn from flat shapes today (owner 2026-12-05: make them look good). Each game gets its "
              "arena background (portrait 900 × 1100, opaque) and its pieces on transparent canvases; the game moves, scales and animates "
              "them, so pieces are single still images. The worm and the aliens already exist (samples/): match their cartoon style and "
              "navy outline. Every asset has its own canvas size and its game in manifest.json."),
    "zone_fluid_3d": dict(title="3D run zones: two ground textures and fluid particles (lava, swamp, shipwreck)", samples=lambda: [os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art", f) for f in
            ("Lava3D/tex_basalt.png", "Lava3D/tex_lava.png", "Lava3D/fx_smoke.png", "Lava3D/fx_lava_splash.png", "ToxicSwamp3D/tex_ground.png", "ToxicSwamp3D/tex_liquid.png",
             "ToxicSwamp3D/fx_splash.png", "Shipwreck3D/tex_liquid.png", "Shipwreck3D/fx_spark.png") if os.path.exists(os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art", f))],
        max_samples=12, req=req_zone_fluid, size=[256, 256], anchor="per asset (see kind)", refs=lambda: [os.path.join(ROOT, "refs/lava_3d_approved.png")] if os.path.exists(os.path.join(ROOT, "refs/lava_3d_approved.png")) else [],
        rework=False,
        notes="Additions to the approved 3D run packs (samples/ shows their existing ground textures, liquids and particles; references/style/"
              "lava_3d_approved.png shows a run level in the game). Each id says its biome folder (Lava3D, ToxicSwamp3D, Shipwreck3D). Ground "
              "textures are seamless, straight from above, fully opaque, and must sit next to the pack's own textures without looking foreign. "
              "Particles are in full colour (the game does not tint these); they animate on lakes of the biome's liquid. Match the cartoon style "
              "and outline of samples/. Every asset has its own canvas size in manifest.json."),
    "lava_3d_level": dict(title="3D run level: Lava Fields (all assets)", samples=lava_samples, max_samples=20, req=req_lava_3d, size=[1024, 1024], anchor="per asset (see kind)",
        refs=lambda: [os.path.join(ROOT, "refs/current_3d_board_lava.png")] if os.path.exists(os.path.join(ROOT, "refs/current_3d_board_lava.png")) else [],
        rework=False,
        notes="The first level of the new 3D run: the run board lies on a small 3D planet the camera looks down on at about 45° (25°–65°), and the "
              "path winds over the planet's curve. The ground is a generated 3D surface the game textures with the ground textures (seamless, "
              "straight from above); decals lie flat on it. Props and creatures are 2D cut-outs standing upright on the surface, so draw them in "
              "the three-quarter view of the board sprites in samples/ (about 30° from above), base at the bottom centre. Creatures come in "
              "separate parts / frames the game animates gently; particles are soft sprites the game tints and moves. Biome: black basalt, "
              "lava orange-red, ember yellow; everything here burns. Match the cartoon style and outline of samples/ and references/style/. "
              "references/style/current_3d_board_lava.png shows the 3D board as it is now (flat, to be replaced). "
              "Exceptions to the technical defaults: every asset has its own canvas size in manifest.json (size wins over the 1024 default); "
              "ground textures, the sky and the concept are fully OPAQUE (no transparency); ground textures and the sky must tile seamlessly; "
              "decals fade to transparent at their edges."),
    "enemies_refine": dict(title="Enemies, elites and bosses: refine all + the missing ones", samples=lambda: in_game_sprites("Enemies"), max_samples=80,
        req=req_all_creatures, size=[512, 512], anchor="bottom-center",
        refs=lambda: in_game_sprites("Aliens", ["alien_nebulisk", "alien_solarch", "alien_voxorr"]),
        notes="Every creature the worm fights, per biome (biome_* fields: its fantasy and palette; one biome's creatures belong together). samples/ holds every enemy, elite and boss as the game shows it now: refine each to the current style (the newest bosses and references/style/), do not redesign it; the requested ones without a sample are new designs. Regular enemies are small and readable, elites bigger and armoured, bosses imposing and filling the frame. Face LEFT (enemies stand on the right of the battle screen)."),
    "legacy_creatures": legacy_cat("legacy_creatures", "Legacy refresh: creatures (Stalker Prime, the drone, 4 run characters)",
        "Owner review 2026-12-04: these creatures are still in their first, pre-ChatGPT version. Each one's sample in samples/ is the sprite the game "
        "shows now: redraw it in the current quality (references/style/ shows approved creatures), same character, pose and role. Elites face LEFT "
        "(they stand on the right of the battle screen); the drone faces RIGHT; the run characters face the camera. Full body, transparent "
        "background, no ground or shadow. Keep each sample's canvas size (manifest.json).",
        lambda: in_game_sprites("Enemies", ["boss_gloop_matriarch", "elite_frost_knight", "elite_reef_guardian"])),
    "legacy_props": legacy_cat("legacy_props", "Legacy refresh: run props and set pieces",
        "Owner review 2026-12-04: the props and set pieces the run board still draws in their first, pre-ChatGPT version. Redraw each sample in "
        "the current quality: same object, same three-quarter view from about 30° above, base at the bottom centre, transparent background, no "
        "cast shadow (the game adds its own). Variants (_2, _3) stay recognisably the same object with a different shape. Keep each sample's "
        "canvas size (manifest.json).", lambda: in_game_sprites("Enemies", ["elite_frost_knight"])),
    "legacy_icons": legacy_cat("legacy_icons", "Legacy refresh: icons (hub, run, summon, skills, status, HUD)",
        "Owner review 2026-12-04: icons still in their first, pre-ChatGPT version (the ones with a newer kit v3 icon are left out). Redraw each "
        "sample in the current icon quality: same meaning and main shape, chunky cartoon, navy outline, transparent background, centred, "
        "readable at 48 px. Status icons must stay distinct from each other at a glance. Keep each sample's canvas size (manifest.json).",
        lambda: in_game_kit_icons(["icon_diamond", "icon_run_coin", "icon_atk", "icon_def"])),
    "legacy_ui": legacy_cat("legacy_ui", "Legacy refresh: UI kit pieces and screen art (dedicated package)",
        "Owner review 2026-12-04: UI pieces and screen art still in their first, pre-ChatGPT version (everything with a kit v3 or modular "
        "replacement is left out, and the loading background). Redraw each sample in the current UI kit quality: same purpose, same shape and "
        "9-slice-friendly borders where the sample has them (plain edges, details in the corners), transparent background unless the sample "
        "is a full backdrop or sky. Keep each sample's canvas size exactly (manifest.json): the game slices and places them by size.",
        lambda: in_game_kit_icons(["icon_diamond", "icon_atk"])),
    "missing_creatures": dict(title="The remaining enemies: elites and bosses without art", samples=missing_creature_samples, max_samples=40,
        req=req_missing_creatures, size=[1024, 1024], anchor="bottom-center", rework=False,
        refs=lambda: [os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art/Enemies", f) for f in ("boss_gloop_matriarch.png", "boss_magma_tyrant.png", "elite_frost_knight.png", "elite_reef_guardian.png") if os.path.exists(os.path.join(REPO, "client/RogueStars/Assets/Art/Resources/Art/Enemies", f))],
        notes="The last creatures the worm fights that have no sprite of their own yet (they borrow a family member's): new designs, each in its biome "
              "(biome_* fields: fantasy and palette; samples/ shows that biome's approved creatures, which these must sit next to). Elites are "
              "bigger and armoured versions of their biome's creatures, bosses imposing and filling the frame (references/ shows approved ones). "
              "Full body, transparent background, feet at the bottom of the canvas (no ground, no shadow, no pedestal), face LEFT (enemies stand "
              "on the right of the battle screen). Match the cartoon style and outline of samples/."),
    "mounts_refine": dict(title="Mounts: refine all + the missing ones", samples=lambda: in_game_sprites("Slice/Mounts"), max_samples=20,
        req=req_all_mounts, size=[512, 512], anchor="bottom-center",
        refs=lambda: in_game_sprites("Aliens", ["alien_mercurix", "alien_voxorr"]),
        notes="Small spaceship / vehicle mounts the worm hero rides. samples/ holds every mount as the game shows it now: refine each to the current style, keep its silhouette and role; the requested ones without a sample are new designs. Every mount needs an open, EMPTY seat on top for the worm (the game places the worm separately): no pilot, no worm drawn in. Face RIGHT."),
    "aliens": dict(title="Aliens", samples=lambda: in_game_sprites("Aliens"), max_samples=40, req=req_aliens, size=[512, 512], anchor="bottom-center",
        refs=lambda: in_game_sprites("Enemies", ["boss_kraken_sovereign", "boss_phoenix", "boss_bandit_king"]),
        notes="Allied creatures that fight next to the worm hero. Cute but capable, each with one clear signature trait. Keep the names and personalities; face RIGHT (they stand on the player's side). samples/ holds every alien as the game shows it now: refine each one to the current style (references/style/, including the newest bosses), do not redesign it."),
    "city_buildings": dict(title="City buildings", samples=lambda: approved("Buildings"), req=req_buildings, size=None, anchor="bottom-center",
        notes="Isometric city buildings, each standing on its own foundation plate, as in the samples. Same isometric angle and plate size for all."),
    "enemies": dict(title="Enemies (all biomes)", samples=lambda: approved("Enemies", lambda f: "/elite_" not in f), req=lambda: req_creatures("enemies"), size=[512, 512], anchor="bottom-center",
        notes="Regular enemies of every biome. Each biome has its own palette and fantasy (see biome_* fields); creatures of one biome must look like they belong together. Face LEFT (enemies stand on the right of the battle screen)."),
    "elites": dict(title="Elites (minibosses)", samples=lambda: approved("Enemies", lambda f: "/elite_" in f), req=lambda: req_creatures("elites"), size=[512, 512], anchor="bottom-center",
        notes="Elites are stronger than regular enemies: bigger, more armoured, more menacing, but still in the same cartoon style. Face LEFT."),
    "bosses": dict(title="Bosses", samples=lambda: approved("Bosses"), req=lambda: req_creatures("bosses"), size=[512, 512], anchor="bottom-center",
        notes="The big final fight of a biome: imposing, readable, full of character, filling the frame more than elites. Face LEFT."),
    "mounts": dict(title="Mounts", samples=lambda: approved("Mounts"), req=req_mounts, size=[512, 512], anchor="bottom-center",
        notes="Small spaceship / vehicle mounts the worm hero rides. Every mount needs an open, EMPTY seat on top for the worm (the game places the worm separately). No pilot, no worm drawn in. Face RIGHT."),
    "level_backgrounds": dict(title="Level (board) environment assets", samples=lambda: uniq(approved("Board set pieces"), 6) + uniq(approved("Board ground chunks"), 4), req=req_level_backgrounds, size=None, anchor="bottom-center",
        notes="Pieces of the isometric run board, per biome: set pieces, ground chunks and scatter props. High three-quarter top-down isometric view, as in the samples. Ground chunks tile next to each other; props stand on the board without their own ground patch."),
    "level_icons": dict(title="Level icons: tile markers and events", samples=lambda: approved("Tile markers"), req=req_level_icons, size=[512, 512], anchor="center",
        notes="Board tile markers (what waits on a tile) and one illustration per biome event (shown when the event opens). Markers must read at a glance at small size; event illustrations show the scene / NPC described."),
    "currencies": dict(title="Currencies", samples=lambda: approved("Currencies") + approved("Summon & menu icons")[:4], req=req_currencies, size=[512, 512], anchor="center",
        notes="Currency icons shown at 32-90 px in resource bars, buttons and rewards. One single bold object each, no coins unless it is a coin currency, no text, no faces. Each must be instantly distinguishable from the others."),
    "backgrounds": dict(title="Backgrounds", samples=lambda: approved("UI backdrops") + approved("Home space backgrounds") + approved("Battle backgrounds"), req=req_backgrounds, size=[1080, 2400], anchor="center",
        notes="Full-screen portrait backgrounds (1080x2400). Keep the key content in the middle 1080x1600 (phones crop top and bottom). Menu backdrops stay calm and low-contrast behind UI; battle backgrounds show the biome with an open floor for the fighters, no characters."),
    "home_planet": dict(title="Home planet", samples=lambda: approved("Home planet") or approved("Planet"), req=req_home_planet, size=[512, 512], anchor="center",
        notes="The player's home planet at its 4 growth stages (shown in the middle of the home screen), plus small eye-candy ships around it."),
    "parts": dict(title="Part items (worm equipment)", samples=lambda: [], req=req_parts, size=[512, 512], anchor="center",
        notes="Equipment parts for the worm (helm, body, arm, legs, tail slots). Tiers must read Scrap -> Alloy -> Plasma -> Quantum (crude to high-tech), the role colour holds within a role, Mythics show their element. No samples exist yet: use the style references."),
    "skills": dict(title="Skill icons (all skills)", samples=skill_samples, req=req_skills, size=[512, 512], anchor="center",
        notes="One icon for EVERY skill in the game: rework the ones that have a current icon (has_current_icon), design the rest new. One bold subject per icon, same slight three-quarter view, subject about 440 px long, readable at 48 px. The family colour dominates, so one family reads as one family at a glance. The game draws the rarity frame; no frame or background."),
    "menu_icons": dict(title="Home and menu icons", samples=lambda: approved("Home tab and side icons")[:10], req=req_menu_icons, size=[512, 512], anchor="center",
        notes="Navigation and menu icons for the home screen, bottom nav and menus. Readable at 64-140 px, one bold object each, no text."),
    "missing_icons": dict(title="Missing tab icons", samples=lambda: in_game_kit_icons(["icon_quests", "icon_arena", "icon_laboratory", "icon_aliens", "icon_city", "icon_guild", "icon_runes", "icon_talents", "icon_mounts", "icon_shop"]), req=req_missing_icons, size=[512, 512], anchor="center", rework=False,
        notes="Side-rail tab icons for the quests, arena and laboratory screens. They sit next to the approved tab and side icons in samples/ and must look like the same set: readable at 64-120 px, one bold object each, no text, no frame (the game draws the tab button)."),
    "missing_skill_icons": dict(title="Missing skill icons", samples=lambda: in_game_skill_icons(10), req=req_missing_skill_icons, size=[512, 512], anchor="center", rework=False,
        notes="Run skill icons, the same set as the approved skill icons in samples/: one bold subject, slight three-quarter view, readable at 48 px, no frame or background (the game draws the rarity frame)."),
    "status_run_icons": dict(title="Status, reward and HUD icons (rework)", samples=lambda: approved("Status icons") + approved("Reward icons") + approved("HUD icons"), max_samples=40, req=req_status_run, size=[512, 512], anchor="center",
        notes="Rework of the existing status effect, reward and HUD icons into the same unified quality. Keep each icon's meaning."),
}


def contact(files, path, cell=180, cols=5):
    if not files:
        return
    rows = (len(files) + cols - 1) // cols
    im = Image.new("RGBA", (cols * cell, rows * (cell + 20)), (40, 37, 72, 255)); d = ImageDraw.Draw(im)
    for i, f in enumerate(files):
        t = Image.open(f).convert("RGBA"); t.thumbnail((cell - 10, cell - 10)); x = (i % cols) * cell; y = (i // cols) * (cell + 20)
        im.alpha_composite(t, (x + (cell - t.width) // 2, y + (cell - t.height) // 2)); d.text((x + 4, y + cell + 3), os.path.basename(f)[:28], fill=(235, 235, 245, 255))
    im.convert("RGB").save(path)


def build(cat, out_dir, template):
    c = CATS[cat]; tmp = tempfile.mkdtemp(); base = os.path.join(tmp, cat)
    os.makedirs(os.path.join(base, "samples")); os.makedirs(os.path.join(base, "references/style"))
    for n, p in STYLE.items():
        if os.path.exists(os.path.expanduser(p)):
            shutil.copy(os.path.expanduser(p), os.path.join(base, "references/style", n))
    for p in (c["refs"]() if "refs" in c else []):
        shutil.copy(p, os.path.join(base, "references/style", os.path.basename(p)))
    samples = []; seen = set()
    for f in c["samples"]():
        sid = sid_of(f)
        if sid in seen:
            continue
        seen.add(sid); dst = os.path.join(base, "samples", sid + ".png"); shutil.copy(f, dst); samples.append(dst)
        if len(samples) == c.get("max_samples", 10):
            break
    contact(samples, os.path.join(base, "samples", "contact_sheet.png"))
    size = c["size"]
    if size is None and samples:
        size = list(Image.open(samples[0]).size)
    req = c["req"]()
    sample_ids = {os.path.splitext(os.path.basename(s))[0] for s in samples}
    for r in req:
        r["output"] = f"{cat}/{r['id']}.png"; r["size"] = r.get("size", size)
        k = r.pop("sample_id", r["id"]); r["sample"] = f"samples/{k}.png" if k in sample_ids else None
    rework = [] if c.get("rework", True) is False else [{"id": s, "output": f"{cat}/{s}.png", "sample": f"samples/{s}.png", "size": size, "task": "rework this approved sample in the unified quality"}
              for s in sorted(sample_ids) if f"samples/{s}.png" not in {r["sample"] for r in req}]
    manifest = {"project": "Rogue Stars", "category": c["title"], "notes": c["notes"], "canvas": size, "anchor": c["anchor"],
                "outline_navy": "#1d1b33", "samples": sorted(os.path.basename(s) for s in samples),
                "style_references": sorted(os.listdir(os.path.join(base, "references/style"))),
                "rework_samples": rework, "requested": req, "counts": {"samples": len(samples), "requested": len(req)}}
    json.dump(manifest, open(os.path.join(base, "manifest.json"), "w"), indent=2, ensure_ascii=False)
    txt = (template.replace("{TITLE}", c["title"]).replace("{CATEGORY_NOTES}", c["notes"]).replace("{N_SAMPLES}", str(len(samples)))
           .replace("{N_REQUESTED}", str(len(req))).replace("{CANVAS}", f"{size[0]} × {size[1]}" if size else "as the samples")
           .replace("{ANCHOR}", c["anchor"]).replace("{CAT}", cat))
    if c.get("rework", True) is False:  # style anchors only: just the requested assets
        txt = re.sub(r"1\. \*\*Rework the .*?\n2\. \*\*Extrapolate to all", "1. The approved samples in `samples/` are the style anchor: do **not** redraw them.\n2. **Produce all", txt, flags=re.S)
        txt = txt.replace("Use the reworked samples as the style anchor", "Use the samples as the style anchor").replace("the reworked samples and all requested assets", "all requested assets").replace(", plus one with each sample shown before and after", ", plus one with the new icons next to the samples")
    open(os.path.join(base, "Instructions.md"), "w").write(txt)
    zp = os.path.join(out_dir, f"rogue-stars-{cat}.zip")
    with zipfile.ZipFile(zp, "w", zipfile.ZIP_DEFLATED) as z:
        for r, _, fs in os.walk(base):
            for n in fs:
                z.write(os.path.join(r, n), os.path.relpath(os.path.join(r, n), tmp))
    shutil.rmtree(tmp)
    return zp, len(samples), len(req), len(rework)


if __name__ == "__main__":
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    template = open(os.path.join(ROOT, "gpt_packages_instructions.md")).read()
    for cat in (sys.argv[2:] or list(CATS)):
        zp, ns, nr, nw = build(cat, out, template)
        print(f"{cat:20s} samples {ns:2d}  requested {nr:4d}  extra reworks {nw:2d}  {os.path.getsize(zp) // 1024} KB")
