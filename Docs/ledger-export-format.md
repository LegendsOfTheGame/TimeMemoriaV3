# Time Memoria → Adventurer's Ledger clipboard export

Contract for the payload written by **Copy for Adventurer's Ledger** on the
Progression tab.

- **Transport:** system clipboard only. The plugin makes no outbound requests.
- **Trigger:** user presses the button. Never automatic.
- **Direction:** one-way, plugin → ledger.

Everything below is **implemented and verified in Time Memoria 3.0.1** unless a
row says otherwise.

---

## Payload

Real output for *Haurche Greystone* (Mateus).

```json
{
  "source": "time-memoria",
  "version": "3.0.1.0",
  "exported": "2026-08-04T03:11:22.4180000Z",
  "name": "Haurche Greystone",
  "server": {
    "pdc": "North America",
    "ldc": "Crystal",
    "world": "Mateus"
  },
  "comm": 831,
  "playtime": {
    "days": 36,
    "hours": 13,
    "asOf": "2026-08-04T02:49:07.1120000Z"
  },
  "combat": {
    "Paladin": 86.505,
    "Warrior": 32.283,
    "Dark Knight": 0,
    "Gunbreaker": 0,
    "White Mage": 91.853,
    "Scholar": 100,
    "Astrologian": 0,
    "Sage": 0,
    "Monk": 0,
    "Dragoon": 0,
    "Ninja": 0,
    "Samurai": 0,
    "Reaper": 0,
    "Viper": 0,
    "Beastmaster": 0,
    "Bard": 100,
    "Machinist": 0,
    "Dancer": 71.218,
    "Black Mage": 0,
    "Summoner": 100,
    "Red Mage": 0,
    "Pictomancer": 0,
    "Blue Mage": 5.283
  },
  "craft": {
    "Carpenter": 100,
    "Blacksmith": 66.007,
    "Armorer": 62.344,
    "Goldsmith": 62.966,
    "Leatherworker": 62.582,
    "Weaver": 62.433,
    "Alchemist": 65.557,
    "Culinarian": 71.458
  },
  "gather": {
    "Miner": 90.422,
    "Botanist": 100,
    "Fisher": 84.988
  },
  "msqBreakdown": {
    "arr": 240,
    "hw": 138,
    "stb": 162,
    "shb": 157,
    "ew": 155,
    "dt": 125
  },
  "msqPatch": {
    "cleared": "7.2",
    "reached": "7.3"
  }
}
```

---

## `quests` — completion per journal section

```json
"quests": {
  "overall": 901, "msq": 583, "era": 19,
  "side": 148, "allied": 20, "class": 140, "leve": 51
}
```

| Key | Journal section |
|---|---|
| `msq` | Main Scenario |
| `era` | Chronicles of a New Era |
| `side` | Sidequests |
| `allied` | Allied Society Quests |
| `class` | Class & Job Quests |
| `leve` | Levequests |

**`overall` is the sum of those six, not the plugin's own Overall.** The plugin
has a seventh section, **Other Quests**, that the ledger has no bucket for.
Sending our Overall would include it and break the ledger's own
"sub-categories sum to Overall" check.

Counts ignore the Settings toggles for excluding Other Quests and Levequests.
Those change what the plugin displays; they are not a claim about what the
character has done, and a display preference must not rewrite stored data.

`questTotals` stays ledger-side. Our denominators are character-filtered — the
starting city, class and Grand Company routes not taken are excluded — so two
characters legitimately have different totals, and ours would not match a static
reference set.

---

## `msqPatch` — story position as a patch

For the ledger's **MSQ Progress** field, and for gating routines on story
milestones. This is how players actually describe their position — "I'm on
6.3" — rather than a quest count.

| Key | Meaning |
|---|---|
| `cleared` | Last patch whose **closing** MSQ quest is complete |
| `reached` | Last patch whose **opening** MSQ quest is complete |

Both require the quest to be **complete**, not merely accepted. `reached: "7.3"`
means 7.3's opening quest is finished and you are inside that patch's content.

`reached` can be one patch ahead of `cleared`: a character who has finished 7.3's
opening quest but not its last one reports `cleared: "7.2", reached: "7.3"`.

