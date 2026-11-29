"""Generates the C# piece table of kit v3 (Kit3Art.Pieces): every imported sprite, its 9-slice border (measured, import-trimmed
px), its draw mode and scale. Also writes skip/isolate lists. Output: table.cs.txt + pieces.json."""
import json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import borders as B
OUT = os.environ.get('KIT3_OUT', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out'))
os.makedirs(OUT, exist_ok=True)

here = os.path.dirname(os.path.abspath(__file__))
root = B.root
PACKDIR = {'01': '01_banners', '02': '02_shop', '03': '03_icons', '04': '04_rewards', '05': '05_panels', '06': '06_controls'}
# board px per source-atlas px: the art's native draw size (a 225 px atlas button ~ 290 board px wide)
BOARD_PER_ATLAS = 1.3

SKIP = {
    '02/ribbon_red': 'two ribbons in one crop (the gold one of the neighbour cell baked in)',
    '05/leaderboard_rows': 'composite: three rows with baked rank medals and icons',
    '05/slots_three': 'composite: panel with three baked slots',
    '05/inventory_grid': 'composite: panel with a baked 4x2 slot grid',
    '06/pagination_group': 'composite: six dots in one sprite',
    '06/dropdown_open': 'composite: open list with baked rows',
    '06/button_home': 'crop cuts the button frame off on the right',
    '06/button_mail': 'crop cuts the button frame off on the right',
    '06/button_upgrade': 'crop cuts the button frame off on the right',
}
iso = set(json.load(open(os.path.join(here, 'isolate.json'))))

# stretchable pieces: id -> mode (Fixed = both axes at the native scale, FitHeight = scaled to the rect height, stretched in x)
SLICE = {}
for c in ['blue', 'green', 'gold', 'purple', 'red', 'gray', 'locked']:
    for s in ['normal', 'pressed', 'selected', 'disabled']:
        SLICE['06/button_rect_%s_%s' % (c, s)] = 'FitHeight'
for c in ['gray', 'green', 'blue', 'purple', 'gold']:
    SLICE['02/product_frame_' + c] = 'Fixed'
    SLICE['02/price_button_' + c] = 'FitHeight'
for k in ['shop_panel', 'premium_panel', 'purchase_dialog', 'diamond_offer_panel']:
    SLICE['02/' + k] = 'Fixed'
for k in ['modal_standard', 'modal_premium', 'modal_warning', 'modal_reward', 'speech_dark', 'speech_light', 'speech_worm', 'panel_hologram',
          'banner_portal', 'character_card', 'quest_card', 'event_card', 'comparison_panel', 'scroll_panel', 'frame_blue', 'frame_gold',
          'frame_portal', 'frame_plain', 'frame_octagonal', 'slot_purple', 'frame_hexagon', 'shop_card']:
    SLICE['05/' + k] = 'Fixed'
for k in ['dropdown_closed', 'quantity_normal', 'quantity_alt', 'quantity_locked', 'divider_time']:
    SLICE['06/' + k] = 'FitHeight'
SLICE['05/divider_star'] = 'FitHeight'
for k in ['banner_planet', 'banner_premium', 'banner_victory', 'banner_defeat', 'banner_boss', 'banner_event', 'banner_chapter',
          'banner_transmission', 'banner_worm']:
    SLICE['01/' + k] = 'FitHeight'

MIN_BAND = 0.06  # an axis whose clean band is narrower than this is not stretched (border 0: the art scales whole in it)

pieces = []
for pk in sorted(PACKDIR):
    pack = B.packs[pk]
    for s in json.load(open(os.path.join(root, pack, 'manifest.json'))):
        name = s['file'].split('/')[-1][:-4]
        k = pk + '/' + name
        if k in SKIP:
            continue
        up = s['size'][0] / float(s['source_content_size'][0])
        scale = round(up / BOARD_PER_ATLAS, 3)
        l = b = r = t = 0
        mode = 'Whole'
        ref = B.load(pk, name, k in iso)
        w, h = ref.shape[1], ref.shape[0]
        if k in SLICE:
            l, b, r, t, w, h, fx, fy = B.measure(pk, name, k in iso)
            mode = SLICE[k]
            if fx < MIN_BAND:
                l = r = 0
            if fy < MIN_BAND:
                b = t = 0
            if l + r + b + t == 0:
                mode = 'Whole'
            elif mode == 'FitHeight' and l + r == 0:
                mode = 'Whole'; l = b = r = t = 0
            elif mode == 'Fixed' and l + r == 0:
                mode = 'FitWidth'
            elif mode == 'Fixed' and b + t == 0:
                mode = 'FitHeight'
        pieces.append(dict(id=PACKDIR[pk] + '/' + name, src=pack + '/' + s['file'], border=[l, b, r, t], mode=mode, scale=scale, size=[int(w), int(h)],
                           isolate=k in iso, icon=pk == '03'))
json.dump(dict(pieces=pieces, skip=SKIP), open(os.path.join(OUT, 'pieces.json'), 'w'), indent=1)
lines = []
for p in pieces:
    l, b, r, t = p['border']
    lines.append('            P("%s", %s, %d, %d, %d, %d, %d, %d, %sf%s),' % (p['id'], 'Kit3Mode.' + p['mode'], p['size'][0], p['size'][1], l, b, r, t, p['scale'],
                                                                  ', isolate: true' if p['isolate'] else ''))
open(os.path.join(OUT, 'table.cs.txt'), 'w').write('\n'.join(lines) + '\n')
print(len(pieces), 'pieces;', sum(1 for p in pieces if p['mode'] != 'Whole'), 'sliced')
for p in pieces:
    if p['mode'] != 'Whole':
        print(p['id'], p['mode'], p['border'], p['scale'])
