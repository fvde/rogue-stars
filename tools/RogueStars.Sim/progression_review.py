#!/usr/bin/env python3
"""Worm progression review page from the simulator's --progression-review output (stdlib only).

    dotnet run --project tools/RogueStars.Sim -c Release -- --progression-review --days 730 --seeds 5 --out <dir>
    python3 tools/RogueStars.Sim/progression_review.py <dir>

Reads <dir>/progression_daily.csv, progression_threat.csv, progression_rules_*.csv and, when present,
progression_stuck.csv (the "spend only when stuck" profile, Active:Stuck) and <dir>/before/progression_daily.csv (a previous
run, shown as before → after); writes <dir>/index.html plus the aggregated tables review_checkpoints.csv, review_levels.csv,
review_value.csv, review_spend.csv, review_compare.csv and review_stuck.csv.
Medians are over seeds; "power at level n" is the Power score at the end of the day the level was first cleared.
"""
import csv, math, statistics as st, sys, collections, html, os

D = sys.argv[1]
OUT = os.path.join(D, 'index.html')
GROUPS = ["base", "worm_levels", "talents", "lab", "parts", "part_levels", "runes", "part_skills", "heroes", "mounts", "aliens"]
GNAME = {"base": "Base worm", "worm_levels": "Worm levels", "talents": "Talents", "lab": "Laboratory", "parts": "Part rarity (base stats)",
         "part_levels": "Part levels", "runes": "Runes", "part_skills": "Part skills", "heroes": "Hero", "mounts": "Mount", "aliens": "Alien squad"}
GCOL = {"base": "--c-base", "worm_levels": "--c-worm", "talents": "--c-tal", "lab": "--c-lab", "parts": "--c-parts", "part_levels": "--c-plv",
        "runes": "--c-rune", "part_skills": "--c-psk", "heroes": "--c-hero", "mounts": "--c-mount", "aliens": "--c-alien"}
PROFILES = ["Casual F2P", "Active F2P", "Active Whale"]
STUCK = "Active Stuck"  # "spend only when stuck" (Active time, F2P, hoards until a campaign level is lost)
PCOL = {"Casual F2P": "--p1", "Active F2P": "--p2", "Active Whale": "--p3", STUCK: "--p4"}
DAYS = [1, 3, 7, 14, 30, 60, 90, 180, 365, 730]
LEVELS = [5, 10, 25, 50, 75, 100, 150, 200, 250, 300, 350, 400, 450]


def rd(name): return list(csv.DictReader(open(os.path.join(D, name))))
def fl(x): return float(x) if x not in ('', None) else math.nan
def med(v):
    v = [x for x in v if not math.isnan(x)]
    return st.median(v) if v else math.nan
def fmt(v, d=0):
    if v is None or (isinstance(v, float) and math.isnan(v)): return '–'
    if abs(v) >= 1e6: return f"{v/1e6:.{1 if abs(v) < 1e8 else 0}f}M"
    if abs(v) >= 1e4: return f"{v/1e3:.0f}k"
    if abs(v) >= 1e3 and d == 0: return f"{v/1e3:.1f}k"
    return f"{v:,.{d}f}"
def esc(s): return html.escape(str(s))


daily = rd('progression_daily.csv')
threat = {int(r['level']): r for r in rd('progression_threat.csv')}
rules = {n: rd(f'progression_rules_{n}.csv') for n in ['worm_levels', 'talents', 'parts', 'runes', 'lab_research', 'lab_nodes', 'stars', 'hero_mount_levels', 'aliens']}
by = collections.defaultdict(dict)
for r in daily: by[(r['profile'], int(r['seed']))][int(r['day'])] = r
seeds = {p: sorted(s for (pp, s) in by if pp == p) for p in PROFILES + [STUCK]}
HAS_STUCK = len(seeds[STUCK]) > 0
NSEEDS = len(seeds[PROFILES[0]]); NDAYS = max(by[(PROFILES[0], seeds[PROFILES[0]][0])])


def at(p, d, k): return med([fl(by[(p, s)][d][k]) for s in seeds[p]])
def income(p, d, cur, window=14):
    d0 = max(1, d - window)
    return med([(fl(by[(p, s)][d]['earned_' + cur]) - fl(by[(p, s)][d0]['earned_' + cur])) / max(1, d - d0) for s in seeds[p]])


# ---- checkpoints -------------------------------------------------------------------------------------------
cp_rows = []
for p in PROFILES:
    for d in DAYS:
        if d > NDAYS: continue
        row = {'profile': p, 'day': d}
        for k in ['main_level', 'power', 'worm_level', 'talent_tier', 'part_rarity_avg', 'part_level_avg', 'parts_mythic_eq', 'runes_socketed', 'lab_done',
                  'hero_stars', 'hero_level', 'mount_stars', 'mount_level', 'squad_size', 'squad_stars_avg', 'spent_usd']:
            row[k] = at(p, d, k)
        # shares: median of each seed's share (sums to ~100)
        for g in GROUPS: row['pw_' + g] = at(p, d, 'pw_' + g)
        for g in GROUPS: row['share_' + g] = med([100 * fl(by[(p, s)][d]['pw_' + g]) / fl(by[(p, s)][d]['power']) for s in seeds[p]])
        for k in daily[0]:
            if k.startswith('inv_') or k.startswith('mg_'): row[k] = at(p, d, k)
        cp_rows.append(row)

# ---- levels ------------------------------------------------------------------------------------------------
def first(p, s, L):
    for d in sorted(by[(p, s)]):
        if fl(by[(p, s)][d]['main_level']) >= L: return d
    return None

maxlv = min(int(max(fl(r['main_level']) for r in daily)), max(threat))
lvl_rows = []
pooled = {}
for L in range(1, maxlv + 1):
    row = {'level': L, 'threat': fl(threat[L]['threat']), 'enemy_mult': fl(threat[L]['mult_eased'])}
    allp = []
    for p in PROFILES:
        ds, ps = [], []
        for s in seeds[p]:
            d = first(p, s, L)
            if d is not None: ds.append(d); ps.append(fl(by[(p, s)][d]['power']))
        ok = len(ds) * 2 > len(seeds[p])
        row[p + ' day'] = med(ds) if ok else math.nan
        row[p + ' power'] = med(ps) if ok else math.nan
        row[p + ' seeds'] = len(ds)
        if ok: allp += ps
    row['pooled_power'] = med(allp) if allp else math.nan
    pooled[L] = row['pooled_power']
    lvl_rows.append(row)

# fit power = a * M^b over levels 30..(last level with >=2 profiles)
pts = [(math.log(r['enemy_mult']), math.log(r['pooled_power'])) for r in lvl_rows
       if r['level'] >= 30 and not math.isnan(r['pooled_power']) and sum(not math.isnan(r[p + ' power']) for p in PROFILES) >= 2]
n = len(pts); mx = sum(x for x, _ in pts) / n; my = sum(y for _, y in pts) / n
b = sum((x - mx) * (y - my) for x, y in pts) / sum((x - mx) ** 2 for x, _ in pts); a = math.exp(my - b * mx)
for r in lvl_rows:
    r['expected_power_fit'] = a * r['enemy_mult'] ** b
    r['parity_power'] = pooled[30] * r['enemy_mult'] / fl(threat[30]['mult_eased'])
fit_max_level = max(r['level'] for r in lvl_rows if r['level'] >= 30 and not math.isnan(r['pooled_power']) and sum(not math.isnan(r[p + ' power']) for p in PROFILES) >= 2)

# walls: days spent per 10-level band, median
def band_days(p, lo, hi):
    v = []
    for s in seeds[p]:
        d0, d1 = first(p, s, lo), first(p, s, hi)
        if d0 is not None and d1 is not None: v.append(d1 - d0)
    return med(v) if len(v) * 2 > len(seeds[p]) else math.nan

def stalls(p):
    out = []
    for s in seeds[p]:
        ds = sorted(by[(p, s)]); prev = None; last = 1; best = (0, 0, 0)
        for d in ds:
            lv = fl(by[(p, s)][d]['main_level'])
            if prev is None or lv > prev:
                if prev is not None and d - last > best[0]: best = (d - last, int(prev), last)
                last = d; prev = lv
        out.append(best)
    return out

# ---- value (cost-effectiveness) ----------------------------------------------------------------------------
AVG = [('worm_levels', 'inv_biomass_worm_levels', 'Biomass'), ('talents', 'inv_biomass_talents', 'Biomass'),
       ('part_levels', 'inv_ore_part_levels', 'Ore'), ('lab', 'inv_data_lab', 'Data'), ('heroes', 'inv_heroxp_heroes', 'Hero XP'),
       ('mounts', 'inv_fuel_mounts', 'Fuel'), ('aliens', 'inv_shards_squad', 'squad alien shards')]
MG = [('Worm level', 'mg_worm_level_per_1k_biomass', 'biomass'), ('Talent rank (best)', 'mg_talent_per_1k_biomass', 'biomass'),
      ('Part level (best)', 'mg_part_level_best_per_1k_ore', 'ore'), ('Part level (average)', 'mg_part_level_avg_per_1k_ore', 'ore'),
      ('Hero level', 'mg_hero_level_per_1k_heroxp', 'hero_xp'), ('Mount level', 'mg_mount_level_per_1k_fuel', 'fuel')]
val_rows = []
for p in PROFILES:
    for d in DAYS:
        if d > NDAYS: continue
        row = {'profile': p, 'day': d}
        for g, inv, cur in AVG:
            iv = at(p, d, inv)
            row['avg_' + g] = at(p, d, 'pw_' + g) / iv * 1000 if iv and iv > 0 else math.nan
        for name, k, cur in MG:
            m = at(p, d, k)
            row['mg_' + k[3:]] = m
            row['day_' + k[3:]] = m * income(p, d, cur) / 1000 if not math.isnan(m) else math.nan
        val_rows.append(row)

# ---- spend shares -----------------------------------------------------------------------------------------
sp_rows = []
for p in PROFILES:
    for d in [30, 90, 180, 365, 730]:
        if d > NDAYS: continue
        g = lambda k: at(p, d, k)
        bio = g('spent_biomass'); ore = g('spent_ore')
        row = {'profile': p, 'day': d,
               'biomass_earned': g('earned_biomass'), 'biomass_spent': bio,
               'biomass_worm_levels': g('inv_biomass_worm_levels'), 'biomass_talents': g('inv_biomass_talents'), 'biomass_city': g('inv_biomass_city'),
               'ore_earned': g('earned_ore'), 'ore_spent': ore, 'ore_part_levels': g('inv_ore_part_levels'), 'ore_climbs': g('inv_ore_climbs'), 'ore_city': g('inv_ore_city'),
               'data_earned': g('earned_data'), 'data_lab': g('inv_data_lab'),
               'gear_earned': g('earned_gear_cores'), 'gear_spent': g('spent_gear_cores'),
               'fuel_earned': g('earned_fuel'), 'fuel_mounts': g('inv_fuel_mounts'),
               'heroxp_earned': g('earned_hero_xp'), 'heroxp_heroes': g('inv_heroxp_heroes'),
               'diamonds_earned': g('earned_diamonds'), 'diamonds_spent': g('spent_diamonds'), 'diamonds_forge': g('inv_diamonds_forge'),
               'usd': g('spent_usd')}
        sp_rows.append(row)


def write_csv(name, rows):
    with open(os.path.join(D, name), 'w', newline='') as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys())); w.writeheader()
        for r in rows: w.writerow({k: (round(v, 4) if isinstance(v, float) and not math.isnan(v) else ('' if isinstance(v, float) else v)) for k, v in r.items()})

