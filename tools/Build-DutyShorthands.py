"""Build data/duty-shorthands.json from the local wiki copy and the game's duty names.

The wiki keeps a redirect for each shorthand players type: TEA, A8S, DRS, M5S.
The local copy (E:\\wiki\\ffxiv_wiki.db) stores no redirect markers. Each
redirect title is saved as its own page with the same text as the page it
points to. So pages with identical text are one duty under several titles.

The game's ContentFinderCondition names choose which title in a group is the
duty's real name. A group with no title that matches a game duty name is left
out: it is not a duty the game knows by that name.

Usage:
    python tools/Build-DutyShorthands.py <names.tsv> [wiki.db]

names.tsv is "<row id>\\t<name>" for each ContentFinderCondition row, read with
Lumina from column 7 (the name).
"""

import collections
import hashlib
import json
import pathlib
import re
import sqlite3
import sys

DST = pathlib.Path(__file__).resolve().parent.parent / 'data' / 'duty-shorthands.json'
WIKI = pathlib.Path(r'E:\wiki\ffxiv_wiki.db')


def field(text, name):
    match = re.search(r'^\|\s*' + name + r'\s*=\s*(.*)$', text, re.MULTILINE)
    return match.group(1).strip() if match else ''


def main():
    names_path = pathlib.Path(sys.argv[1])
    wiki_path = pathlib.Path(sys.argv[2]) if len(sys.argv) > 2 else WIKI

    game = {}
    for line in names_path.read_text(encoding='utf-8').splitlines():
        parts = line.split('\t')
        if len(parts) == 2 and parts[1].strip():
            game[parts[1].strip().casefold()] = int(parts[0])

    groups = collections.defaultdict(list)
    texts = {}
    db = sqlite3.connect(wiki_path)
    for title, text, template in db.execute('select title, raw_text, template_name from pages'):
        if not text or not template or 'Duty' not in template:
            continue
        key = hashlib.md5(text.encode('utf-8')).hexdigest()
        groups[key].append(title)
        texts[key] = text

    duties = []
    unmatched = 0
    for key, titles in groups.items():
        if len(titles) < 2:
            continue

        named = [t for t in titles if t.casefold() in game]
        if not named:
            unmatched += 1
            continue

        name = named[0]
        aliases = sorted(t for t in titles if t != name)
        level = field(texts[key], 'level')
        duties.append({
            'name': name,
            'type': field(texts[key], 'type'),
            'level': int(level) if level.isdigit() else 0,
            'aliases': aliases,
        })

    duties.sort(key=lambda d: d['name'].casefold())
    DST.write_text(json.dumps(duties, indent=1, ensure_ascii=False) + '\n', encoding='utf-8')
    print(f'Wrote {len(duties)} duties to {DST}. Left out {unmatched} group(s) with no game duty name.')


if __name__ == '__main__':
    main()
