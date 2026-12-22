# TMv4 plan

Status: agreed with Haven on 6 December 2026. All ten open questions in
section 8 have an answer. Written 5 December 2026, 16:40 UTC (11:40 local).
Nothing in this file is decided unless the "Decided" column or the
"Decisions" section names a source where Haven decided it.

Words used in this file:

- **TMv4**: the next major version of Tales of Milestones. Its version
  numbers are 4.x.
- **V3**: the plugin in this repo as it is now (3.17.1.15).
- **Classic**: the ImGui windows (`MainWindow`, `WikiWindow`, `FoodWindow`,
  `BestiaryWindow`, `HuntingLogWindow`).
- **Native**: the KamiToolKit (KTK) windows (`MainAddon`, `CompanionAddon`,
  `Tmv4PreviewAddon`).
- **Memory**: the project memory folder
  `C:\Users\haven\.claude\projects\D--Github-TimeMemoriaV2\memory\`. A
  source written as `name.md` is a file in that folder.
- **Loose Ends**: the pinned artifact "Haven's Loose Ends", D17 sections
  (claude.ai/artifact/YPrG2UrSYcAzRANhuYQJRV), rebuilt 1 November 2026.

---

## 1. Goal and hard date

Release TMv4 before Evercold.

- Evercold (patch 8.0) releases on Tuesday 23 February 2027
  (`apex-seasons-rehearsal.md`, from the 31 October 2026 keynote).
- On 5 December 2026 Haven said: "We have 79 days until Evercold comes out.
  I want TMv4 released before then."
- **Hard date: Monday 22 February 2027.** This date is day 79 from
  5 December 2026.
- The plan works backwards from that date. It includes time for the D17
  testing track, because a new plugin must go to `testing/live` first
  (`d17-is-the-destination.md`).

"Released" means that TMv4 is merged into D17 `testing/live` by
22 February 2027 (Haven, 6 December 2026). Promotion to `stable` can come
after that date.

---

## 2. Decisions already made

Each line is a decision that a source says Haven made.

| Date | Decision | Source |
|---|---|---|
| 26 Oct 2026 | The display name is Tales of Milestones. InternalName `TimeMemoriaV3` and `/tm` stay. Shipped in 3.10.1.15. | `rename-tales-of-milestones.md` |
| 26 Oct 2026 | The version is called "TMv4" in notes and for the new folder, not `TimeMemoriaV4`. | `rename-tales-of-milestones.md` |
| 27 Oct 2026 | D17 is the destination. The submission is a 4.x version. InternalName stays `TimeMemoriaV3`. | `d17-is-the-destination.md`, global CLAUDE.md |
| 1 Nov 2026 | Haven re-confirmed the 4.x plan for D17. | `d17-is-the-destination.md` |
| 1 Nov 2026 | PAC's three conditions for the custom-repo listings (chat reading, not written): (1) move everything cleanly into the new v4 repo, (2) release one final v3 under the new name, (3) never update v3 after that. V3 gets normal updates until the day v4 moves to D17. | `d17-is-the-destination.md`, Loose Ends |
| 25 Oct 2026 | The `/tmleve` wanted-target line goes into v4, presence only, never a position. | `levehelper-handoff-offer.md` |
| 25 Oct 2026 | Amendment: a v4 right-click "Gather (GatherBuddy)" entry, through `ICommandManager.ProcessCommand` only. | `prime-constraints.md`, `levehelper-handoff-offer.md` |
| 25 Oct 2026 | Amendment: fixed gather node times in `/tmleve` ("up until 12:39"), never a countdown. | `prime-constraints.md` |
| 26 Oct 2026 | `/tmleve` trip line: zone, aetheryte and teleport cost from `IAetheryteList`, refreshed on zone change only. | `levehelper-handoff-offer.md` |
| 26 Oct 2026 | Native text colours: never force a theme; use `UIColor` rows. Agreed with infi and MidoriKami. Not built. | `native-ui-follows-game-theme.md` |
| 9 Nov 2026 | Shop unlocks is a TMv4 feature (idea, probe first). | `tmv4-shop-unlocks-idea.md`, session "Lunar redesign" |
| 26 Nov 2026 | TMv4 must not restart pacing on a plugin update or reload. | `tmv4-session-survives-reload.md` |
| 1 Dec 2026 | TMv4 is native-only. Classic goes when TMv4 is released. Each Classic-only feature needs a native home first. V3 keeps Classic until then. | `tmv4-drops-imgui-classic.md`, session "New dd interface" |
| 1 Dec 2026 | Trackable links are prohibited in the plugin. Every link opens its real URL. | `no-trackable-links-in-plugin.md` |
| 4 Dec 2026 | The `stellar` block goes in the main export. The read works only inside a Cosmic zone. | `stellar-missions-tmv4-plan.md` |
| 5 Dec 2026 | Stellar Successes reading is added to the plan ("Yes, add it"). Not approved for code. | `stellar-missions-tmv4-plan.md` section 4b |
| 5 Dec 2026 | Hard date 22 February 2027. | Message from Haven, 5 Dec 2026 |
| 6 Dec 2026 | Scope of the 22 February release: the core set (R1 to R6, P1, P2, P5, P6, P8) plus the `/tmleve` window (P10 to P13). Everything else in section 3.2 goes to a 4.x update after the release. | Haven's answer to Q1, 6 Dec 2026 ("Core set plus /tmleve") |
| 6 Dec 2026 | "Released" means: TMv4 is merged into D17 `testing/live` by 22 February 2027. Promotion to `stable` can come after that date. | Haven's answer to Q2, 6 Dec 2026 ("On D17 testing") |
| 6 Dec 2026 | The schedule in section 7 is approved, with the feature freeze on Sun 17 January 2027, 23:59 UTC. | Haven's answer to Q3, 6 Dec 2026 ("Approve schedule") |
| 6 Dec 2026 | Update KamiToolKit to the current version at the start of phase 1 (R4). Each native window gets an in-game test after the update. | Haven's answer to Q4, 6 Dec 2026 ("Update KTK now") |
| 6 Dec 2026 | The Artisan-style custom look (P4) waits for a 4.x update after the release. The release follows the player's game theme, with text colours from `UIColor` rows (P6). | Haven's answer to Q5, 6 Dec 2026 ("Yes, after release") |
| 6 Dec 2026 | Haven asks the Dalamud approval team about the presence-only wanted-target line (P13) before submission, and the PR description quotes the answer. If the answer is no, P13 comes out of the submitted build. | Haven's answer to Q6, 6 Dec 2026 ("Ask approval team") |
| 6 Dec 2026 | No question to PAC about native-only windows. Haven's reason: all of MidoriKami's plugins are native-only. The PR description says in one sentence that TMv4 uses KamiToolKit native windows only. | Haven's answer to Q7, 6 Dec 2026 ("No need to ask, all of Kami's plugins are native only") |
| 6 Dec 2026 | Haven can test in game on every day except scheduled maintenance days. | Haven's answer to Q8, 6 Dec 2026 |
| 6 Dec 2026 | The new v4 GitHub repo is named `TalesOfMilestones` (LegendsOfTheGame/TalesOfMilestones). InternalName stays `TimeMemoriaV3`. | Haven's answer to Q9, 6 Dec 2026 |
| 6 Dec 2026 | Until the move, TMv4 work lives on the `tmv4` branch of TimeMemoriaV3, in the git worktree `D:\Github\TimeMemoriaV3-tmv4`. V3 fixes come in by `git merge main`. At the move, the branch goes to TalesOfMilestones with its full history. | Haven's answer to Q11, 6 Dec 2026 ("(a) tmv4 branch") |
| 6 Dec 2026 | TMv4 ships as `4.0.0.15` on Dalamud API 15. It does not wait for API 16. The API 16 rebuild (P16) comes after it, when Dalamud releases API 16. | Haven's answer to Q10, 6 Dec 2026 ("Yes, 4.0.0.15") |
| 6 Dec 2026 | P1 must show at least what the `/tm` Overview tab shows: the full table on the first screen, counts in the list rows, Achievements Overall, dimmed "not counted" rows, and the gear button. | Haven's side-by-side screenshot, 6 Dec 2026 ("there is a lot missing from v4") |
| 6 Dec 2026 | Active bonuses get their own list (P17), with every bonus the player has active, for example the FC bonus, Road to 90, and crafting and gathering bonuses. Added to the release scope. | Message from Haven, 6 Dec 2026 |
| 8 Dec 2026 | TMv4 keeps one window apart from the main window: `/tmmini`. This was decided when TM moved to the all-in-one main window, and Haven restated it on 8 Dec. So there is no `/tmleve` window. P10 to P13 become a third tab in the Levequests category, beside Progress and Quests. The rows above that say "`/tmleve`" now mean this tab. | `tmv4-main-window-plus-mini-only.md`, Haven, 8 Dec 2026 |

These are **preferences or proposals, not decisions**:

- 1 Dec 2026: Haven likes the DailyDuty 6.1 layout (list on the left,
  detail on the right) more than TM's tab layout. Recorded as a preference
  (`tmv4-dailyduty-61-interface-review.md`).
- 5 Dec 2026: a custom visual design like Artisan 5.0, with a "What's new"
  panel (session "Artisan design review").

---

## 3. Feature list

Size estimates: **S** = up to 1 day, **M** = 2 to 4 days, **L** = 1 to 2
weeks, **XL** = more than 2 weeks. Each size is Claude's estimate of build
time plus one in-game test loop. It does not include waiting for game access.

Status values: **done**, **in progress**, **not started**, **probe needed**
(a fact from the game is not known; it goes to MemoriaProbe first).

### 3.1 Required for TMv4 (decided)

| # | Feature | Status | Source | Size | Depends on |
|---|---|---|---|---|---|
| R1 | Remove Classic. Delete the ImGui windows, `WindowSystem`, `/tm classic`, `/tm native` and the `UseNativeUi` setting. Native becomes the only window. | done 7 Dec 2026, tested in game: the /tm v4 window is now `MainAddon` and opens with `/tm` (Haven chose v4 to replace the tabbed native window). ImGui windows, `WindowService`, `WindowSystem`, `/tm classic`, `/tm native` and `UseNativeUi` removed. `NativeWindowWidth`/`Height` kept unread for R6 | `tmv4-drops-imgui-classic.md` | M | R2 complete |
| R2 | Native homes for every Classic-only feature. See section 4. | done 7 Dec 2026, all tested in game: Hunting Log (`HuntingLogPanelNode.cs`), Food (the Food row, `/tm food4` in Debug), Master's Bestiary (`BestiaryPanelNode.cs`, with "Hide captured"), Quest Wiki Links (`WikiPanelNode.cs`) | `tmv4-drops-imgui-classic.md` | XL (sum of section 4) | KTK decision (R4) |
| R3 | Pacing session survives a plugin update or reload. Keep the open session per character on disk. Model: Merged's `RestedStore.cs`. First check how V3 keeps its session now. | not started | `tmv4-session-survives-reload.md` | M | none |
| R4 | Decide the KamiToolKit pin. V3 pins `b4b7cab` (31 Oct 2026). DailyDuty pins `2643a06` (30 Nov 2026). The gap is 51 commits with breaking changes: Components merged into KTK, namespaces moved, layout engine rework, async addon disposal. It also adds automatic controller navigation and `NativeUiBuilder`. | done 6 Dec 2026: on branch `tmv4`, KTK moved to `f623eac` (the pin of DailyDuty 6.1.0.11, API 15), `lib/KamiToolKit.Components` removed. Builds `-c Debug`. Every native window tested in game by Haven, and a hot reload disposed cleanly. Controller navigation not tested (no controller). | `tmv4-dailyduty-61-interface-review.md`, `kamitoolkit-node-pitfalls.md` | L | Haven's decision (Q4) |
| R5 | Help text, README and AI-DECLARATION describe a native-only plugin. Remove every mention of Classic. | not started | `tmv4-drops-imgui-classic.md`, Loose Ends | S | R1 |
| R6 | Migration for current users. `UseNativeUi` is `false` by default in V3 (`src/Configuration.cs:118`), so most users open Classic today. TMv4 opens Native for everyone. Window size settings that Native copies from Classic (`NativeWindowWidth` / `NativeWindowHeight`) need a native control, because KTK windows have no resize handle. | not started | `tmv4-drops-imgui-classic.md`, code | M | R1 |

### 3.2 Placed in TMv4 earlier, or proposed

Haven already placed some of these items in "TMv4" before the hard date
existed: P8 (4 Dec), P10 and P11 (24 to 26 Oct), P12 (25 Oct), P13
(25 Oct), P14 (9 Nov). "TMv4" then meant the next major version, not a date.
P1 to P7, P9, P15 and P16 were proposals only.

**Scope decided 6 December 2026 (Q1):** the release has P1, P2, P5, P6, P8
and P10 to P13. P3, P4, P7, P9, P14, P15 and P16 move to a 4.x update after
the release. P4 (custom design) is confirmed for after the release (Q5). P16 (API 16)
is confirmed for after the release (Q10): TMv4 ships as `4.0.0.15`.
P18 (feature setup wizard) was added to the release on 6 December 2026 (Haven). On the same day Haven split it into P18.1 (the Wiki feature), P18.2 (the wizard, opened on request only) and P18.3 (the Specialities group).

| # | Feature | Status | Source | Size | Depends on |
|---|---|---|---|---|---|
| P1 | New main window layout: grouped list on the left (Expansions, Categories, Achievements), detail pane on the right with Progress and Quests tabs, search box across the top, Wiki button beside it. | in progress: Debug-only preview `/tm v4` (`src/Windows/Native/Tmv4PreviewAddon.cs`, commit d1fd2e6) | session "New dd interface", `tmv4-dailyduty-61-interface-review.md` | L | R4 |
| P2 | Duty shorthand search (TEA → The Epic of Alexander (Ultimate)), with a Wiki button on the duty row. 313 duties, 756 shorthands, `data/duty-shorthands.json`. Credit added to THIRD-PARTY-NOTICES (GFDL). | done in the Debug preview; ships to users only with P1 | commits d1fd2e6, f93be0a | S | P1 |
| P3 | Settings as a separate window in DailyDuty's shape: shared settings left, feature settings right, a heading and a rule for each section, long lists behind a button. | not started | `tmv4-dailyduty-61-interface-review.md` | M | P1 |
| P4 | Custom visual design (Artisan 5.0 idea): cards, section headings, one accent colour, accent presets. Colour must never carry good/bad meaning. No toasts, no time-remaining estimates. **Conflict to resolve:** the 26 Oct direction says "never force a theme", and native windows take the player's game theme. | not started | session "Artisan design review", `native-ui-follows-game-theme.md` | L | Q5, R4 |
| P5 | "What's new" panel that lists the TMv4 changes. | in progress 6 Dec 2026: the "What's New" row in `/tm v4` shows the `release-notes/*.md` files (shipped in `data/release-notes`), 3 versions per page, newest first (`ReleaseNotesPanelNode.cs`). The game's new quests moved to the "Newest Quests" row. Not committed. | session "Artisan design review"; Haven, 6 Dec 2026 | S | P1 |
| P6 | Native text colours from `UIColor` rows, readable on all 8 game themes. Text in row 1; role shown in words or with the game's glyph icons, not by colour alone (AODA / WCAG 2.0 AA). | not started | `native-ui-follows-game-theme.md` | M | none |
| P7 | Item-gated quests show their real gate ("Needs 10 HQ Bacon Bread") in place of "Lv 1". The required items are in the Quest sheet. | not started | session "New dd interface" (1 Dec 2026) | M | P1 |
| P8 | Stellar missions export: `stellar` block (done + gold `WKSMissionUnit` row ids, fmt 3 runs) in the main export. | committed 8 Dec 2026 (5268ff4). This file records no in-game test. | `stellar-missions-tmv4-plan.md`, `stellar-mission-reads.md` | M | none. Lunar reader first. |
| P9 | Stellar Successes reading: counts from the `WKSAchievement` addon AtkValues while the player has it open. | not started (facts probed 5 Dec 2026) | `stellar-missions-tmv4-plan.md` section 4b | M | P8 |
| P10 | Levequests tab, part 1: the needs list. A third tab in the Levequests category (beside Progress and Quests) lists what the held leves still need. Craft items are expanded to their materials, minus what is already held at each step. Three groups: Gather, Other (hunt or buy) and Craft (with the crafting job). Counts come from bags, armoury, retainers and saddlebag (ItemFinderModule cache). Never show an unloaded container as "0 held". Each line has a flag button that opens the game map through `QuestMapService`: gather → node (game sheets, as in `/probe trip`); hunt → enemy (wiki drop tables and coordinates, credited; the wiki can give fewer spots than the game has); buy → vendor (shop sheets, for example Tepli, Urqopacha 27.5, 11.7: Silver Lobo Hide for 3 bicolor gemstones, with the count held). A gemstone trader's first-talk unlock is not readable, so a buy line never says "available to you". The flag is set only on a click. | committed 8 Dec 2026 (c56e00a, e0aa8a6): the Held leves tab, with flag buttons. | `levehelper-handoff-offer.md`, `tmv4-main-window-plus-mini-only.md`, `gemstone-trader-unlock-unreadable.md` | L | P1 |
| P11 | Levequests tab, part 2: trip line on gather lines (zone, aetheryte, cost) and fixed node times from GatherBuddy `QueryUptimes`. Apache-2.0 credit for GatherBuddy. | probes done (`/probe trip`, `/probe uptime`) | `levehelper-handoff-offer.md`, `prime-constraints.md` | L | P10 |
| P12 | Levequests tab, part 3: right-click "Gather (GatherBuddy)" on gather lines. Help text must change, because it says the plugin never sends a command. | not started | `prime-constraints.md` (25 Oct amendment) | S | P10 |
| P13 | Levequests tab, part 4: wanted-target presence line and treasure chest line. Presence only, no position field anywhere. | **probe needed** (how the game exposes the spawn). D17 risk: the combat rule. | `levehelper-handoff-offer.md`, Loose Ends `d17-wanted` | M + probe | P10, Q6 |
| P14 | Shop unlocks: which shops the character has unlocked and what they can buy. Reference: Lalachievements Shops page (not read yet). | **probe needed**. One unlock (gemstone trader) already proved unreadable. | `tmv4-shop-unlocks-idea.md`, `gemstone-trader-unlock-unreadable.md` | XL, unknown | probe |
| P15 | 4.0 production sheet cards: Ocean Fishing from `IKD*` sheets, quest deep links from the wiki corpus, story-patch numbers. The sheet's claim: "Nothing the plugin shows is guessed at." | not started. Ocean Fishing: **probe needed** (current voyage slot). | `Docs/4.0-checklist.md`, `ocean-fishing-derivation.md`, `ffxiv-wiki-corpus.md` | L each | probes |
| P16 | Dalamud API 16 (`Dalamud.NET.Sdk` 16, KTK on API 16, replace `SeString` in `Logger.Chat`). Version becomes 4.x.x.16. | blocked: NuGet has `Dalamud.NET.Sdk` 15.0.0 as the newest on 5 Dec 2026. | Loose Ends `d17-api16`, `Docs/4.0-checklist.md` | M | Dalamud release |
| P17 | Active bonuses list: a group of its own in the main window, one row for each bonus the player has active now (food, FC actions, Road to 90, crafting and gathering bonuses, and others). The game's own name and text, and the time left as the game's status bar shows it (Haven asked for it on 6 Dec 2026; it is a readout in the plugin's own window, as the Food row has). | done 7 Dec 2026, committed on `tmv4`. Bonuses are player statuses (`/probe bonuses`): `IsFcBuff` plus a fixed id list, with the Eureka Elemental statuses. Armoury Bonus: calculated from class levels (`/probe armoury`: the game does not show it). Elemental EXP Up shows the elemental level "x/20" (`/probe bonustime`). Free company actions: the end time is stored from the FC announcement (channel 69) or from the Free Company window (`AgentFreeCompany.ActionTimeRemaining`). | Message from Haven, 6 Dec 2026 | M | P1 list |
| P18.1 | `/tmwiki` becomes the `Feature` "Quest Wiki Links" (key `Wiki`). It is on by default (`Feature.OnByDefault`): the first time a config meets a feature, `KnownFeatures` records it, and an on-by-default feature is switched on once. After that, the player's choice stands. | built 6 Dec 2026; works in game | Message from Haven, 6 Dec 2026 | S | none |
| P18.2 | Feature setup wizard, a native window built like the Allagan Tools wizard: pages in a list on the left (Welcome, one page per feature, Done), a "Turn on" checkbox per feature, Back, Next and Close. It opens only on request: `/tm setup`, or the button in native and classic Settings. It never opens by itself (Haven, 6 Dec 2026: "we shouldn't have windows pop up"). Each switch is also in Settings; both write the same `EnabledFeatures` value. | built 6 Dec 2026; worked in game, auto-open removed after (not rechecked) | Message from Haven, 6 Dec 2026 | M | P18.1 |
| P18.3 | "Specialities" group in the `/tm v4` left list: one row per feature that is on, with its description, commands and an Open button. With no feature on, one row with a button that opens the wizard. The group follows the switches within a second. | built 6 Dec 2026; works in game | Message from Haven, 6 Dec 2026 | S | P1 list, P18.2 |
| P19 | "Next Steps" row in the Character group: up to 10 suggestions from the same rules as Lunar, then the oldest unfinished quests. Facts only, with level checks; a switch for the row and for each goal in Settings. The export carries the list (`collections.nextSteps`), so Lunar shows the same one. | done 10 Dec 2026; works in game, with the Settings switches | Message from Haven, 10 Dec 2026 | M | P1 list |
| P20 | `/tm` opens on one group. Settings and the setup wizard show one checkbox per group, and only one can be ticked. That group is open in the left list, the other groups are closed, and its first row shows on the right. A saved configuration with several groups or none opens on Expansions. | done 10 Dec 2026; works in game | Message from Haven, 10 Dec 2026 | S | P1 list, P18.2 |

### 3.3 After TMv4

Each item below has a source that puts it after the D17 submission, or it
does not depend on TMv4. Each can go into a 4.x update later.

- **Level milestone history** (time each job reaches a multiple of 5).
  The source says "after submission" and "recording starts from the D17
  submission date". `level-milestone-history-idea.md`.
- **Roulette completion export** (done today, rows 1 to 17). The source says
  "after D17". `roulette-completion-export-idea.md`.
- **"Yolo food" random eat**. Deferred until Franz approves the main
  proposal; needs an Advanced mode switch. `prime-constraints.md`
  (7 Nov 2026).
- **Squadron and retainer export, Daily Todo ticks, society rank fix.** These
  are V3 export work for Lunar and Daily Todo. They do not depend on TMv4.
  `squadron-and-retainer-reads.md`, `daily-todo-export-sync-plan.md`,
  `export-society-rank-not-unlocked.md`.
- **Joke name for 1 April.** Haven wants one; details not settled.
  `rename-tales-of-milestones.md`.

### 3.4 Not in TMv4, and not later

- Merging private tools (EorzeaLine, Faloop, Marks) into Tales of Milestones.
  They stay in `D:\Github\Merged`. `merge-private-plugins-advice.md`,
  `private-projects-go-in-merged.md`.
- Trackable links. `no-trackable-links-in-plugin.md`.
- Cross-character tracking. `cross-character-tracking-closed.md`.
- Anything from Artisan 5.0 that is a toast, a time-remaining estimate, or a
  good/bad colour. Prime Directive.
- Done already, so not TMv4 work: BestiaryMapper merge (the Bestiary feature
  is in V3; `project_bestiarymapper.md`), Crystarium deliveries (closed on the
  Lunar side; `crystarium-deliveries-gap.md`), the `tracker` csproj tag (gone:
  `<Tags>` is now `quest;quests;progression;pacing`).

---

## 4. Classic-only features that need a native home

Source: `tmv4-drops-imgui-classic.md`, plus the code on 5 December 2026.
Native parity for the main window is complete (`Docs/native-parity.md`:
"Still missing from Native: Nothing known"). The gaps are the other windows.

Each native home goes inside the main window (a category, a tab or a
detail pane), not into a window of its own. The only other window is
`/tmmini` (decision of 8 Dec 2026).

| Classic window | Command | Lines | What a native home must keep | Size |
|---|---|---|---|---|
| `src/Windows/WikiWindow.cs` | `/tmwiki` | 255 | Accepted quests by expansion and place, each with its wiki link; society and leve groups. | M |
| `src/Windows/FoodWindow.cs` | `/tm food` | 321 | Food by role; the turn-in eye target; the gear comparison section; the Eat button rules (one meal only). Most of it is native already (the Food row: active food, time left, held food by role). 7 Dec 2026: done. The Food row shows the gear options and the food from accepted quests. In Debug builds, the eye opens the /tm v4 Food row. Release keeps /tm food until v4 is the main window. | S (was L; corrected 7 Dec 2026) |
| `src/Features/Bestiary/BestiaryWindow.cs` | `/tm bestiary`, `/bmap` | 143 | Beast table, live Captured, map flag; `/bmap` also opens the game's Master's Bestiary. | M |
| `src/Features/HuntingLog/HuntingLogWindow.cs` | `/hunt` | 264 | Incomplete monsters per class rank, map flags, the gear set click on the summary line only. 7 Dec 2026: native panel built (summary, filters, search, rows with flag buttons). 7 Dec 2026: done, with the gear set click and sorting by column. | M |
| `src/Windows/MainWindow.cs` | `/tm classic` | 2,129 | Nothing new: Native has parity. Remove it. Check the Classic export row and any setting that exists only there. | S (check) |
| Window size | settings | n/a | `NativeWindowWidth` / `NativeWindowHeight` are copied from the Classic window. KTK windows have no resize handle. | S to M |

The TMv4 preview performance numbers support native-only. Commit 349d9a1
measured a native tab build at about 0.002 to 0.007 ms per frame, and the
Classic window at 0.19 to 0.28 ms per frame (Debug `[FrameTimer]` lines).

---

## 5. D17 submission steps and lead time

Source: Loose Ends D17 sections (1 November 2026) and
`d17-is-the-destination.md`. Lead time is Claude's estimate unless a source
gives one.

| Step | Who | Lead time | Notes |
|---|---|---|---|
| D1. Create the v4 repo `LegendsOfTheGame/TalesOfMilestones` (Q9) and move the code into it cleanly. Link the V3 history from the README and AI-DECLARATION. Carry `NOTICE` and `THIRD-PARTY-NOTICES.txt` unchanged. Keep InternalName `TimeMemoriaV3`. | Haven + Claude | 1 day | PAC condition 1. A single large first commit can look like a bulk drop to a reviewer. |
| D2. Release the final V3 under the new name, with notes that say it is the last V3 build. Then freeze the V3 repo: no new tags, no `repo.json` changes. | Haven | 1 day | PAC conditions 2 and 3. 24-hour release cadence applies. |
| D3. Retake the D17 screenshots from the TMv4 build. Each image 730x380 or smaller. | Haven | 1 day | The files in `assets/d17/` show the old name and old tabs. |
| D4. Correct AI-DECLARATION.md (four open points from the 4 Oct audit). Keep the declared level at Copilot. | Haven | 1 day | Loose Ends `d17-aidecl`. |
| D5. Write the PR description. Haven writes it, not Claude. List the 19 achievement requests, the turn-in eye, the Eat button, the gear set click, the GatherBuddy entry if it ships, and the PAC answers. | Haven | 1 day | Dalamud AI policy. |
| D6. Write `testing/live/TimeMemoriaV3/manifest.toml` (repository, commit, owners, `project_path`, changelog, images). | Haven + Claude | 1 day | New plugins go to testing first. |
| D6b. Update the release-day lines in `Docs/4.0-checklist.md`: they still say `4.0.0.16`. Use `4.0.0.15` (Q10). | Claude | under 1 hour | Release prep. |
| D7. Clean-clone Release build of the exact commit: `--recursive`, `dotnet restore --locked-mode`, `dotnet build -c Release`. Both submodule commits must be public. | Claude | 1 day | Repeat after any SDK or KTK change. |
| D8. Open the PR to `goatcorp/DalamudPluginsD17` (testing). | Haven | review time not known | **Not known.** This plan reserves 3 weeks for review plus testing. |
| D9. Promote from `testing/live` to `stable`: a second PR that copies the manifest folder. No version bump needed. | Haven | review time not known | Inside the 3 weeks above. |
| D10. Tell custom-repo users how to move. Decide when `repo.json` and legendmemoria.org stop offering the plugin. | Haven | 1 day | Loose Ends `d17-users`. |

Answers to have ready for reviewers (Loose Ends "answers to have ready"):
explain the code without Claude; why windows stay open in cutscenes; why
`/tm`; the turn-in eye; the Ko-fi link; **native windows instead of the
Windowing API**. After R1, no window uses the Windowing API. Haven decided
not to ask PAC first (Q7), so the PR description states it in one sentence.

---

## 6. Risks

1. **API 16 timing.** `Dalamud.NET.Sdk` 16 is not on NuGet on
   5 December 2026. If API 16 arrives with Evercold, every plugin needs a
   rebuild after 23 February 2027, TMv4 included. The plan does not depend on
   API 16 before the hard date.
2. **D17 review time is not known.** It is outside Haven's control. The plan
   keeps 3 weeks for it and 1 week of buffer.
3. **Native-only and the Windowing API rule.** Haven judged this low risk
   (Q7, 6 December 2026): all of MidoriKami's plugins are native-only.
4. **The wanted-target line and the combat rule.** Moderators accepted
   presence-only in chat. That is not a written approval.
5. **KTK update.** 51 commits of breaking changes. Disposal order has
   already crashed the game once (`native-ui-disposal-ordering.md`).
6. **Game access.** FFXIV maintenance blocks in-game tests. Each commit needs
   an in-game test first (global CLAUDE.md).
7. **Other work.** Lunar, Merged and V3 releases share the same time.

---

## 7. Schedule, 5 December 2026 to 22 February 2027

All dates are UTC days. Haven approved this schedule on 6 December 2026
(Q3).

| Phase | Dates | Work | Exit check |
|---|---|---|---|
| 0. Plan | Sat 5 Dec to Sun 13 Dec | Answer Q1 to Q8. Decide the KTK pin (R4). Commit or drop the uncommitted stellar work (P8). | Scope list frozen in this file. |
| 1. Foundation | Mon 7 Dec to Sun 3 Jan | R4 KTK update first (decided 6 Dec). R3 session survives reload. P1 main layout from the preview. R6 window size control. P8 stellar export. Levequests tab track: P13 wanted-target probe in MemoriaProbe (early, because it is the only unknown), then P10 needs list. | Native main window works in game with the new KTK. The P13 probe has an answer. |
| 2. Native homes and features | Mon 21 Dec to Sun 17 Jan | Section 4: Wiki, Food, Bestiary, Hunting Log in Native. P5, P6. Levequests tab track: P11 trip line and node times, P12 GatherBuddy entry, P13 presence lines. R1 remove Classic. R5 text. | Every Classic feature has a native home. Classic code is gone. Levequests tab tested in game. |
| **Feature freeze** | **Sun 17 Jan 2027, 23:59 UTC** | After this date: bug fixes only. A feature that is not complete is moved to a later 4.x. | |
| 3. Release prep | Mon 18 Jan to Sun 24 Jan | D1 to D7. Final V3 release (D2). TMv4 release candidate built `-c Release` and tested in game. | PR ready to open. |
| 4. D17 testing | Mon 25 Jan to Sun 14 Feb | D8 PR to testing. Fix review findings until the PR is merged. | TMv4 merged into D17 `testing/live`. This is the release (Q2). |
| 5. Buffer | Mon 15 Feb to Mon 22 Feb | Only for late review findings or a slip. No new work. | TMv4 released. |
| Evercold | Tue 23 Feb 2027 | | |
| 6. Stable | After 22 Feb | D9 promotion PR to `stable`, when testers report no open problems. D10 user move. | TMv4 on D17 `stable`. |

Phases 1 and 2 overlap by two weeks on purpose: work on native homes can
start while the layout settles.

**Days with no in-game test (Q8):** only scheduled maintenance. Known on
6 December 2026: All Worlds Maintenance for the Oceanian Data Center
Relocation, Mon 7 Dec 10:00 UTC to Tue 8 Dec 10:00 UTC (05:00 local 7 Dec
to 05:00 local 8 Dec). Source: the `maintenance` entry in
`LatestNews.json`, read 6 Dec 2026 15:13 UTC. This is the first day of
phase 1. The KTK update can be coded and built in that window. Its in-game
test waits until after 8 Dec 10:00 UTC. Other maintenance is announced on
the Lodestone some days ahead. Add each one here when it is announced. After
a patch, Dalamud can also stay offline until it is updated.

With the Levequests tab in scope (decided 6 December 2026 as `/tmleve`,
moved into the main window on 8 December 2026), phases 1 and 2 have no
slack of their own. The feature freeze stays on 17 January. Proposed order
(not decided) to move items to a later 4.x if work slips: P13 first (it also carries the
D17 combat-rule risk, Q6), then P12, then P11. P10 (the needs list) stays,
because it is the part that improves on LeveHelper.

---

## 8. Open questions for Haven

Ask one at a time, in this order.

- **Q1. Scope.** ANSWERED 6 Dec 2026: core set plus `/tmleve`. Which items in section 3.2 must be in the 22 February
  release, and which can come in a 4.x update after it? The required items
  (R1 to R6) take most of phases 1 and 2. The largest other items are the
  `/tmleve` window (P10 to P13, about 3 to 5 weeks together), shop unlocks
  (P14, unknown, probe first) and the 4.0 sheet cards (P15, about 1 week
  each). A release that keeps R1 to R6 plus P1, P2, P5, P6 and P8 fits the
  schedule with buffer. Each large item added takes buffer away.
- **Q2. What "released" means on 22 February.** ANSWERED 6 Dec 2026:
  merged into D17 `testing/live`.
- **Q3. Schedule.** ANSWERED 6 Dec 2026: approved, feature freeze
  17 January 2027.
- **Q4. KamiToolKit.** ANSWERED 6 Dec 2026: update now. Update the pin to the current KTK (with
  `NativeUiBuilder` and controller navigation) at the start of TMv4, or keep
  `b4b7cab` and update after the release.
- **Q5. Visual design.** ANSWERED 6 Dec 2026: custom look after the
  release; the release follows the game theme. A custom look (Artisan-style accent colour) or the
  player's game theme (the 26 October direction). Both can meet "no good/bad
  colour".
- **Q6. Wanted-target line.** ANSWERED 6 Dec 2026: ask the approval team.
  Ask the question before the P13 build starts in phase 2 (21 December), so
  that a "no" does not waste build time. Ask the approval team before submission, or
  keep it out of the submitted build.
- **Q7. Windowing API.** ANSWERED 6 Dec 2026: no need to ask; all of
  MidoriKami's plugins are native-only. Ask PAC whether a native-only plugin is acceptable,
  before Classic is removed. DailyDuty is native-only, but the source says
  not to cite another plugin as precedent (`levehelper-handoff-offer.md`).
- **Q8. Availability.** ANSWERED 6 Dec 2026: every day except scheduled
  maintenance days. Which days in December and January Haven can test in
  game.
- **Q9. Repo name.** ANSWERED 6 Dec 2026: `TalesOfMilestones`. The name of the new v4 repo (the folder name is "TMv4").
- **Q10. Version number.** ANSWERED 6 Dec 2026: `4.0.0.15` on API 15.
  4.0.0.15 on API 15, or wait for 4.0.0.16 on
  API 16 (the 4.0 sheet assumed `.16`).
- **Q11. Where TMv4 work lives until the move.** ANSWERED 6 Dec 2026:
  the `tmv4` branch of TimeMemoriaV3, in its own git worktree
  (`D:\Github\TimeMemoriaV3-tmv4`). The other option was the
  TalesOfMilestones repo now, with V3 fixes ported by hand.

---

## 9. Sources read for this file

- Memory: `MEMORY.md` and the files named in each row above.
- Sessions: "New dd interface" (local_c9a981af), "Stellar missions TMV4
  plan" (local_5b4c73e3), "TMv4: stellar mission completion on Lunar"
  (local_912a4f88), "Feature demand assessment" (local_a017385b), "Lunar
  redesign" (local_4b77012a), "FFXIV plugins design review" (local_5b54a06a),
  "Self-hosted merged plugin review" (local_c0fe28b4), "TM and lunar
  requirements" (local_636b21f7), "Merged plugin fate detection"
  (local_7e5f213d), "Artisan design review" (local_20e0c7b4). Haven's
  messages in "Feature demand assessment", "FFXIV plugins design review",
  "Self-hosted merged plugin review" and "TM and lunar requirements" had no
  TMv4 item. For "Merged plugin fate detection", only the search hit
  (BestiaryMapper "merged in tmv4") was read; memory already records it.
- Code: `git log` to be0ba2b (3.17.1.15), `Docs/4.0-checklist.md`,
  `Docs/native-parity.md`, `src/Windows/`, `src/Features/`,
  `src/Configuration.cs`, `TimeMemoria.csproj`, submodule pins.
- NuGet `dalamud.net.sdk` version list, read 5 December 2026 16:36 UTC.