write_csv('review_checkpoints.csv', cp_rows)
write_csv('review_levels.csv', lvl_rows)
write_csv('review_value.csv', val_rows)
write_csv('review_spend.csv', sp_rows)

# ---- SVG charts --------------------------------------------------------------------------------------------
W, H, ML, MR, MT, MB = 720, 340, 64, 120, 16, 40

def nice_log_ticks(lo, hi):
    t = []; e = math.floor(math.log10(lo))
    while 10 ** e <= hi * 1.0001:
        for m in (1, 2, 5):
            v = m * 10 ** e
            if lo <= v <= hi: t.append(v)
        e += 1
    return t

def line_chart(series, xlab, ylab, logy=False, logx=False, xmax=None, ymin=None, ymax=None, xticks=None, aria=''):
    xs = [x for s in series for x, _ in s['pts']]; ys = [y for s in series for _, y in s['pts'] if y > 0 or not logy]
    x0 = min(xs) if logx else 0; x1 = xmax or max(xs)
    y0 = ymin if ymin is not None else (min(ys) if logy else 0); y1 = ymax or max(ys) * 1.05
    def X(x): return ML + (W - ML - MR) * ((math.log(x) - math.log(x0)) / (math.log(x1) - math.log(x0)) if logx else (x - x0) / (x1 - x0))
    def Y(y): return MT + (H - MT - MB) * (1 - ((math.log(y) - math.log(y0)) / (math.log(y1) - math.log(y0)) if logy else (y - y0) / (y1 - y0)))
    o = [f'<svg viewBox="0 0 {W} {H}" role="img" aria-label="{esc(aria)}" class="chart">']
    yt = nice_log_ticks(y0, y1) if logy else [y0 + (y1 - y0) * i / 5 for i in range(6)]
    for v in yt:
        o.append(f'<line x1="{ML}" x2="{W-MR}" y1="{Y(v):.1f}" y2="{Y(v):.1f}" class="grid"/><text x="{ML-6}" y="{Y(v)+4:.1f}" class="tick" text-anchor="end">{fmt(v)}</text>')
    for v in (xticks or [x0 + (x1 - x0) * i / 6 for i in range(7)]):
        if v < x0 or v > x1: continue
        o.append(f'<line x1="{X(v):.1f}" x2="{X(v):.1f}" y1="{H-MB}" y2="{H-MB+4}" class="axis"/><text x="{X(v):.1f}" y="{H-MB+18}" class="tick" text-anchor="middle">{fmt(v)}</text>')
    o.append(f'<line x1="{ML}" x2="{W-MR}" y1="{H-MB}" y2="{H-MB}" class="axis"/>')
    o.append(f'<text x="{(ML+W-MR)/2}" y="{H-4}" class="lab" text-anchor="middle">{esc(xlab)}</text>')
    o.append(f'<text x="14" y="{MT+(H-MT-MB)/2}" class="lab" text-anchor="middle" transform="rotate(-90 14 {MT+(H-MT-MB)/2})">{esc(ylab)}</text>')
    labels = []
    for s in series:
        pts = [(x, y) for x, y in s['pts'] if (y > 0 or not logy) and x0 <= x <= x1 and y0 <= y <= y1 * 1.2]
        if not pts: continue
        d = ' '.join(f"{'M' if i == 0 else 'L'}{X(x):.1f},{Y(min(y, y1)):.1f}" for i, (x, y) in enumerate(pts))
        dash = ' stroke-dasharray="5 4"' if s.get('dash') else ''
        o.append(f'<path d="{d}" fill="none" stroke="var({s["color"]})" stroke-width="{s.get("w", 2)}"{dash}><title>{esc(s["name"])}</title></path>')
        lx, ly = pts[-1]; labels.append([Y(min(ly, y1)), X(lx), s])
    labels.sort(key=lambda l: l[0])
    for i in range(1, len(labels)):
        if labels[i][0] - labels[i - 1][0] < 13: labels[i][0] = labels[i - 1][0] + 13
    for y, x, s in labels:
        o.append(f'<circle cx="{x:.1f}" cy="{Y(s["pts"][-1][1]) if s["pts"][-1][1] <= y1 else y:.1f}" r="3" fill="var({s["color"]})"/>'
                 f'<text x="{W-MR+8}" y="{y+4:.1f}" class="slab" fill="var({s["color"]})">{esc(s["name"])}</text>')
    o.append('</svg>')
    return ''.join(o)

def stacked_share(p):
    w, h, ml, mr, mt, mb = 340, 220, 34, 8, 10, 30
    days = [d for d in range(1, NDAYS + 1) if d <= 14 or d % 7 == 0 or d == NDAYS]
    xs = lambda d: ml + (w - ml - mr) * math.log(d) / math.log(NDAYS)
    ys = lambda v: mt + (h - mt - mb) * (1 - v / 100)
    shares = {d: [med([100 * fl(by[(p, s)][d]['pw_' + g]) / fl(by[(p, s)][d]['power']) for s in seeds[p]]) for g in GROUPS] for d in days}
    for d in days:
        t = sum(shares[d]); shares[d] = [v * 100 / t for v in shares[d]]
    o = [f'<svg viewBox="0 0 {w} {h}" role="img" aria-label="Power share by source, {esc(p)}" class="chart small">']
    lower = {d: 0 for d in days}
    for gi, g in enumerate(GROUPS):
        top = [(xs(d), ys(lower[d] + shares[d][gi])) for d in days]
        bot = [(xs(d), ys(lower[d])) for d in reversed(days)]
        path = 'M' + ' L'.join(f'{x:.1f},{y:.1f}' for x, y in top + bot) + ' Z'
        o.append(f'<path d="{path}" fill="var({GCOL[g]})" stroke="var(--bg)" stroke-width="0.6"><title>{esc(GNAME[g])}</title></path>')
        for d in days: lower[d] += shares[d][gi]
    for v in (0, 50, 100): o.append(f'<text x="{ml-4}" y="{ys(v)+4:.1f}" class="tick" text-anchor="end">{v}%</text>')
    for d in (1, 7, 30, 90, 365, 730):
        if d <= NDAYS: o.append(f'<text x="{xs(d):.1f}" y="{h-mb+16}" class="tick" text-anchor="middle">d{d}</text>')
    o.append('</svg>')
    return ''.join(o)

# power over days
ch_power = line_chart([{'name': p, 'color': PCOL[p], 'pts': [(d, at(p, d, 'power')) for d in range(1, NDAYS + 1) if d <= 30 or d % 5 == 0]} for p in PROFILES],
                      'account day', 'Power (median)', aria='Power by account day per profile')
# expected power per level
lv_series = [{'name': p, 'color': PCOL[p], 'pts': [(r['level'], r[p + ' power']) for r in lvl_rows if not math.isnan(r[p + ' power']) and r['level'] >= 3]} for p in PROFILES]
lv_series.append({'name': 'expected (fit)', 'color': '--fg', 'dash': True, 'w': 1.5, 'pts': [(r['level'], r['expected_power_fit']) for r in lvl_rows if r['level'] >= 30]})
lv_series.append({'name': 'threat parity', 'color': '--muted', 'dash': True, 'w': 1.5, 'pts': [(r['level'], r['parity_power']) for r in lvl_rows if r['level'] >= 30 and r['parity_power'] < 1e6]})
ch_level = line_chart(lv_series, 'main level (first clear)', 'Power when first cleared', logy=True, ymin=1000, ymax=1e6,
                      xticks=[0, 50, 100, 200, 300, 400, 500, 600], aria='Power at first clear by main level vs expected and threat parity')
# days to reach a level
ch_days = line_chart([{'name': p, 'color': PCOL[p], 'pts': [(r['level'], r[p + ' day']) for r in lvl_rows if not math.isnan(r[p + ' day'])]} for p in PROFILES],
                     'main level', 'account day first cleared', xticks=[0, 50, 100, 200, 300, 400, 500, 600], aria='Account day each main level is first cleared')
# marginal value over days (Active F2P)
mg_series = []
for (name, k, cur), col in zip(MG[:3] + MG[4:], ['--c-worm', '--c-tal', '--c-plv', '--c-hero', '--c-mount']):
    pts = [(d, at('Active F2P', d, k)) for d in range(1, NDAYS + 1) if (d <= 30 or d % 5 == 0)]
    pts = [(d, v) for d, v in pts if not math.isnan(v) and v > 0]
    mg_series.append({'name': name.replace(' (best)', ''), 'color': col, 'pts': pts})
ch_mg = line_chart(mg_series, 'account day (Active F2P)', 'Power per 1 000 of its currency', logy=True, ymin=0.05, ymax=300, aria='Marginal power per 1000 currency, Active F2P')

# ---- HTML --------------------------------------------------------------------------------------------------
R = rules
wl = {int(r['level']): r for r in R['worm_levels']}
tal = {int(r['tier']): r for r in R['talents']}
labr = R['lab_research']
lab_cost = {(int(r['tier']), int(r['level'])): (fl(r['hours']), int(r['data'])) for r in labr}
lab_maxtier = max(t for t, _ in lab_cost)
lab_total_data = sum(int(r['data_total']) for r in R['lab_nodes']); lab_hours = sum(fl(r['hours_total']) for r in R['lab_nodes'])
lab_stat = [r for r in R['lab_nodes'] if r['kind'] == 'Stat']; lab_weighted = [r for r in lab_stat if r['power_weighted'] == 'True']
parts = {r['name']: r for r in R['parts']}
stars = {int(r['stars']): r for r in R['stars']}
hml = {int(r['level']): r for r in R['hero_mount_levels']}

def t_ck(p):
    rows = [r for r in cp_rows if r['profile'] == p]
    h = ['<div class="tw"><table><thead><tr><th>Day</th><th>Main lvl</th><th>Power</th>' + ''.join(f'<th title="{esc(GNAME[g])}"><i class="sw" style="background:var({GCOL[g]})"></i>{esc(GNAME[g].split(" (")[0])}</th>' for g in GROUPS) + '<th>$ spent</th></tr></thead><tbody>']
    for r in rows:
        h.append(f'<tr><td>{r["day"]}</td><td>{fmt(r["main_level"])}</td><td><b>{fmt(r["power"])}</b></td>' + ''.join(
            f'<td class="{"hi" if r["share_"+g] >= 20 else ("lo" if r["share_"+g] < 1 else "")}">{r["share_"+g]:.0f}%</td>' for g in GROUPS) + f'<td>{fmt(r["spent_usd"])}</td></tr>')
    h.append('</tbody></table></div>')
    return ''.join(h)

def t_state():
    h = ['<div class="tw"><table><thead><tr><th>Profile</th><th>Day</th><th>Worm lvl</th><th>Talent tier</th><th>Part rarity avg</th><th>Part lvl avg</th><th>Mythics eq.</th><th>Runes</th><th>Lab levels</th><th>Hero ★ / lvl</th><th>Mount ★ / lvl</th><th>Squad / ★ avg</th></tr></thead><tbody>']
    rn = ['Common', 'Rare', 'Epic', 'Legendary', 'Mythic', 'M+1', 'M+2', 'M S', 'M S+1', 'M S+2', 'M SS']
    for r in cp_rows:
        if r['day'] not in (7, 30, 90, 180, 365, 730): continue
        h.append(f'<tr><td>{esc(r["profile"])}</td><td>{r["day"]}</td><td>{fmt(r["worm_level"])}</td><td>{fmt(r["talent_tier"])}</td><td>{r["part_rarity_avg"]:.1f} <span class="mut">({rn[int(round(r["part_rarity_avg"]))]})</span></td>'
                 f'<td>{fmt(r["part_level_avg"])}</td><td>{fmt(r["parts_mythic_eq"])}</td><td>{fmt(r["runes_socketed"])}</td><td>{fmt(r["lab_done"])}</td>'
                 f'<td>{fmt(r["hero_stars"])} / {fmt(r["hero_level"])}</td><td>{fmt(r["mount_stars"])} / {fmt(r["mount_level"])}</td><td>{fmt(r["squad_size"])} / {r["squad_stars_avg"]:.1f}</td></tr>')
    h.append('</tbody></table></div>')
    return ''.join(h)

