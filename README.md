# Tales of Milestones

A FFXIV Dalamud plugin for quest progression and pacing — a reflective notebook
for your story journey, not a scoreboard.

> ⚠️ This plugin **cannot** be used for ACT/FFLogs-style performance analysis.
> It does not track, read, or evaluate combat performance in any way.

![The Quests tab](assets/quests.png)

Browse by expansion and section, or let **Recommended** answer "what next" — the
oldest thing outstanding, the next Main Scenario quest, and the next quest for
every job you have actually unlocked. The patch each quest arrived in is not in
the game's own tables; it ships as data.

| | |
|---|---|
| ![Overview](assets/overview.png) | ![Progression](assets/progression.png) |
| Completion by expansion and by section. Excluded categories stay visible but uncounted. | Class and job levels, coloured by role, marking the least progressed in each. |

![The at-a-glance window](assets/mini.png)

A small companion window for while you are actually playing: playtime with the
age of the reading, session and lifetime pacing, and the battle jobs furthest
behind.

Every window above is drawn with the game's own widgets. There is a classic
ImGui version of all of it too — `/tm classic` — and a setting for which one
`/tm` opens.

---

## Status: released

**Tales of Milestones is published.** Install it by adding this repository to Dalamud's
custom plugin repositories:

```
https://raw.githubusercontent.com/LegendsOfTheGame/TimeMemoriaV3/main/repo.json
```

