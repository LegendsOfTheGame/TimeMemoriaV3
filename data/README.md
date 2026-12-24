# Reference data

Facts the game's own files do not carry. Everything here is shipped beside the
assembly and read at runtime, except where a section says otherwise.

## `toc.json` — 566 entries — **read by `TocService`**

Per-patch Main Scenario gates: the `Start` and `Final` quest ids for each patch,
plus `{Chain}Start` / `{Chain}Final` entries for the Chronicles of a New Era
raid series.

```json
{ "Patch": "5.3", "Expansion": "Shadowbringers", "Role": "Start", "Name": "...", "Ids": [69190] }
```

Needed for progression gating — deciding whether a player has reached a given
patch, so unreached content can be hidden unless spoiler mode is on. It also
drives `msqPatch` in the ledger export, which reports story position as a patch
number. The game's own tables express journal structure but not patch
boundaries, so there is no generated equivalent. This was worked out by hand and
is the reason the old repository must not simply be deleted.

### Keeping it current

Every patch from 2.0 to 7.5 has both a `Start` and a `Final` Main Scenario
quest. **When a patch adds Main Scenario, add its bookends here or story
position silently reports the previous patch.**

To find them: the Dawntrail MSQ lives in `JournalGenre` 14 (through 7.3) and 15
(7.4 onward), ordered by `sort`. The wiki names each journal section after its
closing quest, which is a useful cross-check — "Post-Dawntrail Main Scenario
Quests II" has 14 quests and ends on *Into the Mist*, matching genre 15 exactly.

Patches use the collapsed `x.y` form, so an `x.yz` patch extends the `x.y` row
rather than gaining one of its own. **7.56 did continue *Trail to the Heavens*** —
its `Final` now points to *Windborne* (id `71014`), the last of four quests
("Winter's Prelude Quests") added after it, confirmed against the client's own
`Quest` sheet via `tools/SheetProbe` on 8 Sep 2026.

## `festival-names.json` — 129 entries — **read by `FestivalService`**

Festival row id to a display name:

```json
"174": "Moonfire Faire (2026)"
```

The client reports which festivals are switched on, but every row in the game's
`Festival` sheet has a blank `Name`, so an active event arrives as a bare number.