def pct(a, b): return '–' if not b or math.isnan(a) or math.isnan(b) else f"{100*a/b:.0f}%"

def t_spend():
    h = ['<div class="tw"><table><thead><tr><th>Profile</th><th>Day</th><th>Biomass spent</th><th>→ worm lvls</th><th>→ talents</th><th>→ City</th><th>Ore spent</th><th>→ part lvls</th><th>→ Mythic climbs</th><th>→ City</th><th>→ other*</th><th>Ore unspent</th><th>Data earned / to Lab</th><th>Fuel earned / to mounts</th><th>Hero XP earned / to heroes</th><th>Diamonds earned</th></tr></thead><tbody>']
    for r in sp_rows:
        oth = r['ore_spent'] - r['ore_part_levels'] - r['ore_climbs'] - r['ore_city']
        h.append(f'<tr><td>{esc(r["profile"])}</td><td>{r["day"]}</td><td>{fmt(r["biomass_spent"])}</td><td>{pct(r["biomass_worm_levels"], r["biomass_spent"])}</td><td>{pct(r["biomass_talents"], r["biomass_spent"])}</td><td>{pct(r["biomass_city"], r["biomass_spent"])}</td>'
                 f'<td>{fmt(r["ore_spent"])}</td><td>{pct(r["ore_part_levels"], r["ore_spent"])}</td><td>{pct(r["ore_climbs"], r["ore_spent"])}</td><td>{pct(r["ore_city"], r["ore_spent"])}</td><td>{pct(oth, r["ore_spent"])}</td>'
                 f'<td>{fmt(r["ore_earned"]-r["ore_spent"])}</td><td>{fmt(r["data_earned"])} / {fmt(r["data_lab"])}</td><td>{fmt(r["fuel_earned"])} / {fmt(r["fuel_mounts"])}</td><td>{fmt(r["heroxp_earned"])} / {fmt(r["heroxp_heroes"])}</td><td>{fmt(r["diamonds_earned"])}</td></tr>')
    h.append('</tbody></table></div>')
    return ''.join(h)

def t_levels():
    h = ['<div class="tw"><table><thead><tr><th>Main level</th><th>Threat step</th><th>Enemy ×</th><th>Expected power (fit)</th><th>Threat-parity power</th>' +
         ''.join(f'<th>{esc(p)}<br><span class="mut">day · power</span></th>' for p in PROFILES) + '</tr></thead><tbody>']
    for r in lvl_rows:
        if r['level'] not in LEVELS and r['level'] not in (3, 30, 40, 60): continue
        if r['level'] not in [3, 5, 10, 25, 30, 40, 50, 60, 75, 100, 150, 200, 250, 300, 350, 400, 450]: continue
        cells = ''.join('<td>–</td>' if math.isnan(r[p + ' day']) else f"<td>{fmt(r[p + ' day'])} · <b>{fmt(r[p + ' power'])}</b></td>" for p in PROFILES)
        h.append(f'<tr><td>{r["level"]}</td><td>{r["threat"]:.1f}</td><td>{r["enemy_mult"]:.1f}</td><td>{fmt(r["expected_power_fit"]) if r["level"] >= 30 else "–"}</td><td>{fmt(r["parity_power"]) if r["level"] >= 30 else "–"}</td>{cells}</tr>')
    h.append('</tbody></table></div>')
    return ''.join(h)

def t_bands():
    bands = [(1, 10), (10, 20), (20, 30), (30, 40), (40, 50), (50, 75), (75, 100), (100, 150), (150, 200), (200, 250), (250, 300), (300, 350), (350, 400), (400, 450)]
    h = ['<div class="tw"><table><thead><tr><th>Levels</th>' + ''.join(f'<th>{esc(p)}<br><span class="mut">days per level</span></th>' for p in PROFILES) + '</tr></thead><tbody>']
    for lo, hi in bands:
        v = [band_days(p, lo, hi) for p in PROFILES]
        if all(math.isnan(x) for x in v): continue
        h.append(f'<tr><td>{lo}–{hi}</td>' + ''.join(f'<td class="{"hi" if not math.isnan(x) and x/(hi-lo) >= 2 else ""}">{"–" if math.isnan(x) else f"{x/(hi-lo):.2f}"}</td>' for x in v) + '</tr>')
    h.append('</tbody></table></div>')
    return ''.join(h)

def vcell(m, perday):
    if math.isnan(m): return '<td>–</td>'
    return f'<td>{m:.2f}<br><span class="mut">{"" if math.isnan(perday) else f"{perday:.0f}/day"}</span></td>'

def acell(v):
    return '<td>–</td>' if math.isnan(v) else (f'<td>{v:.2f}</td>' if v < 100 else f'<td>{fmt(v)}</td>')

def t_value():
    h = ['<div class="tw"><table><thead><tr><th>Profile</th><th>Day</th>' + ''.join(f'<th>{n}<br><span class="mut">per 1k {cur.replace("_"," ")}</span></th>' for n, k, cur in MG) + '</tr></thead><tbody>']
    for r in val_rows:
        if r['day'] not in (3, 14, 30, 90, 180, 365, 730): continue
        h.append(f'<tr><td>{esc(r["profile"])}</td><td>{r["day"]}</td>' + ''.join(
            vcell(r['mg_' + k[3:]], r['day_' + k[3:]]) for n, k, cur in MG) + '</tr>')
    h.append('</tbody></table></div>')
    return ''.join(h)

def t_avg():
    h = ['<div class="tw"><table><thead><tr><th>Profile</th><th>Day</th>' + ''.join(f'<th>{esc(GNAME[g])}<br><span class="mut">power per 1k {esc(cur)}</span></th>' for g, inv, cur in AVG) + '</tr></thead><tbody>']
    for r in val_rows:
        if r['day'] not in (14, 30, 90, 180, 365, 730): continue
        h.append(f'<tr><td>{esc(r["profile"])}</td><td>{r["day"]}</td>' + ''.join(acell(r['avg_' + g]) for g, inv, cur in AVG) + '</tr>')
    h.append('</tbody></table></div>')
    return ''.join(h)

cp = {(r['profile'], r['day']): r for r in cp_rows}
def C(p, d, k): return cp[(p, d)][k]
lvl = {r['level']: r for r in lvl_rows}
st_cas, st_act, st_wh = stalls('Casual F2P'), stalls('Active F2P'), stalls('Active Whale')

legend = ''.join(f'<span class="lg"><i class="sw" style="background:var({GCOL[g]})"></i>{esc(GNAME[g])}</span>' for g in GROUPS)

SOURCES = f'''
<table class="src"><thead><tr><th>Source</th><th>Gives</th><th>Scaling per step</th><th>Cost per step</th><th>Cap</th><th>Unlock</th></tr></thead><tbody>
<tr><td><b>Base worm</b></td><td>HP 900, ATK 90, DEF 20, Speed 100, Crit 5%, Crit dmg 50% = 690 power</td><td>–</td><td>–</td><td>–</td><td>start</td></tr>
<tr><td><b>Worm levels</b></td><td>flat HP/ATK/DEF; +3% HP/ATK/DEF every 25 levels</td><td>+25 HP, +5 ATK, +2.5 DEF = 18.75 raw power per level</td><td>Biomass 80·L<sup>1.5</sup>·1.01<sup>L</sup>: L10 {fmt(fl(wl[10]['biomass_to_next']))}, L50 {fmt(fl(wl[50]['biomass_to_next']))}, L100 {fmt(fl(wl[100]['biomass_to_next']))}, L200 {fmt(fl(wl[200]['biomass_to_next']))}, L300 {fmt(fl(wl[300]['biomass_to_next']))}</td><td>500 (Σ {fmt(fl(wl[500]['biomass_cum']))} Biomass)</td><td>main level 3</td></tr>
<tr><td><b>Talents</b></td><td>3 buttons (HP/ATK/DEF) per tier; <b>each completed tier +5% ATK, +5% DEF, +5% HP</b>, plus every 5th tier +5 max Stamina / +4% run coins / (every 10th) a draft reroll</td><td>per rank: HP 15·s, ATK 3·s, DEF 1.5·s with s = 1 + 0.35·(tier−1); 5→15 ranks per button</td><td>Biomass; tier 1 {fmt(fl(tal[1]['tier_biomass_total']))}, tier 10 {fmt(fl(tal[10]['tier_biomass_total']))}, tier 20 {fmt(fl(tal[20]['tier_biomass_total']))}, tier 60 {fmt(fl(tal[60]['tier_biomass_total']))} (all ranks + rank-up)</td><td>60 tiers; tier t needs worm level 3 + 8·(t−1)</td><td>main level 3</td></tr>
<tr><td><b>Part rarity</b> (6 slots)</td><td>slot core stat × rarity (1.0/1.7/2.4/3.6/5.6) + role stat; Mythic: synergy stat instead of the role stat</td><td>avg raw power per part at level 1: Common {parts['Common']['raw_power_lv1_avg']}, Rare {parts['Rare']['raw_power_lv1_avg']}, Epic {fl(parts['Epic']['raw_power_lv1_avg']):.0f}, Legendary {fl(parts['Legendary']['raw_power_lv1_avg']):.0f}, Mythic {fl(parts['Mythic']['raw_power_lv1_avg']):.0f}</td><td>Parts pulls (tokens/Diamonds), boss first clears (Rare/Epic), Dark Side 5% Legendary; Mythic ladder: copies + other Mythics + Metal + Ore (2.2k → 17.1k per step)</td><td>Mythic SS</td><td>main level 1</td></tr>
<tr><td><b>Part levels</b></td><td>flat stats +15% of level-1 value per level; % stats linear to 3× at cap</td><td>avg raw power per part at cap: Common {fl(parts['Common']['raw_power_cap_avg']):.0f}, Legendary {fl(parts['Legendary']['raw_power_cap_avg']):.0f}, Mythic SS {fl(parts['Mythic SS']['raw_power_cap_avg']):.0f}</td><td>Ore 30·L<sup>1.4</sup> + Gear Cores 2·(L−9)<sup>1.25</sup> from L10; one Mythic to 100: {fmt(fl(parts['Mythic SS']['ore_to_cap']))} Ore, {fmt(fl(parts['Mythic SS']['gear_to_cap']))} Gear Cores</td><td>by rarity: 10/20/30/50, Mythic 70 → SS 100</td><td>main level 1</td></tr>
<tr><td><b>Part skills</b></td><td>meta skills: Epic 1, Legendary 2, Mythic 3, S 4, SS 5 per part</td><td>Power counts <b>120 per skill</b>, flat at every stage</td><td>comes with rarity / ladder step</td><td>30 (6 × SS)</td><td>main level 1</td></tr>
<tr><td><b>Runes</b></td><td>% HP/ATK/DEF or flat crit/speed/combo/… per socket</td><td>×1 / 2.2 / 4 / 6.5 / 10 by rune rarity (Fury rune: +2% → +20% ATK)</td><td>run loot; 3 → 1 merges</td><td>slots: Rare/Epic 1, Legendary 2, Mythic 3, S 4, SS 5 (+Forge, max 5)</td><td>main level 28</td></tr>
<tr><td><b>Forge / Awakening</b></td><td>Forge: +1 rune slot and +10% / +15% part level-1 stats; Awakening: <b>×2</b> level-1 stats (was ×1.4), awakened skills</td><td>2 Forge steps per part; Awakening once</td><td>Forge 300 + 900 Diamonds, 400 + 1 200 Gear Cores; Awaken 50 Awaken Cores</td><td>–</td><td>Forge main level 50</td></tr>
<tr><td><b>Laboratory</b></td><td>{len(R['lab_nodes'])} nodes: {len(lab_stat)} stat nodes, {len(lab_weighted)} of them ATK / DEF / HP % (move Power: +200% each when maxed), 3 element damage nodes; skill nodes add draft-pool skills (no Power)</td><td>ATK / DEF / HP node level n = n × 1% (tiers 1–3), 2% (4–7), 3% (8–10)</td><td>by node tier and level: Data {fmt(lab_cost[(1,1)][1])} (tier 1 lv 1) … {fmt(lab_cost[(lab_maxtier,5)][1])} (tier {lab_maxtier} lv 5), {fmt(lab_cost[(1,1)][0])} h … {fmt(lab_cost[(lab_maxtier,5)][0])} h; whole tree {fmt(lab_total_data)} Data, {fmt(lab_hours)} h nominal</td><td>5 levels per node; a node opens when its prerequisite has level 1</td><td>Laboratory blueprint (pulled) + building</td></tr>
<tr><td><b>Hero</b></td><td>HP +100 & +5%, ATK +10 & +5% at 1★, ×(1 + star %); +10 HP, +2 ATK per level; collection +0.3% HP/ATK per star owned; trait skills (2 at 1★ → ~4.4 at 10★)</td><td>star bonus 0 / 10 / 22 / 36 / 52 / 70 / 92 / 118 / 148 / 185%</td><td>shards 50/50/50/100/100/100/100/150/150/150 (1 000 to 10★); Hero XP 40·L<sup>1.6</sup> (Σ to 110: {fmt(fl(hml[110]['hero_xp_cum']))})</td><td>10★, level 10 + 10·★ (110)</td><td>main level 18</td></tr>
<tr><td><b>Mount</b></td><td>no stats; Power adds (8% + 0.2 × mount damage %) of the worm's stat power; weapon skills (2 active)</td><td>mount damage +5% at 2/4/6/7/9★, +1% per level</td><td>same shard table; Fuel 50·L<sup>1.5</sup> (Σ to 120: {fmt(fl(hml[120]['mount_fuel_cum']))})</td><td>10★, level 20 + 10·★ (120) → 36.8% of stat power</td><td>main level 26</td></tr>
<tr><td><b>Alien squad</b></td><td>no stats; each squad alien adds (1 + 0.25·rarity + 0.25·(★−1))% of the worm's stat power</td><td>Common 1★ 1% → Mythic 10★ 4.25% per alien</td><td>same shard table</td><td>3 squad seats (Launch Pod workers) → max ≈ 12.75%</td><td>main level 6</td></tr>
<tr><td><b>City</b></td><td>no Power: its worm boons are XP gain %, alien power %, draft rerolls, run-start coins, event skips, awakening slow-down; it seats the squad and runs the Lab (slots, speed)</td><td>–</td><td>Biomass + Ore (build, upgrades, digs)</td><td>–</td><td>main level 15</td></tr>
</tbody></table>'''

