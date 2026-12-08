"""Build data/item-sources.json from the local wiki copy.

The game sheets do not say which enemy drops an item, and the shop sheets do
not say plainly which NPC stands behind a shop. The wiki has both:

- An enemy page has a "Drops table row" for each item it drops, and an
  "NPC location info" row (zone, map coordinates, level) for each place it
  stands.
- A vendor page has a "vendor table row" (item, cost, and a requirement when
  there is one) for each item it sells, and the NPC's own zone and map
  coordinates in its infobox.

Only crafting materials are kept (the wiki's Item infobox "type"), because the
Levequests tab asks for sources only for materials it cannot craft. A place
without map coordinates (a deep dungeon floor, a duty) is left out: the tab
can only flag a map.

The local copy stores each redirect as its own page with the same text, so
pages are read once per distinct text, and the NPC's infobox name (not the
page title) names it.

Usage:
    python tools/Build-ItemSources.py [wiki.db]
"""

import json
import pathlib
import re
import sqlite3
import sys

DST = pathlib.Path(__file__).resolve().parent.parent / 'data' / 'item-sources.json'
WIKI = pathlib.Path(r'E:\wiki\ffxiv_wiki.db')

NUMBER = r'-?\d+(?:\.\d+)?'


def field(text, name):
    match = re.search(r'^\|\s*' + name + r'\s*=\s*(.*)$', text, re.MULTILINE)
    return match.group(1).strip() if match else ''


def clean(value):
    """Drops wiki link brackets: "[[Urqopacha]]" -> "Urqopacha"."""
    value = re.sub(r'\[\[(?:[^|\]]*\|)?([^\]]*)\]\]', r'\1', value)
    return value.strip()


def coordinates(value):
    """ "27.5,11.7" or "27.5, 11.7" (a third number, Z, is ignored)."""
    numbers = re.findall(NUMBER, value)
    if len(numbers) < 2:
        return None
    return round(float(numbers[0]), 1), round(float(numbers[1]), 1)


def row_field(row, name):
    match = re.search(r'(?:^|\|)\s*' + name + r'\s*=\s*([^|]*)', row)
    return clean(match.group(1)) if match else ''


def main():
    wiki_path = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else WIKI
    db = sqlite3.connect(wiki_path)

    materials = set()
    for title, raw in db.execute("select title, raw_text from pages where template_name = 'Item infobox'"):
        if field(raw, 'type').lower() == 'crafting material':
            materials.add(title)

    drops = {}
    vendors = {}
    seen = set()

    for title, raw in db.execute("select title, raw_text from pages where template_name = 'NPC infobox'"):
        if raw in seen:
            continue
        seen.add(raw)

        name = clean(field(raw, 'name')) or title

        dropped = [d.strip() for d in re.findall(r'\{\{Drops table row\|([^|}]+)', raw)]
        dropped = [d for d in dropped if d in materials]
        if dropped:
            places = []
            for row in re.findall(r'\{\{NPC location info\|([^}]*)\}\}', raw):
                parts = [p.strip() for p in row.split('|')]
                if len(parts) < 2:
                    continue
                xy = coordinates(parts[1])
                if xy is None:
                    continue
                level = parts[2] if len(parts) > 2 else ''
                places.append({'zone': clean(parts[0]), 'x': xy[0], 'y': xy[1], 'level': level})

            if not places:
                xy = coordinates(field(raw, 'coordinates'))
                zone = clean(field(raw, 'location'))
                if xy is not None and zone:
                    places.append({'zone': zone, 'x': xy[0], 'y': xy[1], 'level': field(raw, 'level')})

            for item in dropped:
                for place in places:
                    entry = {'enemy': name, **place}
                    if entry not in drops.setdefault(item, []):
                        drops[item].append(entry)

        rows = re.findall(r'\{\{vendor table row\|([^}]*)\}\}', raw)
        if rows:
            xy = coordinates(field(raw, 'coordinates'))
            zone = clean(field(raw, 'location'))
            if xy is None or not zone:
                continue

            for row in rows:
                item = row_field(row, 'item')
                if item not in materials:
                    continue
                entry = {
                    'npc': name,
                    'zone': zone,
                    'x': xy[0],
                    'y': xy[1],
                    'cost': row_field(row, 'cost'),
                }
                requirement = row_field(row, 'req')
                if requirement:
                    entry['req'] = requirement
                if entry not in vendors.setdefault(item, []):
                    vendors[item].append(entry)

    result = []
    for item in sorted(set(drops) | set(vendors)):
        entry = {'item': item}
        if item in drops:
            entry['drops'] = drops[item]
        if item in vendors:
            entry['vendors'] = vendors[item]
        result.append(entry)

    DST.write_text(json.dumps(result, ensure_ascii=False, indent=1) + '\n', encoding='utf-8')
    print(f'{len(result)} items, {sum(len(v) for v in drops.values())} drop places, '
          f'{sum(len(v) for v in vendors.values())} vendor rows -> {DST}')


if __name__ == '__main__':
    main()