It is also carried by [Senither's plugin
list](https://dalamud-plugins.senither.com/plugin/TimeMemoriaV3), which merges a
number of third-party repositories into a single URL.

Two earlier versions were built and flown before this one, which is why it began
at **3.0** rather than 1.0 — it is shaped by what they taught.

[TimeMemoriaV2](https://github.com/LegendsOfTheGame/TimeMemoriaV2) is kept for
reference. It maintained its quest data by hand — 288 JSON files needing an
update every patch — and that is why it stalled: patch 7.5 landed in April 2026
and the data was never added.

This version reads quest data from the game's own journal tables instead, so a
patch's content appears the day it lands and no one has to do anything. That is
the whole point of the rebuild, and it is a direct answer to how the last one
failed. Numbering it 1.0 would hide that.

### Module state

| Module | State |
|---|---|
| Quest UI | ✅ generated from journal tables |
| News / Events | ✅ feed plus client-read festivals |
| Playtime & pacing | ✅ session and lifetime |
| Class & job progression | ✅ with clipboard export |
| Patch attribution | ✅ patch column on quests and What's New |
| Native game windows | ✅ every tab, plus a companion window |
| Ocean Fishing helper | 🔜 Soon™ |

### Versioning

`MAJOR.MINOR.PATCH.API` — first released at **`3.0.0.15`**.

The last digit is the Dalamud API level the build targets, so you can tell which
game version a build is for without opening the manifest. It is safe in the last
position: API levels only ever climb, so the version stays monotonic, which
Dalamud requires for updates to install. Putting it *first* would make a routine
API bump look like a major release of the plugin.

Time Memoria v2 used `AA.B.C.D`, where the digits encoded API level, expansion
band, patch band, and how many quest buckets had been hand-extracted. That was
right for a plugin whose central problem was migrating quest data by hand — the
version told you how far through it you were.

This version has no buckets, and covers every expansion and patch the moment the
game does. Under the old scheme it would read `15.7.5.9` on day one and never
move again. The module table above carries what those digits used to.

### What works

- Quest data generated from the game's own journal tables — no hand-maintained
  quest files, so a patch's content appears the day it lands
- Two-panel questline tree, chain-grouped, with search across every expansion
  including ones the tree is hiding
- Suggested next quest, and per-expansion and per-category progress
- The patch each quest arrived in — not in the game files at all, so it ships
  as data
- MSQ progression gating, spoiler mode, free-trial mode
- Class and job levelling, role-coloured, with clipboard export
- Playtime pacing, session and lifetime
- World state: maintenance windows, patch status, and active events read from
  the client rather than only from the news feed
- What's New — quests added since the baseline snapshot, with the build they
  arrived in
- Per-character completion dates from first install onwards
- Help and Credits

---

## Building

Native UI comes from [KamiToolKit](https://github.com/MidoriKami/KamiToolKit),
which is not published as a package — it is a submodule, and **the build will
fail without it**:

```
git clone --recurse-submodules https://github.com/LegendsOfTheGame/TimeMemoriaV3
```

Already cloned? `git submodule update --init --recursive`, then:

```
dotnet build TimeMemoria.csproj
```

Requires the .NET 10 SDK and a Dalamud development environment.

The assembly is named `TimeMemoriaV3` permanently. Dalamud derives InternalName
from it, and InternalName keys the configuration file and the directory holding
the quest journal — renaming it would orphan both. Only the display name matters
to anyone using the plugin, and that is `Tales of Milestones` (formerly Time Memoria).

---

## Credits

Time Memoria's quest data layer derives from **QuestTracker**, originally by
[isaiahcat](https://github.com/isaiahcat/QuestTracker) and currently maintained
by [keifufu](https://github.com/keifufu/QuestTracker), used under AGPL-3.0. It
is an independent plugin, not affiliated with or endorsed by either author.

See [NOTICE](NOTICE) for the full attribution and the list of changes.

Inspiration, though no code, also came from
[BetterPlaytime](https://github.com/caitlyn-gg/BetterPlaytime) by Infi and
Caitlyn, and [LeveHelper](https://github.com/Haselnussbomber/LeveHelper) by
Haselnussbomber.

---

## Compliance

Tales of Milestones is strictly a quest progression and pacing tool.
[Docs/PRODUCT.md](Docs/PRODUCT.md) gives the full limits and each exception.

It does **not**:

- Read or display DPS, HPS, deaths, wipes, or duty results
- Integrate with ACT, FFLogs, or any combat log format
- Automate any in-game interaction. It never starts a game action by itself and
  never repeats one
- Transmit your data anywhere — the clipboard export is local and user-initiated

A few features act in the game, and only when you click or type a command:

- **Open the map.** A click on a quest, beast, Hunting Log or held leve location
  opens the game map at that location.
- **Open the Master's Bestiary.** `/bmap` opens the game's own window beside the
  plugin's list.
- **Eat a meal.** An "Eat" button in the Food row, or `/tm eat` with a role, uses
  one meal from your inventory. The command works only when you hold one kind of
  meal for that role. If not, the Food row opens and you select the meal. The
  plugin never eats again when the bonus ends.
- **Change gear set.** In the Hunting Log, a click on a class name in the summary
  changes to your gear set for that class. If you have more than one, you select
  it from a list.
- **Gather with GatherBuddy.** If GatherBuddy is loaded, a right-click on a Gather
  line in Held leves shows "Gather (GatherBuddy)". Select it to send `/gather` and
  the item name to GatherBuddy. The text does not go to the game chat.
- **Read achievement counts.** "Read achievement counts" and "Read counts, copy
  everything" ask the game server for 19 achievement counts, one at a time. If
  the server does not answer, the plugin asks for that count again, up to 3 times
  in total. The plugin requests no other data from the game server. It never
  sends these requests at login or on a timer.

The plugin prints in your own chat log to answer a command that you typed. The
Currency Exchange line below is the only other text that it prints. Other players
cannot see this text.

Two game windows can show an eye button. When a quest reward is food, or when
a reward option is gear, the quest turn-in window shows an eye beside "Reward".
A click opens `/tm food`, which lists the food your accepted quests give and the
role each meal suits. For gear, it shows how each option changes the bonuses that
your current class uses, and marks the largest total gain "Most improved". The eye
opens nothing by itself and changes nothing in the game window, and it can be
turned off in Settings.

When a Currency Exchange window sells an item that your held leves still need,
that window shows an eye. Its tooltip gives the count and the cost, and a click
opens Levequests, Held leves. An optional setting (off by default) prints the
same text once in your own chat log each time the shop opens. Nobody else sees
the line, and the plugin never types in chat. Both are in Settings and in
`/tm setup`.

If Allagan Tools is installed, the Held leves tab asks it, through its
plugin interface, for what your saddlebag and retainers hold. Without it, the
plugin reads the game's own Search for Item list. Either way, the free company
chest is not counted.

If GatherBuddy is loaded, the Held leves tab also asks it when a timed gathering
item is available, and shows a clock time.

The plugin makes one network request outside the game. The News tab downloads
one public file, `LatestNews.json`, from this project's own
[ffxiv-latest-news](https://github.com/LegendsOfTheGame/ffxiv-latest-news)
repository on GitHub. A script in that repository builds the file every 6 hours
from the Lodestone news that [lodestonenews.com](https://lodestonenews.com)
collects. The plugin downloads the file once when it loads. While the News tab
is open, it downloads the file again every 15 minutes in the hour after each
6-hour build, and every 30 minutes at other times. After a failed request, it
waits longer before each new attempt, up to 15 minutes. The request sends no
character or account data.

Saved data stays on your PC, in the plugin's configuration folder. It is
limited to:

- Settings.
- Per character: playtime and the open pacing session, the quest journal (quest
  IDs and the time each quest was completed) with its backups, rested EXP
  readings, the time when each free company action ends, and the last achievement,
  Hunting Log, Cosmic Exploration tool and stellar mission readings.
- The names of your retainers, so that Held leves can show where an item is.
- A snapshot of quest IDs, which What's New compares against, and the IDs of
  seasonal events already seen.
- The last 5 exports per character, as JSON files in an `exports` folder. Each
  file holds the same data that the export put on the clipboard.

Nothing it stores can be repurposed as a combat log.

---

## AI usage

Development was AI-assisted at the **Copilot** level as defined by Dalamud's
[AI Usage Policy](https://dalamud.dev/plugin-publishing/ai-policy/) — AI
implements, the maintainer plans, tests and reviews. No assets are AI-generated.

[AI-DECLARATION.md](AI-DECLARATION.md) records this in full, including what AI
got wrong and how it was caught.

---

## Licence

[AGPL-3.0](LICENSE).