**Which to use depends on what the field means to you.**

- If it mirrors what a player would type for "where am I in the story", use
  `reached`. That is the natural reading, and it matches values already entered
  by hand — switching such a field to `cleared` would roll existing users
  backwards by up to a patch on their first import.
- If it gates content that must not appear early, `cleared` is the strict floor.

Pandora Lunar uses `reached`, because its `c.patch` field was hand-entered with
the first meaning.

Either key may be absent, and the whole object is omitted if both are. A brand
new character sends no `msqPatch` at all. **Never store an absent value over one
you already hold** — same rule as `playtime`.

### Known ceiling

The patch boundaries stop at the last patch recorded in `toc.json`, currently
**7.5** — which is also the newest patch to add any Main Scenario, since 7.55
added none. So there is no gap at present.

The ceiling still matters on the day a patch lands: until the new bookends are
added, a character who has finished it reports the previous patch. **It is always
a floor, never an overstatement** — so an importer should never write a lower
value over a higher stored one. Take the greater of the two.

Values are strings, not numbers — `"7.2"`, not `7.2` — because `7.10` will
eventually exist and would sort and compare wrongly as a float. Compare by
splitting on the dot, or map to an ordinal.

---

## `unlocks` — which features this character actually has

```json
"unlocks": {
  "goldSaucer": true, "miniCactpot": true, "jumboCactpot": true,
  "fashionReport": true, "challengeLog": true, "treasureHunt": true,
  "deepDungeon": false, "retainerVenture": true, "pvp": false, "leves": true,
  "huntDaily": true, "eliteHunt": true,
  "clanHunt": true, "veteranHunt": true, "veteranHuntElite": false,
  "nutsyHunt": false, "nutsyHuntElite": false,
  "guildshipHunt": false, "guildshipHuntElite": false,
  "dawnHunt": false, "dawnHuntElite": false,
  "wondrousTails": true,
  "fauxHollows": false, "customDelivery": true, "domanEnclave": true,
  "islandSanctuary": false, "cosmicExploration": false,
  "eureka": true, "bozja": false, "occultCrescent": false,
  "blueMage": false, "maskedCarnivale": false, "anima": true, "yorha": false,
  "zodiacMaps": true, "alliedSociety": true,
  "arcadion": false, "windurst": false,
  "grandCompany": true, "squadron": true
}
```

**This is what `requires` was always approximating.** A main scenario patch was
the only progress figure the export carried, so the ledger had to express
"completed Fantastic Mr. Faux" as "reached patch 5.0". That is wrong in both
directions — it shows Faux Hollows to someone twenty quests into Shadowbringers,
and no patch number at all can express "owns a Gold Saucer pass".

Every key but the last two is `QuestManager.IsQuestComplete` over the quest that
unlocks the feature, read from memory at export time. The ids came from the
wiki's Unlock sections and were checked against the plugin's own
`quest-patches.json` — every one present, patches agreeing. Where an unlock lists
several ids they are starting-city or Grand Company variants of one quest, and
the test is any-of.

`grandCompany` is enlistment. `squadron` is Grand Company rank ≥ 9 — Second
Lieutenant, the rank that opens Adventurer Squadrons, the daily Hunt bills and
player housing, so one read gates several rows.

**The Hunt is five hunts.** Each expansion has its own board, its own unlock
chain and its own weekly elite bill, so there is a daily key and an elite key per
expansion. A Realm Reborn is the one exception: *Let the Hunt Begin* opens the
daily bills and the weekly B-rank bill together, so `huntDaily` answers for both
ARR rows and there is no separate ARR elite key.

`eliteHunt` is **Heavensward**, despite the unqualified name — it is *Elite and
Dangerous*, level 60, patch 3.0, which the wiki says unlocks Heavensward elite
marks. The name is kept because published builds already send it and its value
has never changed; only which row should read it was wrong.

**Absent means "this build did not know about that unlock", never false.** Fall
back to your own patch gate for a missing key. If absent and false meant the same
thing, adding a key in a later version would read as every character suddenly
unlocking that feature.

