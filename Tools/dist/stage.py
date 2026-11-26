"""Copies everything that ships beside the exe into a built folder.

    python Tools/dist/stage.py full      -> Godot/Build/StarfallDanmaku
    python Tools/dist/stage.py demo      -> Godot/Build/StarfallDemo

Run it after an export: the export writes the exe and its data, and nothing else.
"""
import os, shutil, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
DIST = os.path.join(ROOT, 'Godot', 'Dist')
TARGETS = {'full': ('StarfallDanmaku', 'README 請先讀我 (full).txt'),
           'demo': ('StarfallDemo', 'README 請先讀我 (demo).txt')}

which = sys.argv[1] if len(sys.argv) > 1 else ''
if which not in TARGETS:
    raise SystemExit('usage: stage.py full|demo')
folder, readme = TARGETS[which]
out = os.path.join(ROOT, 'Godot', 'Build', folder)
if not os.path.isdir(out):
    raise SystemExit('not built yet: ' + out)

shutil.copyfile(os.path.join(DIST, readme), os.path.join(out, 'README 請先讀我.txt'))
for name in ('LICENSES 授權.txt', 'LICENSES-ENGINE.txt'):
    shutil.copyfile(os.path.join(DIST, name), os.path.join(out, name))
print('staged', which, '->', out)
