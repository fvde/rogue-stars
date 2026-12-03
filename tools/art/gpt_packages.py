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
STYLE = {"base_worm.png": "~/AI/assets/hero/hero_worm/O_s1.png", "hero_star_knight.png": "~/AI/assets/hero-skins/hero_star_knight/O_s1.png",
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


# ---------------------------------------------------------------- categories
CATS = {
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