The whole object is omitted when the player is not loaded, since a payload of
falses would tell the ledger to hide everything.

### Not covered

`zodiac`. "A Relic Reborn" is per weapon — thirteen quests with no shared entry —
so no single id means "has started the Zodiac line". Anything gated on it (Morbid
Motivation) stays ungated rather than gated on an arbitrary one.

---

## Level encoding

`level + (currentExp ÷ expRequiredForThisLevel)`, rounded to **3 decimals**.

| Job | Level | Exp | Encoded |
|---|---|---|---|
| Paladin | 86 | 4,665,561 / 9,231,000 | `86.505` |
| Fisher | 84 | 7,853,871 / 7,948,000 | `84.988` |

- **Max level emits a bare integer** — `100`, never `100.0` or `101`. The game
  keeps reporting an experience requirement at the ceiling instead of zero, so
  max is detected from the character's level cap.
- **`0` is ambiguous** — unlocked-but-unlevelled and never-unlocked are
  indistinguishable in game data.
- **Summoner and Scholar share one experience slot** and always report identical
  values. This is correct, not duplication.
- **Beastmaster ships before it is playable** (8 Sep 2026). Already in the game's
  data, exports as `0` until then.

---

## Field status

| Field | Source | Status |
|---|---|---|
| `combat` / `craft` / `gather` | `IPlayerState.GetClassJobLevel` + `GetClassJobExperience`, `ParamGrow.ExpToNext` | **Built.** Verified job-by-job against the in-game Character panel |
| `name` | `IPlayerState.CharacterName` | **Built** |
| `server.world` | `IPlayerState.HomeWorld` | **Built** |
| `server.ldc` | `World → WorldDCGroupType.Name` | **Built** |
| `server.pdc` | `WorldDCGroupType → WorldRegionGroup.Name` | **Built** |
| `comm` | `IPlayerState.PlayerCommendations` | **Built** |
| `playtime` | Parsed from the `/playtime` system message, plus observed time since | **Built.** Estimated to the export time when `est` is 1 — see below |
| `msqBreakdown` | Filtered MSQ bucket counts per expansion | **Built.** ARR correctly reports 240, not the 289 raw rows, so starting-city and Grand Company filtering is applied |
| `msqPatch` | `toc.json` patch bookends vs `QuestManager.IsQuestComplete` | **Built.** Feeds the MSQ Progress field — see section above. Pandora Lunar consumes `reached` |
| `msqBreakdownTotals` | — | **Deliberately not sent.** Static reference data the ledger already holds, and ours understates Dawntrail |
| `quests` | Top-level journal section completion | **Built.** Six sections plus `overall` — see section below |
| `questTotals` | — | **Deliberately not sent.** Our denominators are character-filtered and would not match the ledger's static ones |
| `huntGroups` | The 16 A/S "Mark of the ..." achievements (ARR, HW, SB): completion bitmap, or the progress slot when the player views one or presses a read button | **Built.** Array of `{id, count, max, asOf}`; `id` is the Achievement row id. The game's count per group only, never which marks. A group never read is left out |

| `huntLog` | `MonsterNoteManager` (12 blocks: 8 classes, Rogue, 3 Grand Companies), saved per character by `HuntingLogService` | **Built 22 Nov 2026.** See the section below |

### `huntLog` — the Hunting Log

```json
"huntLog": {
  "asOf": "2026-11-22T18:40:00.0000000Z",
  "logs": { "GLA": [1, 3,3,0,0, 3], "MRD": [3, 4,0,0,0, 4,3,0,0, 4], "gc1": [3] }
}
```

- The key is the class's English abbreviation (`GLA`, `PGL`, `MRD`, `LNC`,
  `ARC`, `CNJ`, `THM`, `ACN`, `ROG`) or `gc1`, `gc2`, `gc3` (Maelstrom, Twin
  Adder, Immortal Flames).
- The first number is the rank: the number of ranks complete, which is also
  the 0-based current rank. Classes have 5 ranks and Grand Companies have 3.
  A finished log is the rank alone (`[5]` or `[3]`).