fit_txt = f"Power ≈ {a:.0f} × M<sup>{b:.2f}</sup>"
def pl(L): return fmt(lvl[L]['pooled_power']) if L in lvl and not math.isnan(lvl[L]['pooled_power']) else '–'
d3, d730 = C('Active F2P', 3, 'mg_worm_level_per_1k_biomass'), C('Active F2P', 730, 'mg_worm_level_per_1k_biomass')
FINDINGS = []  # filled after the comparison / stuck sections are computed (see "findings" below)

# ---- 0 · before → after (a previous run in <dir>/before) ----------------------------------------------------
BD = os.path.join(D, 'before')
HAS_BEFORE = os.path.exists(os.path.join(BD, 'progression_daily.csv'))
bby = collections.defaultdict(dict)
if HAS_BEFORE:
    for r in csv.DictReader(open(os.path.join(BD, 'progression_daily.csv'))): bby[(r['profile'], int(r['seed']))][int(r['day'])] = r
bseeds = {p: sorted(s for (pp, s) in bby if pp == p) for p in PROFILES + [STUCK]}

def first_in(byx, p, s, L):
    for d in sorted(byx[(p, s)]):
        if fl(byx[(p, s)][d]['main_level']) >= L: return d
    return None

def level_stat(byx, sd, p, L):
    """(median day, median power) the level is first cleared, NaN unless most seeds get there."""
    ds, ps = [], []
    for s in sd[p]:
        d = first_in(byx, p, s, L)
        if d is not None: ds.append(d); ps.append(fl(byx[(p, s)][d]['power']))
    return (med(ds), med(ps)) if sd[p] and len(ds) * 2 > len(sd[p]) else (math.nan, math.nan)

def at_in(byx, sd, p, d, k):
    v = [fl(byx[(p, s)][d][k]) for s in sd[p] if d in byx[(p, s)] and k in byx[(p, s)][d]]
    return med(v) if v else math.nan

def share_in(byx, sd, p, d, g):
    v = [100 * fl(byx[(p, s)][d]['pw_' + g]) / fl(byx[(p, s)][d]['power']) for s in sd[p] if d in byx[(p, s)]]
    return med(v) if v else math.nan

def arrow(b, a, d=0, pctsign=''):
    if math.isnan(b) and math.isnan(a): return '–'
    cls = '' if math.isnan(b) or math.isnan(a) else ('up' if a > b else 'down' if a < b else '')
    return f'<span class="mut">{fmt(b, d) if not math.isnan(b) else "–"}{pctsign}</span> → <b class="{cls}">{fmt(a, d) if not math.isnan(a) else "–"}{pctsign}</b>'

CMP_LEVELS = [10, 25, 50, 100, 150, 200, 300, 400, 500]
CMP_DAYS = [30, 90, 180, 365, 730]
cmp_rows = []
COMPARE_HTML = ''
if HAS_BEFORE:
    for p in PROFILES:
        for L in CMP_LEVELS:
            bd, bp = level_stat(bby, bseeds, p, L); ad, ap = level_stat(by, seeds, p, L)
            cmp_rows.append({'profile': p, 'metric': f'level {L}', 'day_before': bd, 'day_after': ad, 'power_before': bp, 'power_after': ap})
        for d in CMP_DAYS:
            if d > NDAYS: continue
            row = {'profile': p, 'metric': f'day {d}', 'level_before': at_in(bby, bseeds, p, d, 'main_level'), 'level_after': at(p, d, 'main_level'),
                   'power_before': at_in(bby, bseeds, p, d, 'power'), 'power_after': at(p, d, 'power')}
            for g in GROUPS: row['share_' + g + '_before'] = share_in(bby, bseeds, p, d, g); row['share_' + g + '_after'] = share_in(by, seeds, p, d, g)
            cmp_rows.append(row)
    keys = []
    for r in cmp_rows:
        for k in r:
            if k not in keys: keys.append(k)
    with open(os.path.join(D, 'review_compare.csv'), 'w', newline='') as f:
        w = csv.DictWriter(f, fieldnames=keys); w.writeheader()
        for r in cmp_rows: w.writerow({k: (round(v, 4) if isinstance(v, float) and not math.isnan(v) else ('' if isinstance(v, float) else v)) for k, v in r.items()})

    def t_cmp_levels():
        h = ['<div class="tw"><table><thead><tr><th>Main level</th>' + ''.join(f'<th>{esc(p)}<br><span class="mut">Power at first clear</span></th><th>{esc(p)}<br><span class="mut">day</span></th>' for p in PROFILES) + '</tr></thead><tbody>']
        for L in CMP_LEVELS:
            cells = ''
            for p in PROFILES:
                r = next(x for x in cmp_rows if x['profile'] == p and x['metric'] == f'level {L}')
                cells += f'<td>{arrow(r["power_before"], r["power_after"])}</td><td>{arrow(r["day_before"], r["day_after"])}</td>'
            h.append(f'<tr><td>{L}</td>{cells}</tr>')
        h.append('</tbody></table></div>')
        return ''.join(h)

    def t_cmp_days():
        h = ['<div class="tw"><table><thead><tr><th>Day</th>' + ''.join(f'<th>{esc(p)}<br><span class="mut">main level</span></th><th>{esc(p)}<br><span class="mut">Power</span></th>' for p in PROFILES) + '</tr></thead><tbody>']
        for d in CMP_DAYS:
            if d > NDAYS: continue
            cells = ''
            for p in PROFILES:
                r = next(x for x in cmp_rows if x['profile'] == p and x['metric'] == f'day {d}')
                cells += f'<td>{arrow(r["level_before"], r["level_after"])}</td><td>{arrow(r["power_before"], r["power_after"])}</td>'
            h.append(f'<tr><td>{d}</td>{cells}</tr>')
        h.append('</tbody></table></div>')
        return ''.join(h)

    def t_cmp_share():
        days = [d for d in (90, 365, 730) if d <= NDAYS]
        h = ['<div class="tw"><table><thead><tr><th>Source</th>' + ''.join(f'<th>{esc(p)}<br><span class="mut">day {d}</span></th>' for p in PROFILES for d in days) + '</tr></thead><tbody>']
        for g in GROUPS:
            cells = ''
            for p in PROFILES:
                for d in days:
                    r = next(x for x in cmp_rows if x['profile'] == p and x['metric'] == f'day {d}')
                    cells += f'<td>{arrow(r["share_" + g + "_before"], r["share_" + g + "_after"], 0, "%")}</td>'
            h.append(f'<tr><td><i class="sw" style="background:var({GCOL[g]})"></i>{esc(GNAME[g])}</td>{cells}</tr>')
        h.append('</tbody></table></div>')
        return ''.join(h)

    cmp_series = []
    for p in PROFILES:
        cmp_series.append({'name': p + ' before', 'color': PCOL[p], 'dash': True, 'w': 1.5,
                           'pts': [(L, level_stat(bby, bseeds, p, L)[1]) for L in range(5, 801, 5) if not math.isnan(level_stat(bby, bseeds, p, L)[1])]})
        cmp_series.append({'name': p + ' after', 'color': PCOL[p], 'pts': [(r['level'], r[p + ' power']) for r in lvl_rows if not math.isnan(r[p + ' power']) and r['level'] % 5 == 0]})
    ch_cmp = line_chart(cmp_series, 'main level (first clear)', 'Power when first cleared', logy=True, ymin=1000, ymax=1e6,
                        xticks=[0, 100, 200, 300, 400, 500, 600, 700, 800], aria='Power at first clear by main level, before (dashed) and after (solid) the progression changes')
    day_series = []
    for p in PROFILES:
        day_series.append({'name': p + ' before', 'color': PCOL[p], 'dash': True, 'w': 1.5, 'pts': [(d, at_in(bby, bseeds, p, d, 'main_level')) for d in range(1, NDAYS + 1) if (d <= 30 or d % 5 == 0)]})
        day_series.append({'name': p + ' after', 'color': PCOL[p], 'pts': [(d, at(p, d, 'main_level')) for d in range(1, NDAYS + 1) if (d <= 30 or d % 5 == 0)]})
    ch_cmp_days = line_chart(day_series, 'account day', 'main level (median)', aria='Main level by account day, before (dashed) and after (solid)')
    COMPARE_HTML = f'''<section id="compare"><div class="eyebrow">0 · before → after</div><h2>What the owner's changes 1–3 did</h2>
<p>Same profiles, seeds and days, simulated on the previous rules (<span class="mut">grey, left of the arrow</span>) and on the new ones (<b>bold</b>):
(1) awakening ×2 level-1 stats instead of ×1.4; (2) every completed talent tier +5% ATK, DEF and HP, no Speed / crit perks; (3) a Laboratory of ATK / DEF / HP stat nodes only (+200% each over 60 nodes, plus the element damage nodes),
research priced by node depth and level, deeper nodes open at level 1. Green = higher, red = lower.</p>
<h3>Main level by account day</h3>{ch_cmp_days}
{t_cmp_days()}
<h3>Power per campaign level</h3>{ch_cmp}
{t_cmp_levels()}
<h3>Contribution by source (Shapley share of Power)</h3>{t_cmp_share()}
<p class="mut">Data: <code>before/progression_daily.csv</code> (previous rules) and <code>progression_daily.csv</code>; per-metric values in <code>review_compare.csv</code>.</p></section>'''