Converted from `FestivalName.csv` in
[Critical-Impact/LuminaSupplemental](https://github.com/Critical-Impact/LuminaSupplemental),
which is crowd-sourced and **GPL-3.0** — compatible with this project's AGPL-3.0.
Placeholder rows (`None`, `Unknown`) are dropped so the service falls back to
`Festival #id` rather than displaying a lie, and a few names that had been
round-tripped through a UTF-7 encoder upstream are decoded (`Yo+AC0-kai` →
`Yo-kai`).

### Reading the names

The naming carries meaning worth knowing before "tidying" any of it away:

- **A year in the name** — `Hatching Tide (2021)` — is one specific year's run.
  Each year gets its own id, which is why the same event appears many times.
- **No year** — `Yo-kai Watch` — is a flag reused whenever that event returns.
- **`Special Event Flag`** marks that a recurring event is running. It is a real
  designation rather than a missing name — but it is not itself an event, and
  the event it accompanies is switched on separately under its own name. So
  `FestivalService` hides it: listing both shows the same thing twice, once
  under a label that means nothing to a player.
- **Zone world-state ids** are not events. They switch on scenery, NPCs or music
  in one zone. `FestivalService.WorldStateIds` hides them by id, because this file
  is regenerated from upstream. Festival 256 is the Unmoored Isle (patch 7.56).
  Festival 261 is the Starlight music in Lower Jeuno.
- **Not every festival is a seasonal event.** Id 101 is `Ocean Fishing`, which
  the client switches on only while you are aboard the boat and off the moment
  you leave. It is deliberately *not* filtered — it is unique and briefly true.

That distinction is the whole rule for hiding anything here: `Special Event Flag`
goes because something else already says the same thing under a better name.
Nothing goes merely for being unfamiliar. Filtering by an allowlist of expected
names is what made Yo-kai Watch invisible in the previous version, and reading
the client instead is the reason it is visible now.

Refresh by re-running `tools/Convert-FestivalNames.py` against a fresh copy of
the upstream CSV.

## `quest-patches.json` — 5,343 ids — **read by `QuestPatchService`**

Quest id to the patch that introduced it:

```json
"65821": 2.0
```

No patch data exists in the game files — there is no `Patch` sheet, only
`ExVersion` with its six expansion rows. This was fetched from Garland Tools,
which derives it by diffing XIVAPI dumps across versions.

Quests that were replaced by a later patch keep every id, and the ids disagree:
*Way of the Gladiator* is `65821` = 2.0 and `65789` = 3.1, because 3.1 added a
second route into the same content. **Resolve a multi-id quest to the lowest
patch across its ids** — the question is when the content first existed. Do not
use lowest id; the two do not correlate.

Refresh with `tools/Fetch-QuestPatches.ps1`, which is resumable.

## `bestiary.json` — 50 entries — **read by `BestiaryFeature`**

One row for each beast in the Master's Bestiary (Beastmaster):

```json
{ "No": 2, "Name": "Squirrel", "Source": "Ground Squirrel", "Zone": "Central Shroud", "X": 24, "Y": 16, "DutyNote": null, "MinLevel": 1, "Gourd": null }
```

`No` is the `XBMPet` row id. The game uses the same id for its capture state.
`Source` is the enemy that you tame the beast from. `Zone`, `X` and `Y` give
the map position. `DutyNote` gives the position when the beast is in a duty.
`Gourd` names the Kornago Gourd that unlocks the beast.

The game files do not record where to tame each beast. This file is a copy of
`data.json` from the Bestiary Mapper plugin. When you change one copy, change
the other copy too. The zone name must be the same as a `PlaceName` in the
`TerritoryType` sheet, or the map flag does not open.

The capture state is not in this file. The plugin reads it live from
`XBMManager`.

## `hunting-log.json` — 666 monster slots — **read by `HuntingLogFeature`**

Where to find each Hunting Log monster. The key is the `MonsterNote` row id
(class id × 10000, or Grand Company id × 1000000, plus rank × 10 plus task
number). The value has one entry for each monster slot of that task, in the
same order as `MonsterNote.MonsterNoteTarget`. Each slot is a list of
locations:

```json
"30032": [[[153, 6, 0, 15, 29]], [[146, 23, 0, 20.5, 35]], [[137, 17, 0, 16.6, 26.1]]]
```

A location is `[TerritoryType, Map, duty TerritoryType, X, Y]`. The duty
TerritoryType is 0 for an open-world location. When it is not 0, the monster
is inside that duty.

The game files give only a zone and a sub-area name for each monster
(`MonsterNoteTarget.PlaceNameZone` / `PlaceNameLocation`), with no
coordinates. This file was converted on 22 Nov 2026 from `Hunty/monsters.json`
in the Hunty plugin ([Infiziert90/Hunty](https://github.com/Infiziert90/Hunty),
commit `b3c9125`, MIT License). The conversion matched every Hunty task to a
`MonsterNote` row by its name and covered all 666 slots. Six Hunty monster ids
are a different `BNpcName` row with the same name (Russet Yarzon, Puk
Hatchling). The plugin takes names from the sheet, so this has no effect.

The monster names, the kill counts that a task needs, and the player's kills
are not in this file. The plugin reads them from `MonsterNote` and from
`MonsterNoteManager`.

## `quest_category_index.json` — 3,817 entries

Maps quest id to a category path and a display order:

```json
"65621": { "Path": "A Realm Reborn/Main Scenario", "Order": 12 }
```

Used by the old codebase to order class and job quests. The current data layer
gets ordering from `Quest.SortKey` and structure from `JournalGenre`, so this is
most likely redundant. Retained until that is confirmed rather than assumed.

---

All of these are read-only. If one becomes genuinely unused, delete it in a
commit that says so, rather than letting it rot here.
