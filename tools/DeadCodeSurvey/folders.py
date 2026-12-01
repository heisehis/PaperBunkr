import collections
import json
import os
import sys

out = sys.argv[1]
files = json.load(open(os.path.join(out, 'files.json'), encoding='utf-8'))
agg = collections.defaultdict(lambda: [0, 0, 0, 0])
for f in files:
    parts = f['File'].replace(os.sep, '/').replace('\\', '/').split('/')
    folder = '/'.join(parts[1:4]) if len(parts) > 4 else '/'.join(parts[1:3])
    a = agg[folder]
    a[0] += 1
    a[1] += f['Lines']
    if f['Status'] == 'dead':
        a[2] += 1
        a[3] += f['Lines']

print(f"{'folder':58} {'files':>5} {'lines':>6} {'deadF':>5} {'deadLn':>6}")
for k, (n, l, dn, dl) in sorted(agg.items(), key=lambda kv: -kv[1][3])[:34]:
    if dl:
        print(f"{k:58} {n:5} {l:6} {dn:5} {dl:6}")

for f in files:
    if f['Status'] == 'mixed':
        print('mixed:', f['File'], f['DeadTypes'][:5])
