"""Checks every imported kit v3 file against the Python measure (same trim/isolation → same size, so the borders line up)."""
import json, os, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import borders as B
OUT = os.environ.get('KIT3_OUT', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out'))
os.makedirs(OUT, exist_ok=True)
dest = sys.argv[1]
INV = {'01_banners': '01', '02_shop': '02', '03_icons': '03', '04_rewards': '04', '05_panels': '05', '06_controls': '06'}
P = json.load(open(os.path.join(OUT, 'pieces.json')))['pieces']
bad = 0
for p in P:
    pk, name = p['id'].split('/')
    ref = B.load(INV[pk], name, p['isolate'])
    got = np.array(Image.open(os.path.join(dest, p['id'] + '.png')).convert('RGBA'))
    if ref.shape != got.shape:
        bad += 1; print('SIZE', p['id'], ref.shape, got.shape); continue
    d = np.abs(ref[:, :, 3].astype(int) - got[:, :, 3].astype(int)).max()
    if d > 0:
        bad += 1; print('ALPHA', p['id'], d)
print(len(P), 'checked', bad, 'mismatches')