- The numbers after the rank are the kill counts of the current rank: 4 for
  each of the 10 tasks, in task order, with the trailing zeros cut off. So
  `"MRD": [3, 4,0,0,0, 4,3,...]` means rank 4, task 1 monster 1 has 4 kills,
  task 2 monsters 1 and 2 have 4 and 3.
- Ranks below the rank are complete. Ranks above it have no kills.
- The monster names and the count each monster needs are not in the export.
  They are in the `MonsterNote` sheet: row = class id × 10000 (Grand Company
  id × 1000000) + rank × 10 + task number (1-10).
- Only unlocked classes (level above 0) are sent. A Grand Company log with no
  progress is left out. The whole block is left out when the plugin has never
  read the log for this character.
- The reading never goes down: a rank never falls, and a count never falls
  inside the same rank. `asOf` is the time of the last change.

### `collections.nextSteps` — the Next Steps list

Implemented in TMv4 (4.0). The list that the plugin shows in **Next Steps**, in
the same order, with a maximum of 10 entries. The ledger shows this list and
does not calculate its own. Each entry has these fields:

| Field | Type | Content |
|---|---|---|
| `goal` | string | `MainScenario`, `MentorTank`, `MentorHealer`, `Duty`, `Relic` or `JobQuest` |
| `kind` | string | The heading, for example "Job quests: Summoner" |
| `title` | string | The quest, duty or relic stage, in the client language |
| `ex` | number or null | The expansion (`ExVersion` row). `null` for a relic. |
| `meta` | string | The journal genre, place and level |
| `why` | string | One fact, for example "Needs Lv 90. Healer is 72." |

The field is absent when the list is empty, and in exports from older versions.
The ledger then uses its own rules. A goal that the player turns off in Settings
is not in the list.

### Not available from the plugin

`duty`, `tradeCollected`, `tradeMade`, `routines`, `notes`, `custom`,
`jobQuestsDone`. These stay ledger-side and must not be touched by an import.

`societies` rank/points sits in game memory but has not been investigated.

---

## Notes for the importer

1. **Merge, never replace.** The payload is a subset of a character record.
   Anything absent must survive untouched — particularly `routines` and their
   `lastDone` timestamps, `notes`, and `jobQuestsDone`. **Absent means "no
   data", never "zero".**

2. **Do not match on name.** The ledger holds *"Haurchefaunt Greystone"*; the
   game reports *"Haurche Greystone"*. Use an explicit user-chosen link, or
   `name + world` with a confirmation step. Never auto-create a record.

3. **`msqBreakdown` is completion only.** In the sample it happens to equal the
   totals because this character has finished all MSQ — do not assume that
   holds. Dawntrail reads `125` against the true `139`; the missing 14 are the
   7.4 quests the plugin does not yet carry.

4. **`quests` / `questTotals` are absent and will stay absent** until the data
   layer reports them correctly. The current build is missing Beast Tribe,
   Feature and Levequest data and runs roughly 28% short. Gate on `version`
   rather than probing for the fields.

5. **Two timestamps, different meanings.** `exported` is when the snapshot was
   taken — everything except playtime is live as of then. `playtime.asOf` is
   when lifetime playtime was last refreshed, which only happens when the
   player runs `/playtime`. If `asOf` is missing but `days`/`hours` are
   present, the figure predates this version and its age is unknown.

   **Estimated playtime.** When `playtime.est` is `1`, `days`/`hours` are the
   last `/playtime` reply plus the logged-in time the plugin observed since.
   Then `asOf` is the export time, and `readAt` is the time of the last
   `/playtime` reply. The plugin never runs `/playtime` itself. MemoriaProbe
   checked the estimate on 12 November 2026: three comparisons, one across a
   full game exit, all within the one-minute truncation of `/playtime`. Time
   played while the plugin is not loaded is missing until the player runs
   `/playtime` again. Without `est`, the fields have the old meaning. A record
   saved before this version sends no `est` until the player runs `/playtime`
   once.

6. **Job names are the English sheet names, title-cased**, matching the keys
   already used in `combat` / `craft` / `gather`.

7. Raw `exp` / `expToNext` integers can be added alongside the encoded decimals
   if the ledger ever wants exact progress bars.
