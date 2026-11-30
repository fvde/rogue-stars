#!/usr/bin/env python3
"""Worm progression review page from the simulator's --progression-review output (stdlib only).

    dotnet run --project tools/RogueStars.Sim -c Release -- --progression-review --days 730 --seeds 5 --out <dir>
    python3 tools/RogueStars.Sim/progression_review.py <dir>

Reads <dir>/progression_daily.csv, progression_threat.csv and progression_rules_*.csv; writes <dir>/index.html plus the
aggregated tables review_checkpoints.csv, review_levels.csv, review_value.csv and review_spend.csv.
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
PCOL = {"Casual F2P": "--p1", "Active F2P": "--p2", "Active Whale": "--p3"}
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
seeds = {p: sorted(s for (pp, s) in by if pp == p) for p in PROFILES}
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
labr = R['lab_research']; lab_total_data = int(labr[-1]['data_cum']); lab_hours = sum(fl(r['hours']) for r in labr)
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
<tr><td><b>Talents</b></td><td>3 buttons (HP/ATK/DEF) per tier + a tier perk (stamina cap, run coins %, +3 speed, +0.5% crit, +2% ATK or a draft reroll)</td><td>per rank: HP 15·s, ATK 3·s, DEF 1.5·s with s = 1 + 0.35·(tier−1); 5→15 ranks per button</td><td>Biomass; tier 1 {fmt(fl(tal[1]['tier_biomass_total']))}, tier 10 {fmt(fl(tal[10]['tier_biomass_total']))}, tier 20 {fmt(fl(tal[20]['tier_biomass_total']))}, tier 60 {fmt(fl(tal[60]['tier_biomass_total']))} (all ranks + rank-up)</td><td>60 tiers; tier t needs worm level 3 + 8·(t−1)</td><td>main level 3</td></tr>
<tr><td><b>Part rarity</b> (6 slots)</td><td>slot core stat × rarity (1.0/1.7/2.4/3.6/5.6) + role stat; Mythic: synergy stat instead of the role stat</td><td>avg raw power per part at level 1: Common {parts['Common']['raw_power_lv1_avg']}, Rare {parts['Rare']['raw_power_lv1_avg']}, Epic {fl(parts['Epic']['raw_power_lv1_avg']):.0f}, Legendary {fl(parts['Legendary']['raw_power_lv1_avg']):.0f}, Mythic {fl(parts['Mythic']['raw_power_lv1_avg']):.0f}</td><td>Parts pulls (tokens/Diamonds), boss first clears (Rare/Epic), Dark Side 5% Legendary; Mythic ladder: copies + other Mythics + Metal + Ore (2.2k → 17.1k per step)</td><td>Mythic SS</td><td>main level 1</td></tr>
<tr><td><b>Part levels</b></td><td>flat stats +15% of level-1 value per level; % stats linear to 3× at cap</td><td>avg raw power per part at cap: Common {fl(parts['Common']['raw_power_cap_avg']):.0f}, Legendary {fl(parts['Legendary']['raw_power_cap_avg']):.0f}, Mythic SS {fl(parts['Mythic SS']['raw_power_cap_avg']):.0f}</td><td>Ore 30·L<sup>1.4</sup> + Gear Cores 2·(L−9)<sup>1.25</sup> from L10; one Mythic to 100: {fmt(fl(parts['Mythic SS']['ore_to_cap']))} Ore, {fmt(fl(parts['Mythic SS']['gear_to_cap']))} Gear Cores</td><td>by rarity: 10/20/30/50, Mythic 70 → SS 100</td><td>main level 1</td></tr>
<tr><td><b>Part skills</b></td><td>meta skills: Epic 1, Legendary 2, Mythic 3, S 4, SS 5 per part</td><td>Power counts <b>120 per skill</b>, flat at every stage</td><td>comes with rarity / ladder step</td><td>30 (6 × SS)</td><td>main level 1</td></tr>
<tr><td><b>Runes</b></td><td>% HP/ATK/DEF or flat crit/speed/combo/… per socket</td><td>×1 / 2.2 / 4 / 6.5 / 10 by rune rarity (Fury rune: +2% → +20% ATK)</td><td>run loot; 3 → 1 merges</td><td>slots: Rare/Epic 1, Legendary 2, Mythic 3, S 4, SS 5 (+Forge, max 5)</td><td>main level 28</td></tr>
<tr><td><b>Forge / Awakening</b></td><td>Forge: +1 rune slot and +10% / +15% part level-1 stats; Awakening: ×1.4 level-1 stats, awakened skills</td><td>2 Forge steps per part; Awakening once</td><td>Forge 300 + 900 Diamonds, 400 + 1 200 Gear Cores; Awaken 50 Awaken Cores</td><td>–</td><td>Forge main level 50</td></tr>
<tr><td><b>Laboratory</b></td><td>36 nodes: {len(lab_stat)} stat nodes, of which only {len(lab_weighted)} move Power (HP/ATK/DEF %, crit, crit dmg, combo, counter, dodge, DR); skill nodes add draft-pool skills (no Power)</td><td>stat node level n = n × step (e.g. +1% ATK per level, +5% at 5)</td><td>Data 14·h<sup>0.75</sup> and h = 1.5 h × 1.0355<sup>k</sup> for the k-th research; whole tree {len(labr)} researches = {fmt(lab_total_data)} Data, {fmt(lab_hours)} h nominal</td><td>5 levels per node</td><td>Laboratory blueprint (pulled) + building</td></tr>
<tr><td><b>Hero</b></td><td>HP +100 & +5%, ATK +10 & +5% at 1★, ×(1 + star %); +10 HP, +2 ATK per level; collection +0.3% HP/ATK per star owned; trait skills (2 at 1★ → ~4.4 at 10★)</td><td>star bonus 0 / 10 / 22 / 36 / 52 / 70 / 92 / 118 / 148 / 185%</td><td>shards 50/50/50/100/100/100/100/150/150/150 (1 000 to 10★); Hero XP 40·L<sup>1.6</sup> (Σ to 110: {fmt(fl(hml[110]['hero_xp_cum']))})</td><td>10★, level 10 + 10·★ (110)</td><td>main level 18</td></tr>
<tr><td><b>Mount</b></td><td>no stats; Power adds (8% + 0.2 × mount damage %) of the worm's stat power; weapon skills (2 active)</td><td>mount damage +5% at 2/4/6/7/9★, +1% per level</td><td>same shard table; Fuel 50·L<sup>1.5</sup> (Σ to 120: {fmt(fl(hml[120]['mount_fuel_cum']))})</td><td>10★, level 20 + 10·★ (120) → 36.8% of stat power</td><td>main level 26</td></tr>
<tr><td><b>Alien squad</b></td><td>no stats; each squad alien adds (1 + 0.25·rarity + 0.25·(★−1))% of the worm's stat power</td><td>Common 1★ 1% → Mythic 10★ 4.25% per alien</td><td>same shard table</td><td>3 squad seats (Launch Pod workers) → max ≈ 12.75%</td><td>main level 6</td></tr>
<tr><td><b>City</b></td><td>no Power: its worm boons are XP gain %, alien power %, draft rerolls, run-start coins, event skips, awakening slow-down; it seats the squad and runs the Lab (slots, speed)</td><td>–</td><td>Biomass + Ore (build, upgrades, digs)</td><td>–</td><td>main level 15</td></tr>
</tbody></table>'''

fit_txt = f"Power ≈ {a:.0f} × M<sup>{b:.2f}</sup>"
def pl(L): return fmt(lvl[L]['pooled_power']) if L in lvl and not math.isnan(lvl[L]['pooled_power']) else '–'
d3, d730 = C('Active F2P', 3, 'mg_worm_level_per_1k_biomass'), C('Active F2P', 730, 'mg_worm_level_per_1k_biomass')
FINDINGS = [
    f"<b>Expected Power per level</b> (median of all profiles when the level is first cleared): level 10 ≈ {pl(10)}, 25 ≈ {pl(25)}, 50 ≈ {pl(50)}, 100 ≈ {pl(100)}, 200 ≈ {pl(200)}, 300 ≈ {pl(300)}, 400 ≈ {pl(400)}. From level 30 on it follows {fit_txt} (M = enemy threat multiplier), i.e. roughly ×1.5 Power per ×2 enemy strength.",
    f"<b>Part levels are the backbone.</b> They are 30–44% of Power from day 14 on for every profile (Shapley share), and Ore is the binding currency until the parts reach their level cap. Active F2P has all six parts at Mythic SS level 100 around day {next((d for d in range(1, NDAYS+1) if at('Active F2P', d, 'part_level_avg') >= 99.9), '–')}; after that Ore piles up ({fmt(at('Active F2P', 730, 'earned_ore')-at('Active F2P', 730, 'spent_ore'))} unspent at day 730, whale {fmt(at('Active Whale', 730, 'earned_ore')-at('Active Whale', 730, 'spent_ore'))}).",
    f"<b>Power does not keep pace with the enemies, and it does not have to.</b> From level 30 on, the power players clear a level with grows as {fit_txt} of the enemy multiplier M. Keeping the level-30 ratio would need {fmt(lvl[300]['parity_power'])} Power at level 300; players clear it with about {fmt(lvl[300]['pooled_power'])}. The in-run build (drafts, Lab skills, part % stats such as fire damage, mount and alien damage) carries the rest, and the Power formula weights none of that. Power is a weak predictor of progress late on.",
    f"<b>At the same level, every profile has about the same Power.</b> Level 100: Casual {fmt(lvl[100]['Casual F2P power'])}, Active F2P {fmt(lvl[100]['Active F2P power'])}, whale {fmt(lvl[100]['Active Whale power'])}. Money buys speed rather than a stronger worm per level: the whale reaches level 300 on day {fmt(lvl[300]['Active Whale day'])} against day {fmt(lvl[300]['Active F2P day'])} for Active F2P, with {fmt(C('Active Whale',365,'power')/C('Active F2P',365,'power')*100-100)}% more Power at day 365 and {fmt(C('Active Whale',730,'power')/C('Active F2P',730,'power')*100-100)}% at day 730 (${fmt(C('Active Whale',730,'spent_usd'))} spent). The caps (parts SS 100, full Lab, hero 10★) compress the gap in year two.",
    f"<b>Part skills dominate the first weeks, then fade.</b> 120 Power per skill is {min(C(p,7,'share_part_skills') for p in PROFILES):.0f}–{max(C(p,7,'share_part_skills') for p in PROFILES):.0f}% of Power at day 7 (a single Mythic adds 360) but only {C('Active F2P',730,'share_part_skills'):.0f}% by day 730, because the 120 never scales. Early Power jumps from a pulled Epic/Mythic outweigh weeks of worm levels.",
    f"<b>The Laboratory is a dead zone for Power.</b> The full tree ({fmt(lab_total_data)} Data, {fmt(lab_hours)} h) gives {C('Active Whale',365,'share_lab'):.0f}% of Power; only {len(lab_weighted)} of its {len(lab_stat)} stat nodes touch a weighted stat. The whale finishes the tree by about day {next((d for d in range(1, NDAYS+1) if at('Active Whale', d, 'lab_done') >= 182), '–')} and then earns Data with no sink ({fmt(at('Active Whale',730,'earned_data')-at('Active Whale',730,'inv_data_lab'))} unspent by day 730; Active F2P {fmt(at('Active F2P',730,'earned_data')-at('Active F2P',730,'inv_data_lab'))}). Its real value is run skills, which Power does not show.",
    f"<b>The City takes as much Biomass as the worm and adds no Power.</b> At day 180 Active F2P has put {pct(C('Active F2P',180,'inv_biomass_city'), at('Active F2P',180,'spent_biomass'))} of its Biomass into the City, against {pct(C('Active F2P',180,'inv_biomass_worm_levels'), at('Active F2P',180,'spent_biomass'))} into worm levels and {pct(C('Active F2P',180,'inv_biomass_talents'), at('Active F2P',180,'spent_biomass'))} into talents. Its payoff is indirect (production, squad seats, Lab), so the Power curve is lower than the Biomass income suggests.",
    f"<b>Talents beat worm levels on Biomass 3–20×, but are gated by them.</b> A talent rank gives {C('Active F2P',14,'mg_talent_per_1k_biomass'):.1f} Power per 1k Biomass at day 14 against {C('Active F2P',14,'mg_worm_level_per_1k_biomass'):.1f} for a worm level. Tier t needs worm level 3 + 8·(t−1), so most of the time talents are blocked and Biomass goes into levels. By day 730 a worm level is worth {C('Active F2P',730,'mg_worm_level_per_1k_biomass'):.2f} Power per 1k Biomass ({d3/d730:.0f}× less than on day 3) and worm levels cost ≥ {fmt(fl(wl[140]['biomass_to_next']))} each.",
    f"<b>Alien squad and mount shares are small and flat.</b> The squad is {C('Active F2P',180,'share_aliens'):.0f}% of Power at day 180 with 3 aliens at {C('Active F2P',180,'squad_stars_avg'):.0f}★ (the formula caps at ≈13% of stat power), the mount {C('Active F2P',180,'share_mounts'):.0f}–{C('Active F2P',730,'share_mounts'):.0f}%. Every alien species is at 10★ for F2P by about day 365 (20 000 shards in total), after which alien income has no Power use.",
    f"<b>Casual F2P stalls for weeks from level ~70.</b> Its longest gaps without a new level run {', '.join(f'{s[0]} days at level {s[1]}' for s in sorted(st_cas, reverse=True)[:3])} (5 seeds). Days per level rise to {fmt(band_days('Casual F2P', 75, 100)/25, 1)} in levels 75–100. Active F2P's worst gaps are {', '.join(f'{s[0]} days (level {s[1]})' for s in sorted(st_act, reverse=True)[:2])}; the whale's {', '.join(f'{s[0]} days (level {s[1]})' for s in sorted(st_wh, reverse=True)[:2])}.",
    f"<b>Fresh Mythics are weaker in stats than Legendaries.</b> A level-1 Mythic averages {fl(parts['Mythic']['raw_power_lv1_avg']):.0f} raw stat power against {fl(parts['Legendary']['raw_power_lv1_avg']):.0f} for a Legendary (the synergy stat replacing the role stat is often an unweighted damage %). The Mythic's Power comes from its skills and its level cap 70 → 100; climbing S → SS changes no base stat.",
]

css = '''
:root{--bg:#f6f7f9;--panel:#ffffff;--fg:#1b2330;--muted:#6b7585;--line:#dde2ea;--accent:#2a5bd7;--hi:#fff1d6;
--p1:#c2410c;--p2:#2a5bd7;--p3:#7c3aed;
--c-base:#9aa3b2;--c-worm:#2f855a;--c-tal:#68d391;--c-lab:#d53f8c;--c-parts:#b7791f;--c-plv:#dd6b20;--c-rune:#f6ad55;--c-psk:#e53e3e;--c-hero:#3182ce;--c-mount:#805ad5;--c-alien:#38b2ac;
--sans:"IBM Plex Sans",system-ui,sans-serif;--mono:"IBM Plex Mono",ui-monospace,monospace}
@media (prefers-color-scheme:dark){:root:not([data-theme="light"]){--bg:#11151c;--panel:#181d26;--fg:#e6e9ef;--muted:#97a0ae;--line:#2b3340;--accent:#7aa2ff;--hi:#3a2e14;
--p1:#fb923c;--p2:#7aa2ff;--p3:#c4a1ff;--c-base:#6b7585;--c-worm:#48bb78;--c-tal:#9ae6b4;--c-lab:#f687b3;--c-parts:#d69e2e;--c-plv:#f6893b;--c-rune:#fbd38d;--c-psk:#fc8181;--c-hero:#63b3ed;--c-mount:#b794f4;--c-alien:#4fd1c5;color-scheme:dark}}
:root[data-theme="dark"]{--bg:#11151c;--panel:#181d26;--fg:#e6e9ef;--muted:#97a0ae;--line:#2b3340;--accent:#7aa2ff;--hi:#3a2e14;
--p1:#fb923c;--p2:#7aa2ff;--p3:#c4a1ff;--c-base:#6b7585;--c-worm:#48bb78;--c-tal:#9ae6b4;--c-lab:#f687b3;--c-parts:#d69e2e;--c-plv:#f6893b;--c-rune:#fbd38d;--c-psk:#fc8181;--c-hero:#63b3ed;--c-mount:#b794f4;--c-alien:#4fd1c5;color-scheme:dark}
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
'''

head = f'''<title>Worm Progression Review</title>
<meta name="claude:viewport-fit-sides" content="cover">
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=IBM+Plex+Mono:wght@400;600&family=IBM+Plex+Sans:wght@400;600;700&display=swap">
<style>{css}</style>'''

body = f'''<main>
<header><div class="eyebrow">Rogue Stars · balance review</div><h1>Worm progression: what builds Power, at what cost, and how much each level asks</h1>
<p>Profiles: Casual F2P (2 × 7.5 min/day), Active F2P (4 × 15 min/day), Active Whale (Active time + $300/month). {NSEEDS} seeds each, {NDAYS} simulated days through the real rules engine
(<code>tools/RogueStars.Sim --progression-review</code>). Numbers are medians over seeds. The per-source split of Power is an exact Shapley attribution over
<code>WormSystem.ComputePower</code> (percent bonuses and the mount/squad shares are shared fairly among the sources they multiply); it reproduces the engine's Power on all {len(daily)} simulated days.</p>
<p class="src-note">Sources of numbers: <b>rule constants</b> come from <code>ContentDb</code> (dumped to <code>progression_rules_*.csv</code>); <b>sim</b> numbers come from <code>progression_daily.csv</code>.
"Power at level n" is the Power at the end of the day that level was first cleared (an estimate: the clear may happen earlier that day). "Invested" currency is derived from the state (levels, ranks, research index), not logged spending; "Ore → other" is gross Ore on parts that were later fed or replaced (refunded) and the Replicator.</p></header>

<section><h2>Findings</h2><ol class="find">{''.join(f'<li>{f}</li>' for f in FINDINGS)}</ol></section>

<section><div class="eyebrow">1 · rule constants</div><h2>Every power source</h2>
<p>The Power score is Σ stat × weight (HP 0.2, ATK 2, DEF 1.5, Speed 0.5, Crit 20, Crit dmg 3, Dodge 20, Combo 15, Counter 15, DR 25, Life steal 15) + 120 per meta skill + the mount share + the squad share (<code>WormSystem.ComputePower</code>).
Stats with no weight (element damage, alien/mount power from Lab and City, rage gain, boss damage, shield power, status chance, loot luck) add nothing to Power. "Raw power" below is stats × weights before percent bonuses.</p>
<div class="tw">{SOURCES}</div></section>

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

<section class="mut"><p>Files next to this page: <code>review_checkpoints.csv</code>, <code>review_levels.csv</code>, <code>review_value.csv</code>, <code>review_spend.csv</code> (aggregated),
<code>progression_daily.csv</code> (every profile × seed × day), <code>progression_threat.csv</code>, <code>progression_rules_*.csv</code>. Regenerate: <code>dotnet run --project tools/RogueStars.Sim -c Release -- --progression-review --days {NDAYS} --seeds {NSEEDS} --out DIR</code>, then <code>python3 tools/RogueStars.Sim/progression_review.py DIR</code>.</p></section>
</main>'''

open(OUT, 'w').write(head + body)
print('wrote', OUT, f'fit a={a:.1f} b={b:.3f} over levels 30-{fit_max_level}')
