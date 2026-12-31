# ADR 0027 — The guided path sorts, gives and recommends, and never locks anything

- **Status:** Accepted
- **Date:** 2026-12-31 (decided by the maintainer)
- **Context source:** players who felt overwhelmed by the crafting and blueprint menus, and the issues #4860–#4882;
  [GUIDED_PATH.md](../GUIDED_PATH.md) (how it is built), [ADR 0026](0026-world-modes-story-pace-and-the-next-goal.md)

## Context

From the first minute the menus show every blueprint and everything that can be built: 150 blueprints, more than 500
recipes. Some players enjoy that. Others asked: "What am I supposed to build now, out of all this?" The story, the training
and VEGA's tips each named something else, and most blueprints have nothing to do with the task at hand.

The question was how a version of the game could look in which the story leads step by step to the blueprints and things
that it needs, without taking the open game away from the others.

## Decision

1. **The path sorts, gives and recommends. It never locks.** A guided player first sees the one thing to do now with exactly
   the parts for it. Everything else is one page away and says when it will come, or how to have it sooner. No rule of the
   server refuses a guided player anything it allows a free one.
2. **It is a setting of the player, not a world mode and not a rule of the world.** `PlayerState.PathMode` is empty (never
   chosen), `guided` or `free`; it can be changed at any time in the Journal. Two friends in one world can play differently.
3. **The world only gives the default** for whoever never chose. It is written once when the world is created
   (`WorldMetadata.GuidedPathDefault`): on in Adventure, off everywhere else. Nobody's running game changes by itself.
4. **Research stays.** Knowledge, materials and the tech tree work as before for everybody. Beside them VEGA *gives* blueprints:
   at the start of a section the ones its order needs, and in the optional projects the one the next step needs. A gift
   ignores prerequisites and counts as no research.
5. **Every blueprint has exactly one place on the path** (`data/guided_path.json`): gear of a section, a gift, part of a
   project, or a theme that opens later. A test fails when a new blueprint has none.
6. **Projects lead to the big things** — the bio lab, a ship of one's own, the crystal workshop, a station, body parts, the
   matter forge. They are chapters of an ordinary story pack ("VEGA's projects"), so free players can start them too.
7. **One plan for everybody who asks "what does this take?"** The menu, the card on the screen and VEGA's tips use the same
   `GuidedPathPlanner`.
8. **An older client is a free player.** The path needs the word `path1`; without it nothing of the path is sent.

## Alternatives

- **Lock everything that is not on the path yet:** rejected. It takes away what players in the same world can do, makes every
  mistake in the path a dead end, and punishes curiosity. The server would need a second set of rules.
- **Replace knowledge points by quests for everybody:** rejected. It would rebuild the progress of every running save, and
  the free search is what many players like. The quests exist beside it.
- **A new world mode "Story":** rejected. Modes are rows of rules (ADR 0026), and this is no rule: it would force one way of
  playing on everybody in the world.
- **Only tidy up the menus:** not enough. The better badges and the kept pages (for everybody) help to find things, but do
  not say what to do.

## Consequences

- A new blueprint needs a place in `data/guided_path.json`, or the data test fails. A new story step that asks for something to
  be built needs a target the planner can read.
- The path must keep the promise that nothing is locked: a guided player who does something else is never sent back, and
  whatever is built or researched early counts.
- Two orders of the objective line exist, one for guided players and the old one. Tests hold the old one unchanged.
- Whether beginners are less overwhelmed is a play test, not something the tests can show. The save notes when each story
  step was through (`PlayerState.StepTimes`), and `BlocksBeyondTheStars.Tools steps` prints it.