# ---- talents in full detail ------------------------------------------------------------------------------------
def t_talents():
    h = ['<div class="wrap"><table><thead><tr><th>Tier</th><th>Worm lv</th><th>Ranks</th><th>Biomass / rank</th><th>Tier total</th><th>HP / rank</th><th>ATK / rank</th><th>DEF / rank</th>'
         '<th>Power (ranks)</th><th>Power / 1k Biomass</th><th>Completion</th><th>Perk</th><th>Σ completion</th></tr></thead><tbody>']
    tot = 0
    for r in R['talents']:
        tot += fl(r['completion_pct'])
        h.append(f'<tr><td class=num>{r["tier"]}</td><td class=num>{r["req_worm_level"]}</td><td class=num>{r["max_rank"]}</td>'
                 f'<td class=num>{int(r["rank_cost_first"]):,} → {int(r["rank_cost_last"]):,}</td><td class=num>{int(r["tier_biomass_total"]):,}</td>'
                 f'<td class=num>{fl(r["hp_per_rank"]):.0f}</td><td class=num>{fl(r["atk_per_rank"]):.1f}</td><td class=num>{fl(r["def_per_rank"]):.1f}</td>'
                 f'<td class=num>{fl(r["raw_power_tier"]):,.0f}</td><td class=num>{1000 * fl(r["raw_power_tier"]) / fl(r["tier_biomass_total"]):.2f}</td>'
                 f'<td>+{fl(r["completion_pct"]):.0f}% ATK, DEF, HP</td><td>{esc(r["perk"])}</td><td class=num>+{tot:.0f}%</td></tr>')
    h.append('</tbody></table></div>')
    return ''.join(h)

tal_share = {p: C(p, NDAYS, 'share_talents') for p in PROFILES}
TALENTS_HTML = f'''<section id='talents-detail'><h2>Talents in full detail</h2><p>Every talent tier from the rules (<code>progression_rules_talents.csv</code>): the worm level that unlocks it, ranks, Biomass per rank (first → last), the tier's total Biomass, stats per rank, the raw Power of the ranks (stats × weights), Power per 1,000 Biomass,
the <b>completion bonus</b> (owner 2026-11-30: +5% ATK, +5% DEF, +5% HP for every completed tier) and the extra perk. The +3 Speed and +0.5% crit chance perks are gone and the +2% ATK perk is folded into the +5%; Stamina, run coins and the draft reroll keep their places.
The completion bonus is a percent: it adds to every other percent source and multiplies the worm's whole flat stat (base, levels, talent ranks, parts, hero), so its Power grows with the build; in the sim talents (ranks + completion) are {tal_share["Casual F2P"]:.0f}% / {tal_share["Active F2P"]:.0f}% / {tal_share["Active Whale"]:.0f}% of Power on day {NDAYS} (Casual / Active F2P / whale).</p>
{t_talents()}</section>'''

# ---- laboratory in full detail -------------------------------------------------------------------------------
lab_nodes = R['lab_nodes']; lab_by_id = {r['node']: r for r in lab_nodes}
BRANCH_ORDER = ['offense', 'defense', 'vitality', 'elements', 'command']
STATN = {'Atk': 'ATK', 'Def': 'DEF', 'Hp': 'HP', 'FireDamage': 'element damage'}

def req_names(r):
    if not r['requires']: return '–'
    sep = ' + ' if ' + ' in r['requires'] else ' / '
    ids = r['requires'].split(sep)
    return (' and ' if sep == ' + ' else ' or ').join(esc(lab_by_id[i]['name']) if i in lab_by_id else esc(i) for i in ids)

def t_lab_nodes():
    h = ['<div class="wrap scroll"><table><thead><tr><th>Node</th><th>Id</th><th>Branch</th><th>Tier</th><th>Kind</th><th>Stat</th><th>Per level</th><th>At level 5</th><th>Data (all levels)</th><th>Hours (all levels)</th><th>Opens after (level 1)</th></tr></thead><tbody>']
    rows = sorted(lab_nodes, key=lambda r: (BRANCH_ORDER.index(r['branch']) if r['branch'] in BRANCH_ORDER else 9, int(r['tier']), r['kind'] != 'Stat', r['node']))
    for r in rows:
        stat = STATN.get(r['stat'].split(' ')[0], r['stat']) if r['kind'] == 'Stat' else ('Mythic skill' if r['levels'] == '1' else 'draft skill')
        h.append(f'<tr><td>{esc(r["name"])}</td><td><code>{esc(r["node"])}</code></td><td>{esc(r["branch"])}</td><td class=num>{r["tier"]}</td><td>{r["kind"]}{" (default)" if r["default"] == "True" else ""}</td>'
                 f'<td>{esc(stat)}</td><td class=num>{esc(r["per_level"])}</td><td class=num>{esc(r["stat_max"])}</td><td class=num>{int(r["data_total"]):,}</td><td class=num>{fl(r["hours_total"]):,.0f}</td><td>{req_names(r)}</td></tr>')
    h.append('</tbody></table></div>')
    return ''.join(h)

def t_lab_cost():
    h = ['<div class="wrap"><table><thead><tr><th>Tier</th><th>Nodes (stat)</th><th>ATK / DEF / HP per level</th>' + ''.join(f'<th>Level {lv}<br><span class="mut">Data · hours</span></th>' for lv in range(1, 6)) + '<th>Whole tier<br><span class="mut">Data · hours</span></th></tr></thead><tbody>']
    for t in range(1, lab_maxtier + 1):
        tn = [r for r in lab_nodes if int(r['tier']) == t]
        st_n = [r for r in tn if r['kind'] == 'Stat' and r['stat'] in ('Atk', 'Def', 'Hp')]
        per = st_n[0]['per_level'] if st_n else '–'
        h.append(f'<tr><td class=num>{t}</td><td class=num>{len(tn)} ({sum(1 for r in tn if r["kind"] == "Stat")})</td><td class=num>{esc(per)}</td>' +
                 ''.join(f'<td class=num>{lab_cost[(t, lv)][1]:,} · {lab_cost[(t, lv)][0]:g} h</td>' for lv in range(1, 6)) +
                 f'<td class=num>{sum(int(r["data_total"]) for r in tn):,} · {sum(fl(r["hours_total"]) for r in tn):,.0f} h</td></tr>')
    h.append('</tbody></table></div>')
    return ''.join(h)

lab_levels_total = sum(int(r['levels']) for r in lab_nodes)
def lab_done_day(p):
    return next((d for d in range(1, NDAYS + 1) if at(p, d, 'lab_done') >= lab_levels_total), None)
lab_stat_pct = {k: sum(fl(r['stat_max'].strip('+%')) for r in lab_nodes if r['kind'] == 'Stat' and r['stat'] == k) for k in ('Atk', 'Def', 'Hp')}
LAB_HTML = f'''<section id='lab-detail'><h2>Laboratory in full detail</h2>
<p>Every node (<code>progression_rules_lab_nodes.csv</code>). Owner pass 2026-11-30: stat nodes give only <b>ATK, DEF and HP</b> (plus the three element damage nodes); crit, crit damage, counter, dodge, combo, damage reduction, shield power, rage gain, status chance, boss damage, loot luck, alien power and mount power nodes are gone; the skill nodes stay.
{sum(1 for r in lab_nodes if r['kind'] == 'Stat' and r['stat'] in ('Atk', 'Def', 'Hp'))} ATK / DEF / HP nodes in two chains of {lab_maxtier} tiers per stat (offense = ATK, defense = DEF, vitality = HP) add up to <b>+{lab_stat_pct['Atk']:.0f}% ATK, +{lab_stat_pct['Def']:.0f}% DEF and +{lab_stat_pct['Hp']:.0f}% HP</b> when maxed; a node opens once the node(s) above it have level 1.
Cost and time depend only on the node's tier (its depth) and the level researched — table below; the whole tree is {fmt(lab_total_data)} Data and {fmt(lab_hours)} nominal hours ({lab_levels_total} levels).
In the sim the tree is complete on day {lab_done_day('Active Whale') or '–'} (whale) / {lab_done_day('Active F2P') or '–'} (Active F2P); Casual has {fmt(at('Casual F2P', NDAYS, 'lab_done'))} of {lab_levels_total} levels on day {NDAYS}.</p>
<h3>Research cost by tier and level</h3>{t_lab_cost()}
<h3>Every node</h3>{t_lab_nodes()}</section>'''

