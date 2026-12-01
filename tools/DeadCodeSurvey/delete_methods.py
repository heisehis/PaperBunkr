import collections
import json
import os
import re
import sys

methods_json, repo = sys.argv[1], sys.argv[2]
rows = [r for r in json.load(open(methods_json, encoding='utf-8')) if r['Status'] == 'dead']
by_file = collections.defaultdict(list)
for r in rows:
    by_file[r['File']].append(r)

removed = skipped = 0
for rel, methods in by_file.items():
    path = os.path.join(repo, rel)
    raw = open(path, 'rb').read()
    bom = raw.startswith(b'\xef\xbb\xbf')
    text = raw[3 if bom else 0:].decode('utf-8')
    newline = '\r\n' if '\r\n' in text else '\n'
    lines = text.split(newline)
    drop = set()
    for m in sorted(methods, key=lambda m: m['StartLine'], reverse=True):
        start, end = m['StartLine'] - 1, m['EndLine'] - 1
        block = lines[start:end + 1]
        shares_line = not re.match(r'^\s*(public|private|protected|internal|static|unsafe|new|async|extern|sealed|partial)\b', block[0])
        trailing = re.sub(r'^.*?[;}]\s*$', '', block[-1]).strip()
        if shares_line or trailing or any(l.lstrip().startswith('#') for l in block) or any(i in drop for i in range(start, end + 1)):
            skipped += 1
            print('skipped', rel, m['StartLine'], m['Name'])
            continue
        drop.update(range(start, end + 1))
        removed += 1
    for _ in range(3):
        i = 0
        while i < len(lines):
            if i not in drop or (i > 0 and i - 1 in drop):
                i += 1
                continue
            j = i
            while j < len(lines) and j in drop:
                j += 1
            p, q = i - 1, j
            if 0 <= p and q < len(lines):
                prev_blank, next_blank = not lines[p].strip(), not lines[q].strip()
                if (prev_blank or lines[p].rstrip().endswith('{')) and next_blank:
                    drop.add(q)
                elif prev_blank and lines[q].strip().startswith('}'):
                    drop.add(p)
            i = j
    out = [l for i, l in enumerate(lines) if i not in drop]
    open(path, 'wb').write((b'\xef\xbb\xbf' if bom else b'') + newline.join(out).encode('utf-8'))

print(f'removed {removed} methods, skipped {skipped}, files {len(by_file)}')
