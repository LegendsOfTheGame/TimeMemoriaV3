# Product principles

Tales of Milestones shows quest progress and quest pacing. It is a notebook for
the player's own story. It is not a scoreboard.

This document gives the limits for every feature and every contribution. If a
feature conflicts with a limit, the limit wins.

## What the plugin never does

- It does not read, show, store or export combat logs, DPS, HPS, deaths, wipes
  or duty results. Its data is not suitable for ACT or FFLogs analysis.
- It does not automate play. It does not inject input. It does not repeat an
  action, and it does not start a game action by itself.
- It does not send a chat message or a game command for the player.
- It does not show toasts, overlays or alerts. Its windows show the time that
  remains in only two places: active bonuses, and game maintenance.
- It does not judge the player. It uses no thresholds and no good or bad
  language, and it does not compare players.
- It does not read the data of other characters.

## How the plugin shows data

- Text describes what happened. It does not say what the player must do.
- The plugin can sort the player's own data, for example to show the jobs with
  the lowest level. The order is information, not a score.
- Each feature must work for a new character that has no data, no items and no
  unlocks. This is the usual state, not a special case.
- Spoiler Mode and Free Trial Mode apply to each feature that shows quests or
  expansions.

## Exceptions

All other interaction stays in the plugin's own windows. The maintainer approved
each exception below one at a time. An exception does not permit a similar
feature.

Three rules apply to each exception that acts in the game:

- The player starts the action with a click or a typed command.
- One click or command does one action.
- The plugin acts only when there is nothing to choose. If there is a choice,
  the player makes it.

| Exception | Limit |
|---|---|
| Open the game map at a quest, a beast, a Hunting Log monster, or a place for a held leve item | The player clicks the location. |
| `/bmap` opens the game's own Master's Bestiary beside the plugin's list | The player types the command. |
| Eye button on the quest turn-in window | It shows only when a reward is food or gear. It opens the plugin's Food row. It changes nothing in the game window. A setting turns it off. |
| Eye button on the Currency Exchange window | It shows only when the shop sells an item that a held leve still needs. It opens the plugin's Held leves tab. A setting turns it off. |
| Chat line at the Currency Exchange | Off by default. It prints the same text as the eye, once each time the shop opens. It is the only text that prints without a typed command. No other player sees it. |
| Eat a meal from the inventory | The player clicks "Eat" or types `/tm eat`. It uses one item. It never eats again by itself. |
| Change gear set from the Hunting Log | The player clicks a class name in the summary. If there is more than one gear set, the player selects one. |
| "Gather (GatherBuddy)" in the Held leves tab | It shows only when GatherBuddy is loaded. The player right-clicks a Gather line and selects the entry. The plugin sends `/gather` and the item name to GatherBuddy. The text does not go to the game chat. |
| Ask the game server for 19 achievement counts | The player presses the button. It never runs at login, on export or on a timer. |
| Print the reply to a typed command | It prints in the player's own chat log. No other player sees it. |

## Data and network

- Saved data stays in the plugin's configuration folder on the player's PC.
- An export goes to the clipboard and to a local `exports` folder, only when the
  player asks for it.
- The plugin downloads one public news file from GitHub. The request sends no
  character data and no account data.
- The plugin can read data from Allagan Tools and GatherBuddy on the same PC, if
  the player installed them. It works without them.

## Change a limit

The maintainer decides. Open an issue before you write code for a feature that
needs a new exception. Then update this document, the README Compliance section
and the Help text in the same change.