# ---- 5 · spend only when stuck --------------------------------------------------------------------------------
STUCK_HTML = ''
stk_rows = []
if HAS_STUCK and os.path.exists(os.path.join(D, 'progression_stuck.csv')):
    stk = list(csv.DictReader(open(os.path.join(D, 'progression_stuck.csv'))))
    SRC = ['pulls', 'parts', 'worm', 'heroes', 'mounts', 'lab', 'city']
    SRCN = {'pulls': 'Pulls', 'parts': 'Parts', 'worm': 'Worm & talents', 'heroes': 'Heroes', 'mounts': 'Mounts', 'lab': 'Laboratory', 'city': 'City'}
    SRCC = {'pulls': '--c-psk', 'parts': '--c-plv', 'worm': '--c-worm', 'heroes': '--c-hero', 'mounts': '--c-mount', 'lab': '--c-lab', 'city': '--c-base'}
    CURN = {'biomass': 'Biomass', 'ore': 'Ore', 'gear_cores': 'Gear Cores', 'data': 'Data', 'diamonds': 'Diamonds', 'hero_xp': 'Hero XP', 'fuel': 'Fuel',
            'part_tokens': 'Part tokens', 'alien_tokens': 'Alien tokens', 'blueprint_tokens': 'Blueprint tokens', 'part_awaken_cores': 'Awaken Cores'}
    for x in stk:
        x['pb'] = int(x['power_before']); x['pa'] = int(x['power_after']); x['lv'] = int(x['level']); x['d'] = int(x['day'])
        x['spent'] = x['pa'] > x['pb']
        x['jump'] = 100 * (x['pa'] / x['pb'] - 1) if x['pb'] else 0
    sseeds = sorted({int(x['seed']) for x in stk})
    per_seed = {sd: [x for x in stk if int(x['seed']) == sd] for sd in sseeds}

    def spent_txt(x, src):
        v = x['spent_' + src].strip('"')
        if not v: return ''
        parts_ = []
        for kv in v.split(';'):
            k, a = kv.split(':'); parts_.append(f'{fmt(float(a))} {CURN.get(k, k.replace("_", " "))}')
        return ', '.join(parts_)

    BANDS = [(1, 25), (25, 50), (50, 100), (100, 150), (150, 200), (200, 300), (300, 400), (400, 500), (500, 600), (600, 800), (800, 1200)]
    band_rows = []
    for lo, hi in BANDS:
        per = []
        for sd in sseeds:
            if per_seed[sd] and max(x['lv'] for x in per_seed[sd]) >= lo:  # seeds that got this far
                per.append([x for x in per_seed[sd] if lo <= x['lv'] < hi])
        allb = [x for bb in per for x in bb]
        if not allb: continue
        sp = [x for x in allb if x['spent']]
        row = {'levels': f'{lo}–{hi - 1}', 'lo': lo, 'hi': hi,
               'failures_per_seed': med([len(bb) for bb in per]),
               'with_spend_per_seed': med([sum(1 for x in bb if x['spent']) for bb in per]),
               'nothing_per_seed': med([sum(1 for x in bb if not x['spent']) for bb in per]),
               'failures_per_level': med([len(bb) for bb in per]) / (min(hi, max(x['lv'] for x in allb) + 1) - lo),
               'retry_won_pct': 100 * sum(1 for x in sp if x['retry_won'] == '1') / max(1, sum(1 for x in sp if x['retry_won'] in ('0', '1'))),
               'retry_won_nothing_pct': 100 * sum(1 for x in allb if not x['spent'] and x['retry_won'] == '1') / max(1, sum(1 for x in allb if not x['spent'] and x['retry_won'] in ('0', '1'))),
               'jump_median_pct': med([x['jump'] for x in sp]) if sp else math.nan,
               'jump_p90_pct': sorted(x['jump'] for x in sp)[int(0.9 * (len(sp) - 1))] if sp else math.nan,
               'seeds': sum(1 for bb in per if bb)}
        gain = {s_: sum(int(x['gain_' + s_]) for x in sp) for s_ in SRC}
        tot = sum(max(0, v) for v in gain.values()) or 1
        for s_ in SRC: row['gain_share_' + s_] = 100 * max(0, gain[s_]) / tot
        band_rows.append(row)
    with open(os.path.join(D, 'review_stuck.csv'), 'w', newline='') as f:
        w = csv.DictWriter(f, fieldnames=[k for k in band_rows[0] if k not in ('lo', 'hi')]); w.writeheader()
        for r in band_rows: w.writerow({k: (round(v, 4) if isinstance(v, float) and not math.isnan(v) else ('' if isinstance(v, float) else v)) for k, v in r.items() if k not in ('lo', 'hi')})

    def bar_chart(cats, stacks, ylab, aria, colors, names, ymax=None):
        w, h, ml, mr, mt, mb = 720, 300, 56, 150, 14, 44
        n = len(cats); bw = (w - ml - mr) / n
        top = ymax or max(sum(st_[i] for st_ in stacks) for i in range(n)) * 1.08 or 1
        Y = lambda v: mt + (h - mt - mb) * (1 - v / top)
        o = [f'<svg viewBox="0 0 {w} {h}" role="img" aria-label="{esc(aria)}" class="chart">']
        for i in range(6):
            v = top * i / 5
            o.append(f'<line x1="{ml}" x2="{w-mr}" y1="{Y(v):.1f}" y2="{Y(v):.1f}" class="grid"/><text x="{ml-6}" y="{Y(v)+4:.1f}" class="tick" text-anchor="end">{fmt(v, 0 if top > 20 else 1)}</text>')
        for i, c in enumerate(cats):
            x = ml + i * bw + bw * 0.15; base = 0
            for j, st_ in enumerate(stacks):
                v = st_[i]
                if v <= 0: continue
                o.append(f'<rect x="{x:.1f}" y="{Y(base+v):.1f}" width="{bw*0.7:.1f}" height="{Y(base)-Y(base+v):.1f}" fill="var({colors[j]})" class="bar"><title>{esc(names[j])} {esc(c)}: {v:.1f}</title></rect>')
                base += v
            o.append(f'<text x="{x+bw*0.35:.1f}" y="{h-mb+16}" class="tick" text-anchor="middle">{esc(c)}</text>')
        o.append(f'<line x1="{ml}" x2="{w-mr}" y1="{h-mb}" y2="{h-mb}" class="axis"/>')
        o.append(f'<text x="{(ml+w-mr)/2}" y="{h-6}" class="lab" text-anchor="middle">main level of the failure</text>')
        o.append(f'<text x="14" y="{mt+(h-mt-mb)/2}" class="lab" text-anchor="middle" transform="rotate(-90 14 {mt+(h-mt-mb)/2})">{esc(ylab)}</text>')
        for j, nm in enumerate(names):
            o.append(f'<rect x="{w-mr+10}" y="{mt+j*18}" width="10" height="10" fill="var({colors[j]})"/><text x="{w-mr+26}" y="{mt+j*18+9}" class="slab" fill="var(--fg)">{esc(nm)}</text>')
        o.append('</svg>')
        return ''.join(o)

    cats = [r['levels'] for r in band_rows]
    ch_fail = bar_chart(cats, [[r['failures_per_level'] * r['with_spend_per_seed'] / max(1e-9, r['failures_per_seed']) for r in band_rows],
                               [r['failures_per_level'] * r['nothing_per_seed'] / max(1e-9, r['failures_per_seed']) for r in band_rows]],
                        'failures per level (median seed)', 'Failures per campaign level, by level range', ['--p4', '--muted'], ['spent, then retried', 'nothing left to spend'])
    ch_jump = bar_chart(cats, [[r['jump_median_pct'] * r['gain_share_' + s_] / 100 if not math.isnan(r['jump_median_pct']) else 0 for r in band_rows] for s_ in SRC],
                        'Power jump per failure, % (median)', 'Median Power jump of a spend pass, split by source, per level range', [SRCC[s_] for s_ in SRC], [SRCN[s_] for s_ in SRC])

    def t_bands_stuck():
        h = ['<div class="tw"><table><thead><tr><th>Levels</th><th>Failures<br><span class="mut">per seed</span></th><th>per level</th><th>with a spend</th><th>nothing to spend</th><th>Power jump<br><span class="mut">median · p90</span></th><th>Retry won<br><span class="mut">after a spend</span></th><th>Retry won<br><span class="mut">nothing spent</span></th>' +
             ''.join(f'<th>{SRCN[s_]}<br><span class="mut">share of jump</span></th>' for s_ in SRC) + '</tr></thead><tbody>']
        for r in band_rows:
            h.append(f'<tr><td>{r["levels"]}</td><td>{fmt(r["failures_per_seed"])}</td><td class="{"hi" if r["failures_per_level"] >= 3 else ""}">{r["failures_per_level"]:.1f}</td><td>{fmt(r["with_spend_per_seed"])}</td><td>{fmt(r["nothing_per_seed"])}</td>'
                     f'<td>{r["jump_median_pct"]:.1f}% · {r["jump_p90_pct"]:.1f}%</td><td>{r["retry_won_pct"]:.0f}%</td><td>{r["retry_won_nothing_pct"]:.0f}%</td>' +
                     ''.join(f'<td class="{"lo" if r["gain_share_" + s_] < 1 else ""}">{r["gain_share_" + s_]:.0f}%</td>' for s_ in SRC) + '</tr>')
        h.append('</tbody></table></div>')
        return ''.join(h)

    def t_timeline(sd):
        rows = [x for x in per_seed[sd] if x['spent']]
        h = [f'<div class="wrap scroll"><table><thead><tr><th>#</th><th>Day</th><th>Level</th><th>Power before → after</th><th>Jump</th><th>Spent on (Power gained · currency)</th><th>Retry</th></tr></thead><tbody>']
        idx = {id(x): i + 1 for i, x in enumerate(per_seed[sd])}
        for x in rows:
            what = '; '.join(f'<b>{SRCN[s_]}</b> {("+" + fmt(float(x["gain_" + s_]))) if x["gain_" + s_] != "0" else "±0"}' + (f' <span class="mut">({spent_txt(x, s_)})</span>' if spent_txt(x, s_) else '')
                             for s_ in SRC if x['gain_' + s_] != '0' or spent_txt(x, s_))
            rt = {'1': '<b class="up">won</b>', '0': '<span class="down">lost</span>'}.get(x['retry_won'], '–')
            h.append(f'<tr><td class=num>{idx[id(x)]}</td><td class=num>{x["d"]}</td><td class=num>{x["lv"]}</td><td class=num>{x["pb"]:,} → {x["pa"]:,}</td><td class=num>{x["jump"]:.1f}%</td><td style="white-space:normal;text-align:left;min-width:320px">{what}</td><td>{rt} <span class="mut">d{x["retry_day"]}</span></td></tr>')
        h.append('</tbody></table></div>')
        return ''.join(h)

    def t_stuck_vs():
        h = ['<div class="tw"><table><thead><tr><th>Day</th><th>Active F2P<br><span class="mut">level · Power</span></th><th>Spend only when stuck<br><span class="mut">level · Power</span></th><th>Stuck: failures so far<br><span class="mut">median seed</span></th></tr></thead><tbody>']
        for d in [7, 30, 90, 180, 365, 730]:
            if d > NDAYS: continue
            nf = med([sum(1 for x in per_seed[sd] if x['d'] <= d) for sd in sseeds])
            h.append(f'<tr><td>{d}</td><td>{fmt(at("Active F2P", d, "main_level"))} · {fmt(at("Active F2P", d, "power"))}</td><td>{fmt(at(STUCK, d, "main_level"))} · {fmt(at(STUCK, d, "power"))}</td><td>{fmt(nf)}</td></tr>')
        h.append('</tbody></table></div>')
        return ''.join(h)

    def t_stuck_levels():
        h = ['<div class="tw"><table><thead><tr><th>Main level</th><th>Active F2P<br><span class="mut">day · Power</span></th><th>Stuck<br><span class="mut">day · Power</span></th></tr></thead><tbody>']
        for L in [25, 50, 100, 200, 300, 400, 500, 600]:
            a_ = level_stat(by, seeds, 'Active F2P', L); s_ = level_stat(by, seeds, STUCK, L)
            if math.isnan(a_[0]) and math.isnan(s_[0]): continue
            h.append(f'<tr><td>{L}</td><td>{fmt(a_[0])} · {fmt(a_[1])}</td><td>{fmt(s_[0])} · {fmt(s_[1])}</td></tr>')
        h.append('</tbody></table></div>')
        return ''.join(h)

    nfail = med([len(per_seed[sd]) for sd in sseeds]); nspend = med([sum(1 for x in per_seed[sd] if x['spent']) for sd in sseeds])
    sp_all = [x for x in stk if x['spent'] and x['retry_won'] in ('0', '1')]
    ns_all = [x for x in stk if not x['spent'] and x['retry_won'] in ('0', '1')]
    retry_sp = 100 * sum(1 for x in sp_all if x['retry_won'] == '1') / max(1, len(sp_all))
    retry_ns = 100 * sum(1 for x in ns_all if x['retry_won'] == '1') / max(1, len(ns_all))
    big = sorted([x for x in stk if x['spent']], key=lambda x: -x['jump'])
    first_fail = med([per_seed[sd][0]['d'] for sd in sseeds if per_seed[sd]])
    worst_band = max(band_rows, key=lambda r: r['failures_per_level'])
    STUCK_SUM = {'nfail': nfail, 'nspend': nspend, 'retry_sp': retry_sp, 'retry_ns': retry_ns, 'worst': worst_band, 'bands': band_rows}
    STUCK_HTML = f'''<section id="stuck"><div class="eyebrow">5 · sim · new profile</div><h2>Spend only when stuck</h2>
<p>An Active-time F2P player (4 × 15 min/day, same runs, ads and stamina refills as Active F2P) that <b>hoards every resource</b>: no worm levels or talents, no part levels, pulls, heroes, mounts, Lab research or City building until it <b>loses a main campaign level</b> (the frontier).
Then it spends everything once, in this order: pulls (new items first), parts, worm &amp; talents, heroes, mounts, Laboratory, City (the bots' usual "best value first" routines), and retries at once if its Power rose; otherwise it retries in a later session.
Collecting (City production, finished research, quests, mail) is not spending and happens as usual. {len(sseeds)} seeds, {NDAYS} days; every failure is in <code>progression_stuck.csv</code> (day, level, Power before / after, Power gained and currency spent per source, the retry's result).</p>
<div class="kpis"><div class="kpi"><b>{fmt(nfail)}</b><span>failures in {NDAYS} days (median seed), {nfail / NDAYS:.1f} a day</span></div>
<div class="kpi"><b>{fmt(nspend)}</b><span>of them with something to spend ({100 * nspend / max(1, nfail):.0f}%)</span></div>
<div class="kpi"><b>{retry_sp:.0f}%</b><span>retries won after a spend pass ({retry_ns:.0f}% when nothing was left to spend)</span></div>
<div class="kpi"><b>{fmt(at(STUCK, NDAYS, 'main_level'))}</b><span>main level on day {NDAYS} (Active F2P {fmt(at('Active F2P', NDAYS, 'main_level'))})</span></div></div>
<h3>Failures per level range</h3>{ch_fail}
<h3>Power jump per failure</h3><p>Median Power gain of a spend pass (failures that spent something), split by the source that produced it.</p>{ch_jump}
{t_bands_stuck()}
<p class="mut">"Per level" is failures ÷ levels in the range (median seed); highlighted ≥ 3. "Retry" is the next attempt at the same level. A spend pass's Laboratory Data shows as Power only when the research is collected later (it counts under the Lab in section 2, not here).</p>
<h3>Against Active F2P (same time, spends as it goes)</h3>{t_stuck_vs()}{t_stuck_levels()}
<h3>Failure timeline, seed {sseeds[0]}</h3><p>Every failure of seed {sseeds[0]} that had something to spend ({sum(1 for x in per_seed[sseeds[0]] if x["spent"])} of {len(per_seed[sseeds[0]])}; the others found nothing new to spend and are in the CSV): what each source gained in Power and what it cost, and whether the retry won.</p>
{t_timeline(sseeds[0])}</section>'''

