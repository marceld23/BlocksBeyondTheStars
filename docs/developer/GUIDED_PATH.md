# The guided path

How the version of the game works in which the story leads step by step to the blueprints and things it needs (#4860–#4882).
Why it is built this way: [ADR 0027](adr/0027-guided-path-sort-give-never-lock.md). For players: the manual, "The guided path".

**The one rule: the path sorts, gives and recommends. It never locks anything.** No server check asks for it. Whoever plays
guided may research, craft and build everything a free player may, and whatever is done early counts.

## Who is guided

| Question | Answer |
| --- | --- |
| Where it is stored | `PlayerState.PathMode`: empty (never chosen), `guided` or `free` (`PathModes`) |
| What counts while it is empty | `WorldMetadata.GuidedPathDefault`, written once when the world is created (`WorldModes.StartsGuided`: Adventure) |
| Who may be guided at all | a client with the word `path1`, a player's story that is switched on, not Creative (`GuidedPathSystem.Available`) |
| Asked with | `SettingGuided(s)` = the wish; `GuidedFor(s)` = the wish and it is available right now |
| Changed by | the question at the very first start, and the switch in the Journal at any time (`StoryPackIntent` with `pathGuided` / `pathFree`) |

An older client never sends `path1`. It gets no message of the path, no pack of projects and no changed text: its player is a
free player. "I know the game" at the training question also stores `free`.

**The question** (`AskForThePath`, `GameServerVegaChoices.cs`) is a line of the tutorial pack, sent directly behind the training question. It waits in
the client's queue, so "I know the game" throws it away together with the pack's other lines. Whoever was never asked (an older save, a
world without the training question) hears once where the switch is (`vega.hint.path_switch`), unless they already know a blueprint
the path would give them.

## The path file: `data/guided_path.json`

| Part | Meaning |
| --- | --- |
| `sections` | the story in eight pieces: which chapters belong to it, `gear` that is worth having now, `gifts` that VEGA hands over, the `order` (a story mission) that asks for them, the `reward` when the order was really played |
| `quests` | the optional projects, in the order in which they start by themselves, the section `from` which they may, and the blueprints they give |
| `themes` | everything else, grouped; a group `opens` with a section or a passed project |
| `secret` | blueprints that stay hidden until they are found, as before |
| `holdHints`, `holdCourses` | tips and short courses of VEGA that wait for their section or project |

**Every blueprint stands there exactly once.** `GuidedPathDataTests` fails when a new one has no place, and
`GameContent.ValidateGuidedPath` refuses a file with unknown keys, a blueprint before its prerequisite or a gift without an order.

### Adding a blueprint

1. Is it needed for the story? Then it is a `gift` of the section whose order asks for it.
2. Does a project ask the player to build it? Then it belongs to that project, and a step of the pack gives it.
3. Is it useful for most players at one point? Then it is `gear` of that section, never before its prerequisite.
4. Everything else goes into a theme.

## What the server does

`GuidedPathSystem` (behind `IGuidedPathHost`, one field in `GameServer.Systems.cs`) decides; the files `GameServerGuidedPath*.cs`
connect it with the story.

- **Section.** The story's chapter gives the section, never backwards. While an order of an earlier section is open, that
  section stays: its things are still needed.
- **Gifts.** `GiveBlueprint` teaches a blueprint without its prerequisites. It counts as no research: no research event, no
  title, no chapter bonus. Steps that ask for exactly this blueprint close.
- **Orders** (`m_tools`, `m_radar`, `m_jump`) do not lapse with the end of their chapter as long as the player's setting is
  guided. They stand first on the objective line, one at a time.
- **Rewards** come once per player and section, and only when the order was *played*: its last step has its done key. Whoever had the drill or the
  module already gets none, and neither does somebody who comes to the path later for what they did before (`PathBegins`). A part
  that does not fit into the backpack goes into the player's own ship hold, or waits. Nothing is dropped on the ground.
- **Projects** start by themselves, one at a time, when nothing more important runs. One that cannot start yet waits and lets
  the next one go first. After ten minutes of play without progress VEGA offers once to leave it for now. A project is behind the player
  (`QuestPassed`, milestone `path:quest:<id>`) when it is done or skipped, when this world does not have it, or when its pack is switched off;
  then its theme opens. The crystal workshop is made of jobs: the blueprint of the next job comes with the hand-in of the last one.
- **The training** never holds up the story of a guided player for good: after an hour of play, or half an hour with 45
  knowledge, VEGA starts the story and the lessons stay open.

- **Tips and goals.** `ViewOf(s)` lists what leads to the running targets and to the section's gear: blueprints, recipes, materials. The
  research, craft and ore tips and the next goal of a guided player come from it (`GameServerCraftHints.cs`,
  `GameServerNextGoalPath.cs`); without a fitting one VEGA stays silent. `HoldsHint` and `HoldsCourse` keep back what belongs to a later
  section; a held tip leaves no milestone, so it comes later or after switching to free.

For free players the same tips changed too (#4864): a running step or accepted mission first, then better gear, then the short list `craftTips` in
`data/categories.json`, then silence. Before that VEGA named the first of 527 recipes that fitted.

What is remembered: milestones `path:section:<id>`, `path:gift:<blueprint>`, `path:reward:<section>` (`:due` while it waits for
room), `path:quest:<id>`, `path:leave:<id>` (offered once), `path:made:<mission>:<recipe>` (a part of a job that was made, until the job is handed in), `path:skipped:<mission>`, `path:hint:switch`, `path:on`. Never with the prefix `vega:` or `story:`, because those are counted elsewhere.

### The projects

They are the optional chapters of the side pack `data/stories/quests` ("VEGA's projects"): bio lab, a ship of one's own,
a station, bionics, matter. The sixth, the crystal workshop, is the short course `c8` of the training pack. Free players find them in the Journal.
A step may give things: `onComplete.blueprints` and `onComplete.items` ([STORY_PACK_AUTHORING.md](STORY_PACK_AUTHORING.md)).

What is special about this pack (`GameServerQuestPack.cs`), for guided and free players alike:

- A client without `path1` never hears of it (`PackShownTo`): no Journal entry, no line, no step.
- Single steps cannot be skipped, only a whole project. Started again, it goes on where the player left it, and nothing is given twice.
- A running step looks again every second whether it is done already (the titanium plates were bought, not made) or cannot be done any more
  (a friend salvaged the last wreck); then its stand-in takes over.
- What there was no room for is a debt (`story:quests:step:<id>:owes`) that survives a restart.
- `QuestPackTests` pins the blueprints of `quests` in `data/guided_path.json` to what the steps give: change both together.

## One plan for menu, screen and tips

`GameContent.PathPlanner` (`GuidedPathPlanner`) answers "what does this take, and what of it is missing?". A target is a word of
`PathTargets`:

| Word | Means |
| --- | --- |
| `craft:<recipe>` | make it, in runs of the recipe |
| `item:<item>` | have it, in pieces |
| `module:<module>` | build it into the ship |
| `ship:<type>` | build this ship |
| `research:<blueprint>` | know the blueprint |

`ForTarget(target, count, have)` walks through the recipes and takes off what the player has, from the top down: with a finished drill
no plate is asked for, with a finished plate no ingot. Nobody else adds up net amounts. It counts pieces; a quest counts runs of a
recipe, and `PiecesOf(target, runs)` turns one into the other. Raw things are always found, never made (`RecipeFor` is null for ore, whatever
a converter can do).

## The message

`GuidedPathState` (id 404, server to client, only with `path1`). The server sends **what** the player is to do; the client works
out the parts, because it knows the inventory. Sent when it changes, at most once a second, and once after every join.

| Field | Content |
| --- | --- |
| `Available`, `Guided`, `Chosen` | for the switch in the Journal; `Chosen` = the player has decided, not the world |
| `Section` | id of the section; the client reads the chapter number for "Comes in chapter 5" from the path file |
| `Orders` | first the step of the objective line, then the path order, the project, other running steps with a target |
| `Orders[].Targets`, `Counts` | what is still to do, all of it; `Counts` in runs for `craft:`, in pieces for `item:` |
| `Helpful`, `Earlier` | gear of this and of earlier sections as `research:` words |
| `OpenThemes`, `QuestsThrough` | the themes that are open, the projects that are behind the player |
| `HoldTold`, `Hold` | outside the ship: what lies in its hold, because the path counts it and the inventory message shows it only aboard (`PathHold`) |
| `StationsTold`, `Stations` | the crafting stations the player made once or has as a ship module ("refinery"), so the card on the screen does not ask for a second one (#4908) |

## What the client shows

- **My path** in Crafting, Blueprints and Ship: *Now* (the targets of the orders with their parts), *Helpful* (a suggestion without a
  counter), open themes; *Build* and *Later* are one page away, *All* is the old menu. `GuidedMenu` in `Client.Core` does the sorting, so
  the tests can prove that no card gets lost: Now + Helpful + themes + before + Build + Later = All. In the Blueprints tab *Build* is called
  *Researched*. A tab that has nothing for the running step says so and leads to the one that has. Details:
  [CRAFTING_TECH_SHIP_UI.md](CRAFTING_TECH_SHIP_UI.md).
- **Later** always says two things: when it comes by itself, and how to have it sooner ("Or research it: from 45 knowledge").
- **On the screen** the parts of the current target are pinned while the player has pinned nothing (`PinTargets` decides, `HudPinnedRecipe` draws).
  Off with VEGA's hints or with the Journal button "Parts on the screen" (`ClientSettings.PathPartsOnHud`, nothing is sent). A target behind an
  unknown blueprint is shown as that blueprint first. A station the plan needs and the player never had is a part too ("Forge 0/1", on top);
  one they carry, made before or have as a ship module is named only when everything else is there ("Needs a Forge nearby — or your ship's
  Refinery module while you're aboard", `CraftStationText.NeedStation`) (#4908).
- **Toasts** for blueprints that are not on the path yet stay silent; the menu shows them as before (`GuidedMenu.Announces`). The dot on a tab
  lights only for a blueprint that a running step needs (`GuidedMenu.Asks`).

## Measuring how long it takes

The save notes for every player when a step was through, in seconds of real play (`PlayerState.StepTimes`; negative = skipped). Print it with

```powershell
dotnet run --project src/BlocksBeyondTheStars.Tools -- steps <savesRoot> <worldName> [playerId]
```

Work on a copy of the save. The numbers of the path (3,600 s, 1,800 s and 45 knowledge, 600 s) are guesses until such a list of a play test
says something better.

## Tests

`GuidedPathDataTests` (the file), `GuidedPathPlannerTests` (the plan), `GuidedPathSettingTests` (who is guided, older clients), `StepTimesToolTests`.
