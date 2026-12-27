# ADR 0024 — The look package: deep light and shade, own colours per world, and a look slider

- **Status:** Accepted
- **Date:** 2026-12-24 (decided by the maintainer)
- **Context source:** four concept pictures by the maintainer and the direction that came with them; the epic #4612;
  [LOOK.md](../LOOK.md) (how it is built); ADR 0003 (custom URP shaders), ADR 0021 (graphics tiers), ADR 0023 (indirect
  light on desktop High).

## Context

The game look of November 2026 (#3930 and its follow-ups) gave the world soft blocks, plants as bodies, fur and large
suns. Next to the concept pictures it still read as flat: sun and shade were nearly equally bright, a filter in the
star's colour lay over the whole picture, clouds were see-through cards, water hardly mirrored the sky, lava did not
light anything around it, space was nearly black, and a tool in the hand was a black lump.

Several of those points were not oversights but earlier decisions, taken one at a time: shade at most 5–10 % darker than
sunlight, water that shows its bed at every depth, a warm wash over the cabin, a space that stays mostly dark. Each made
sense alone; together they kept the picture flat.

The maintainer's direction had three parts:

1. The concept pictures are the yardstick for **quality**, not for hue. Worlds differ by their colour moods, and that
   stays.
2. The player decides how stylised the game looks, from realistic to candy-coloured.
3. Where an earlier decision about the look stands in the way of the better picture, the picture wins. The browser may
   look different.

## Decision

1. **Light carries the picture.** By day the shade is clearly darker than the sun and takes a cool hue worked out per
   world; the sun is golden, more so in the evening; at night the moon lights the land cool. The star's colour lives in
   light, sky and haze, no longer in a filter over the finished picture.
2. **No fixed palette.** Every rule starts from the world's own colours: its star, its sky, its ground, its temperature.
   The only fixed directions are "shade never turns green" and "moonlight is cool".
3. **A look slider** (`GameLook.Style`, 0 realistic – 0.5 standard – 1 candy) moves colour strength, edges, joints, tile
   pattern, shine and glow. It only drives shader globals, the colour grade, the bloom and the strength of the
   sun's shadows: it applies at once, works on every preset and in the browser, never picks a hue and never
   changes a mesh.
4. **These earlier rules are replaced:**
   | Earlier rule | Now |
   | --- | --- |
   | Shade at most 5–10 % darker than sunlight | Deep shade; only the darkest tones are lifted by day |
   | Nights as bright as they were | Ground under the open sky about twice as bright, the sky darker and bluer |
   | The bed of a sea is readable to 6 m (#213) | Readable in the shallows, gone below about five metres (Medium and High) |
   | Water takes the full colour of the light | Water keeps its own colour, the light tints it in part |
   | Milky panes everywhere (#4041) | Clear from inside a ship, milky from outside |
   | The cabin is one warm wash (#2813–#2815) | Dark steel by day, the lamps bring the warmth |
   | Space stays mostly dark | A deep blue sky with a coloured nebula per star system |
   | Phases of far planets are always true | A far planet against the light still shows part of its day side |
   | Black rock gets less light at night | It gets as much as other rock, and is charcoal in lava worlds |
5. **The tiers of ADR 0021 hold.** Every part has a cheap path or stays as it was on Low, Potato and in the browser; no
   part may exist only as an expensive one.
6. **Display only.** Nothing here may change rules, saves, world generation or the protocol. What looks like a place and
   is none (the mountain ranges at the horizon) must follow the real world behind it and may not lead anyone astray:
   there is none over open sea, on airless worlds or in bad weather.

## Consequences

- **High costs more.** On a laptop, preset High, 1600×900: ship cabin 16.3 → 18.6 ms per frame, walking 19.7 → 24.4 ms,
  open land 26.8 → 30.7 ms. The other presets and the browser are not measured yet; [TODO.md](../../../TODO.md) lists it
  as open. The automatic preset choice still protects slow machines.
- **Light values now depend on each other.** Sun share, ambient share, shadow strength, bloom threshold and tone curve
  were tuned as one set in `GameLook.cs` and `GameLook.Style.cs`; changing one alone shows on every world.
- **Pictures decide.** A change to these values has to be compared on worlds of different colours, by day, in the
  evening and at night. The clip director (`ClipDirector.cs`) can record a scene from the same place before and after,
  effects included.
- **New worlds of an unusual colour work without tuning**, because the rules start from the world. If one looks wrong,
  the rule is wrong, not the world's palette.
- Tree crowns keep their form; only their picture from afar and the changeover to it are softer.

## Amendment: the second round (accepted by the maintainer, 2026-12-25)

The first round was judged with pictures of the clip director's second camera, which has no traced light and no MSAA.
Judged through the player's own camera (`-clipLiveView`), some of its choices and some older ones had to change:

| Earlier rule | Now |
| --- | --- |
| Terrain forms per block, with flagstones, ripples and cracks on flat ground | Steps that run through several blocks of an edge; flat ground stays whole |
| Golden sunlight at every hour | Gold belongs to a low sun; by day the near air and the sky are clear, and every world's sky keeps its own hue up to overhead |
| Airless worlds are crisp to the horizon | Their far ground fades into a thin glow (Medium and High) |
| Bodies in the sky have the size of their real distance | One real neighbour is drawn 16 to 28 degrees wide; light, time and the star map do not follow it |
| Every plate of a ship in space is equally readable | A hull has a sun side and a dark side, and the dark side stays readable |
| A look value that is 0 on a tier costs nothing there | It still costs registers and sums; Low and Potato get a version of the block shader without those parts |

- **Rolled animals change their shape in existing worlds too**; authored animals and those of the school club keep theirs.
- **Every visible part has a switch** for look checks (`LookProbe.SwitchOff`), so it can be judged and taken back alone.
- **Cost**, graphics card per frame on a laptop with 8 GB, outdoors: High 29.2 → 32.7 ms, Medium 12.5 → 14.1 ms,
  Low 6.2 → 6.4 ms. Medium pays 13 to 19 % more, which is more than intended.

## Amendment: the third round (decided 2026-12-25)

A walk that turns once around on the spot, instead of the prettiest direction of a scene, showed that part of what was
missing could not be drawn: the foreground was empty and the land was strewn evenly.

| Earlier rule | Now |
| --- | --- |
| Display only: nothing here may change world generation or saves | Still true for every existing world. **New** worlds are laid out in groups and grow six large plants (terrain generation 62, save version 31, each raised once) |
| Near relief is calculated noise | Ten height pictures give the form of sand, earth, rock, snow, ice, crystal, bark and wood; the colour stays the block's |
| A block takes one light value per face | Lamp light and daylight run out from corner to corner (Medium and High) |
| Clouds lie in the water as their outlines | The mirror breaks into streaks and fades before one's feet |
| A sleeping animal keeps the height it fell asleep at | One that walks lies on the ground (every tier); one that flies or hovers stays where it is |
| How far a world is from its star is seen in the sky and on the chart only | It also sets the day's brightness, 110 % on the nearest orbit and 80 % far out, never darker than a storm (every tier, 2026-12-27, #4720) |

- **What an area gives stays about equal.** Groups, plants and trees are balanced against the old worlds, wood within a few
  percent. A change to `data/growth.json` or to a rule of generation 62 after its release needs a new generation.
- **Forms, not kinds:** small creatures and the particles of the weather got bodies; there is no new creature, no new weather
  and nothing new in the air. Crowns, kinds of trees and the furniture of the ship keep their form.
- **Cost**, graphics card per frame on a laptop with 8 GB, Medium, 1920×1080, outdoors: 14.1 → 12.8 ms, walking 12.6 → 11.7 ms, aboard
  8.9 → 8.2 ms. The outdoor spot is a new world, and its more open land has a part in that. High was not measured again.