# ---- findings (computed from the data above) -----------------------------------------------------------------
def lab_share(p, d): return C(p, d, 'share_lab')
FINDINGS = []
if HAS_BEFORE:
    def cmpv(p, d, k): return next(x for x in cmp_rows if x['profile'] == p and x['metric'] == f'day {d}')[k]
    FINDINGS.append(f"<b>The owner's changes roughly triple late Power and push every profile far deeper.</b> Active F2P: day 365 level {fmt(cmpv('Active F2P', 365, 'level_before'))} → {fmt(cmpv('Active F2P', 365, 'level_after'))}, day {NDAYS} level {fmt(cmpv('Active F2P', NDAYS, 'level_before'))} → {fmt(cmpv('Active F2P', NDAYS, 'level_after'))} with Power {fmt(cmpv('Active F2P', NDAYS, 'power_before'))} → {fmt(cmpv('Active F2P', NDAYS, 'power_after'))}; whale day {NDAYS} level {fmt(cmpv('Active Whale', NDAYS, 'level_before'))} → {fmt(cmpv('Active Whale', NDAYS, 'level_after'))}; Casual day {NDAYS} level {fmt(cmpv('Casual F2P', NDAYS, 'level_before'))} → {fmt(cmpv('Casual F2P', NDAYS, 'level_after'))}. The first weeks barely change (day 30: {fmt(cmpv('Active F2P', 30, 'level_before'))} → {fmt(cmpv('Active F2P', 30, 'level_after'))}); the gain grows with talent tiers and deep Lab tiers. The campaign threat curve was tuned to the old pace, so the endless levels now pass {fmt(cmpv('Active F2P', NDAYS, 'level_after') / max(1, cmpv('Active F2P', NDAYS, 'level_before')), 1)}× faster for Active F2P by day {NDAYS}: rewards per level, unlock levels and the Dark Side Data curve all arrive earlier.")
    FINDINGS.append(f"<b>The Laboratory went from a dead zone to a main source.</b> Its Shapley share of Power on day 365 is {cmpv('Casual F2P', 365, 'share_lab_before'):.0f}% → {cmpv('Casual F2P', 365, 'share_lab_after'):.0f}% (Casual), {cmpv('Active F2P', 365, 'share_lab_before'):.0f}% → {cmpv('Active F2P', 365, 'share_lab_after'):.0f}% (Active F2P), {cmpv('Active Whale', 365, 'share_lab_before'):.0f}% → {cmpv('Active Whale', 365, 'share_lab_after'):.0f}% (whale). Every stat node now moves Power (+{lab_stat_pct['Atk']:.0f}% ATK / DEF / HP when maxed). The whale finishes the tree on day {lab_done_day('Active Whale') or '–'}, Active F2P on day {lab_done_day('Active F2P') or '–'} ({fmt(lab_total_data)} Data); after that Data has no sink again ({fmt(at('Active F2P', NDAYS, 'earned_data') - at('Active F2P', NDAYS, 'inv_data_lab'))} unspent by Active F2P on day {NDAYS}). Casual earns too little Data to go deep ({fmt(at('Casual F2P', NDAYS, 'lab_done'))} of {lab_levels_total} levels on day {NDAYS}), so the Lab widens the gap between Casual and Active players.")
    FINDINGS.append(f"<b>Talent tiers are now a main source late on.</b> Talents are {cmpv('Active F2P', NDAYS, 'share_talents_before'):.0f}% → {cmpv('Active F2P', NDAYS, 'share_talents_after'):.0f}% of Active F2P's Power on day {NDAYS} and {cmpv('Active Whale', NDAYS, 'share_talents_before'):.0f}% → {cmpv('Active Whale', NDAYS, 'share_talents_after'):.0f}% of the whale's: with {fmt(C('Active F2P', NDAYS, 'talent_tier'))} / {fmt(C('Active Whale', NDAYS, 'talent_tier'))} tiers done the completion bonus alone is +{5 * C('Active F2P', NDAYS, 'talent_tier'):.0f}% / +{5 * C('Active Whale', NDAYS, 'talent_tier'):.0f}% ATK, DEF and HP. Percent sources add up (talents + Lab + milestones + runes + hero) and multiply the whole flat stat, parts included — the brief's \"percent of the worm's base stats\" is not how the engine applies it (same as the old +2% ATK perk).")
    FINDINGS.append(f"<b>Awakening ×2 is a small, late effect.</b> Awakening needs 50 Awaken Cores per part (first one around day 160–300), so it touches one or two parts in year one; part rarity (base stats, where awakening counts) stays at {C('Active F2P', 365, 'share_parts'):.0f}% of Power on day 365 for Active F2P ({cmpv('Active F2P', 365, 'share_parts_before'):.0f}% before).")
FINDINGS.append(f"<b>Expected Power per level</b> (median of all profiles when the level is first cleared): level 10 ≈ {pl(10)}, 25 ≈ {pl(25)}, 50 ≈ {pl(50)}, 100 ≈ {pl(100)}, 200 ≈ {pl(200)}, 300 ≈ {pl(300)}, 400 ≈ {pl(400)}. From level 30 on it follows {fit_txt} (M = enemy threat multiplier). Keeping the level-30 ratio would need {fmt(lvl[300]['parity_power'])} Power at level 300; players clear it with about {fmt(lvl[300]['pooled_power'])}: the in-run build (drafts, Lab skills, part % stats) carries the rest.")
FINDINGS.append(f"<b>Part levels are still the backbone.</b> They are {min(C(p, 365, 'share_part_levels') for p in PROFILES):.0f}–{max(C(p, 365, 'share_part_levels') for p in PROFILES):.0f}% of Power on day 365, and Ore stays the binding currency until the parts reach their cap.")
FINDINGS.append(f"<b>At the same level, the profiles have similar Power; money buys speed.</b> Level 100: Casual {fmt(lvl[100]['Casual F2P power'])}, Active F2P {fmt(lvl[100]['Active F2P power'])}, whale {fmt(lvl[100]['Active Whale power'])}. The whale has {fmt(C('Active Whale',365,'power')/C('Active F2P',365,'power')*100-100)}% more Power than Active F2P on day 365 and {fmt(C('Active Whale',NDAYS,'power')/C('Active F2P',NDAYS,'power')*100-100)}% on day {NDAYS} (${fmt(C('Active Whale',NDAYS,'spent_usd'))} spent).")
if STUCK_HTML:
    wb = STUCK_SUM['worst']
    top_bands = sorted(STUCK_SUM['bands'], key=lambda r: -r['failures_per_level'])[:3]
    FINDINGS.append(f"<b>Spending only when stuck costs almost nothing.</b> The hoarder fails {fmt(STUCK_SUM['nfail'])} times in {NDAYS} days ({STUCK_SUM['nfail'] / NDAYS:.1f} a day: it tries the frontier every session), but only {fmt(STUCK_SUM['nspend'])} failures find something new to spend, so in practice it spends before almost every retry. It ends on level {fmt(at(STUCK, NDAYS, 'main_level'))} against {fmt(at('Active F2P', NDAYS, 'main_level'))} for Active F2P. Retries win {STUCK_SUM['retry_sp']:.0f}% after a spend pass and {STUCK_SUM['retry_ns']:.0f}% with nothing new to spend: a single pass adds a fraction of a percent of Power, so a level falls to repeated attempts and the slow drip of income, not to one big spend. Failures cluster at levels {', '.join(r['levels'] for r in top_bands)} ({', '.join(f'{r["failures_per_level"]:.1f}' for r in top_bands)} failures per level); a spend pass is worth a median {wb['jump_median_pct']:.1f}% Power there, mostly from {max(SRC, key=lambda s_: wb['gain_share_' + s_]) and SRCN[max(SRC, key=lambda s_: wb['gain_share_' + s_])]}.")
FINDINGS.append(f"<b>Casual F2P still stalls for weeks.</b> Its longest gaps without a new level run {', '.join(f'{s_[0]} days at level {s_[1]}' for s_ in sorted(st_cas, reverse=True)[:3])}; days per level are {fmt(band_days('Casual F2P', 75, 100)/25, 1)} in levels 75–100.")

