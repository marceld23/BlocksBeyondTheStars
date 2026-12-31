# ADR 0026 — World modes as one table, a story that may wait once, and a next goal for everybody

- **Status:** Accepted
- **Date:** 2026-12-30 (decided by the maintainer)
- **Context source:** player reports of December 2026 and the issues #4827–#4851;
  [HARD_SURVIVAL.md](../HARD_SURVIVAL.md), [STORY_IMPLEMENTATION.md](../STORY_IMPLEMENTATION.md),
  [TUTORIAL_PACK.md](../TUTORIAL_PACK.md) (how it is built)

## Context

Players reported two opposite things. Younger ones starved, did not find the material for their first better drill, or got
stuck in the training. Practised ones met the Guardian before they had any gear to face it: story progress is a score, and
fighting machines filled it faster than anybody could build. Hard Survival made that worse, because more machines meant a
faster story. And between two lessons, or after the training, the screen often said nothing about what to do next.

## Decision

1. **A world mode is a row in one table** (`WorldModes`). The new-world screen offers Sandbox, Adventure, Explorer and Hard
   Survival. A mode is not stored; it is read back from the rules. *Creative* has no card any more, but worlds that have it
   keep it.
2. **Adventure is Explorer with a harmless empty stomach.** The food bar stays and runs down, so eating stays a part of the
   game; it only never hurts. A bar that is simply gone would have taken cooking and farming out of view.
3. **The story may wait at one single place.** In a new world "The Guardian" waits until somebody has owned a drill of
   titanium tier, or until the score is ten points higher. The second way is what keeps the older rule alive that nobody can
   get stuck: a drill can be built everywhere, and whoever never builds one passes by helping and exploring.
4. **Worlds remember their pace** (`WorldMetadata.PacingVersion`). Higher thresholds, the wait and the faster machines of Hard
   Survival exist only in worlds created with it. Texts, recipes and help reach every world.
5. **A player always sees what to do next.** Order: the running story, training or mission step; what the story waits for;
   then the next goal, worked out by the server from what the player has. Every waiting place names what ends the wait.
6. **A night can be slept through, without a bonus.** Only the clock of that one world moves. Machines, crops, markets and
   everything else on the shared clock gain nothing.

## Earlier rules this replaces

| Earlier rule | Now |
| --- | --- |
| A lead never holds a story beat back | One beat may wait, with a way around it |
| Oxygen and hunger run down slowly in Hard Survival (#3765) | At the normal rate |
| Leaving Hard Survival changes only the death rule | Every level that still stands at the mode's value goes back |
| 20–45 s until a machine comes back, 10 s pause (#740) | 10–20 s and 5 s in Hard Survival with the new pace, unchanged elsewhere |
| Steel in the titanium drill | Iron plates: steel needs nickel, which many first worlds do not have |
| VEGA names the radar scanner at the first hit without one (#3825) | Only once it is within reach |
| One warning sound for all bars (#753) | The stomach growls; the others keep the sound |
| No time skip in bed (#2823) | Everybody asleep skips the night; still no bonus |

## Consequences

- Two sets of worlds exist for good. A change to the story's numbers must say which set it means, and tests cover both.
- A new mode is one row, its name in 14 languages and a card; nothing else may ask "which mode is this".
- The numbers come from a model with assumed kinds of players, not from measured games. They live in the story pack and in
  a few constants, so a play test can correct them without new code.
- A story pack that wants a waiting place needs a second way out; the validator asks for it.

## Alternatives

- **A fixed chain of tasks before the Guardian:** rejected. In a generated galaxy a named place may not exist.
- **Higher thresholds only:** slows everybody down and still lets a player arrive without gear.
- **The new pace for old worlds too:** would have moved chapters under players who are in the middle of them.
- **Hunger switched off in the new mode:** see decision 2.
