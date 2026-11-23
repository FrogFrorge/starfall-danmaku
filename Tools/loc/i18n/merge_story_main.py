"""Fold the rewritten main story into the translation pipeline.

Takes the per-scene files written while translating (zh -> {ja, fr}) plus the English in
Tools/loc/story_main_en.json, gives every new Chinese line an id in source.json, and writes the
Japanese and French into out_ja_3.json / out_fr_3.json so build.py picks them up.

    python Tools/loc/i18n/merge_story_main.py <folder with tr_*.json>
"""
import glob, io, json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
SRC = os.path.join(HERE, 'source.json')
EN = os.path.join(ROOT, 'Tools', 'loc', 'story_main_en.json')
sys.stdout.reconfigure(encoding='utf-8')

tr = {}
folder = sys.argv[1] if len(sys.argv) > 1 else HERE
for f in sorted(glob.glob(os.path.join(folder, 'tr_*.json'))):
    part = json.load(io.open(f, encoding='utf-8'))
    tr.update(part)
    print('%-14s %3d lines' % (os.path.basename(f), len(part)))

en = json.load(io.open(EN, encoding='utf-8'))
src = json.load(io.open(SRC, encoding='utf-8'))
by_zh = {r['zh']: r for r in src}
next_id = max(r['id'] for r in src) + 1

added = 0
for zh, e in en.items():
    if zh in by_zh:
        by_zh[zh]['en'] = e
        continue
    row = {'id': next_id, 'zh': zh, 'en': e}
    src.append(row)
    by_zh[zh] = row
    next_id += 1
    added += 1
json.dump(src, io.open(SRC, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print('source.json: %d new lines, %d total' % (added, len(src)))

for lang in ('ja', 'fr'):
    out = {}
    missing = 0
    for zh, both in tr.items():
        row = by_zh.get(zh)
        if row is None:
            print('  not in source.json:', zh[:30])
            continue
        t = both.get(lang, '').strip()
        if t:
            out[str(row['id'])] = t
        else:
            missing += 1
    p = os.path.join(HERE, 'out_%s_3.json' % lang)
    json.dump(out, io.open(p, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    print('%s: %d lines written, %d blank' % (os.path.basename(p), len(out), missing))

todo = [zh for zh in en if zh not in tr]
print('still untranslated (ja/fr):', len(todo))
for zh in todo[:5]:
    print('   ', zh[:40])