css = '''
:root{--bg:#f6f7f9;--panel:#ffffff;--fg:#1b2330;--muted:#6b7585;--line:#dde2ea;--accent:#2a5bd7;--hi:#fff1d6;
--p1:#c2410c;--p2:#2a5bd7;--p3:#7c3aed;--p4:#0f766e;
--c-base:#9aa3b2;--c-worm:#2f855a;--c-tal:#68d391;--c-lab:#d53f8c;--c-parts:#b7791f;--c-plv:#dd6b20;--c-rune:#f6ad55;--c-psk:#e53e3e;--c-hero:#3182ce;--c-mount:#805ad5;--c-alien:#38b2ac;
--sans:"IBM Plex Sans",system-ui,sans-serif;--mono:"IBM Plex Mono",ui-monospace,monospace}
@media (prefers-color-scheme:dark){:root:not([data-theme="light"]){--bg:#11151c;--panel:#181d26;--fg:#e6e9ef;--muted:#97a0ae;--line:#2b3340;--accent:#7aa2ff;--hi:#3a2e14;
--p1:#fb923c;--p2:#7aa2ff;--p3:#c4a1ff;--p4:#5eead4;--c-base:#6b7585;--c-worm:#48bb78;--c-tal:#9ae6b4;--c-lab:#f687b3;--c-parts:#d69e2e;--c-plv:#f6893b;--c-rune:#fbd38d;--c-psk:#fc8181;--c-hero:#63b3ed;--c-mount:#b794f4;--c-alien:#4fd1c5;color-scheme:dark}}
:root[data-theme="dark"]{--bg:#11151c;--panel:#181d26;--fg:#e6e9ef;--muted:#97a0ae;--line:#2b3340;--accent:#7aa2ff;--hi:#3a2e14;
--p1:#fb923c;--p2:#7aa2ff;--p3:#c4a1ff;--p4:#5eead4;--c-base:#6b7585;--c-worm:#48bb78;--c-tal:#9ae6b4;--c-lab:#f687b3;--c-parts:#d69e2e;--c-plv:#f6893b;--c-rune:#fbd38d;--c-psk:#fc8181;--c-hero:#63b3ed;--c-mount:#b794f4;--c-alien:#4fd1c5;color-scheme:dark}
body{background:var(--bg);color:var(--fg);font:15px/1.55 var(--sans);padding-left:max(16px,env(safe-area-inset-left,0px));padding-right:max(16px,env(safe-area-inset-right,0px));padding-block:24px 64px}
main{max-width:1180px;margin:0 auto;display:grid;gap:28px}
h1{font-size:1.9rem;margin:0;text-wrap:balance;letter-spacing:-.01em}h2{font-size:1.3rem;margin:0 0 8px;text-wrap:balance}h3{font-size:1rem;margin:16px 0 6px}
p{margin:6px 0;max-width:78ch}.mut{color:var(--muted);font-size:.85em}
section{background:var(--panel);border:1px solid var(--line);border-radius:10px;padding:20px 22px;min-width:0}
.eyebrow{font:600 .72rem var(--mono);letter-spacing:.08em;text-transform:uppercase;color:var(--muted)}
.tw{overflow-x:auto;margin:8px 0}table{border-collapse:collapse;font-size:.82rem;font-variant-numeric:tabular-nums;width:100%}
th,td{border-bottom:1px solid var(--line);padding:5px 7px;text-align:right;vertical-align:top;white-space:nowrap}th{font-weight:600;color:var(--muted);font-size:.75rem}
td:first-child,th:first-child{text-align:left}td.hi{background:var(--hi);font-weight:600}td.lo{color:var(--muted)}
table.src td,table.src th{white-space:normal;text-align:left;min-width:110px}table.src{font-size:.8rem}
.chart{width:100%;max-width:760px;height:auto;display:block}.chart.small{max-width:360px}
.chart .grid{stroke:var(--line);stroke-width:1}.chart .axis{stroke:var(--muted);stroke-width:1}.chart text{font:11px var(--mono);fill:var(--muted)}.chart .lab{font:12px var(--sans);fill:var(--muted)}.chart .slab{font:600 11px var(--sans)}
.trio{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:16px}.trio>div{min-width:0}
.sw{display:inline-block;width:10px;height:10px;border-radius:2px;margin-right:5px;vertical-align:-1px}.lg{display:inline-flex;align-items:center;margin:2px 12px 2px 0;font-size:.8rem}
ol.find{padding-left:1.4em;display:grid;gap:10px}ol.find li{max-width:95ch}
.src-note{font-size:.8rem;color:var(--muted);border-left:3px solid var(--line);padding-left:10px}
code{font:.85em var(--mono)}
.wrap{overflow-x:auto;max-width:100%}.scroll{max-height:560px;overflow:auto;border:1px solid var(--line);border-radius:6px}
.scroll thead th{position:sticky;top:0;background:var(--panel)}
td.num{text-align:right}td.up{color:#15803d}td.down{color:#b91c1c}
.chart .bar{stroke:none}
.kpis{display:grid;grid-template-columns:repeat(auto-fit,minmax(170px,1fr));gap:12px;margin:10px 0}.kpi{border:1px solid var(--line);border-radius:8px;padding:10px 12px}
.kpi b{display:block;font-size:1.35rem;font-variant-numeric:tabular-nums}.kpi span{color:var(--muted);font-size:.8rem}
'''

head = f'''<title>Worm Progression Review</title>
<meta name="claude:viewport-fit-sides" content="cover">
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=IBM+Plex+Mono:wght@400;600&family=IBM+Plex+Sans:wght@400;600;700&display=swap">
<style>{css}</style>'''

body = f'''<main>
<header><div class="eyebrow">Rogue Stars · balance review</div><h1>Worm progression: what builds Power, at what cost, and how much each level asks</h1>
<p><b>Rules as of the 2026-11-30 owner pass</b>: awakening ×2 level-1 stats, talent tiers +5% ATK/DEF/HP each (no Speed / crit perks), Laboratory with ATK/DEF/HP stat nodes only (+200% each over 60 nodes), research priced by node depth and level, deeper nodes open at level 1 (section 0 compares with the previous run).
Profiles: Casual F2P (2 × 7.5 min/day), Active F2P (4 × 15 min/day), Active Whale (Active time + $300/month), and <b>Spend only when stuck</b> (Active time, F2P, hoards everything until it loses a campaign level; section 5). {NSEEDS} seeds each, {NDAYS} simulated days through the real rules engine
(<code>tools/RogueStars.Sim --progression-review</code>). Numbers are medians over seeds. The per-source split of Power is an exact Shapley attribution over
<code>WormSystem.ComputePower</code> (percent bonuses and the mount/squad shares are shared fairly among the sources they multiply); it reproduces the engine's Power on all {len(daily)} simulated days.</p>
<p class="src-note">Sources of numbers: <b>rule constants</b> come from <code>ContentDb</code> (dumped to <code>progression_rules_*.csv</code>); <b>sim</b> numbers come from <code>progression_daily.csv</code>.
"Power at level n" is the Power at the end of the day that level was first cleared (an estimate: the clear may happen earlier that day). "Invested" currency is derived from the state (levels, ranks, research index), not logged spending; "Ore → other" is gross Ore on parts that were later fed or replaced (refunded) and the Replicator.</p></header>

<section><h2>Findings</h2><ol class="find">{''.join(f'<li>{f}</li>' for f in FINDINGS)}</ol></section>
{COMPARE_HTML}

<section><div class="eyebrow">1 · rule constants</div><h2>Every power source</h2>
<p>The Power score is Σ stat × weight (HP 0.2, ATK 2, DEF 1.5, Speed 0.5, Crit 20, Crit dmg 3, Dodge 20, Combo 15, Counter 15, DR 25, Life steal 15) + 120 per meta skill + the mount share + the squad share (<code>WormSystem.ComputePower</code>).
Stats with no weight (element damage, alien/mount power from City and kits, rage gain, boss damage, shield power, status chance, loot luck) add nothing to Power. Percent bonuses (talent tiers, Lab, milestones, runes, hero) all add up and multiply the worm's whole flat stat (base, levels, talent ranks, parts, hero). "Raw power" below is stats × weights before percent bonuses.</p>
<div class="tw">{SOURCES}</div></section>
{TALENTS_HTML}
{LAB_HTML}

<section><div class="eyebrow">2 · sim</div><h2>Contribution over the journey</h2>
{ch_power}
<h3>Share of Power by source (account day, log scale)</h3><div>{legend}</div>
<div class="trio">{''.join(f'<div><b>{esc(p)}</b>{stacked_share(p)}</div>' for p in PROFILES)}</div>
{''.join(f'<h3>{esc(p)}</h3>{t_ck(p)}' for p in PROFILES)}
<p class="mut">Cells ≥ 20% are highlighted. Shares are each source's Shapley value over the total, median over seeds (rows may not sum to exactly 100).</p>
<h3>Progression state at checkpoints</h3>{t_state()}
<h3>Where the currencies go</h3>{t_spend()}
<p class="mut">Biomass/Ore shares are of gross spending (sim). Data, Fuel and Hero XP show income vs what the Lab, mounts and heroes hold; the difference is unspent.</p></section>

<section><div class="eyebrow">3 · sim vs threat curve</div><h2>Expected Power per campaign level</h2>
<p>There is no "required power" in the rules: enemies scale by the threat multiplier M(t) = 1.075<sup>t</sup>·(1 + 0.05·t) at threat t = <code>CampaignDef.ThreatAt(n)</code>
(one step per level to 30, then 0.4 → 0.06 steps per level), with the early-level ease on HP/ATK for levels 1–12. Two reference lines:
<b>expected (fit)</b> = {fit_txt}, fitted to the median power at first clear of all profiles for levels 30–{fit_max_level};
<b>threat parity</b> = the level-30 power scaled 1:1 with M (what Power would need if the worm had to match enemy stats alone).</p>
{ch_level}
{t_levels()}
<h3>When each level is first cleared</h3>{ch_days}
<h3>Days per level (walls)</h3>{t_bands()}
<p class="mut">Highlighted: ≥ 2 days per level. Longest stall per seed (days without a new level · level · from day): Casual {esc(st_cas)}, Active F2P {esc(st_act)}, whale {esc(st_wh)}.</p></section>

<section><div class="eyebrow">4 · sim</div><h2>Cost-effectiveness</h2>
<p><b>Next step</b>: Power gained by the next purchase per 1 000 of its currency, and below it the same step times the profile's daily income of that currency (Power per day of income: comparable across currencies). "–" = maxed, locked or blocked (a talent tier waits for its worm level; parts at their cap).</p>
{ch_mg}
{t_value()}
<h3>Average value so far</h3><p>Each source's Power (Shapley) per 1 000 of the currency it has absorbed. Part rarity, skills and runes come from pulls and loot and have no single currency.</p>
{t_avg()}</section>

{STUCK_HTML}
<section class="mut"><p>Files next to this page: <code>review_checkpoints.csv</code>, <code>review_levels.csv</code>, <code>review_value.csv</code>, <code>review_spend.csv</code>, <code>review_compare.csv</code>, <code>review_stuck.csv</code> (aggregated), <code>progression_stuck.csv</code> (every failure of the stuck player),
<code>progression_daily.csv</code> (every profile × seed × day), <code>progression_threat.csv</code>, <code>progression_rules_*.csv</code>. Regenerate: <code>dotnet run --project tools/RogueStars.Sim -c Release -- --progression-review --days {NDAYS} --seeds {NSEEDS} --out DIR</code>, then <code>python3 tools/RogueStars.Sim/progression_review.py DIR</code> (a previous run in <code>DIR/before/</code> is shown as before → after).</p></section>
</main>'''

open(OUT, 'w').write(head + body)
print('wrote', OUT, f'fit a={a:.1f} b={b:.3f} over levels 30-{fit_max_level}')
