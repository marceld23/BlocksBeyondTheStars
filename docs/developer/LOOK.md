# The game's look — how it works and where the code is

Status: part of the game. There is one look and no switch for it; the player's look slider (§18) decides how stylised it
reads. The decisions behind it are [ADR 0021](adr/0021-graphics-tiers-desktop-high-potato-browser.md) (the graphics
tiers) and [ADR 0024](adr/0024-look-package-and-look-slider.md) (deep light and shade, own colours per world, the
slider); what is still open is in [TODO.md](../../TODO.md). The player-facing side is in
[USER_MANUAL.md](../user/USER_MANUAL.md) (§4 *The look of the world*, §6 Editors). The normative style rules are
[ART_BIBLE.md](ART_BIBLE.md); the effects around the look (indirect light, fog, headlamps, post stack) are in
[ADVANCED_GRAPHICS.md](ADVANCED_GRAPHICS.md).

The look is presentation only. The server, the save format and the network protocol are untouched, with three exceptions
that belong to world generation 48 (§2): the colour harmony, the grouped flora and the promised red and blue suns. Those
are Shared/WorldGeneration code that server and client compute alike; older worlds keep their colours, plants and stars
bit for bit.

## How to read this doc

- **Fixed values.** The numbers of the look live in `client/Assets/BlocksBeyondTheStars/Scripts/GameLook.cs` as
  constants (the ranges per preset, the shares, the budgets). Those the look slider moves have three marks — realistic,
  standard, candy — in `Scripts/GameLook.Style.cs` (§18); the standard mark is the constant in `GameLook.cs`. Change a
  value there and rebuild. What each preset meshes and builds at all is decided in `Scripts/GameLook.Tiers.cs` (#3946),
  one property per part: whether the mesher records crown cells, grass edges and plant cells for the near drawers
  (`RecordCrownCells`, `RecordGrassClumps`, `RecordPlantCells`), which crown far form a preset gets
  (`CrownFarFormsTier`), the emitter reach (`LongEmitterReach`), plain figures (`PlainFigures`), the plant far pictures
  (`PlantFarPictures`), the terrain forms (`TerrainFormsNow`), and `MeshTierKey`, which tells when the loaded chunks
  must be meshed again.
- **Globals, not keywords.** `Scripts/Sky.Look.cs` and its sisters (`Sky.StarLight.cs`, `Sky.Mist.cs`,
  `Sky.GlowHaze.cs`, `Sky.Windows.cs`, `Sky.Space.cs`, and `AirLook.cs`) publish the values the shaders read as globals once a frame. The
  shared shader parts are in `Shaders/AtmosphereCommon.hlsl` (light, haze, lamps, night) and `Shaders/LookSurface.hlsl`
  (water, lava, frost, the mirrored sky, the tile mask). Shader branches are driven by those values, not by keywords.
  The one exception is the short version of the world's shaders for Low and Potato (`BBTS_PLAIN_BLOCKS`, §4): a global that is
  0 on those tiers must become a constant there, or Low pays for it.
- **One light for everything.** Blocks, meadow, plant bodies, far terrain and models ask the same functions for the sun,
  the shade, the night and the lamps. A change to a light rule belongs in `AtmosphereCommon.hlsl`, or a seam shows
  between near and far ground.
- **"Desktop class"** below means `HighDetails.DesktopClass` (`ClientSettings.FarViewLightDevice` is false): the Windows
  and Linux clients. The browser (WebGL / WebGPU) and phones are light devices.
- **Tiers.** Every part lists what High, Medium, Low, Potato and the browser get, following ADR 0021. "Every tier" means
  the code path does not look at the preset; whether it runs well there is in the last section. Two switches carry most
  of the difference between Medium and Low: `_Sc_ScreenFx` (`ClientSettings.cs`; 1 on Medium and High, where the shaders
  may read the depth and colour of the scene, else 0) for the shaders, and "desktop class and Medium or High" for what
  C# builds. **The browser offers only Potato and Low** (`src/BlocksBeyondTheStars.Client.Core/PresetLimit.cs`,
  `Scripts/ClientSettings.Platform.cs`, #3946): a stored higher preset is lowered on load, the settings row toggles
  between the two, and the automatic calibration never steps above Low. So the browser gets what its preset gets, minus
  what needs a desktop-class client.
- **Changing the preset in a loaded world.** When the change alters what the mesher emits (`MeshTierKey` — every change
  that crosses Low, and between Medium and High for the tufts of the crowns, §6), every loaded chunk is meshed again (`Scripts/GameBootstrap.LookTier.cs`).
  The emitter reach is fixed per loaded world (the light index keeps each source's reach from the moment its chunk
  arrived), and the rounding of figures and tools is fixed for the run: a change to or from Potato shows at the next
  start.
- Files are under `client/Assets/BlocksBeyondTheStars/` unless they start with `src/`.

What each tier gets:

| Part | High (desktop) | Medium (desktop) | Low | Potato | Browser (Low or Potato) |
|---|---|---|---|---|---|
| The look slider (§18) | yes | yes | yes | yes | yes |
| Light and shade, golden and cold light, moonlight, sky colours (§1), cold worlds (§23) | yes | yes | yes | yes | as its preset |
| Calm tiles, soft blocks, joints, grain, sod, debris, regrow marker, critter bodies | yes | yes | yes | yes | as its preset |
| Clear air around the eye, the soft veil behind it (§1) | yes | yes | no | no | no |
| The day sky in the world's own colour (§1) | yes | yes | yes | yes | yes |
| Clean day air, the moon's side at night, the thin glow of airless worlds (§1) | yes | yes | no | no | no |
| The great planet or moon in the sky (§1) | yes, a fine map and four sizes of noise on it | two sizes of noise, a map a quarter smaller | the same disc with the small map, no noise | as Low | as Low |
| Edge light by its source, seam where rock touches melt (§4, §22), brighter highlights (§1) | yes | yes | no | no | no |
| The forms of ground, rock, ice, crystal and wood up close, calm joints and soft patches on open ground, worn metal (§4) | forms run out between 12 and 30 m; scratches, brushed mirror | forms run out between 8 and 14 m, plainer wear; joints and patches as on High | no | no | no |
| Cool shade, stronger melt and crystals under the traced light (§1, §22) | Windows | no | no | no | no |
| Haze that grows evenly over the far land (§1), with the far view on | yes | yes | yes | yes | yes |
| Longer reach of lava, crystal and glow-plant light | yes | yes | classic reach | classic reach | classic reach |
| Glowing haze, lava mist (§22), pools of lamp light (§21) | yes | yes | yes | yes | as its preset |
| Balls of light around crystals and glowing plants (§21) | up to 160, together at most 8 screens | up to 80, together at most 2.5 screens | no | no | no |
| Bloom | stronger outdoors, from above white | as High | as High | LDR buffer: only near-white blooms | as Potato |
| Depth of field in play | yes | no (since #4885) | no | no | no |
| The sun's shadows reach | 150 m | 50 m | 40 m | none | as its preset |
| Edge smoothing | 4 samples and SMAA | SMAA (2 samples when a player switches SMAA off) | none | none | none |
| Clouds (§10) | heaps that shade themselves, with small heads on them, ten more low ones | heaps that shade themselves | heaps, plain shading | as Low | as Low |
| Water (§11) | clear shallows, depth, ripples, mirrored sky and shore | as High | own colour, more cover at a flat view, a sheen of sky | as Low | as Low |
| Lava, ice, frost, ceiling lamps up close (§4) | plates, cracks, glints, a drawn lens; a second, finer lattice of cracks in the ice of lakes | plates, cracks, glints, a drawn lens | slow waves of glow, the tile | as Low | as Low |
| Glossy blocks and metal (§4) | mirror sky and ground, indoors the room | mirror sky and ground | one flat sky colour | as Low | as Low |
| Grass clumps, cover under plants | 24 m | 12 m | no (not recorded) | no (not recorded) | no |
| Small growth in groups (§5) | the leaders of a group 60 m, the rest 26 m, a dark foot to 32 m | about a third of the things, 24 m and 13 m, no foot | no; the even tufts of *Ground details* where they ran | as Low | as Low |
| Grass, flowers and plants part for walkers (§5) | yes | yes | no | no | no |
| Plant bodies, vines | 32 m | 16 m | no (not recorded); baked far picture | no; the crossed tile picture | no; the crossed tile picture |
| Crown clusters, crown forms, leaf picture | 48 m, with a shadow of their own shape to 28 m | 18 m, shadow to 12 m | no (not recorded) | no | no |
| Tufts on the leaf faces behind the clusters (§6) | no (not recorded) | 18 to 40 m | no (not recorded) | no | no |
| Giant conifers with boughs and a spire (§6) | yes | yes | no, leaf cubes | no | no |
| Needle and palm crowns beyond the clusters | far forms on every cell | far forms on every cell | far forms on the outer cells + spire | leaf-block shell | as its preset |
| Fur, feathers, toes, rounded creature boxes | yes | half the felt | no | no | no |
| Relief of scales, plates and leather; the sun through ears and fins (§7) | yes | yes | no | no | no |
| Sun on an animal, bright side against shaded side (§7) | about 3 : 1 | about 3 : 1 | about 2.5 : 1 | about 2 : 1 | about 2.5 : 1 |
| Shine of hides, armour, tools and furniture (§7, §8, §14) | yes | yes | no | no | no |
| Furniture lit by its room (§14) | yes | no | no | no | no |
| Figures, tools and critters in the light of their own place (§25) | yes, with a share of the traced light | yes | no | no | no |
| The weather's particles (§26): flakes, ice grains, fine rain, splashes with a ring | yes | yes, 15 % fewer | soft dots and bars | as Low | as Low |
| The cockpit in first person, or a Guardian AI's display (§27) | yes | yes | yes | yes | yes |
| The pilot in an open cockpit, the whole figure (§27) | up to 90 blocks away | up to 90 | up to 40 | up to 40 | up to 40 |
| The smallest creatures (§7) | modelled forms with drawn wings and walking legs, small lamps with soft light | as High | bodies of boxes, the six lights as sprites | as Low | as Low |
| Rounded and formed avatar and tool parts | yes | yes | yes | plain boxes | as its preset |
| Drills in the hand and in other hands | every part | every part | every part | every part, as plain boxes | every part, as its preset |
| First-person sleeve, cuff and glove (`hand=off`); light in the heal tank and the quiet selection frame beside a station (`cabin=off`) | yes | yes | plain boxes, capsule, full frame | as Low | as Low |
| The lamps of a parked ship's cabin as lamps (`cabinlamps=off`), the light line at the foot of its walls (`cabinstrips=off`) (§15) | yes, mirrored in the picture of the room | yes, mirrored as calculated spots | no, the baked light | as Low | as Low |
| Device forms | soft edges | soft edges | hard edges | hard edges | hard edges |
| Ships (§28): engine bells / raised plates | soft edges / soft edges, four patterns | soft edges / hard sides | hard edges / half of them | a plain ring / flat panels | as Low |
| Soft edges of player forms and built-in bitmap furniture | yes | yes | no | no | no |
| Terrain steps (§17) | yes | yes | no (not looked for) | no | no |
| Far terrain (§19), with the far view on | steps, trees where the woods are, rock caps on stems | as High | smooth slopes, rock caps on stems | as Low | as Low |
| Mountain ranges at the horizon (§20), with the far view on | four rows | three rows | no | no | no |
| Space (§24) | drawn nebula (1024 px a face), 3600 stars, engine cores, navigation lights, two soft lights, drawn coasts, clouds and rings, round globes; the star near by with six storms, eruptions, arcs and wisps | as High, nebula 512 px a face, half the noise; four storms, one size of cells | painted clouds, 1500 stars, plain engine flames, one even light, plain globes; the star near by with one size of cells and three storms | as Low | as Low |

## 1. Light and sky (#3927, #4598, #4599)

**What the player sees.** The sun never passes through the zenith: it stands lower at noon, so the side faces of blocks
get sun all day. By day light and shade lie far apart — open shade is about a quarter as bright as the sunlit ground —
and they differ in hue: the sunlight is a pale peach under a high sun and gold toward the evening, the shade is cool. At
night the moon lights the land in a cool blue, the sides turned to it more than the others. The sky runs from the
horizon colour to a deeper, more saturated zenith, and it has two sides: a warm one toward the sun and a cooler one across
from it. By day the first 80 metres or so show their full colour, and the land behind them falls into layers, each paler
and cooler than the one before. One body of the system stands large and low in the sky, pale by day and clear at night, with
a moon beside it if there is one. A world without air has a thin glow along its horizon. Lava, crystals and glowing plants light a cliff, not only the blocks
beside them, and the haze near them takes their colour. Creatures, avatars, doors and other models stand in the real sun
of the world. With depth of field (High), what sits in the middle of the picture is sharp and the background well behind it
goes soft.

**How.** Every rule starts from the world's own colours — its star, its sky, its temperature. No rule picks a hue for a
world; the only fixed directions are that shade never turns green and that moonlight is cool.

- **The sun's arc.** The sun rotation in `GameLook.cs` tilts the arc about the line from sunrise to sunset, so sunrise
  and sunset keep their moments and only the light's direction changes (the time of day is not touched).
- **Sun and shade by day** (`Sky.PublishLook`, `Sky.PublishLookLight` in `Scripts/Sky.Look.cs`): the ambient term is a
  sky colour above and a ground colour below, mixed by the face's direction. By day the ambient's share is 0.78, the
  sun's 1.95, and a cast shadow keeps out 90 % of the sun (`GameLook.AmbShare`, `SunShare`, `ShadowStrength`). Before
  sunrise, at night and in a station the plain light holds (`PlainAmbShare` 1, `PlainSunShare` 1.1,
  `PlainShadowStrength` 0.7), at every setting of the slider; `Sky.DayWeight` leads from one to the other in the early
  morning. The values belong together with the bloom threshold and the grade — changing one alone shows on every world.
- **The shade's hue** (`Sky.ShadeHue`): the sky's own hue. Where star and sky share a hue, it leans to the counter
  colour of the two (`GameLook.CounterHueNow`), so light and shade never melt into one colour; green never leads.
  `Sky.ShadeLevel` then raises the ambient a little (at most ×1.4) on worlds where that hue would swallow the ground's
  own colour, so the shade lies equally deep on red sand, grass and ice.
- **The star's light** (`Scripts/Sky.StarLight.cs`): the higher a white to yellow star stands, the more its light is
  evened out (`EvenedShare`, `AdaptedLight`), so a yellow star does not turn every material yellow; coloured stars keep
  their colour. `GoldenLight` then lays a warm hue over the light while the sun is up — gold under a low sun, a pale peach
  in the clean air under a high one; less for coloured stars and in bad weather, not at all on cold worlds (§23) — and
  gives back most of the brightness that costs. `MoonLight` takes over
  after sunset with a cool hue. The star's colour lives in light, sky and haze; the colour filter over the finished
  picture carries only 10–28 % of it (`Sky.SetGrade`).
- **The distance from the star** (#4720; `Shared/World/SunDistance.cs`, `Client.Core/DistanceLight.cs`,
  `Scripts/SunDistanceLook.cs`, every tier): a world on the first orbit has 110 % of the usual day, one on the sixth or farther
  out 80 %, in a straight line between them; 1 lies at about 1540 units, so the Earth of the Sol system is as bright as before. The
  server works the level out from the orbit and sends it with the environment (`WorldEnvironment.DayLevel`); a moon takes its
  planet's, a station or a wreck in space stays at 1, and the planet a save starts on never goes below 1. It is a look and not
  physics, which would be a factor of fifty. The level belongs to the day and never adds up with bad weather, a cold world and a red
  star to a dusk at noon: it takes nothing away below a linear luma of 0.50 (`DistanceLight.DayFloor`, about a full storm), lifts
  nothing above 1, and leaves evening and night alone. Light, luminous sky and mist take it once, in linear light; the clouds'
  own colour, the flight view and the landing cover do not. `LookProbe` token `sundistance=off` shows the world without it.
- **The night** (`BbtsNightFill` in `AtmosphereCommon.hlsl`): ground under the open sky gets a cool fill of (0.225,
  0.290, 0.440), tops half as much again, so the land has form in the dark. Caves and tunnels do not get it — it goes by
  the skylight. On Medium and High three things keep trunks, rocks and towers from standing in the night as black holes
  (`AirLook.PublishNight`): every face takes the moon's own light by the angle it stands at to it, up to 220 % more of the
  fill, a fifth of that behind the clouds of a storm; a dark surface gives back a little of it that its own colour would
  swallow, a deep violet crown some and coal most (`BbtsNightBody`); and from a few metres on a thin cool air (at most
  26 %) lies as a pale mist before everything outdoors (`BbtsNightAir`). Close by it goes by the skylight of the thing, so a
  dark doorway stays dark; from 45 m on at least 70 % of it lies before everything. Under the crown of a giant tree no
  skylight is left, and with it no fill: its trunk stood in the land as a black hole. Calculated, not measured, with the three
  against without them: a violet crown under the open sky, 60 m away, is about twice as bright on its top, 2.2 to 2.5 times on
  its side to the moon and 1.5 to 1.6 times on its side in the shade, a meadow in front of the player 1.4 to 1.5 times. The trunk
  of a giant tree 90 m away stays the darkest thing in the picture, a dark blue one with about a fifth of the light of the
  sky beside it. Switch: `nightrim=off`.
- **The sky** (`Shaders/Atmosphere.shader`, `Sky.LuminousSky`, `OwnSky` in `Client.Core`): the dome runs from the
  horizon colour to the zenith. The day sky is lifted so it is the brightest large area of the picture, except where a
  planet's data paints the sky's colour (`Sky.PaintedSky`). **Every world keeps its own hue from the horizon to overhead, on
  every preset**:
  - *Clear* (`OwnSky.Clear`): the hue the server rolled, without its grey. A pale sky gains colour, a strong one keeps what it
    has; only a truly grey one takes the blue of clear air.
  - *Overhead* (`OwnSky.Overhead`): the same family, a step deeper and richer, at 42 to 66 % of the horizon's light. Yellow stays
    brightest, for a dark yellow is olive and a dark orange brown. A blue world takes `Sky.SkyBlue`, `Sky.ZenithLevel` and
    `AirLook.CleanZenith` there; `OwnSky.BlueShare` alone says which sky is a blue one.
  - *The star* (`OwnSky.UnderStar`): a high white to yellow star gives the sky 6 % of its hue. An orange, red or blue one turns the
    sky's hue toward its own, by about 50 degrees for a blue star and up to 80 for a red one, and leaves it clear: multiplied, blue
    and orange give green, and mixed they give grey. A blue sky so goes to lilac under a warm star, a yellow one to rose under a
    blue star. The star comes first and the weather after it, so clouds make a sky paler and never turn it into another colour.
    A low star tints the sky as before.
  - *An evening* overhead is rose to violet on most worlds, mostly violet around a sun height of 0.2; from there the sky goes straight
    to its own colour (`Sky.HighDay`). A blue world is a clear blue before that (`Sky.ClearedSky`).

  `OwnSkyTests` works out the sky of several hundred worlds with these rules and holds that `OwnSky.Overhead` has the last word on
  the colour overhead: two rules made for a blue sky once ran on every world and left nearly all of them the same blue.

  `BbtsHorizon` and its parts (`BbtsSkyWarm`, `BbtsSkyCool`, `BbtsHorizonBand`, `BbtsNightGlow`) are shared by the dome, the
  far end of the haze and the sky the water mirrors, so land and sea run into the sky without a line. How fast the zenith's
  colour comes in is `BbtsZenithRise`.
- **The air.** On Medium and High the ground mist sets in gradually from about 22 m on and is full only at 110 m by day,
  and a soft veil sets in from about 44 m on (`Sky.PublishClearAir`). On every tier with the far view on, the linear
  haze gives way to one that grows evenly up to the end of the far land, so ridge stands behind ridge (`Sky.PublishAir`,
  `_Sc_AirFar`); the side of the sky across from the sun takes a second, cooler hue (`Sky.CoolSide`). Fog weather,
  worlds that are never clear, storms and water around the camera keep their own haze.
- **Clean air by day** (`Scripts/AirLook.cs`, Medium and High on a desktop). A yellow star's light, a pale sky and the mist
  of the valleys each carried the same yellow, and together they lay over a midday picture as one brown film. `AirLook.Clean`
  says how clean the air is: 0 while the sun stands lower than 0.32 (the sine of its height), 1 from 0.60 on, less in
  clouds, storms, fog and on worlds with a standing mist. **An evening therefore keeps its gold, its glow and its mist to
  the digit**; everything below fades in as the sun climbs:
  - *Distance* (`BbtsHazeTerms`, `BbtsHazeMix`): veil and ground mist set in behind 82 m, and those metres no longer count
    for what lies behind them. From there the haze over the far land thickens toward the horizon in four soft steps, cooler
    and lighter than before; only a low sun warms it. Beyond the middle distance it is as thick as on any other day, so a
    forest recedes and the last land is pale enough to run into the mist of the ranges behind it (§20).
  - *Zenith* (`AirLook.CleanZenith`): over a blue world a clear blue in its own turn of it. The other skies' colours do not
    depend on the preset (`OwnSky`, above); here only the change from horizon to overhead takes more of their height.
  - *Light* (`AirLook.SunWarmth`): most of the way from gold to a pale peach (`NoonPeach`), so grass, sand and stone keep their
    own hues beside each other and the sunny side of a street still has the sun in it. Shade, sky and haze do not take it.

  Not touched: skies painted in the data and most of an orange, red or blue star's colour. Calculated: low ground hidden at
  150 m to 5 % instead of 18 %, at 200 m to 15 % instead of 30 %, at 400 m to 48 % instead of 63 %, at 800 m to 90 % as before.
  Switch: `cleanair=off`.
- **A world without air** (`AirLook.ThinGlow`, `Sky.ThinAir`, `FarRanges.ThinGlow`, Medium and High on a desktop): bright
  ground against a black sky stood there like a wall. A thin band of light lies along the horizon — the world's sky colour
  with that of the crystals and lights around, turned toward blue — gone a hand's breadth higher, added to the black so that
  every star stays. The far ground falls off into the same colour, from 140 m on, or from 45 % of the view where that is
  nearer. There is no mist and no haze close by, not even the hot one over a lava lake. The glow is neither sky nor air:
  `_Sc_FogSky` stays the black sky that hulls, crystals and ice mirror, only `BbtsHazeMix` puts `_Sc_ThinGlow` in its place,
  and `BbtsHazeIsAir` tells the sunbeams that there is nothing to shine in. None of it where there is no ground
  (`AirLook.OnGround`: a station, the flight view, the inside of a ship out in space), and none with the haze switched off. The
  crystal world has no air but a day sky of its own; above its atmosphere line, on a high hill, that sky turns black, and
  there it gets the glow as well (`AirLook.AirlessGround`).
  Switch: `thinglow=off`.
- **The great body of the sky** (`Client.Core/Planets/GreatBodyRules.cs`, `Scripts/GreatSkyBody.cs`, `GreatBody` in
  `Shaders/SkyBodyPhase.shader`; every tier). By their true distances the other worlds of a system are dots. So the most prominent one is
  drawn 16 to 28 degrees wide, and the most prominent moon left (without a moon, another world) 4 to 6; one that already looks wider
  keeps its size, a rock gets at most 8, all others keep the size and the path they had. Which one, how wide and how high follow from the world and the
  body, so a world keeps its sky. No body is invented, and only the picture knows: light, tides, star map and travel do not change.
  - *Path.* It peaks at 20 to 38 degrees and turns only 70 to 100 degrees along the horizon. Bearing and orbit clock are the ones it
    always had. Where the passage would meet the sun, the whole passage is turned by the smallest angle that keeps 5 degrees of sky
    between the two discs (about one passage in five, mostly by 20 degrees). The turn is searched for once in a passage
    (`GreatBodyRules.RiseHour` tells one from the next) and only while the body is out of sight, and there the bearing jumps back at
    the end of a cycle, so nobody sees it move. A clock that is set while the body is up counts from its next passage on.
  - *By day* the disc is not painted over the sky, it only adds light to it (blend One, 1 − alpha, alpha 0). The shaded side is
    therefore exactly the sky and never a dark disc. The lit side is a pale version of its map; its foot melts into the haze, a low sun
    warms it. On Medium and High the light comes from where the sun stands, so the disc has a shaded side with a faint veil in the
    sky's own colour; only when the sun stands behind the body does the light swing round until nearly half of the disc is lit, because
    the true phase there is a thin crescent. Low, Potato and the browser take the light from between the sun and the eye. Under a dark day sky (a lava world, a storm) the added light is a smaller share of the sky, or the disc would stand
    out twice as far there. Calculated over game pictures (display values, lit side against the sky beside it): 27 to 45 %
    brighter by day, about 50 % under a lava sky, the foot within 3 steps of 255 of the sky, nothing outside the disc.
  - *In the evening* the disc begins to cover the sky, so it draws the sky behind itself. `SkyBehind` therefore has every term of the
    dome's `SkyDome`, the sun's wide glow too: a term that is missing there is a dark disc in the afterglow. Change both.
  - *At night* the alpha comes with the stars: the disc covers them, shows its true phase and a faint earthshine. Worlds without
    air show that clear globe at every hour. Clouds, land, rain and fog cover it like every body of the sky.
  - *The small discs* (Medium and High on the desktop). An opaque globe in one flat tone looked like a paper dot pasted on the sky, so the
    other bodies take the same drawing: by day a pale disc with a shaded side in the sky's own colour, at night a clear globe with its
    true phase, 1.6 times brighter than the great one, so little darker than the globe was. By day they add their light to the sun like the
    great moon does instead of covering it. Under a black sky without air, on Low and Potato, in the browser and with
    `smallmoons=off` they stay the globes they were.
  - *Order.* They are drawn after the domes (queue 2500), the nearest first, so that its depth keeps the ones behind it out of its disc: the
    small discs, each just before the next wider one (`SkyDiscRow`), then the great body's moon, then the great body 1.4 times farther away,
    then the rings, last the planet's own ring (`GreatSkyBody`'s orders). `_Vista` = 0 on every other globe and in the space view: opaque, as before.

  The log names it (`[SkyBodies] great body … degrees wide, bearing …`) and says for each passage where it stands and at which
  time of day it is highest, so that a test picture can be pointed at it. Not in a station and not in space. Lakes do not
  mirror it (§11: the mirrored sky is calculated and has no moons). Switch: `bigplanet=off`.
- **Surfaces in this light** (`AtmosphereCommon.hlsl`): `BbtsSunFacing` lets a low sun light the faces that look at it
  more evenly; `BbtsPaleGround` holds pale ground back under a high sun, so sand and snow keep their grain;
  `BbtsHoldChroma` holds the strongest colours back, by the slider.
- **The longer reach of natural lights** — on Medium and High only, fixed when a world is entered
  (`GameLook.LongEmitterReach`): lava, crystals and glowing plants reach twice as far in the block light index, at most
  nine blocks. Under the open sky the day outshines them (`BbtsOpenDayGlow`), molten rock stays strong at any hour.
- **The glowing haze** (`Scripts/Sky.GlowHaze.cs`): reads the natural lights within 56 blocks of the player's chunk from
  the world's light index about twice a second, forms one mean colour, amount and height, and `BbtsGlowHaze`
  (`AtmosphereCommon.hlsl`) mixes the haze toward it. A few crystals carry 130 m, a whole lava field 420 m. Lights that
  lie buried under rock while the player stands in the open do not count.
- **Bloom** (`GameLook.Bloom`, called from `UrpScenePost`): outdoors the threshold lies above white (1.15), so sunlit
  sand and snow do not glow, and the intensity is raised by 1.3; aboard and in a home the values fade back to the
  classic ones (the "home" share). One pixel counts for at most 64 (`BloomInputCap`, #4846; no lamp or spark comes near it):
  the bloom clamps a broken pixel (NaN or infinite) to Unity's limit of 65472 and spreads it into a white disc over half the
  picture. The other half of that guard is `BbtsValidColour` (`FxCommon.hlsl`): the block shaders, `LitColor` and `FxDebris`
  pass their final colour through it, and an invalid or negative value comes out black. It tests the bits (`asuint`), because
  a compiler may drop `isnan`, and is empty in the browser build, whose limits (WebGL 2) and buffer need none of it. A new
  shader that ends in a division, a root or a power of a value that can go negative ends in it too.
- **The grade** (`UrpScenePost.ApplyGradeNow`): outdoors only 0.35 of the cosiness slider's warmth and softness reaches
  the picture, because the sunlight itself is golden there, and the darkest tones are lifted a little (more by day than
  at night). On top of the biome's grade the look adds 6 each to saturation and contrast, the slider its own share. A
  cabin keeps half its warmth by day.
- **Highlights** (`UrpScenePost.LiftHighlights`, `GameLook.HighlightLift`, desktop on Medium and High): behind the tone
  curve sunlit tops ended near 0.63 to 0.67 (linear), close to the middle tones. The grade lifts what lies above 0.60 in
  the scene, in full from 1.2 on: pale sand at noon goes from 0.67 to 0.76, a snowfield from 0.63 to 0.70, white plaster
  from 0.72 to 0.81. Below 0.53 nothing moves. The lift ends above the brightest ground, so sand and snow keep their grain
  (its contrast grows a little). None aboard, at home, in the flight view, and none on a crystal world, whose
  whole ground glows. Switch: `highlights=off`.
- **The shade under the traced light** (High on Windows, [ADR 0023](adr/0023-real-time-indirect-light-on-desktop-high-and-unity-6-7.md);
  `Scripts/IndirectLight.Look.cs`, `IndirectLightRules`, `giCool` in `BlockAtlas.shader`). The rays take their sky from
  the render settings' ambient colour. That is the haze's colour, orange in the evening, and what sunlit sand throws back
  is orange too, so the shade of a plain had the colour of its sunlit side. Three steps give it back the hue it has on
  every other tier, by day only:
  - The rays' sky keeps its brightness and goes 30 % of the way to the hue of `_Sc_AmbSky` (`IndirectLight.LendShadeHue`,
    `ShadeHueMost`). The colour is swapped for the frame of the gameplay camera and put back after it.
  - In open shade the traced light leans 36 % to that hue (`ShadeLean`, `BbtsOpenShade`), a wall with a quarter of the
    ground's. It does less in corners and on undersides, and nothing on leaves, under a roof, in a cave or near melt: there the
    colour the rays bring is the strength of the picture. A face in the sun is spared nearly all of it, under a low sun too.
  - A trace of a veil (16 %) of that light lies on natural ground without the ground's own colour, because yellow sand gives
    back hardly any blue. What a player dyed or painted has none and keeps its colour in the shade.

  **The shade keeps the ground's own hue.** Golden sand is golden brown in the shade, darker and a little cooler, never grey. So
  the hue the light leans to follows the block (`BbtsShadeOn`): on warm ground it keeps its red, on white things violet and
  deep blue are held back to a faint blue. With 65 %, the whole hue for the rays' sky and a veil of 35 % the shade of a savanna was
  pale clay beside strong yellow, sunlit sand was beige in patches, and white trunks were lilac.

  Calculated (sRGB, sand in the sun / in the shade): savanna in the evening (242, 172, 0) / (167, 100, 2), desert (250, 205, 15) /
  (189, 134, 61); white bark in the desert (235, 219, 186) / (183, 159, 148). At night the rays' sky is blue already and
  nothing changes. Switch: `coolshade=off`.
- **Pale ground in full sun** (`BbtsPaleKnee` in `Shaders/LookSurface.hlsl`, desktop on Medium and High): the tone curve holds back each
  colour channel by itself, so sunlit yellow sand ran to nearly white, and its grain and steps with it. Before that, the sun's part
  of the light on a pale natural face is cut to one share for the whole land. The share follows the sun that level ground gets at
  this hour, not the light on the single face: a knee for each face alone brought the sunlit side of a step and its top to the same
  brightness. The face's plane and the mean of its tile are asked, so the pattern keeps its contrast. Shade, night, grass, red sand and
  dark ground are untouched, snow keeps nearly all of its white (under a strongly coloured sun a little less, or the curve washes
  the sun's colour out of it), and in the evening next to nothing of it is left. Calculated with the
  colour the desert's sand had in the picture (252, 224, 130): two thirds of the light, (250, 205, 15), and a step of a tenth in its
  pattern shows 5.5 levels instead of 3.4. Switch: `neardetail=off`.
- **Depth of field** (`UrpScenePost.DriveFocusBlur`): URP's Gaussian depth of field (the menu blur shares the profile
  and wins); `PlayerController.Focus.cs` focuses on the first block in the middle of the picture (plants and leaves
  count, water does not), fast toward near things and slowly back. Blur starts only well behind the focus, so the middle
  distance stays sharp while you build at arm's length, and a look into the distance stays sharp everywhere.
- **Models** (`Shaders/LitColor.shader`) read the sun direction and hue globals in the world and keep the studio light
  in menus and previews; the first-person hand and tool take only a small share of the world's light (`GameLook.Hand`),
  so they stay readable.

**Files.** `Scripts/GameLook.cs`, `Scripts/GameLook.Style.cs`, `Scripts/GameLook.Tiers.cs`, `Scripts/GameLook.Light.cs`,
`Scripts/AirLook.cs`, `Scripts/IndirectLight.Look.cs`, `Scripts/Sky.cs`, `Scripts/Sky.Look.cs`, `Scripts/Sky.StarLight.cs`, `Scripts/Sky.Mist.cs`, `Scripts/Sky.GlowHaze.cs`,
`Scripts/SkyBodiesView.cs`, `Scripts/GreatSkyBody.cs`, `Scripts/UrpScenePost.cs`, `Scripts/PlayerController.Focus.cs`,
`src/BlocksBeyondTheStars.Client.Core/Planets/GreatBodyRules.cs`, `Shaders/SkyBodyPhase.shader`,
`Shaders/AtmosphereCommon.hlsl`, `Shaders/Atmosphere.shader`, `Shaders/BlockAtlas.shader`, `Shaders/MeadowLight.hlsl`,
`Shaders/PlantBody.shader`, `Shaders/FarTerrain.shader`, `Shaders/LitColor.shader`.

**Tiers.** Light, shade, the star's, the evening's and the moon's light, the sky, its great body and the glowing haze: every tier and
the browser. The haze over the far land: wherever the far view is on. The clear air around the eye with its soft veil,
the clean day, the moon's side, the thin glow and the longer emitter reach: High and Medium on a desktop; elsewhere their
globals are 0 and the shaders keep the plain rules. Bloom runs on every preset, but Potato and the browser's Low render to an
LDR buffer, where only near-white pixels cross the threshold. Depth of field: desktop class on High, never with *Reduced
effects*, so never in the browser (Medium had it until #4885).

**Known limits.** Each world shader still calls the light functions itself (block, transparent, meadow, plant, far
terrain, scatter, `LitColor`); a new term must be added to all of them or a seam shows between near and far ground. The
glowing haze is one colour for the whole view.

## 2. Colour harmony per world — world generation 48 (#3928, suns #3942)

**What the player sees.** On a world created with generation 48 or later the plants, clouds, valley mist and water
answer the sky instead of being five independent rolls: tree crowns take one hue in a fixed relation to the sky, the
other plant species take hues from the world's scheme, clouds and mist sit beside the sky's hue, clean water follows the
sky inside a sea-green-to-indigo arc. Worlds differ in mood — balanced, vivid, pastel, earthy or gloomy — and the moods
and schemes a world can roll depend on its planet kind. Plants grow in groups with clearings between them. Every galaxy
holds exactly one promised red sun and one promised blue sun, never in the start system, and rarely a further one; all
other suns are ordinary white to orange ones. Older worlds keep all of this exactly as before.

**How.**

- **The harmony** (`src/BlocksBeyondTheStars.Shared/World/WorldHarmony.cs`): the sky is the anchor. Crowns get one hue
  per world (a neighbour, a third of the hue circle or the opposite of the sky's hue); the other species take a hue from
  the world's scheme (`Triad`, `Monochrome`, `Rainbow`); the mood (`WorldMood`) sets saturation and brightness bands, and
  no plant gets so dark that its trunk could not stay darker. `WorldPalettes.cs` holds the planet kinds (derived from the type's
  data through `MistProfiles.FamilyOf`, never from a key list), each with its own sky anchors and its own chances for the
  five moods and three schemes. A type may pin its mood in `data/planets.json` (`colourMood`, today only `arena_nigra`:
  `gloomy`). Fixed skies, fixed mists, fixed water, poison water, a fixed flora palette and white clouds or mist stay as
  authored; ship cabins and station decks (void types) get no harmony.
- **Where it is wired.** `AtmosphereTints.SkyRgb` / `CloudRgb`, `MistProfiles.For` (takes the terrain generation),
  `FluidTints.ForWorld`, `FloraTints.For` / `ForWorld`, `PlantGlowLight.PackedFor` (a glowing plant's light follows its
  leaves). Server: `GameServerWeather.cs` (mist), `GameServerBio.cs` (colour of cloned plants). Client:
  `GameBootstrap.Environment.cs`, `GameBootstrap.Meadow.cs`, `FarTerrainView.cs`, `SpaceView.Descent.cs` (the landing
  cover takes the target world's cloud and sky colour), `PlanetOrbitLook.GroundColor` and `Client.Core/PlanetMapBaker.cs`
  (the planet seen from space). `JoinAccepted.LocationId` and `WorldReset.LocationId` (appended fields, no protocol bump)
  give the client the location id the plant colours are built from.
- **Grouped flora** (`src/BlocksBeyondTheStars.WorldGeneration/WorldGenerator.FloraGroupsGen48.cs`, called from
  `WorldGenerator.ChunkFill.cs`): fields of a few blocks hold at most one group, its chance following a clearing pattern;
  inside a group the density rises, around it a ring takes what the group's cap cuts off, the free ground gets less, so
  the amount of plants per world stays about the same. Most columns of a group grow the group's species. No trigonometry,
  no allocation per column. The grass tufts on landing-pad islands are deliberately not grouped.
- **The suns** (`src/BlocksBeyondTheStars.Shared/World/StarColors.cs`, the generation-aware `ForSystem` overload,
  `PromisedSuns`): two
  of the systems the galaxy starts with, other than the start system, are picked from the seed — one red, one blue;
  every other system except the start system has a small chance (`RareShare`) of a further red or blue one; the start
  system always has an ordinary sun. The red is the existing red-dwarf anchor, the blue the existing blue anchor, each
  blended only a little toward its own neighbour. A star still depends only on the seed, its index, the start count and
  the start system, so a growing galaxy keeps its colours.
- **The gates.** `WorldDescription.ColourHarmonyGeneration`, `GroupedFloraGeneration` and `RareStarsGeneration` are all
  48, and `CurrentTerrainGeneration` is 48. The save version is unchanged (18). The full generation entry is in
  [WORLD_GENERATION.md](WORLD_GENERATION.md) §63.

**Tiers.** World data: identical on every tier and in the browser.

**Known limits.** How dark a gloomy world reads in play is only computed (the sky colour also feeds ambient light and
distance fog). Very densely planted types (flower fields) show hardly any groups: their groups sit at the density cap.

## 3. Calm tiles (#3929)

**What the player sees.** The bundled tiles are redrawn in a calm style: soft forms instead of busy pixel noise, with a
deliberately weak pattern. The light draws the grain (relief, fine grain, soft edges, §4), the tile gives
the colour. A tile a player painted (their own pack or a world texture) shows exactly as painted. Rock and ore are the
exception since #4000: they read as natural stone of up to three materials with their own grain (granite as pink
feldspar, pale quartz and dark mica; an ore as deposits seated in the rock with a darker rim and a lighter glint),
because the calm one- and two-colour rocks read as flat paint.

**How.**

- **The tile set.** The calm tiles are the game's tiles: `client/Assets/Resources/textures/<key>.bytes`, loaded by
  `GameTextures` like before; there is no second tile folder. 583 tiles: 487 redrawn with an image model from the
  previous tile as the edit reference, 80 generated greyscale forms coloured by script with the previous tile's colours
  (one or two materials), 3 generated device tiles and 13 drawn by script (the grass sides, the mushroom cap and its
  gills, the geyser hole that nothing draws any more, the device raster tiles, the burger patty). Only the 16 coat pattern masks
  (`creature_pattern_*`) and the 5 horn ramps (`creature_horn_*`) were not redrawn: the code distributes colours by
  them. Cut-out tiles (plants, leaves, critter sprites, fire) keep their exact old alpha; surfaces (hides, the suit, the
  held materials, liquids) wrap and keep their mean colour. The scripts, their order and which steps cost money are in
  [tools/ai-assets/calm_tiles/README.md](../../tools/ai-assets/calm_tiles/README.md) — a record of how the set was made,
  not a build step: the committed `.bytes` are the source of truth. `rock_tiles.py` (#4000) redrew the 39 rock and ore
  tiles from the tiles before the calm set: the 14 rocks, the 23 ores (carbon and the tainted ores included) and two new
  bundled keys, `bedrock` and `obsidian` (painted in code before; the code painter stays as the fallback). Rocks keep
  0.6 × the old tile's contrast, ores 0.85 × and never less than the calm tile's, and every tile keeps the old mean
  colour, so the far terrain and the map do not change. Mars's ground (#4018, `make_mars_tiles.py`, no model):
  `red_sand` is the calm `sand` tile and `red_rock` the natural `stone` tile, recoloured pixel by pixel to the blocks'
  data colours (form and seams kept). Per-key origin in `tools/ai-assets/texture_provenance.json` (it also keeps the
  other bundlers off these keys), licence notes in `NOTICES.md`. The art rule for tiles used on built objects: a tile
  that becomes a building piece of a larger generated object (a giant mushroom's cap, a trunk, a burger) shows no whole
  object and no seam per block.
- **The calming mask for tiles painted in code.** The rule which tile counts as calm is
  `src/BlocksBeyondTheStars.Client.Core/Textures/CalmTileRule.cs`, applied by `Scripts/BlockTextureAtlas.CalmTiles.cs`:
  a bundled still tile that wins for its key is a calm tile (the two mask families above are not, and never enter the
  block atlas anyway); a tile a player painted is exempt as well; a tile painted in code (no bundled file) and an
  animated tile are not calm tiles. The block shader fades the slots that are not exempt toward their tile's mean colour
  on natural faces at any distance (`BbtsLookCalm`, the same mix the distance softening uses), so code-painted tiles sit
  with the calm set. The atlas keeps one texel per slot (`_Sc_LookTileMask`): 0 = a player painted it, a value next to 0
  = drawn calm (both keep their pattern), 1 = calm this slot. A painted tile also keeps its colours: every rule that
  changes a natural face — held colours, pale ground, dark rock, ice, lava, metal (§4) — asks the mask through
  `BbtsTileMask` / `BbtsTileHeld` (`Shaders/LookSurface.hlsl`). The relief and normal map keep their detail either way.
  Creature hides are calmed separately when they load (`CreatureBuilder.CalmHide`, a fixed share toward the mean); where the light
  draws a hide (§7) its tile goes nearly flat instead.
  The texel's other channels tell the shader what the slot shows (`Scripts/BlockTextureAtlas.Surfaces.cs`): green = its
  material for the form up close (§4), blue = how much lighter or darker a ground variant is than its block's own tile, alpha = how far
  the tile's own light and dark may step back for that form.
- **Ground variants.** The three variants of a ground block (stone, dirt, sand, snow, basalt, deepslate, granite, mud)
  are, for a redrawn tile, the tile mirrored (left-right, top-bottom) with a small brightness step instead of the old
  cracks and speckles. A painted tile gets only the small brightness step, never mirrored, so a painted arrow or letter
  stays readable; a painted plant tile keeps its outline (no eroded edge).
- **The grass sod and two face tiles** (`Scripts/LookSod.cs`): grass, alien grass and mycelium show earth with the
  grass hanging over the upper edge on their sides and earth below; a giant mushroom's cap shows gills on its underside.
  The face tiles are dealt into the client's block definitions before `ShapeFaceTextures` builds its table, so
  `data/blocks.json`, the server and content validation are untouched. Face tiles taken from the redrawn set are marked
  calm like block tiles, so the calming never mixes the sod's earth and green into one colour.
- **Sandstone ground** (`Scripts/BlockTextureAtlas.GroundTops.cs`): sandstone's tile shows layers lying one above the
  other — right on a wall, wrong on the ground, where a desert read as wooden boards. Its top and bottom wear a cap tile
  of plain sand grain made from the block's own colours, turned by quarters from cell to cell; the layers on its sides
  are softened. A painted sandstone tile stays on all six sides.
- **The geyser vent** (`Scripts/ChunkMesher.Vent.cs`) is drawn as the ground block beside it: the most common natural
  full ground block among its four neighbours, else one row lower, else the block below. Natural ground is every terrain
  block and whatever else a world type has as its surface (crystal and carbon are ores in the data, #4710; such an
  ore counts only where the world put it, not where a player placed it), never a building block (`VentGroundRules` in
  Client.Core, tested over all world types). No grass carpet grows on it. For the server, the steam and collision it stays a
  geyser.
- **The geyser's opening** (`VentForm` in Client.Core, `Scripts/ChunkMesher.VentForm.cs`, #4709). Where air lies over the
  vent, the mesher cuts the square 0.25 … 0.75 out of the ground's top face (four quads around it, the outer edge as before)
  and builds an irregular shaft about half a block wide and three quarters of a block deep into the vent's own cell, with a
  low broken rim of stone around it. Everything lies on the raster of eight cells per block, the rim's free edges are cut like
  a small form's (`ShapeChamfer`). Four drawn outlines in four quarter turns, picked by a hash of the cell, built once and
  kept: 289–351 triangles per vent and four quads of ground instead of one; a chunk without a vent pays nothing.
  - *Stone.* Rim and shaft wear the ground's own tile, under a cover of living plants (`grass`, `alien_grass`, `mycelium`,
    `chime_moss`) dirt, which lies below nearly all of them. The `stone` tile would be the same grey on every world.
  - *Dark.* The shaft is drawn in tint mode 2 with a grey that falls from 0.35 under the rim to 0.08 on the floor, and with a
    falling share of the daylight (0.5 → 0) and the lamp light (0.3 → 0) over the vent. The tint does the most: it multiplies
    the tile before any light on every path of the shader, while traced light does not ask for the vertex's daylight. Below
    0.55 daylight the shader lays neither snow nor wetness, so the floor stays dark in a blizzard.
  - *One form for all presets and the browser*, without a texture, a shader variant or a setting of its own. The collider stays
    the full cube: nobody falls in. The tile `geyser_hole`, the flat picture of before, is no longer drawn; it stays because
    every atlas slot dealt after it would move.
- **The burning cell and the torch** (`Scripts/ChunkMesher.Fire.cs`, `Scripts/LookFlames.cs`, #4519, #4521): the flames
  are flame cards now ([VFX.md](VFX.md) § Flames), and the mesher draws what burns under them — a bed of embers
  (`fire_embers`), a charred crown (`fire_charred_leaves`) or a charred block (`fire_charred`), by the fuel kind the
  server stamped into the cell — and the lit torch as its stick (`torch_stick`). Only in the streamed world chunks and
  only where the flame view draws the flame (`GameLook.FlameLook`); a fire or torch tile a player painted keeps the
  classic look.

**Files.** `Scripts/GameTextures.cs`, `Scripts/BlockTextureAtlas.cs`, `Scripts/BlockTextureAtlas.CalmTiles.cs`,
`Scripts/BlockTextureAtlas.GroundTops.cs`, `src/BlocksBeyondTheStars.Client.Core/Textures/CalmTileRule.cs`,
`Scripts/LookSod.cs`, `Scripts/ShapeFaceTextures.cs`, `Scripts/ChunkMesher.Vent.cs`, `Scripts/ChunkMesher.Fire.cs`,
`Scripts/LookFlames.cs`, `Scripts/GameLook.Flames.cs`, `Shaders/BlockAtlas.shader`, `Shaders/LookSurface.hlsl`.

**Tiers.** Every tier and the browser (it is the tile set).

**Known limits.** `held_darkmetal` and `held_plastic` still show a faint seam. The crystal ore, ice and alien grass are
calmer but less distinctive than before. The mesher still turns the top face of the eight ground kinds in quarter turns,
so a painted arrow on a stone top can point another way. A painted log's end grain is still calmed. A closed crown
(§6) shows leaves as their mean colour, so a painted leaf picture is lost on it.

## 4. Soft block edges, joints, materials (#4604)

**What the player sees.** Every opaque block reads as a solid body: a free edge is rounded and catches the light, a face
toward a neighbour ends in a soft crease. About a third of the creases all but vanish, so a flat floor reads as slabs of
several sizes, not a grid, and on open ground they are only a trace. Natural faces carry a fine grain, the blocks of a
wall differ a little in brightness, and shade gathers where a block meets the ground. Planks, bricks and cut stone lie
tight, metal shines, ice is a clear body under a frosted top, molten lava carries dark plates with glowing cracks, and a
round ceiling lamp has a lens in a steel ring.

**How.** All in the block shader (`Shaders/BlockAtlas.shader`), nothing in the mesh's shape or the data.

- **The form** (`BbtsFormCoord`, `BbtsBlockForm`): the vertex stage tells which edges of a face are free, from the inset
  the mesher's bevel leaves there (`ChunkMesher.BevelAmount`, unchanged); the fragment stage tilts the normal toward a
  free edge within the outer 0.13 of the tile (`GameLook.SoftEdge`) and darkens a crease toward a neighbour
  (`GameLook.Joint`). Each crease's strength comes from a hash of the two cells it lies between, so both faces sharing
  an edge agree. Both bands are never narrower than a pixel and get weaker instead, so far blocks do not shimmer.
- **The light on an edge** (`BbtsEdgeLight` holds it to a share of its face's, so no wire frame appears around pale
  blocks). On a desktop client on Medium and High it has two parts (`_Sc_LookEdge.x`): the sun, a lamp, a crystal or melt
  may draw a line with 2.6 times that share (melt 7 times, the sun on natural ground 6 times unless it is black rock), but only where the edge is turned to
  that light and more so than its face (`BbtsEdgeFacing`); the light of the sky, which comes from everywhere, gets 0.6 of the
  share, by day on grown ground 0.25, so a rim in the shade is a trace. **The border of a sunlit top shines all round its step**, whichever way
  the side below looks: it keeps the top's own sun although it leans outward, and gets the line as a warm lift of the
  ground's colour; the slanted strip on the side away from the sun keeps half of that sun, a little darker than the top.
  By the side alone only the few pieces turned right at the sun lit up, and a step was a row of loose white
  dashes. On black rock (basalt, obsidian, ash) and on built things it is fainter, or it would be a wire frame. The line is whole up
  to 45 m (at 1080 lines), half at 60 m and gone at 90 m (`BbtsEdgeSeen`): beyond 50 m it is thinner than a pixel. In the flight view the
  edges follow their own rule (§24). The slanted cuts of terrain steps (§17) count as edges like a cube's. On the other
  tiers, and with `edgelight=off`, one even light with one limit lies on every edge.
- **Which blocks part by how much** (`BbtsJointShare`): full on natural ground and rock, a fraction on worked and
  painted material, none on ice and crystal.
- **Materials are known by their gloss.** The mesher packs gloss and metal into every vertex
  (`ChunkMesher.BlockMaterialSlow`), and the shader recognises a few of them by a value only they have: ice (`IceGloss`
  0.87), snow (`SnowGloss` 0.24), ceiling lamps (`LampGloss` 0.07), worked material (`WorkedGloss` 0.09), concrete 0.20,
  cut stone and travertine 0.26, the crystal block (gloss 0.95, metal 0.15). A new block must not take one of these
  values by accident. A block may bring its own `gloss` / `metal` in `data/blocks.json`.
- **Metal and gloss** (Medium and High): a glossy face mirrors the sky above, its horizon and the lit ground below
  (`BbtsMirrorWorld` in `Shaders/LookSurface.hlsl`). The seams and rivets on the plates of built metal walls sink into
  the plate, less so right in front of it; a painted hull and a ship's cabin keep theirs.
- **Ice** (`BbtsIceHill`, `BbtsIceSheet`, Medium and High): blocks of ice are clear with frost on their top and edges. The ice of a
  frozen sea is a dark, clear sheet in the slate blue of the far ice, and every point of it is either ice or snow:
  - *Drifts* (`BbtsIceDrift`): white, dull snow on a fifth to a quarter of the sheet, blown out along one wind into long shapes with torn
    ends. Four sizes of noise, each gone before it is finer than a pixel; their slope lights the side toward the sun and lays a thin shade
    on the ice at the other.
  - *Cracks* (`BbtsIceCrack`): the borders of a lattice of cells of some 8 m, up to 18 m from the eye: a line on the surface and the pale
    plane that goes 40 cm down from it, seen through the ice. They are nearly straight, for a lattice bent more than a trace folds over
    itself and draws arcs. High has a second lattice of cells of some 3 m within 8 m.
  - *Mirror*: the sky with its clouds as paler reaches of the same cold blue. A cloud lifts the mirrored sky after its limit of 1, not
    before: the limit holds the blue back first, and under a warm sun the cloud was a yellow-green stain in the ice. The mirror is there
    once: the bonus that makes other ice look wet leaves out a lake. The joints between its blocks tilt less, or the mirror showed a floor
    of planks.
  - `lakeice=off` brings back the sheet before it (`BbtsIceLake`: thin veils of snow, bent cracks, clouds as soft blobs; its slate blue and its
    veils belong to the switch `water`).
- **Frost and snow sparkle** in the sun up to 25 m (`BbtsFrostPoint`, Medium and High): grains of 3.5 mm, never smaller than a pixel, in cells that
  grow with what a pixel covers, so none falls between two pixels at a flat view. Bare ice has a tenth of it. `frostpoints=off` lights
  whole cells of 5.5 cm again (`BbtsFrostGlint`), as the crystal hides of animals still do on purpose.
- **Crystal blocks** (Medium and High) shine from inside: their upright faces are lighter toward the middle, their free
  edges only a step lighter than the face.
- **A plain of crystal** (`gem` and `BbtsCrystalPlain`, Medium and High, on worlds whose whole ground is crystal): the tops drop
  most of the tile and its relief. Each block is clear or frosted as a whole, in areas of several metres; near the eye thin dark
  clefts part the blocks and faint cuts show in the stone, and both run out with the distance (all of them at once were a raster,
  none of them a sheet under clouds). The light from within
  takes a trace of shadow (none under a low sun, or the plain would jump in the moment it sets) and of the corners, and the frost
  sparkles in the sun. As a field of glowing tiles the land was
  one flat, glaring cyan floor. Switch: `neardetail=off`.
- **Lava** (`BbtsLavaFloes`, `BbtsLavaFall`): plates of cold rock drift on the melt, with cracks that open where it is
  hottest; far out the pattern gives way to a slow glow. Low, Potato and the browser draw slow waves of glow
  (`BbtsLavaCrust`).
- **Falling water** (`BbtsWaterFall`): white strands that run down the fall, many times longer than wide. Medium and High draw two
  layers, broad ones at 3 m/s and thin ones at 6 m/s; Low, Potato and the browser one at 4.5 m/s. A layer goes over into its mean as
  its strands get thinner than two pixels, so a far fall neither flickers nor changes its brightness. On every tier a fall
  takes the mean colour of the water tile instead of its picture. Until #4715 the streaks were waves over the
  height, and the tile has level bands of its own: both drew bright lines across the fall. A lamp on the fall whitens its strands
  as well, or they would lie dark in the beam.
- **Ceiling lamps** (`BbtsLampLens`, Medium and High): the lens and its steel ring are drawn at the screen's resolution
  instead of from the 64-texel tile. The lens is cut glass: a clear eye and eight steps with dark grooves and fine ribs,
  which melt into their mean far away; the plate beside the ring catches a little of its light. Aboard a ship the lens takes two
  thirds of that width, because the lamps hang right over the head; the light in the room is the same.
- **Dark rock** (`BbtsRockLift`): black stone and coal are lifted a little where they are darkest, never to one level,
  so a cliff keeps its pattern.
- **Grain** (`BbtsLookGrain`): a fine grain on natural faces, gone between 10 and 28 m. Up close the forms below take its
  place on Medium and High, and behind it each of the grain's octaves ends where a pixel is too wide for it (`BbtsNearGrain`): fading
  by distance alone, it stood as a ring of speckle round the player.
- **Sides** by day: upright faces toward the sun take more light and those turned away less, in the shade too, so form
  shows without a cast shadow.

What a player painted — a tile, a design, a dye — keeps its pattern and its colours: where the tile mask (§3) or the dye
says so, the rules for ice, lava, lamps, metal and dark rock are off; the rounded edges and the creases stay. Closed
crowns (§6) take their painted cubes' tilt instead of the block's form.

**The material up close** (desktop client on Medium and High, `Shaders/NearSurface.hlsl`, `Scripts/GameLook.Near.cs`). All of
it is driven by `_Sc_LookNear`; at 0 — every other tier, and `neardetail=off` — the shader takes the plain way with the plain
numbers.

Low and Potato draw the world with a short version of six shaders (`BBTS_PLAIN_BLOCKS`, set with the preset by
`GameLook.PublishPlainBlocks`): blocks, water and glass, models (`LitColor`), far land, sky (`Atmosphere`) and clouds. In it everything
that starts at Medium is a constant of 0. A uniform of 0 is not
enough: the code behind the branch still claims its registers (47 instead of 37) and part of its sums (a fifth more
instructions outside every branch), and a frame on Low took 1.1 ms longer for a picture that was the same. A new switch
that is 0 on both tiers is declared through `BBTS_FINE_SWITCH` (`Shaders/DesktopSwitch.hlsl`); one that is on for Low on the desktop, or read by
other shaders alone, through `BBTS_DESKTOP_SWITCH` ([WEBCLIENT_FEASIBILITY.md](WEBCLIENT_FEASIBILITY.md) § "Shader size on WebGL 2"). `PlainBlocksShaderStripper` leaves out the combinations nothing draws.

**Work whose result is nothing is behind a real branch** (`UNITY_BRANCH` or `[branch]`), on every tier. For a plain `if` or `? :` the compiler
often works out both sides and picks one, and a texture read outside a branch is always paid. The big ones: the lamp
light, the glow from below and the melt seam run only where block light or a glow reaches the face; the shadow map is not read on a face
turned away from the sun or behind the shadow distance; an octave of the grain ends where it is smaller than a pixel; the headlamps stop at once when none
is lit; the water asks only the cloud cards its mirrored ray can hit and reads the clouds' shadow once. A new part belongs behind the condition
under which it shows, or every pixel of the ground pays for it.

- **Which material.** `NearSurfaceRules.Of` (Client.Core) reads it from the block's definition: granular terrain is sand,
  terrain that needs a drill rock, other terrain earth, an ore block ore. By key: snow, ice, crystal, the grass kinds, trunks and planks;
  salt and scree as sand; sandstone, red rock, sulfur stone and dripstone as layered rock; basalt, bedrock, coral rock and moss
  stone as coarse rock. Obsidian is glass and stays smooth. Fluids, everything that glows, is metal or shows a picture has none; iron, copper and titanium ore have theirs in spite
  of their sheen. The atlas writes it into the tile card (§3), so no vertex carries it. A new terrain block needs no line of code.
- **The forms** (`BbtsNearRelief`): ten pictures of height, each 2 x 2 m and seamless — sand, earth, rock, layered rock, coarse rock,
  snow, ice, crystal, bark, wood. They hold form only, no colour: the hue stays the tile's. The tracked files are
  `client/SurfaceForms/form_<name>.bytes` (512 x 512, one byte a texel, bottom row first; how they are made:
  `tools/ai-assets/surface_forms`), a desktop build carries them as `StreamingAssets/surface_forms`, a browser build does not.
  `SurfaceFormMaps` (Client.Core) turns one into what the shader reads: slope along both axes, height about the mean, roughness as a whole.
  The mips are the mean of the slopes, so a far form levels out by itself and nothing crawls; what the slopes of a mip have lost goes into
  the width of the sun's glint. A form bends the normal, shades its hollows and changes the tone a little, never the hue. How strong
  each material is stands in one table in the shader (`BbtsFormOf`); sand keeps 20 % and snow 25 % on a wall, for the wind lays them on the
  ground. On a plain of crystal half of the form is left.
  Forms run out between 12 and 30 m on High and between 8 and 14 m on Medium. The sheet of a frozen lake keeps 15 %.
- **Loading** (`Scripts/SurfaceForms.cs`): a texture array of 14 MB on the graphics card, there only while the finer light runs, given back
  after a change to Low. It is not packed: Unity packs no array at run time, and the packed formats leave a calm slope a handful of
  steps. Files are read and worked out off the main thread, one layer is handed over a frame. Until the last one is there, and where a file is missing
  or has another length (one warning in the log), the blocks show the painted tile with its old grain.
- **No repeat to be seen** (`BbtsFormFree`): areas of several metres show the picture from another place each; where two meet, the higher stone
  lies on top. The areas come from the sheet of cloud noise the shader has bound anyway. A cliff's layers are moved sideways only, so
  they run through a whole cliff at the same height. Sand and snow ripple in fields: even lines everywhere read as corduroy.
- **The painted tile steps back** where the form stands, or two patterns lie on each other (`BbtsFormStep`, `BbtsFormTile`): its light and dark go
  to the tile's own mean, so a block keeps its brightness and its hue. A texel of another hue stays, and a tile that tells its block by a
  second colour or by black patches (moss stone, coral rock, granite, bedrock) steps back by a third of that only
  (`StepBackCode`). Tainted earth, the sides of the grass kinds, ore and grass do not step back at all: an ore is found by its grains. The parallax (High) goes with
  the tile, because it is taken from the tile's light and dark: two patterns at two depths would slide over each other.
- **Where the pattern lies.** On meshes that rest on the world's grid it follows the place in the world, so it runs on from block
  to block; walls that face along x are shifted, or every other corner would show the same picture mirrored; on wagons, lifts and ships it follows the place in the mesh (`BbtsNearRests`), or it would slide over them.
- **Calm joints on open ground** (`BbtsNearJoint`): whole up to 2.5 m, almost nine tenths from 8 m on, half from 70 m, so the land stays a
  land of blocks and a far plain is not a tiled floor. (An eighth from 8 m on made it a smooth sheet.) Joints within a natural wall keep 85 %,
  about half from 40 m.
  Free edges, terrain steps, planks, cut stone, metal and everything painted are untouched. On flat ground the tone step
  of the variant tiles is taken back between 4 and 10 m, and the printed picture of loose ground and of the tops of
  layered rock fades to about half between 8 and 26 m.
- **Ground patches** (`BbtsGroundPatches`): the soft patches of the far land (§19; noises of 37 m and 11 m) lie on the blocks as well, at half
  their strength around the player and with a trace of warm and cool, growing to the far land's own strength where the streamed
  blocks end. Both files must keep the same two noises, or a ring appears there (`NearSurfaceTests`). The place in the noise follows the
  block alone: a top has the far land's, a wall shifts with its height. Nothing in it may hang on the camera, or the patches slide over
  the land as one walks.
- **Worn metal** (`BbtsMetalWear`): the gloss of a bare metal block varies within the tile — rows of the brush, broad dull patches,
  dull seams, bright rounded edges, on High a few scratches within 2.5 m. The mean gloss stays the block's own, so a wall mirrors as much
  as before and a deck somewhat more. The colour changes by a few percent, on a scratch or a rubbed edge by 10 to 25 %, and only on undyed
  metal. Machine fronts and other tiles with a picture have no wear.
  In a room with a mirror picture (High, §15) lamps are drawn out across the brush by two more reads of that picture.
- **Rock's gloss**: single polished grains flash close to the eye; black rock on a lava world is glassy in patches. Neither these nor worn
  metal go above a gloss of 0.80 (`BbtsNearGloss`), or the sun's glint on them would blink.

Tokens for a comparison: `neardetail` switches all of it off; `surfaceforms`, `calmjoints`, `patches` and `metalwear` switch off one part each.
With `surfaceforms=off` the blocks show the painted tile with its old grain; joints, patches and worn metal stay. All of them can be
switched while the world runs and are parts of the sweep (`-perfSweep`, [CLIENT_TESTING.md](CLIENT_TESTING.md)).

**Block light per corner.** The light of lamps, lava and crystals lies on every corner of a face, not on the face as a
whole, so it runs smoothly over a wall. That holds for cubes, device forms (§12) and terrain forms (§17) on every preset
(`Scripts/ChunkMesher.cs`: `Ao.FaceCornerBlockLight`; `FormCell.AddBlockLight` for the forms). On Medium and High the direction
the light comes from is read at the corners too (`GameLook.SmoothLampLight`, `Ao.AddFaceLightDir`), and slabs, stairs and awnings take
light and direction from the corners of the cell above them (`Scripts/ChunkMesher.LampLight.cs`); with one direction per face the light
of a window stood on the wall as squares. Switch: `brightglows=off`.

**Daylight per corner.** The skylight (`SkylightField`) was one value per face, so the ground under a palm or a loose crown, where open and
covered columns alternate, stood in light and dark squares, most of all at night. On Medium and High each corner of a cube, a device form
or a terrain form takes the mean of the open cells that meet there (`Scripts/ChunkMesher.SkyCorners.cs`, `MeshAo.FaceCornerSky`), by the
rule of the block light. The strip along an edge takes the brighter of its two faces at each corner (`ChamferSky`). Slabs and stairs keep
their one value. Same switch.

**Files.** `Shaders/BlockAtlas.shader`, `Shaders/NearSurface.hlsl`, `Shaders/LookSurface.hlsl`, `Shaders/AtmosphereCommon.hlsl`,
`Scripts/ChunkMesher.cs`, `Scripts/GameLook.Near.cs`, `Scripts/SurfaceForms.cs`, `Scripts/BlockTextureAtlas.Surfaces.cs`,
`src/BlocksBeyondTheStars.Client.Core/NearSurfaceRules.cs`, `src/BlocksBeyondTheStars.Client.Core/SurfaceFormMaps.cs`, `Scripts/Sky.Look.cs` (the globals), `Scripts/GameLook.cs`, `Scripts/GameLook.Style.cs` (what
the slider moves).

**Tiers.** Rounded edges, creases, grain, sides and block light per corner: every tier and the browser. Clear ice,
frost, the crystal's inner light, lava plates, the drawn lens, the mirrored surroundings, the calm of metal walls and the material up
close: Medium and High.

**Known limits.** The rounding is a shading effect: it does not follow a player form's micro boxes (those get real soft
edges, §13). The relief up close is one as well: a block's outline stays straight. Tin, nickel, cobalt, platinum, lead, zinc and
tungsten blocks have no metal value yet, so they show no wear.

## 5. Grass as clumps; plants as bodies; ground cover (#3930, #3931, #4609)

**What the player sees.** Near the camera grass tops grow dense clumps of blades with a fringe at open block edges, in
the world's grass colours. Small plants are small bodies — stems, leaves, blossoms, caps — that sway in the wind; beyond
their range they are the crossed picture again, now with the body's own outline. The meadow swells and thins out, and
small things stand in groups where such things gather: tussocks and stones at the foot of a rock, moss and little
mushrooms at a tree, reeds and shells at a shore, dry tufts and small succulents on sand, dry grass and grey stones through
snow, needles on ice, shards beside a crystal, glowing dots beside a glowing plant, cinder with a glowing seam at lava. On
open ground a group stands every seven blocks or so, tall in its middle and low at its rim, and between the groups the
ground stays calm. None of it can be collected, and all of it is a third of a block tall at most, a little duller than the
real plants. Grass, flowers and plants part for the player and for animals. Grass and its clumps also grow under a plant on
a narrow foot, lower under a plant with leaves near the ground. Strands hang from the underside of tree crowns.

**How.**

- **Grass clumps** (`Scripts/GrassClumps.cs`, `Shaders/GrassClump.shader`, `Shaders/MeadowLight.hlsl`): the mesher
  records each grass top with its open edges; `GrassClumps` draws the clumps instanced per chunk. Grass takes the
  softened sun shadow of the ground beneath it, so a blade does not flip between sun and shade under a swaying crown. The
  High preset's grass carpet is calmed under the clumps and kept out of the SSAO (`GameLook.cs`: the carpet
  leaves the depth prepass and draws right after the SSAO): the SSAO's per-frame noise on the carpet's fine strands made
  it flicker. Most of the flicker is gone; a little remains.
- **Plant bodies** (`Scripts/PlantBodies.cs`, `Scripts/PlantForms.cs`, `PlantForms.More.cs`, `PlantForms.Solid.cs`,
  `Shaders/PlantBody.shader`): the mesher records every plant (`PlantCell`, at the crossed plant, the solid plant, the
  bred plant and the flower pot) and keeps its crossed picture or simple solid form in the chunk as the far stage, with
  a mark in the leaf code. Near the camera `PlantBodies` draws the bodies as instanced copies per chunk. A plant changes
  from its picture to its body as a whole: each cell has its own distance within the last metres of the range
  (`BbtsPlantNearShare` in `AtmosphereCommon.hlsl`), so a field changes neither in a raster of dots nor along one ring
  around the player. Twenty-four build types cover every plant block. A species' form is rolled per world and species from
  the seed (four individuals per species); crops and authored plants have the same form on every world. Colours come
  from the world's species colour, the cell's colour (dyed and bred plants, tree fruit) or the plant's own tile (crops,
  authored plants); the main colour takes its brightness from the leaves of the plant's tile. Hanging plants hang from
  the cell's ceiling, stacked strands join into one strand, water plants sway like in a current, glowing plants glow.
  Solid plants keep their old collision and are scaled like it. Crystals are cut stones: a narrow foot, a wide girdle, a
  crown and a point, lit deep where a facet turns away and bright where one looks into it, with a point of light in the
  foot and the sky mirrored in their facets. A budget on the bodies a frame submits shrinks the range slowly (down to a
  third) in a kelp forest or a dense jungle floor and lets it grow back.
- **Light on grass and plants** (`Shaders/PlantBody.shader`, `Shaders/MeadowLight.hlsl`): the same functions as the
  ground (§1) — sun, shade, night, lamp light —, so no plant outshines the soil it stands on. Plants and blades are
  darker at the foot and lighter toward the tips, and show a sunny and a shaded side by day (blades only near the
  viewer, up to 16 m). The grass carpet lies down where one looks along it instead of down on it (`BBTS_SHELL_STAND` in
  `Shaders/GrassShellCommon.hlsl`): its level layers would show as rows of dashes there.
- **The baked far picture** (`Scripts/PlantBodies.FarPictures.cs`, `Scripts/PlantForms.Far.cs`,
  `src/BlocksBeyondTheStars.Client.Core/PlantFarBake.cs`, `Shaders/PlantFar.hlsl`): once per world each species with a
  body is rasterised from two sides into a cell of a small far atlas (`_Sc_LookPlantFar`, form and brightness only — the
  world colour is applied by the shader as before); the atlas' last cell maps a tile slot to its picture, and the block
  shader samples the far atlas for a crossed picture whose slot has an entry. Baked lazily over the frames after a world
  loads, about a millisecond a frame, on a desktop-class client on Low and up (`GameLook.PlantFarPictures`). This
  includes the school club's authored plants: near the camera they are bodies,
  so their far picture follows the body. Left out on purpose: the solid plants (their far stage is an opaque form in
  the chunk mesh: the one they collide with, or cut stones for the crystals, below) and the water lily (seen from the side a
  pad is a line).
- **Growth forms** (`src/BlocksBeyondTheStars.Shared/World/GrowthForms.cs`, `GrowthColours.cs`, `Scripts/PlantForms.Growth.cs`,
  `Scripts/ChunkMesher.Growth.cs`, `Scripts/GrowthOutline.cs`): the crystal group (0.95 to 1.45 blocks), the ball plant (0.6 to
  1.1) and the thick grass tuft (0.7 to 1.1) are one block each and a whole bundle, up to half a block taller than the cell and
  never wider. The height is one of four steps taken from the cell (`GrowthForms.StepAt`), and the step IS the individual: each
  of the four bodies is built to exactly its height, stands upright in the middle of its cell and is only turned, never scaled,
  leaned or shifted. The crossed picture has the same height, so nothing jumps when they swap and every preset shows the same
  plant. The far picture is baked once per species, from the third step, and drawn at the cell's height (stretched by 0.74 to
  1.13). The tiles, which Potato and the browser show, are exported from the same bodies in pale colours, because the shader
  takes a saturated texel for a blossom (`BbtsBlossomMask`); `GrowthFormsEditModeTests` holds them to the bodies. A stone's crossed
  picture carries the cutout code 2.9 instead of 3 and stands still in the wind. Colours: the tuft wears the grass's hue, the
  crystal group the family of `flora_crystal`, the ball plant the side of the wheel opposite the grass on every world. No
  collider; the selection frame and the cracks are as tall as the bundle. Triangles: 80 to 135, 890 to 944 and 480 to 576.
  Aiming: the part outside the cell belongs to the plant. `AimWalk` (`src/BlocksBeyondTheStars.Client.Core/AimWalk.cs`), the block
  march behind mining, placing and scanning, looks in every free cell on the ray for a form that rises out of the cell below or
  hangs out of the cell above, and returns the plant's own cell; a block that really stands there wins. Tests: `AimWalkTests`.
- **The soft glow of the growth forms** (`src/BlocksBeyondTheStars.Client.Core/GrowthGlow.cs`, `Scripts/ChunkMesher.GrowthGlow.cs`,
  `FloraAccent.hlsl`, `PlantBody.shader`, `BlockAtlas.shader`): in the dark the crystal group, the finger coral's tips and the blossom
  vine's blossoms shine by themselves, on the worlds that have glowing plants (`GlowRules`: none on four in ten, only the crystal and
  weaker on three, all three forms on the rest). The client works the level out from the seed with the generator's own function.
  The mesher writes it as emission below 0.25, a range no other plant uses: body, far picture and tile read the same number.
  Under 0.08 it means that only tips or blossoms shine, at four times the number. By day, and in the shade by day, nothing shows,
  and nothing around the plant gets brighter. Tests: `GrowthGlowTests`, `GrowthGlowEditModeTests`.
- **Growth forms that hang, and the coral** (`Scripts/PlantForms.GrowthHanging.cs`, `Scripts/PlantForms.GrowthCoral.cs`,
  `Scripts/ChunkMesher.Growth.cs`): the **finger coral** (0.5 to 1.1 blocks, round fingers, some forked, with light tips) is built
  and drawn like the three above and stands still like the stone. The **blossom vine** hangs 0.9 to 1.7 blocks from the top of its
  cell; its leaves wear the crown's hue, its blossoms are the block's accent. Within three blocks of one the crown vines, which are
  display only, step back. The **ledge vine** hugs the first wall in the ladder's order (`ChunkMesher.WallVineAt`), by the rule the
  server holds it with (`PropShapes.HoldsLight`), and a strand keeps the wall of the cell above it. Its individual is no height but
  the piece of the curtain: two sets of strand lengths, goes on below or not, begins here or not - 8 meshes, every other column
  mirrored. The strands stand at the same places in all of them, so they join from cell to cell. Its far picture is ONE card flat
  before the wall, seen from the front only; in the lowest cell it is cut into a pointed strip per strand, as long as the body's.
  A hanging plant's tile is painted as it hangs, its root in the top row, and the baked far pictures are turned over to match.
  Triangles: ledge vine 624 to 816, coral 654 to 912, blossom vine 388 to 892.
- **Crystals from afar** (`src/BlocksBeyondTheStars.Client.Core/CrystalFarForms.cs`, `Scripts/ChunkMesher.CrystalFar.cs`):
  `flora_crystal`, `flora_shardbloom` and `flora_emberbloom` collide as a cone, and that cone used to be their far picture on
  High and Medium and the whole plant on every other preset. The chunk mesh draws a few flat cut stones instead, in the
  measures of the near body: three pointed prisms, a fan of shards, a cup of pointed petals, eight turned variants each. Tile,
  tint, glow and light are the cone's, and so is the mark that hides it behind the near body; 66 to 77 vertices against the
  cone's 72. A facet lies on the tile as high as it stands in the cell, whatever way it looks: the shader bends a solid plant
  by that height (`BbtsBlockSway`), and facets that disagree on a shared corner open in the wind. On every preset, in the
  browser too, also for the crystal parts of a bred plant. The cone stays the collider. Switch:
  `LookProbe.BevelOff` (§17). Tests: `CrystalFarFormsTests.cs`.
- **Small growth in groups** (`src/BlocksBeyondTheStars.Client.Core/GroundGrowth/`, `Scripts/ChunkMesher.GroundGrowth.cs`,
  `Scripts/GrassClumps.Growth.cs`, `Scripts/GrassClumps.GrowthField.cs`, `Scripts/GrassClumps.GrowthForms.cs`): the mesher
  looks around every open natural ground cell (12 blocks, up to 4 more at walls and edges) for what a group would lean on —
  a rock wall, a trunk, a shore, a step, a crystal, a glowing plant, lava — and compares a smooth patch field with a
  threshold for that place (`GroundGrowthRules.LevelAt`). On open ground a loose net carries the groups (`Groups`: four
  squares of seven blocks in five hold one, 1.4 to 2.5 blocks in radius): a threshold on a smooth field leaves bare holes
  thirty blocks wide, and in half of all views nothing stood within eight metres. So a cell in five of the open ground carries
  something, about half of those at the foot of a rock, three in four at a cliff or a tree, nine in ten beside a crystal, and
  always as a group with a heart and a rim (net and field close with the round world, like the grove colours). Fifteen kinds (`GrowthKind`), two to five per
  place (`GrowthMixes`): a mix of everything reads as confetti. The leader stands close to what the group leans on, the smaller
  ones around it; the heart is up to twice as tall as the rim.
  **What makes it seen:** things of 10 to 35 cm; tufts instead of stones where the ground is pale; and a tone set off from the
  ground (in `BbtsClumpVert`: a thing in a pale tile is darker than that tile, one in a dark tile lighter), because a tuft on
  sand or snow in the ground's own brightness is not there for the eye. Everything but the meadow's clumps also keeps back the
  same share of a high sun as pale ground does (`BbtsPaleGround`), or the tone would be measured against a ground brighter than
  the one on the screen. A stone wears the tile of the rock wall beside it, on grass the grey stone's, else that of its ground:
  the grey stone's tile lay on snow like coal. On High each thing stands on a dark foot, a soft disc that darkens the
  ground (the shader's last pass, a material of its own); it never reaches over an open edge (`GrowthItem.Foot`).
  **How far:** from afar the tallest thing of each cell in the heart stands for its group (`GrowthItem.Far`, one thing in
  five); the rest is drawn where it is more than a few pixels. The distance is the true one from the eye. From a rise of ten
  metres the nearest open ground in view is 11 to 32 m away, from a cliff 44 m.
  **How it is drawn:** the chunks in reach hand their things to one field (`GrowthField`), which keeps one batch per kind
  and square of the land (40 m wide on High, 24 m on Medium), collects them anew when a chunk changed or the camera walked
  three metres (at most every eight frames) and draws them. The squares lie fixed in the world: with four quarters around the
  camera all boxes met at the eye, and for somebody walking on the ground nothing was ever culled. Worked out on the real
  worlds, a walker on High has 20 to 45 of 40 to 100 draws in view, 0.1 to 0.3 million triangles a pass.
  Colours are the world's: tufts and moss take its grass hue, stones the rock beside them, twigs its wood, shards and dots the
  crystal or the plant they grew beside. A floor of crystal wears its own splinters; the top of a lone pillar stays bare.
  Only a lump of snow is as bright as the ground beside it.
  What must not happen is in the rules and their tests: nothing on the ice of a frozen lake (`IsLakeIce`: one or two blocks
  thick; it looks like water, and stones would float on it), on a built cell, beside a built block, without the open sky
  or on the rim and the floor of a hole a player dug (it would pop up the moment he digs). Built is what the stored edits say,
  not the block: a stone house, a log cabin and a crystal lantern are made of the blocks of a cliff, a tree and a cave
  (`GroundGrowthRules.AsPlaced`; a plant that grew back and water that ran on stay nature). Nothing above `MaxHeight`
  (0.35 m); blades beside a real plant are lower still; no living thing on a world without life or on Mars's red ground
  (#4018). The chunk is meshed again when a block changes, so a group goes with its ground. The growth replaces the two even sprinkles (the T0 tufts of
  `GroundScatter` and the ground cover below) and follows the player's *Ground details* setting.
  A budget on the things a frame submits (`GameLook.GrowthBudget`: 4500 on High, 1200 on Medium) shrinks the range slowly
  in a rocky wood. Switch: `growth=off`, which brings the even cover and the even meadow back exactly as they were.
- **The meadow's swell** (`GroundGrowthRules.Meadow`, `GrassClumps.MeadowAt`): a slow field, about eleven blocks wide,
  leaves one low clump instead of two on the calm tops (a little under half of them) and full ones where it swells. The
  clumps saved there pay for the groups.
- **Giving way** (`Shaders/GroundPush.hlsl`, `Scripts/GroundPush.cs`, `Scripts/CreatureView.GroundPush.cs`): once a frame the
  detail pass publishes up to eight walkers, the player and the animals nearest to the eye within 14 m, each with a radius by
  its size; an animal in the air is none. `BbtsGroundPush` stands beside the wind in the one vertex step that all passes of a
  shader share, so depth and shadow part with the blade. A blade leans away and lies lower; a plant leans as a whole, by
  each part's pivot; stones, cacti, caps and crystals stand, and so do the strands in water and from ceilings: they are
  stacked from one body per cell and would tear at the joints. In a herd a radius runs out toward the first animal that found
  no place in the list, so no tuft snaps when two of them change rank. The walker's height counts: nobody on a ledge above or
  in a jump parts anything. The grass carpet does not take part (its layers are one mesh with a point a metre). Switch: `push=off`.
- **The even ground cover** (`ChunkMesher.ScrubKindOf`, drawn by `GrassClumps` where the growth in groups is off): tufts in
  patches (none between them) on sand, earth, mud, peat, ash and salt; pebbles alone on stone, basalt, granite, sandstone
  and moss stone, and on Mars's red sand and red rock (nothing grows there, #4018). In the ground's own colour.
- **Cover under plants** (`ChunkMesher.cs`, `BlockTraits.CoverUnderOf` in `ChunkMesher.HighDetails.cs`): a ground cell
  counts as open under a plant with a narrow foot. Full cover under a stem flower, a bush, a sapling, an ember bloom; low
  cover under a leaf tuft, a blade tuft, a strand, a pitcher plant; none under cushions, mosses, mushrooms, crystals and
  solid plants. Only the carpet and its clumps grow there, no loose tuft or pebble. Under water, leaves and solid blocks
  nothing changes.
- **Vines under crowns** (`ChunkMesher.cs`, right after a crown cell is recorded): under about one crown cell in six
  with air below, the mesher adds imagined plant cells (the world's hanging kelp form and colour, one to three cells
  long) that `PlantBodies` draws. Never under leaves a player placed. Display only: no block, no collision, nothing in
  the world data.

**Files.** As named above, plus `Scripts/ChunkMesher.cs`, `Scripts/ChunkMesher.HighDetails.cs`, `Scripts/GameLook.cs`,
`Scripts/GameLook.Growth.cs`. Tests: `GroundGrowthRulesTests.cs`, `LivingGroundWiringTests.cs`.

**Tiers.** Grass clumps and ground cover: desktop class, High 24 m, Medium 12 m; on Low, Potato and in the browser the
mesher does not even record their cells (`RecordGrassClumps`), and the ground keeps the flat tile. The growth in groups:
where the clumps run, High 60 m for the leaders of a group, 26 m for the rest and 32 m for the dark foot; Medium 24 m and 13 m
with about a third of the things and no foot.
Giving way: where grass, flowers or plant bodies are drawn, so High and Medium; the browser does not compile it. Plant bodies and vines: desktop class, High 32 m, Medium 16 m, then the baked far picture; on Low,
Potato and in the browser no plant cells are recorded (`RecordPlantCells`) and no picture is hidden near the eye. The far
picture is baked on a desktop client on Low too, so Low shows it at every distance; Potato and the browser bake nothing
and keep the crossed tile picture. Cover under plants: where the clumps and carpet run.

**Known limits.** Thin blades (reeds, grass tufts, salt grass) lose a few pixels of width in the far picture. Pots,
hanging plants, stacked strands, the water lily's height and the solid plants' collision were never confirmed in play.
In ships and stations plants are still the old pictures and forms. The vines have no far stage. Pebbles were removed
once before (#3120, "they read as boxes"); these are round. The small growth casts no shadow of its own (the grass clumps'
passes have none); the dark foot (High only) and the SSAO set it on the ground. Its cost is estimated from its
triangles, not measured. Other players and townspeople do not part the grass yet.

## 6. Tree crowns (#3932)

**What the player sees.** Near the camera a crown is a cluster of small cubes with real gaps between them that rock in
the wind, with the leaf picture running across the cubes; very close to the eye the cubes shrink away so they do not
fill the view. Farther out the crown is a closed block with a painted cube pattern, and dense forests get a closed
canopy. On Medium small cubes stick out of that block's faces up to 40 m away, so its outline is one of leaves. Conifers are cones
of sloping boughs under a spire, the giant ones too; palms carry long feathered fronds and a rosette over the
trunk. Their far stage keeps that outline.

**How.**

- **Staged clusters** (`Scripts/CrownClusters.cs`, `Shaders/BlockAtlas.shader` instanced variant): the mesher records
  every crown cell and meshes the closed far picture; `CrownClusters` draws the clusters near the camera instanced, with
  their own shadows over the nearer part of the range (beyond it the closed far cube casts). At the range's end the
  clusters dither in over the last 3 m (`GameLook.CrownFade`) in front of the whole far cube, and the cube dithers out
  one such band further in (`BbtsCrownCoreGone`, `BbtsCrownCoreDepth`), so no crown is see-through on the way. A budget
  on the clusters a frame submits shrinks the range slowly (down to a third). The leaf picture on the cubes is a share
  of the leaf tile, running across all cubes of a cell and on into the next cell in world axes; it fades to one colour
  per cube between 10 and 20 m, where a leaf would be smaller than a pixel.
- **A crown is one body** (`BbtsCrownBody`, `BbtsCrownCalm` in `BlockAtlas.shader`, `_Sc_LookEdge.w`; desktop on Medium
  and High): near clusters and far cubes take the same shading, so the cross-fade does not show. Tops are the lightest, undersides
  the darkest, and two slow maps part the boughs (about five metres) and the trees. The small cubes' own tones, which made
  one noisy mass of a forest, fade from 14 m on to a third at 55 m. The darkest leaves (the giant trees') give back more
  light. At night the tops take a cool sheen from the night's fill; against the sun a little light comes through, where the
  sun reaches the crown: the shader asks its shadow map five metres on, for the leaf's own far side is always in shadow.
- **Crown forms** (`Scripts/ChunkMesher.CrownForms.cs`, `BlockShapeGeometry.CrownForm`): for each needle and frond cell
  the mesher looks for the tree's axis (the nearest trunk block within three cells, level or up to two below). A needle
  cell becomes a bough that slopes outward in three flat steps, its length cut to a cone under the tree's top; a bare
  trunk block at the top of a generated conifer gets a spire (display only, one cell above the trunk). A frond cell
  becomes a long frond pointing away from the trunk, level while the frond continues in the next cell and drooping at its
  end; over the trunk sits a rosette of six short fronds. Without a trunk nearby the cell stays a cluster. Broadleaf
  and blossom crowns are unchanged, and so are the giant trees but the conifer.
- **Giant conifers** (#4729, `Scripts/ChunkMesher.CrownGiants.cs`; Medium and High on a desktop): all giants share one leaf block, so
  the mesher tells the conifer by its build (`src/BlocksBeyondTheStars.Client.Core/GiantTrunkFinder.cs`). It looks for a square of at least
  3 × 3 giant logs within 13 cells and follows it up and down. A conifer has two leaf cells on the axis above the trunk with nothing beside the lower one, or a layer of leaves closed around the trunk with two
  open ones below it. The hollow crowns of the broadleaf and the jungle giant have neither. The outermost leaf cell of
  each layer is then a bough, the longest on every full layer (each third one), the upper cell on the axis is the spire, and boughs in air cells close
  the bare end of the trunk (display only, and none where a leaf was cut away). A crown has about 900 boughs, so their far forms are lighter than the small conifer's: the
  side toward the trunk is left out, and those between two full layers are ridges of three quads (`CrownFarForms.RootHidden`, `Light`). A leaf cell a player placed stays a leaf cube, and a pillar of logs a player built is no tree.
  Every chunk of a crown decides on its own and must get the same answer as its neighbours, or a face between two of them is missing. So
  the rule holds while a player digs: a layer of the trunk needs its four corners and half of its logs, the widest layer of the trunk counts, and the trunk
  goes on over up to four layers without a log. A tunnel or a shaft leaves the crown as it is; a crown whose trunk is gone turns back into cubes.
  Before and after each change in or beside a giant tree the client reads the trunks close by, and only when the crown itself reads differently all its
  chunks are meshed again, in the same step as the edited one (`GiantCrownEdits`, `GameBootstrap.GiantTreeEdge.cs`). The same comparison runs when a chunk
  streams in, so the other giants cost no second mesh.
  `LookProbe.GiantBoughsOff` (`giantboughs=off`) shows the old crown.
- **Tufts of the middle distance** (#4729, `Scripts/CrownTufts.cs`, `Scripts/GameLook.CrownMid.cs`; Medium on a desktop only): the mesher
  records which faces of a leaf cell look into air, and each of them wears a tuft: three small cubes that stick 13 to 25 cm out of it, an
  instance of a shared mesh of 30 triangles. The painted cube behind stays, so nothing can open. A tuft has no fade: it grows out of its
  face shortly before the cluster in front of it thins out, and sinks back over the last 8 m before 40 m
  (`BbtsCrownPartScale`, the same in the forward and the depth passes). It casts no shadow, the cube does, so only chunks in the view are drawn.
  Boughs, fronds and crown bodies have none. A budget of 5,000 tufts a frame shortens the outer range by the rule of the clusters (`GraphicsTierRules.TuftBudget`).
  A chunk's tufts are made in steps of 256 faces or one buffer, and after 1 ms the rest waits for the next frame; until it is done the chunk shows the
  tufts it had. A chunk has up to about 900 of them, a third of a millisecond. In the trial one build held a frame for 6.4 ms; repeated in
  the editor, such stalls came from the garbage of growing lists and from making buffers. So the lists get their size at once and up to 16 batches with their buffers are used again (they go back with the preset and with the world). `LookProbe.CrownMidOff` (`crownmid=off`).
- **Far forms** (`Scripts/ChunkMesher.CrownFar.cs`, `src/BlocksBeyondTheStars.Client.Core/CrownFarForms.cs`): beyond the
  near range the chunk draws, instead of the block shell, a simple form inside the near form's outline: a needle bough as
  one closed wedge with the same slope, the spire as a frustum, fronds as two-sided cards, the palm heart as six spokes.
  Drawn through the existing far path, so the cross-fade to the near clusters is the same.
- **Crown bodies** (#4724; `src/BlocksBeyondTheStars.Client.Core/CrownBodies.cs`, `Scripts/ChunkMesher.CrownBodies.cs`): the
  giant flower's petals and leaves, the giant mushroom's cap and the Fifi blossom are solid blocks, not `TreeFoliage` keys
  (that list also decides collision, light, fire, doors and creatures), but they are drawn like crowns: clusters near the
  eye, the painted cube beyond, in the tile's own colours. Each small cube, near and painted, takes the tile's colour at its
  own place (one of 8 × 8 fields, the mip three finer than the mean), so the cap keeps its dots; from 60 to 130 m that
  settles to the mean. The boxes are in `CrownBodyBoxes`: small cubes on a lattice that never overlap, because two colours in
  one plane would flicker. Petals and blossoms are loose cubes and sway; the cap and the giant leaf stand still, have a closed
  75 cm cube in the middle and at least one small cube in every upright row around it, so nobody looks straight down through
  the block they stand on; the cap also has a closed plate over its gills. The gills are one plain face at every distance. The
  cubes do not shrink at the eye: nobody walks through these blocks. A glowing body (the Fifi blossom) gives its light from its
  plain colour, untouched by `BbtsCrownBody` and the painted cubes' tones, and its cubes keep the tile's picture of many small
  blossoms out to 30 m, fading to one colour each at 70 m. A cell a player placed or changed stays the smooth
  cube, except the Fifi blossom, so that a planted Fifi plant looks like a wild one; the natural cells beside a mined one stay
  crowns and close the side that opened.
- **Faces beside a crown body**: where clusters are recorded, a body no longer hides what is behind it, so stem, ground and
  slope draw the face toward it (`MeshBuild.ShapedNeighbourOpens`), and the body draws its painted cube toward them too,
  because their edges are cut there. The two faces look in opposite directions, so only one is ever seen. Body beside body
  draws nothing while both sway or both stand still; a petal beside a giant leaf opens a slit in the wind, so there both draw.
  None of these adds a collider face (`FormOnlyOpens`, `DrawnOnly`); sunlight and lamp light treat the cell as the
  solid block it is, and the cluster takes the light of the brightest cell around it.

**Files.** As above, plus `Scripts/ChunkMesher.cs`, `Scripts/Sky.Look.cs` (`_Sc_LookLeaf`), `Scripts/GameLook.cs`,
`Scripts/BlockShapeGeometry.CrownBodies.cs`, `Scripts/BlockShapeGeometry.CrownTufts.cs`. Tests: `CrownBodiesTests.cs`,
`ChunkMesherCrownBodiesEditModeTests.cs`, `CrownFarFormsTests.cs`, `GiantTrunkFinderTests.cs`, `ChunkMesherCrownGiantsEditModeTests.cs`.

**Tiers.** Clusters, crown forms and the leaf picture: desktop class, High 48 m, Medium 18 m (24 m until #4885); on Low, Potato and in the
browser the mesher records no crown cells (`RecordCrownCells`) and every crown is the closed block. Needle and palm
crowns beyond the clusters (`CrownFarFormsTier`): on High and Medium every cell draws its far form; on Low only the
crown's outer cells do, plus the spire (the cells inside are covered by them); on Potato they are the plain leaf-block
shell, no spire. The browser follows its preset. Crown bodies: clusters like the others on High and Medium; on Low, Potato and
in the browser the painted cube at every distance, standing still, with no face more than before (their neighbours keep
hiding what they hid). Counted from the generator on fungal worlds, every chunk in reach and none culled: at most about
11,400 clusters on High and, at the 24 m it had then, 4,900 on Medium, leaves included, against a budget of 20,000 (`GameLook.CrownBudget`).

**What the tufts cost** (#4729, reference laptop, 1600 × 900, a dense wood with giants): on Medium 0.59 ms of the graphics card with
7,945 tufts in view (24 to 48 m, budget 8,000), of 10.9 ms for the whole picture. High had them in a trial from 48 to 72 m: 1.54 ms with 15,876 tufts, of 28 ms for the whole
picture, for crowns that fill a few per cent of it. So High has none.
The giant conifer's form was counted, not measured: a whole tree of middle size has 13,236 triangles in the chunk meshes instead of 7,256 (the smallest
7,600 instead of 4,144, the largest 20,868 instead of 11,794), and 6 % fewer as clusters.

**Known limits.** On ships and stations, dropped and in the hand, a crown body is the smooth cube. The leaf faces inside a hollow giant
crown wear tufts too and count into the budget, though nobody outside sees them. A closed crown lets no sun flecks through. In dense forests a cell may take the neighbouring tree's
trunk as its axis. Far forms reach up to 0.4 of a block over a chunk border; the chunk visibility check was not reviewed
for that. A far conifer costs about 2.6 times the triangles of its block shell on Medium and High (computed, not
measured); Low draws only the outer cells, Potato the shell. A measurement taken while the crowns were built put dense
forest worlds at about a third more frame time.

## 7. Creatures (#3933, #4609)

**What the player sees.** Furry animals have felt, bristles, shag or strands; feathered ones have wings of real
feathers, a tail fan and a crest. Every box of every animal has rounded edges. Every rolled land animal has a build of its own (runner, grazer, hopper,
lumberer, waddler, crawler, climber), a snout or a beak, ears, and feet that go with it (paws with toes, hooves, bird's
feet, webs); how it is built is in [CREATURE_RIG.md](CREATURE_RIG.md), section "The standard body". On Medium and High (desktop) a snout
has a fine mouth line with raised corners (`CreatureMouth`), and a bristly animal's bare skin (snout, belly, inside of the ears) wears the
short fur instead of the bristle tile, which without blades over it reads as scales (`faces=off`). On every tier a sleeper faces its own way,
the same on every client (`CreatureStartHeading`), and its "z z z" floats just over the body as it lies (`sleepers=off`). Hides are calmer. In the sun an animal has a bright and a shaded side like the ground it stands on; its
back is light, its belly and lower legs are darker, and a soft shade lies where a leg meets the belly. Fur lies in tufts, dark and
rich between the hairs. Scales, plates and folds catch the sun, slime is wet, chitin polished, leather dull, crystal glitters.
Eyes are clear in every light, with a point of light on the side it comes from. An animal in the shade keeps the colour of its
coat. A medusa is a clear, pulsing bell over
a glowing core with solid arms. The smallest creatures — butterflies, beetles, fish, snails — are small bodies with
beating wings and wagging tails that point where they move; the ones that are lights (fireflies, glow-worms, wisps,
spore floaters, ember mites, glowing plankton) stay glowing sprites.

**How.**

- **Fur and feathers** (`Scripts/CoatForms.cs`, `Scripts/CoatForms.Feathers.cs`, `Scripts/CreatureBuilder.Coat3d.cs`,
  `Scripts/CoatMotion.cs`, `Shaders/CreatureCoat.shader`): the standard build, the dog, the cat and the monkey (on these three only the big parts, see CREATURE_RIG.md). Fur where a part's hide is a fur kind
  (`fur`, `velvet`, `down`, `bristles`, `shaggy`, `wool`), feathers on wings with a feather hide. `CreatureBuilder` hangs a
  coat mesh under each box and the feathers at shoulder and wrist; `CoatMotion` switches the short felt off beyond its
  range and feeds each mesh the blades' lean from the part's motion and the wing's fold. The shader takes the colour from
  the part's hide under the root, lights like `LitColor`, lets the tips shine through against the sun, and draws after
  the opaques without a depth pass, so the SSAO does not flicker on it. No shadow. A felt budget per frame shrinks the
  felt's range when many furry animals stand close.
- **The lie of the coat** (`Scripts/CoatForms.Tufts.cs`): the hairs of a tuft of about four by four share direction, length and
  tone, lean toward its middle and get shorter and darker at its rim; the light goes over the tuft, not over each hair. Hair is
  shorter at the edge of a part, strands gather into locks, a bird's tabs lie in rows. As many blades as before. An animal made
  from a drawing keeps the old lie (`StylesFor(…, drawn)`).
- **Fur with depth** (`BbtsFurDepth`, `BbtsSkinUnderFur` in `Shaders/CreatureLight.hlsl`): the roots and the skin under them are
  darker and more saturated than the coat, the tips lighter. The two balance each other: seen from a few steps away the fur is as
  bright as the bare coat (within a tenth, calculated), so an animal is seen in the dark as well as ever and does not change where the
  felt ends. **Whoever changes one of the three numbers has to change the others with it.** Pale fur has half the contrast, or its tips
  would burn out. No hue is added, so grey fur stays grey. The height on a hair comes with the mesh (bend weight times `w` of the coat
  coordinate), not from its brightness. The skin is only darker where felt really stands: `CreaturePartMarks.cs` gives the coat of a
  furred part a twin with `_Furred` 1, which a belly, a snout or toes in the same mesh do not wear, and `BbtsFeltOn` leaves out what
  sticks out of the part's box. The glow pattern takes none of this shade. An animal made from a drawing has the fur it had.
- **Rounded boxes** (`Scripts/RoundedCube.cs`, used by `CreatureBuilder.TileCube` for all creature builds): the radius
  is a share of the box's thinnest side (`GameLook.Round`, 0.12), with the cube's texture coordinates; touching boxes
  show a joint. A part may also narrow towards one end (`PartTaper`) or be a flat plate cut to an outline of four to
  eight corners (`PartOutline`, `PlateForm`); both keep the edge share of the boxes and are sharp-edged on Low, Potato
  and in the browser. The calls are in `CreatureBuilder.Forms.cs`. The toes are part of the sole's mesh, so a foot
  costs one renderer.
- **The far stage of rounded boxes** (`Scripts/RoundLod.cs`): every rounded part of an avatar, a tool or an animal is
  registered with its plain twin (`RoundLod.Assign`); a pass over a few hundred parts a frame swaps by distance — a part
  turns plain where its rounding is under half a pixel (on Low, Potato and the browser a whole pixel), measured to the
  nearest enabled camera.
- **Light on an animal** (`Shaders/LitColor.shader` with `_Beast` 1 and `Shaders/CreatureCoat.shader` for the fur; what both share is
  in `Shaders/CreatureLight.hlsl`, switched by `_Sc_BeastLook` from `Scripts/CreatureShade.cs`): by day a coat takes about three
  times the sun it took (`SunMore`), as far as the sky is open over it (`BbtsBeastOpen`: the light of its place, else the shadow map;
  beyond the reach of the shadows nothing tells, and it takes only Potato's small share). In the shade, at night, in caves and stations
  nothing changes. A pale coat gives up to a third of the sun back, or white fur would lose its form. The bright rim lies only on the side
  of the light and takes the coat's own hue, so no grey sheen lies on the fur. `CoatShade` gives back what a shade of the opposite
  hue swallows of a coat — a fox in a blue shade stays a fox; `CreatureShade.cs` publishes the plain light it measures against.
- **One body** (`src/BlocksBeyondTheStars.Client.Core/Creatures/CreatureBodyShade.cs`, `Scripts/CreaturePartMarks.cs`): the finished
  body is measured once in its rest pose. Each part learns how high it sits between the feet and the back, and which of its faces go
  into a neighbour more than twice as broad (a leg into the belly, a neck into the head); there it gets a soft shade. Links of one
  chain get none, or every joint would show as a ring. A lying plate has no height to measure by: an eyelid (open, it is folded to
  nothing) takes the shade of its head, a spread wing one shade. The shade at a joint and the darker feet go with the day; at night and
  in a cave the light from all around stays whole. The values are packed into the 32 bits every mesh renderer hands its shader
  (`SetShaderUserValue`, `unity_RendererUserValue`), so the parts keep their shared materials and stay in one batch. 0 = unknown =
  the part is shaded by its own height as before; a body `MarkParts` is not called for looks like that.
- **The surface of a hide** (`src/BlocksBeyondTheStars.Client.Core/Creatures/CreatureHideSurface.cs`, `Scripts/CreatureHideSkins.cs`,
  `HideGrain` in `LitColor`): the hide tile's brightness is read as a height. From it comes one 64² map with the slopes (rg) and the
  height (b), laid over the part in metres along its own axes, one repeat every 1 to 1.8 m and a little larger on a big species. The
  sun lights the slopes, the gaps are a little darker in any light, and the coat's own tile goes nearly flat, so nothing is drawn
  twice. Per hide the table holds relief, shade, gloss, metal, wetness, glitter and size. Mip maps level the slopes with the distance
  and the shine widens with them, so nothing flickers. Fur and feathers have no entry; an animal made from a drawing
  (`AnimalOutlines.KeepsItsDrawing`) and a hide a player painted keep the plain tile and its old gloss (`GlossOfHide`). Horn, teeth
  and claws share one gloss. The values reach `LitColor` as `_HideMap`, `_Hide` and `_Wet`, the gloss through `Scripts/ModelGloss.cs`
  (§8).
- **The sun through thin parts** (`BbtsShineThrough`): ears, fins, crests, wing skins (by name and by being flat,
  `CreaturePartMarks.IsThin`) and feathers glow in a warm tone of their coat when the sun stands behind them.
- **Eyes** (`CreatureEyes.DrawFine`, `BbtsEye`): the eye looks drawn at 128² with mip maps and without a painted highlight. The
  shader (`_Eye`) lights them without the hue of the shade, never darker than a third, and sets the point of light by the sun, the
  nearest lamp or the sky; it is never smaller than a pixel.
- **The medusa** (`Scripts/CreatureBuilder.Medusa.cs`, the `_Jelly` branch of `Shaders/Cloud.shader`): a see-through
  bell with a wavy rim over an opaque, softly shining nucleus, so the animal reads as solid in front of the sky.
- **Contact patch** (`Scripts/BlobShadow.cs`, `src/BlocksBeyondTheStars.Client.Core/Feel/ContactShadowFade.cs`): on
  desktop from Medium up a soft patch stays under the feet by day as well, beside the sun's own shadow
  (`GroundDayStrength`).
- **The smallest creatures** (`Scripts/CritterBodies.cs`, `Shaders/CritterBody.shader`, `Scripts/MicroFaunaView.cs`): 49
  of the 55 micro-fauna kinds as bodies of boxes and plates without a tile, in three colour slots from the kind's tone;
  24 build types — eleven of the land and air (moth, buzzer, dragonfly, beetle, ant, spider, crawler, snail, fish,
  hopper, balloon), five more of the land (fluff seed, scorpion, lizard, frog, cap walker, #4148) and eight of the water
  (jelly, seahorse, shrimp, eel, puffer, ray, crab, star, #4149). The six lights stay sprites. Wings and tails move in
  the shader from the time and a value per animal, one material for all. The shader is in the always-included list
  (`Editor/BuildScript.cs`). Which kinds live where: [MICRO_FAUNA.md](MICRO_FAUNA.md).
- **The smallest creatures up close** (`Scripts/CritterFineBodies*.cs`, `CritterFineForm.cs`, `CritterFineBody.cs`, `CritterGlows.cs`,
  `Shaders/CritterFine.shader`; rules in `src/BlocksBeyondTheStars.Client.Core/MicroFauna/CritterLook.cs` and `CritterGait.cs`): on
  desktop Medium and High all kinds are modelled, without a texture and without a colour of their own. Butterflies wear three
  wing designs per world, legs step by the ground covered, fliers lean into their curves, and the six lights are small things with a
  lamp in their own rhythm and a soft ball of light. How it is built: [MICRO_FAUNA.md](MICRO_FAUNA.md), "The fine forms".

**Tiers.** Fur, feathers, toes and rounded creature boxes: desktop class on Medium and High (Medium: half the felt range
and density). Low, Potato and the browser keep the plain boxes. The relief and the shine of hides, the sun through thin parts, the
medusa's halo and inner strands, the contact patch by day and the modelled small creatures: desktop class on Medium and High. Calmer hides, the shade of the
whole body, the stronger sun (less of it on Low, in the browser and above all on Potato, which has no shadow map to tell whether an
animal stands under a tree), the eyes, the kept coat colour and the plain critter bodies: every tier and the browser. Switch for all of
it, with the bodies: `animals=off` (`LookProbe.AnimalsOff`); for the modelled small creatures alone `critters=off`
(`CritterFineBodies.Off`), which shows on the critters that appear after it. The far stage's swap distance is the whole-pixel one on Low
and in the browser; on Potato figures and tools are plain boxes anyway (§8).

**Known limits.** Coat meshes are built per species and never freed (long sessions over many worlds collect memory);
after a preset change, animals already built keep their old felt density and hides. The shade where two parts meet is as wide as the
rest pose says; it does not move when a leg swings far out. The relief starts anew on every box, and at 45 degrees it changes from
one side's drawing to the next. Triangle counts per animal were counted in an
offline preview, not measured in play. The critters are lit and go dark at night like the ground (the old sprites were
unlit); where figures have the light of their place (§25) that goes for caves as well, on the other tiers they are lit by the
sun term there.

## 8. The avatar and held tools (#3934, #4608)

**What the player sees.** The player figure and the NPCs have narrow flat bevels, every held tool has rounded edges. Barrels, shafts, antennas,
handles and rods have flattened (chamfered) long edges, flanges, lens rings and caps too; a drill's bit is a cone. The
NPCs' hoe and hammer handles are flattened like every other handle. Tools and armour show their materials: polished
steel, painted plates, glass, wood and rubber each shine in their own way, and energy cells and screens glow.

**How.**

- **Avatar** (`Scripts/PlayerAvatar.Round.cs`, hooks in `PlayerAvatar.cs`, `PlayerAvatar.PaintMesh.cs`, `HeldItem.cs`
  for the first-person arm): boxes with flat bevels (`BevelBuild`, `GameLook.AvatarRound`, 0.06 of the thinnest side); a painted
  part gets at most one texel of its paint tile, so the paint stays where it was painted, and the head under a painted face
  likewise; very thin parts stay sharp. Joints, neck and clothes are in [AVATAR_RIG.md](AVATAR_RIG.md) §4.
- **Tools** (`src/BlocksBeyondTheStars.Client.Core/HeldPartForms.cs` — the rule, `HeldFormMeshes.cs` — the meshes,
  `HeldItemShapes.cs`, `HeldWorkTools.cs` — the NPCs' tools; client `HeldTextures.ToolPartMesh` / `FormMesh`,
  `HeldItem.PartCube`): a part with an exactly square cross-section becomes a chamfered bar when it is long against its
  thickness, a chamfered plate when it is thin against its width; the frontmost bar along the axis of a drill becomes a
  cone; wide housings and screens stay rounded boxes. A part may name its form in the data — `"f"` on a `heldModel` part
  (`HeldModelPart.F`): `box`, `soft`, `chamfer`, `taper`, `cone`, `wedge` or `helix`, with a direction where it has one
  ([HELD_ITEMS.md](HELD_ITEMS.md) "Part forms") — which overrides the rule. A player's own tool look keeps its boxes
  (`ToolLook.ToParts` writes `box`); the wire format is unchanged.
- **Shine** (`Scripts/ModelGloss.cs`, `Shaders/LitColor.shader`): each material has a gloss and a metal value
  (`ModelGloss.Of`; the armour's and the props' are named constants there). Outdoors a glossy part mirrors the world's
  sky and ground (`BbtsMirrorWorld`); in the hand, indoors and in previews it mirrors a studio that hangs on the camera
  (`Studio`), so a tool shines the same whichever way the player looks. The global `_Sc_ModelGloss` switches all of it,
  so a change of the preset applies at once.
- **Colours of a held part** (`HeldTextures.MaterialFor`): the part's own colour times its material tile, with a floor
  under the light so a tool never sinks to a black shape; a glowing part shines by itself on top (`_Glow`).
- **One mesh per material** (`Scripts/HeldItemMerge.cs`): the parts of a held model that share a material and move
  together are drawn as one mesh; a drill's bit stays separate, because it turns. The merged meshes are shared between
  players and kept for the next quick-bar switch. Every device draws every part of a drill (#4914): merged, the whole
  model is a handful of draw calls and under ten thousand vertices, and the short drill of three boxes that Low, Potato,
  the browser and phones showed before saved next to nothing.
- **The hand that holds it** (`Scripts/Viewmodel.Stance.cs`): the first-person arm wears the suit's colour, and a drill
  sits a little higher in the hand (`DrillLift`). A suit is painted 64 dots wide, and on the sleeve in front of the eye one dot
  is a fifth of a hand: from Medium up on a desktop `HandCloth` (`Client.Core`) weaves the painting into cloth for the held hand
  alone. Flecks of up to four dots in nearly the hue around them sink back, edges of real patterns stay and get soft, and a
  faint twill lies over it (about 0.5 MB a suit; `hand=off` keeps the painting).

**Tiers.** High, Medium and Low (desktop and browser): bevelled avatar parts, tool parts in their forms; the
far stage (§7) turns parts plain with distance. Full drills: everywhere. Shine: desktop class on Medium and High. Potato: plain
boxes for the avatar and every tool part — no rounding and none of the forms (`GameLook.PlainFigures`). This is fixed for
the run from the preset at start-up, so a figure never mixes round and plain parts; a change to or from Potato shows at the
next start.

**Known limits.** A bevelled avatar has up to four times the vertices of a plain one (no measurement in play). Parts whose size
changes after building (jump boots) keep their mesh. A figure in a preview with a hand-triggered camera (poster or clip
capture) may show plain parts. Held blocks, miniatures and icons are untouched.

## 9. Debris and the regrow marker (#3935)

**What the player sees.** A broken block splits into pieces that show its own texture; drill chips show a small cut of it.
Plants, crystals, torches, lanterns, ladders and flower pots break into much smaller pieces that start close to them,
leaves into medium ones; a full block keeps the old size. Pieces of a glowing block glow. Where a harvested plant regrows,
a small version of that very plant stands and grows, instead of two green quads.

**How.**

- **Debris** (`Scripts/FxKit.Debris.cs`, `Scripts/ChunkMesher.Debris.cs`, `Shaders/FxDebris.shader`): each particle
  carries two vectors through `SetCustomParticleData` — its tile rectangle in the atlas and its tint (world tint mode,
  glow) — and the two debris systems pass them as vertex streams to `FxDebris.shader`, which reads the block atlas as the
  global `_Sc_FxAtlas`. Still one particle system and one draw per debris kind. Size and start offset per block kind come
  from `ChunkMesher.DebrisFit`; a smaller piece shows a smaller cut so the texel size stays about the block's. Where plants
  are bodies, their pieces take the body's colours (`PlantBodies.TryBodyColours`) instead of the old crossed picture.
  In space: mined cells and chips show the cell's tile, breaking asteroids one of their cells' tiles, hull hits and
  destroyed ships `metal_panel`, robot bolts `scrap_metal`. Callers: `MiningFx.cs`, `SpaceView.Structures.cs`, `SpaceFx.cs`,
  `SpaceView.Combat.cs`, `FxDefeat.cs`.
- **The regrow marker** (`Scripts/FloraGrowthFx.cs`): the plant that regrows there, small, growing from about a sixth to
  most of its size, then the real plant takes over. Where plants are bodies it is the species' body
  (`PlantBodies.CreateStandIn`, same mesh, turn and individual as the cell's plant); elsewhere the species' crossed picture
  on the chunk material, or a slim column with the species' tile for solid forms. Hanging plants grow down. The marker
  follows the server's cue `FloraRegrowStarted`, which goes out only for a plant that still has its ground when it is
  picked (#4403 — one without ground is simply gone), rides the world-stream channel with the block changes (#4404, so
  the client's rule "a marker whose ground turns to air goes" sees them in the order they happened) and, like every cell
  of an area burst, names its cell by the wrapped X (#4405).

**Tiers.** Every tier and the browser; body colours and body markers where plant bodies run (§5).

**Known limits.** Gotcha for anyone touching it: the particle system's *Custom Data* module must stay off — switched on
it scales the values written by script, and the cuts land in the wrong place; every new debris particle gets both
vectors written, even a plain one, or a dead particle's tile can linger in the slot. Not reproduced on debris: dyed cells,
painted hulls, the biome looks, ground variants. The regrow marker does not copy the per-plant size, lean and offset the
mesher rolls (a small jump at the end) and is invisible beyond the bodies' range on High and Medium.

## 10. Clouds (#3935, #4599)

**What the player sees.** Cumulus and layer clouds are heaps of round billows on a flat underside: solid in the middle,
with a crisp, soft outline. Every billow is lit for itself — the star's light on the sunny side, the sky's colour in its
shade, a bright rim at thin edges toward the sun — over one even, shaded base; a bank behind another one is paler than it.
By day they are white against a blue sky, in the evening gold and rose. At night the moon lights them from the other side. High cirrus
shows as fibres of ice. Clouds toward the horizon take the colour of the air. Fair weather brings bright clouds, bad
weather dark ones, and a cloud grows out of its middle instead of fading in.

**How.**

- **The shapes** (`Scripts/Clouds.Heap.cs`): twelve silhouettes are painted once at start — six cumulus, three banks,
  three wisps. The first nine are heaps of balls (`HeapShape`, `HeapField`), the wisps bundles of fibres (`WispPixels`).
  The texture carries the surface direction in red and green, how far the surface stands out in blue and the distance to
  the outline in alpha. 256 pixels tall on desktop, 128 elsewhere.
- **The light** (`BillowCloud` in `Shaders/Cloud.shader`): a card is lit from that direction; on Medium and High a short
  march over the heap (`HeapSun`) lets one billow shade the next, and noise frays the outline.
- **The colours** (`Clouds.BillowColours`): the planet's cloud colour in the light of the hour, mixed between a fair and
  a stormy paint by `WeatherLook.Fair` (Client.Core). In clean air (§1) the lit side takes 40 % of the star's hue instead of
  75 %, and the shade the colour of the sky overhead. Gotcha: `Material.SetColor` converts a property declared as a
  colour from sRGB to linear once more, so the colours are passed sRGB-encoded.
- **The finer light** (`_Sc_CloudLook` from `AirLook.PublishClouds`; Medium and High on a desktop). Near the flat base the
  small light and dark forms, the shadow march and the rim are taken out: seen edge-on they ran down it as vertical streaks.
  The base itself is lit from below, by what ground, sea and the low sky throw back (about one and a half times the shade, and
  some of the air's colour), its outline wavers a little and dissolves over a wider stretch than the crowns'. The light
  rises over a wider range, so the lit side no longer ends in one flat bright patch, and the rim toward the sun is a third
  brighter. Clouds behind 170 m take more of the air's colour. On High small round heads swell on the large ones
  (`HeapHeads`): they turn the light, never the outline, so the form of a cloud is the same everywhere. Switch:
  `cloudlight=off`.
- **The water's copy**: on Medium and High the eight largest clouds in view are handed to the water with their silhouettes
  (`CloudMirror`, `CloudShapes`), and it mirrors them (`BbtsSeaSky`, §11).

Clouds always stand behind all land, the far terrain included. Cloud shadows, the sea of clouds, weather and drift
(`CloudDeck`) are separate and described in [ADVANCED_GRAPHICS.md](ADVANCED_GRAPHICS.md); the clouds over a globe are in
§24.

**Tiers.** The heaps: every tier and the browser. Self-shading, the frayed outline and the finer light: Medium and High.
The desktop client on High gets the small heads and ten more low clouds.

**Known limits.** A cloud is still a card that turns to the eye, so its form does not change as you walk around it.

## 11. Water (#3935, #4601)

**What the player sees.** Water has a colour of its own, a depth and a mirror. In the first metre the bed is well
visible and only lightly tinted, and the sun's moving web of light lies on it: closed meshes with bright knots, as on the floor of a pool.
On the way down blue water turns green, then turquoise, then into its own deep colour; from two to three metres on that
colour has the upper hand, and below about five the bed is gone. A thin line of foam laps where the water meets land.
Broad, lively waves run over it with small ripples between them, ruffled in one place and almost smooth in the next, and the
bed sways under them. Toward the horizon the surface mirrors the sky, the clouds in their own outlines and colours — drawn
out downward and broken into level pieces by the waves — and the shore. A low sun, at night the moon, draws a path of many
small lights on it, and by day single points of light flash up. By night a pond lies dark and calm with the stars and
the aurora in it. The far sea looks like the water at your feet and runs into the sky without a line.

**How.** `Shaders/BlockAtlasTransparent.shader` draws the water blocks, `Shaders/FarTerrain.shader` the far sea; both
ask `Shaders/LookSurface.hlsl` for the body and, on Medium and High of a desktop, `Shaders/WaterSurface.hlsl` for the open
surface seen from above:

- **Colour** (`BbtsWaterHue`, `BbtsWaterDeep`): the world's water colour, dark and saturated. A colour drawn from the
  seed leans a little to blue-green; one the planet's data names is kept as it is (`_Sc_LookSea.x`). The light gives the
  water its brightness and only a part of its hue (`BbtsWaterLit`), under every star and in the evening too: the orange
  of an evening sea is the sky and the sun in its mirror. On generation-48 worlds clean water follows the sky inside its
  hue arc (§2).
- **Depth** (`BbtsWaterClear`, `BbtsWaterBed`): what comes through depends on the way the eye's ray runs through the
  water, per colour channel. The bed runs into the water's hue on the way down and grows blurred between 4 and 10 m.
- **Clear shallows** (`Shaders/WaterShallows.hlsl`, `_Sc_LookWater.w`): the top of a body of water takes a rule of its own.
  `BbtsShallowClear` takes little in the first metre and its full share from the second on, so the bed is gone at the
  same depth as before; `BbtsShallowBed` and `BbtsShallowHue` lead the bed through green and turquoise, because yellow sand
  mixed with blue at once is grey. Only blue water does that: green, violet or red water and a colour the planet's data names keep
  their hue at every depth. In water of every colour the light far from its own hue goes sooner from the second metre on, so a
  sandbank lies in blue water as a turquoise spot and not as a grey one. By night all water counts 0.9 m deeper, so it closes over the bed.
  The bed goes down in whole blocks, and pale sand met deep blue in one hard cut. `BbtsShallowShore` softens it with the distance to the
  bank, which the mesher hands over smooth across the blocks (`water.y`: 1 at the waterline, 0 three blocks out): on its way out the
  sand turns turquoise before the step, and behind it, or under a steep bank, the deep begins lighter.
  The scene's copy is half as fine as the screen, so near the eye the bed is sharpened (`SharpBed`), less and less down to the 4 m where the blur begins. All of it measures the water along the eye's
  ray, not along the view axis as the plain rule does, so a spot keeps its colour while the player turns.
- **The web of light** (`BbtsLightWeb`): six wavelets bend the sunlight on its way down, and where they squeeze it together
  the bed is brighter. The mean stays near the bed's own brightness (up to about 6 % more), so the bed is not lit up as a
  whole. It lies on flat ground only and needs the direct sun on that spot (none in a shadow, up to a quarter less in a cloud's;
  the moon writes a tenth), goes with heavy weather (`_Sc_LookWater.y`; a tenth is left in a full storm), and fades out before
  its threads get thinner than a pixel.
- **The foam line** (`BbtsLapLine`): as wide as the water behind the surface is thin, so it stands at walls that face the
  viewer, at posts and at plants. A bank one looks over hides its own wall from the depth texture. There `BbtsSeaBank`
  looks at the depth just beyond the nearest block borders: land at the height of the block's top means a bank, and the
  same line laps along it (`BbtsSeaBankLine`, up to 60 m). Gotcha: the wide band of froth the mesher marks along a shore (three
  blocks, fading out) is not drawn on the open surface. It was a thin veil, and a few hundredths of white in a warm sun's colour
  over dark water are brown mud, which looked like a dirty bed. The plain rule still has it.
- **The hue of the depths** (`BbtsSeaHue`, `BbtsSeaBody`): water that is bluer than it is green leans further to blue between
  1.5 and 7 m; turquoise and green water keep their own hue. The deep body is about a third brighter, because the steeper
  mirror leaves more of it to be seen, but not where the hue is nearly pure blue or named by the planet's data: there it was a signal
  blue. The far sea counts as deep.
- **The sides of the ripples** (`BbtsSeaFacet`): looked down at, the mirror shows next to nothing, so the slope toward the sun lightens or
  darkens the water's own colour by up to a third or a quarter; at a level view hardly, where the mirror draws the ripples. Farther off,
  where only longer and flatter waves are drawn, the slope counts up to 2.6 times as much.
- **Waves** (`BbtsSeaSlope`): five octaves of the crests of a warped noise (`BbtsRipple`, the plain rule's too), each 2.1 times as
  long as the next, starting at a few centimetres at the feet and at five and a half pixels along the view farther out; the finest has faded out before it
  is three pixels long, for shorter ones flicker (with ten and five the water looked smeared beside the plain rule's). The view's foreshortening counts, not the distance alone. Under them runs a slow
  swell of about 9 m, and slow patches (about 64 by 27 m) make one stretch ruffled and the next almost smooth. What is finer
  than a pixel makes the mirror softer. Gotcha: no sums of sine trains. They crossed into a woven pattern on a calm lake,
  however they were bent. Gotcha: everything in an octave may depend on its number only, never on its place in the sum, or a ring
  stands on the sea where the next octave takes over. Its length comes from `BbtsSeaSize` alone: a wave's phase is its world
  position times its wave number, tens of thousands of radians a few kilometres out, so a length worked out twice with a different fifth digit is a ring as well. A test scene at the
  world's origin does not show that.
- **The bed sways** (`BbtsSeaBend`): by the size the bent light has in the world, at most about half a metre. The rule before it was a step on
  the screen; close to the eye it reached fifty pixels and carried the colour of a bank out into the lake.
- **The mirror** (`BbtsSeaMirror`): 5 % looking straight down by day, rising with the third power to 96 % at the flattest view, and
  more where it holds a sunlit cloud (`BbtsSeaBright`): a true mirror's seventh of an orange cloud over blue water is grey.
  Before one's feet that addition runs out: there the pieces of a cloud lay on the dark water like scraps of paper. A cloud
  in rain gets hardly more than its due, one by night or behind the mirrored shore none. For the same reason the water tints its
  mirror by a tenth at most (`BbtsSeaTinted`).
  It shows the same sky as the dome (`BbtsMirrorSky`), at night the stars (`BbtsMirrorGlow`) and the aurora (`BbtsMirrorAurora`;
  `Scripts/AuroraMirror.cs` hands over where its curtains hang and their light), and the eight largest clouds
  (`BbtsSeaSky`) in their own outlines: `Scripts/CloudShapes.cs` packs the painted silhouettes into one small texture array.
  They are lit from where the drawn deck is lit (`_Sc_CloudFrom`): the sun, at night the moon, in bad weather the whole sky, with the
  bright lining of each round head on its sunward side and a share of the air before them. Gotchas: without the lining the lake held
  brown smears, and drawn along the outline instead it was a white contour line. In fair weather the shaded side is drawn lighter than
  the sky around it, for a seventh of its true grey over blue water is a stain. By day and in fair weather the light rises evenly to the crown and the
  shade lets the sky through down to a quarter: one even tone with thin bright lines lay on the lake as a grey slab. The unseen ripples smear a cloud (`BbtsSeaSoft`, three quarters of their slope: by all of it the level streaks were gone),
  by the texture's anisotropic filter: near the eye twice as far up and down as sideways, far out
  a little farther sideways. Gotcha: at a flat view a ripple moves the mirrored ray up and down but hardly sideways, and a cloud's
  side stood on the lake as a straight upright cut. `BbtsSeaPush` moves the ray sideways by the slope as well, for the clouds and
  for the shore, and the cover fades toward the card's border. The push has to go the way the ripple turns the ray anyway: with the
  other sign the two cancel some 20 degrees down, and images stand there as stiff as posts. It is whole down to just under 40 degrees: a cloud
  whose crown stands above the picture has only its steep flank in the lake at the viewer's feet.
- **The shore in the mirror** (`BbtsSeaShore`): a march of eight growing steps through the scene's depth, on the screen
  instead of in the world, closed in by five halvings. It is not searched for where it would not count: far out, and where one
  looks steeply into the water. There a dim image of the bank used to lie on the bed as a grey strip with a hard end.
- **The sun's path** (`BbtsSeaGlitter`): a long column under a low sun, a round patch under a high one. The sparkles
  (`BbtsSeaSparkle`) are points and short dashes a few pixels long, at every distance: dense in the path, a few single ones in a
  wide field around it, and by day a rare one anywhere near the eye. All of it lights up less than a twentieth of the surface,
  and none of it lies in a shadow or in the depth of a cloud's. Their grid follows the sun in steps of a 32nd turn, not all the
  time: turned with it about the world's origin it would slide under the water by metres a second. Heavy weather takes the path
  and the sparkles (`WaterLook.GlitterLeft`; a tenth is left in a full storm).
- **The mark** (`marked` in the near water's shader): a tile's alpha says "water" near the eye, but far out the small
  mip levels mix it with its neighbours in the atlas. With the open surface the mark the mesher writes decides.
- **Without the scene's depth** (Low, Potato, the browser): the water covers its bed more the flatter one looks at it
  and carries a sheen of the sky; its own colour is drawn a little brighter (`BBTS_WATER_PLAIN`). Its glint is two crossing,
  bent waves that fade out with the distance (`BbtsPlainGlint`), mostly in a cool hue: one sine alone drew stripes over the whole lake,
  and the plain gold of a warm sun is brown on blue water.

A water tile a player painted keeps its picture.

**Files.** `Shaders/BlockAtlasTransparent.shader`, `Shaders/WaterSurface.hlsl`, `Shaders/WaterShallows.hlsl`,
`Shaders/LookSurface.hlsl`, `Shaders/FarTerrain.shader`, `Scripts/WaterLook.cs` (the switch), `Scripts/Sky.Look.cs`
(`_Sc_LookWater`), `Scripts/FarTerrainView.cs` (`_Sc_LookSea`), `Scripts/Clouds.cs` and `Scripts/CloudShapes.cs` (the clouds
to mirror), `Scripts/AuroraMirror.cs` (the aurora to mirror).

**Tiers.** Clear shallows, depth, ripples, mirror and the sun's path: Medium and High. Low, Potato and therefore the
browser draw the plain water; a browser does not even compile the shallows. `LookProbe.ShallowsOff` (`shallows=off`)
brings back the shallows as they were, for a comparison and to measure their cost. `WaterLook.SurfaceOff` (`water=off`) brings
back the surface before the open one, near and far: `_Sc_LookWater.x` is 2 with it and 1 without, and at 1 the older functions of
`LookSurface.hlsl` (`BbtsWaterSlope`, `BbtsWaterMirror`, `BbtsMirrorClouds`, `BbtsSunPath`) draw it as before.

A painted water tile keeps its picture, and the other fluids keep theirs.

**From the side** (`flank`, `brink`, every tier, #4722): where standing water ends at an open side, at the steps of a stream or at the
edge of a jetty, the side is water without ripples. The mesher gives it no water mode, so the shader tells it by what its water
branch accepts without one. It takes the mean colour of the tile instead of its picture; a lamp lights it in the world's own water
colour and without the broad sheen of a wet wall (Medium and High mirror the lamp itself). Below its upper edge it is a little
lighter, further down a little darker, and the edge is a thin line of light that wavers on Medium and High and is plain on the lower
tiers. The edge is found by the tile's coordinate, so it is right for a whole block of water under a ceiling too. Before, the side
kept the tile's picture for the lamp's light, and at night the old bright net stood at every step of a stream. The lower tiers now
take the mean colour for the top of the water as well, except above a diver, where the picture is all they draw.

**The layers below the top one** (every tier, #4728). A side stands over the whole depth of the water, toward open cells only:
air, a dry plant, a dry form; never toward water, stone or a chunk that has not arrived. Water with water above it is in one of two
states. If it runs down free it is a waterfall (mode 4). Otherwise it is calm: the mesher marks the side with 0.25
(`ChunkMesher.LowerSideMark`), which is still a side for the shader but has no bright edge, only the darker tone the layer above ends
in. `WaterfallDetect.RunsFree` decides, once for a whole open column (plants and forms standing in the water count as water). A cell
is thin if fewer than three cells of water stand behind its open side; one block with water on both its sides, a post or a stone, is
looked past. A column with three thin cells is a sheet and runs, and so does a column of at most three cells with two thin ones; one
or two thin cells under a deeper side are the lake's own uneven bed. An open side more than eight cells high always runs, or the wide
falls off a sky island would stand still. Before, only the thin sheet had sides below its top layer and every long lake side counted
as one: a lake beside a dug bank ran down its own side, and where a plant stood in it a layer was missing. Toward a machine or a
trapdoor with water around it there is no calm side: it takes no water in and would stand in a box of four walls. Spray and the sound
of a fall follow the same rule.

The see-through part writes no depth and is drawn in the order of its triangles. Along a view that goes down, the surface of a lake
lies before the walls in its depth; along one that goes up, out of a dug pit or a dry room, the wall lies before the surface. So the
mesher places every calm side twice (`PlaceLowerSides`): before the rest of the see-through part with the mark 0.25, and after it with
0.375 (`LowerSideMarkUp`). The shader clips the one that does not fit the view (`BbtsLowerSide`), so each side is still painted once.

An edit re-meshes what it can turn: water that came or went as before, plus ten cells up and down close by; stone or air beside an open
side or in the way behind it (`WaterfallDetect.EditTurnsASide`) only those. Limits: a curtain thicker than two cells and no higher
than eight reads as calm, and so does a sheet of one or two cells under a deeper stream; a trench of one or two cells opened along its
length runs, and so does a side with three cells of steep rock right behind it. Lava, gas seas and the Ressaw fluid keep their own
rules.

**From below** (`BbtsWaterBelow`, Medium and High, #4718): overhead a diver looks out through a round window at the world above,
gently bent by the ripples. Flatter than the critical angle of water (48.6 degrees from straight up) the surface mirrors only the
water, so it takes the colour of the murk (`_Sc_FogSky`) with faint light and dark ripples and runs into the haze without an edge.
It mirrors neither the sky nor anything on the screen; only a lamp shows in it. Until then it mirrored the sky at 30 % at every
angle, and where a ripple's ray met something on the screen the image was blue instead of the sky's red: at sunset the surface was
full of specks. In a cave the surface is as dark as the light that reaches it. A surface the eye looks down on while the camera
counts as under water — the last hand's breadth before it comes up, a pool farther down — is a thin sheet over the bed, like the
sides. A painted water tile keeps its picture. Low, Potato and the browser never mirrored anything from below and keep their plain
sheet.

**Known limits.** The shore's mirror image comes from the picture on the screen: what stands outside it is missing
there, and the sky takes its place; where one thing hides another, a small bright gap can show at its edge. Only the eight
largest clouds are mirrored. The foam at a bank ends straight at a block's corner. A diver sees the older web of light
(`BbtsCaustics` in `AtmosphereCommon.hlsl`).

## 12. Devices as forms inside their cube (#3936)

**What the player sees.** Workbench, forge, tanks, desks, terminals, machine housings, crates and other devices have a
form inside their block — a worktop on legs, a forge with a fire niche and a chimney, tanks with a base, a glowing column
and a lid, desks with a key deck and a screen — while the block still takes the whole cell: collision, mining, aiming and
the placement ghost are the cube's. A device with a front keeps the direction it was placed in.

**How.**

- **Data model** (`src/BlocksBeyondTheStars.Client.Core/DeviceForms.cs`): a form is up to 48 boxes on an eighth-of-a-block
  raster (the custom-shape format's 8³ grid), each with a colour slot. Each slot names a tile for top, bottom, side and
  front, and each tile a mapping mode: *by position* (the face shows the part of the tile that lies at its place in the
  cell — for raster tiles and flat front pictures) or *whole picture* (the tile fills the face — for a picture of a whole
  thing). `DeviceForms.FromVoxels` reads a form drawn in the game's form editor (the cell value is the slot), so a
  device form can later be drawn in the editor instead of in code.
- **The form table** (`DeviceFormTable.cs`): forms for 25 devices and 3 crates, since #4339 the furniture lamps with
  their unlit twins (`DeviceFormLamps.cs`), and the furniture of #4340, #4583 and #4587 (below). The workbench has no back wall: it is the
  workshop station's marker, and a marker block keeps its full top, because the station decor (§14) stands on it.
  Devices without a sensible form stay cubes — the Crystal Net parts, stalls, station and ship core blocks, drills, the
  matter sender. `data_cache` and the cockpit marker `ship_helm` get a plinth with a glowing band.
- **Faces and turning** (`DeviceFormFaces.cs`, client `Scripts/DeviceFormGeometry.cs`, `Scripts/ChunkMesher.DeviceForms.cs`,
  `Scripts/LookDeviceForms.cs` — registers the forms' tiles in the atlas): faces covered by another box of the same form
  are left out; the form turns so its front lies where the cube shows its front picture — the stored front
  (`CubeFacing`, [CUSTOM_SHAPES.md](CUSTOM_SHAPES.md) "The front"). Devices that had a front already (the forge, the
  terminals and desks …) keep storing it; five formed devices store it now too: the workbench, the three crates
  (`crate`, `wood_crate`, `transport_crate`) and the thumper (`"facing": "toward"` in `data/blocks.json`), so building
  beside them never turns them, and their top picture turns with the front (`CubeFacing.TopUvTurns`). The other formed
  devices look the same from all four sides and store nothing. Blocks placed before, and blocks placed by ship layouts,
  settlements and kits (descriptor 0), keep the front derived from their open neighbours.
- **Neighbours.** A neighbour's face toward a device is drawn (the device no longer seals it); the decision depends on the
  block id alone, so it is the same in every chunk.
- **Soft edges** (`DeviceFormSoft.cs`, `Scripts/ChunkMesher.DeviceSoft.cs`): the same 45° chamfer as player forms
  (`ShapeChamfer`, §13); edges on the cell border stay hard, a strip takes the tile, mapping and light of one of its two
  faces (vertical before horizontal, the front first). A triangle cap (`ChunkMesher.DeviceSoft.cs`) would keep a form
  hard if its chamfer grew too large; at its value all 28 forms are soft.
- **Material tiles and the micro-cube raster.** Many device tiles are a picture of the whole device on a background — fine
  on a cube's face, wrong on a small part, which would show half a button. The forms therefore use material tiles
  (`devform_*` in `Resources/textures`: dark and light housing metal, deck with keys, screen, embers, two tank liquids,
  vent louvres, signal lamp). Their pattern sits on the micro-cube raster — one eighth of a block is eight texels: a key
  per micro cube, a louvre per eight texels, screen rows of eight texels, housing plates of 32 texels — so any box that is
  a whole number of micro cubes shows whole keys and louvres. The rule for any tile on a formed thing: its pattern lies
  on the micro-cube raster or it has no motif; a picture of a whole object belongs only on a whole face.
- **What keeps its look.** A device a player reshaped or painted keeps that. Icons, held blocks and the far ship hull stay
  cubes; ships, trains, lifts and miniatures run through the same mesher and get the forms. `StationScreenView.cs` hangs
  the station screens onto the `data_cache` plinth's column.
- **The mount (#4339).** A form says what it hangs from (`DeviceFormMount`, Client.Core `DeviceForms.cs`): the floor of its
  cell (every device before the lamps), the ceiling (`Ceiling`: the top of the cell — the ceiling lamp) or the back wall
  (`BackWall`: the +Z side, the one opposite the front — the wall lamp). Validation (`DeviceForms.Problems`) asks that
  some box touches the mount and every other box is held by it or by a held box. The mount is drawing only: a device is
  never refused or dropped for want of it — a ceiling lamp set in the open still hangs from the top of its own cell, and
  mining the wall behind a wall lamp leaves the lamp. A back-wall device declares `"facing": "wall"` (`CubeFacing.Wall`):
  the client sends the clicked face as the intent's up-face, the server stores it as the front (`CubeFacing.FrontForPlacement`
  with the clicked face), so the back rests on the clicked wall; clicked on a floor or ceiling it turns to the player
  like a `toward` block. The later furnishings (stove, fridge, wardrobe, toilet, sink, bathtub) take a mount the same way.
- **Dyed devices (#4339).** A dyed device is tinted on every face (one tint mode per cell), except the faces of a slot
  marked undyed (`DeviceFormSlot.AllUndyed`, resolved per face by `DeviceForms.SlotTintMode`): a dyed lamp's shade takes
  the colour, its brass keeps its own. The dye is also the lamp's light colour, as for every light.
- **The furniture lamps (#4339)** (`DeviceFormLamps.cs`): table, floor, ceiling and wall lamp, lit and as their Crystal Net
  `_off` twins — the same boxes with the unlit shade tile. Their tiles are `devform_lamp_shade`, `devform_lamp_shade_off`
  and `devform_brass` (drawn by rule on the micro-cube raster, `make_raster_tiles.py`). They are walked through like the
  lantern: no collider (`WalkThroughBlocks.CubeHasCollider`), and a neighbour beside one keeps its own collider face
  (`FormOnlyOpens` only skips it toward a device that has a collider), so nobody falls into the floor under a table
  lamp. Each lamp is an ordinary block light of its own radius (4, 6, 7, 4).
- **The modern lamps (#4586)** (also `DeviceFormLamps.cs`): the neon tube (a long tube on a rail, back wall), the light
  panel (a flat field of light in a thin frame, ceiling) and the ring lamp (a glowing ring on a cross, ceiling), radius
  5, 7 and 7. They follow every rule of the four lamps above, in other materials: the fitting is `devform_steel` (undyed),
  the light one milky glass tile without a motif, `devform_lamp_diffuser`, and unlit `devform_lamp_diffuser_off`.
- **Kitchen, bath and wardrobe (#4340)** (`DeviceFormKitchenBath.cs`): stove, fridge, wardrobe, toilet, sink and bathtub,
  each on the floor of its cell with `"facing": "toward"`. The three cabinets (stove, fridge, wardrobe) wear their own
  AI-made picture as their FRONT, sliced by position onto the front faces a little behind their handles; the stove's top
  is the hob. The toilet, the sink and the bathtub are built from material tiles only — their pictures are just their
  inventory icons. New tiles, drawn by rule on the micro-cube raster (`make_raster_tiles.py`): `devform_ceramic` (white
  glaze with a broad soft shade and a faint speckle — no joints, no motif), `devform_steel` (fine horizontal brushing and
  one soft sheen band per 32-texel plate) and `devform_hob` (dark glass with one grey burner ring per 32-texel plate —
  four whole rings on a stove's top; a cooking mark, no glow). They are solid furniture with the full-cube collider, so each reaches
  full height somewhere (the stove's control panel, the toilet's cistern, the sink's splashback, the bathtub's tap) — a
  player who stands on one stands on the cube's top, not in the air over a low part. No slot is undyed and the blocks are
  not tintable. The bathtub's water is the teal tank liquid without a glow.
- **Holo computer and light switch (#4583, #4587)** (`DeviceFormUsedDevices.cs`). The computer stands on the floor with
  `"facing": "toward"`: a dark console (`devform_metal_dark`) with a lit key deck (`devform_deck`), a slim stand and a thin
  upright screen at full height between two glowing projector bars (`devform_screen`). Its four displays are four blocks
  with the same boxes; the block's own picture IS the display and fills the screen's front as a whole picture. The screen
  glows with the block's emission but the block lights no room. A floating hologram like the cockpit's would need a view
  per block — `StationDecorView` hangs it on ship station markers only — so the glowing screen carries the look alone. The
  light switch hangs on the back wall (`"facing": "wall"`): a ceramic plate, a steel rocker and a small amber light.

**Tiers.** The forms are chunk geometry: every tier and the browser. Soft edges: desktop class on Medium and High
(`BlockShapeGeometry.SoftTierAllows`); Low, Potato and the browser keep hard edges. The lamps' forms, the mount and the
undyed brass are the same on High, Medium, Low, Potato and the browser (world geometry); each lamp's light is the
ordinary block light every tier draws; the cushion is one atlas tile. The kitchen, bath and wardrobe forms (#4340) and
their three tiles are the same on High, Medium, Low, Potato and the browser too — world geometry and atlas tiles,
nothing tier-gated beyond the soft edges every form shares.

**Known limits.** A form has about 32 to 74 triangles instead of a cube's 12, the most expensive one with soft edges
(the workbench) 228 — counted, not measured in play. Shadow and collision treat the device as a full cube; the light of
lamps lies on it corner by corner (§4). Bullet holes and marks on a device's side float in front of recessed parts.
Standing on a low device (a stretcher) you stand visibly above the form.

## 13. Player forms: colour slots and soft edges (the world side) (#3941)

**What the player sees.** A self-made form can use five colour slots — main, second, accent, dark, glow — and its outer
edges are softly chamfered on High and Medium.

**How.**

- **Colour slots** (`src/BlocksBeyondTheStars.Client.Core/Forms/ShapeColourSlots.cs`, `ShapeColourSlotRule.cs`): the
  cell value of a form (`Shared/World/CustomShape.cs`) is the slot — 1 main, 2 second, 3 accent, 4 dark, 5 glow, higher
  values read as main. Format, server, saves and wire are unchanged; to them every non-zero value is "filled". The client
  merges the cells per slot; collision keeps the slot-blind boxes (`AddShapedBlock` takes separate visual and collision
  faces for player forms). The rule acts on the per-vertex values: second is a lighter step of the block's colour, dark a
  darker one (less light and, on a dyed block, a darker hue), glow shines at least at a set strength, accent is the
  opposite colour of the dye on a dyed block and a shiny metal inlay on an undyed one (the mesher cannot read a tile's
  mean colour off the main thread). A form whose slot version needs more than 48 boxes is drawn in one colour.
- **Soft edges** (`src/BlocksBeyondTheStars.Client.Core/Forms/ShapeChamfer.cs`, `Scripts/BlockShapeGeometry.ShapeLook.cs`,
  `Scripts/ChunkMesher.ShapeLook.cs`): a 45° chamfer on the form's outer edges, about half a micro cell wide and never
  wider than the cube bevel; edges on the cell border stay hard; above a face cap the form keeps hard edges. Painted and
  see-through forms stay as before. Collision is unchanged.
- **Geometry cache key** (`src/BlocksBeyondTheStars.Client.Core/Forms/ShapeGeometryKey.cs`, used by
  `BlockShapeGeometry.CacheKey`): the built face list is cached per yaw, up-face, form, cell and the soft flag. Since
  #4334 the form index is 8 bits wide (player forms up to 149, built-ins reserved up to 255), so the key packs the form
  into bits 5–12, the cell into 13–15 and the soft flag into bit 16; the old key reserved only six bits for the form, so
  a form of 64 or more would have collided with the cell field. `WideFormIndexClientTests` proves the key unique headless.
- **Built-in bitmap forms** (#4336; armchair, sofa ends, stool, wall shelf, bookcase, counter, planter box, window
  frame — `Shared/World/BuiltInBitmapForms.cs`, [CUSTOM_SHAPES.md](CUSTOM_SHAPES.md)): built-in furniture drawn from an
  8³ bitmap takes this same path (`ShapeCode.IsBitmapForm`), so it gets the colour slots (dark legs, plinths and soil,
  a lighter counter top), the soft edges and the slot-blind collider exactly like a player form; only the bitmap comes
  from the table instead of the save's registry. Their inventory icon is the front silhouette with the columns whose
  front cell is the dark slot drawn a step darker (`ShapeIconFactory.FrontDarkCells`); player-form icons are unchanged.

**Tiers.** Colour slots: every tier and the browser. Soft edges: desktop class on Medium and High
(`BlockShapeGeometry.SoftTierAllows`). The built-in bitmap forms follow the same rule: their geometry and colour slots on
every tier and in the browser, their soft edges only on Medium and High on desktop.

**Known limits.** Under the calm tiles, undyed second, accent and all glow cells keep the full tile pattern beside calmed
main cells. The placement ghost and the icons show the chamfer in one colour. An older client shows a slotted form in
one colour. Round primitives inside player forms are not part of this.

## 14. Ship station decor (#3937, cockpit #4054, hologram #4055, housing #4607)

**What the player sees.** The cockpit desk is a body of its own — a base, a thin body, a top, two cheeks, two key decks
sloping toward the pilot and a short tilted frame with the flickering screen — facing the pilot; lab and console
terminals are the same in small (green and teal screens) and face the side you stand on; the medbay's heal tank stands on
a base with a collar and a cap. From Medium up on a desktop a soft column of light fills it (`CabinLook.AddHealLight`,
`FxShell` with `_Soft`): under a lamp one block up it ends there and hides the cap, in a higher room it reaches up to the
cap, which four thin posts carry (`HealTankFit` asks again twice a second). The lower tiers and the browser keep the
translucent capsule. The housing of desk and terminals is light sheet metal in riveted plates, and on High
the lamps of the room light it.

The cockpit desk is low (#4054): its top edge is 5/8 of a block over the desk block, and the holographic system map
floats over it a little above eye height (1.78 blocks over the cabin floor) and leans 30° toward the pilot, so the
planets' orbits pass over the top edge of the desk's screen and not across it.

The map shows the system the ship is in (#4055): the star in its own colour, every body as a dot in the charts' colours
where the travel screen's chart shows it, an orbit ring through every planet, a belt as one band, the body you are at
bigger and brighter, all on a faint round sheet inside the station's cell. The planets travel along their rings in time
lapse.

**How.** `Scripts/StationDecorView.cs`, `StationDecorView.Forms.cs`, `StationDecorView.FormMesh.cs`,
`StationDecorView.Facing.cs`, `src/BlocksBeyondTheStars.Client.Core/StationDecorForms.cs` (boxes and mapping),
`StationDecorFacing.cs` (the side), `StationDecorView.HoloMap.cs` and
`src/BlocksBeyondTheStars.Client.Core/HoloSystemMap.cs` (the map). The decor still sits in the cell over the station's
marker block (the map too), without collision, and the server knows nothing of it. Boxes are multiples of an eighth of a
block, metal and keys are mapped by size (an eighth of a block = eight texels), the screen tile only on the screen's
front, in grey shown in the station's colour. Drawn with `LitColor`, so it stands in the look's light. The housing is
painted metal (§8). On High its plates — bevelled joints and rivets — are drawn at the screen's resolution in the mean
colour of the housing tile (`DrawPlates` in `Shaders/LitColor.shader`, `_PlateTone`); the tile itself
(`devform_metal_light`) shows on the other tiers and wherever a pack or a world replaces it. Where there is a picture of
the room (High, `RoomReflections.cs`) the housing is lit by it (`InRoom`, `_Room`) instead of by the studio on the
camera. There is no other decor path. **How a console finds its side:** the cockpit desk's front faces away from the
ship's nose — the nose runs from the engine cells to the helm (`TransitionCockpit.Nose`, as the transition camera uses
it); without a ship model it assumes +Z, like the standard ships. A terminal faces the side a player can stand on (the
neighbouring cell free at marker and decor height, floor below); with several, the one toward the ship's centre. The
side is found once per build; while the marker block is not loaded yet the view asks again twice a second and turns with
what it knows after half a minute. The form hangs under its own child object (`DecorFormTurn`), so turning never touches
the screen's animation.

**The map.** `HoloSystemMap` (Unity-free, tested against generated systems) lays the system out with
`SystemOrreryLayout`, the travel chart's layout, in a chart of 100 units fitted to 0.345 blocks, and gives every body
what it circles, its distance, its direction at second 0 and its speed. The speed comes from the body's orbital period
(`NetBody.OrbitPeriodDays`, negative = the other way): one orbit takes 12 s × √days, held to 24–90 s around the star
and 6–20 s around a planet, because a real orbit takes hours and a moon's is a hundred times shorter than an outer
planet's. Orbits on the star or on each other are spread first by the charts' shared rule (`OrbitSpacing`, #4726,
[FIXED_SYSTEMS.md](FIXED_SYSTEMS.md) § "The small charts"). The satellites of one body turn together at the pace of the
slowest, and so do the members of a belt — they share a ring or a band and would run through each other. A body without a period (a station, a wreck) keeps its place.
In flight space the bodies stand still, so the map drifts away from the flight chart; that is intended. The map hangs
on the desk's turning child at `StationDecorForms.HoloMapHeight`, tilted by `HoloMapTilt`; a test pins that its sheet
passes over every corner of the desk and stays in the cell. It is built when the player comes within five blocks, and
again when the star map or the location changes (the clock runs on, so the planets do not jump back); away from it,
it is scaled to nothing and updates nothing. The build editors' outline of the cockpit station
(`MarkerSilhouettes`) follows the same heights.

**Tiers.** The forms: every tier and the browser. Drawn plates and light from the room: High; shine: Medium and High.
One draw call more per station. The map is the same on every tier: one small sphere per body and three flat meshes
(sheet, belts, rings), only while the player stands near.

**Known limits.** The heal tank's cap, like its capsule, reaches out of the one cell (the column of light ends under a ceiling one block up). The map's translucent parts use
the cloud shader like the other glows aboard, so a pea-souper thins them.

## 15. Ship cabins: dark steel and lamps (#3938, #4607)

**What the player sees.** By day a cabin is dark, polished steel, and its lamps bring the warmth: round ceiling lamps
with a lens and a rim, pools of light below them, reflections of the lamps in the floor. The panes are clear from
inside, so one looks out at the landscape or the stars, and milky from outside; at night they are lit.

**How.**

- **Where a cabin is.** `RoomReflections.cs` publishes the box of the nearest parked ship on every tier (`_Sc_CabinMin`,
  `_Sc_CabinMax`); `BbtsCabin` (`AtmosphereCommon.hlsl`) tells the shaders whether a point lies in it. Deck and hull
  under the open sky are not the cabin. Bases and stations are not one either.
- **The light in it** (`BlockAtlas.shader`): the two flat fills — the sky's light under a roof and the interior fill —
  keep only a quarter and about two fifths there, so the lamps do the lighting; `BbtsCabinLamp` shapes the pools below
  them, and corners closed in by their neighbours lie darker. Steel mirrors the room (High, `RoomReflections.cs`),
  elsewhere the lamps' light from above. On Medium and High bare steel is brushed and worn (§4), and the floor mirrors the
  lamps a third more than the walls do.
- **Lamps that light the room** (`_Sc_LookEdge.z`; desktop on Medium and High): the pool under a lamp is up to half as
  bright again and warmer; between the lamps and in closed corners it is a little darker, never black. Metal
  draws a lamp out into a wide, soft streak. The baked light had one direction for a whole face (it still has on Low), which showed every plate's edge:
  on a wall it has half its say, on floors and ceilings none, there the pool itself is the sheen. The picture of the room (High) is mirrored sharply enough to show the lamps. The rings of a ceiling lamp's lens have about a fifth of their former contrast.
- **Lamps as lamps** (`Shaders/CabinLamps.hlsl`, `Scripts/CabinLamps.cs`, `CabinLampRules` in `Client.Core`; `_Sc_CabinLamps`, desktop on
  Medium and High; token `cabinlamps`). The baked light knows no distance as a room does: it loses a ninth per cell and keeps only the strongest
  lamp, so in a cabin of three by five blocks it is nearly even and mixes to brown. There the eight lamps nearest to the eye now light every point by
  distance and direction, and 30 % of the baked light stay as what the walls throw back. In a cabin this takes the place of the two points above;
  `cabinlamps=off`, Low, Potato and the browser still have them. What to know before changing it:
  - A lamp is a block of the category `light` (or one with a player's glow) that hangs under a roof and has a free cell below. Light strips in a
    wall, wing lights and a lamp on a table are none and keep their baked light: where a face has more of it than the lamps of the
    list explain, it counts in full (`other` in `BlockAtlas.shader`).
  - Walls stop the light without a ray: a point the lamp can see has at least the baked level this lamp alone would leave there
    (`BbtsLampLevel`; a dyed lamp starts at its strongest channel, as the flood does). A lamp behind a wall can still shine through where a nearer lamp of the own room is brighter. Models (`LitColor.shader`)
    have no baked level and ask for no wall.
  - The new light goes into `bl`, so the soft limits for pale furniture and for the lamps' own faces see it. A light added beside `bl` burns
    the furniture out.
  - The mirrored spots are for the tier without a picture of the room; on High the picture shows the lamps, and the pads of the
    stations mirror as much as the plates between them.
  - Not in the flight view's cabin and not in bases: only a parked ship publishes its box.
- **The light line** (token `cabinstrips`, same files): 5 cm of cool light, 5 cm over the deck, on upright bare steel, with a faint shine on the
  wall and the deck. (The deck shines at every edge with corner shade, also beside a crate: a pixel does not know what stands next to it.) It goes by the height of the deck the eye is over (`CabinLampRules.Deck`). A wall a player dyed or painted has none; the
  hull's own paint counts as bare. The light strips of the hull shine 15 % stronger beside it, which is as much as the lamp limit allows.
- **The lamp limit** (`BbtsLookCabinLimit`): a soft knee, only for strongly glowing faces under a roof. It caps how
  bright a white texel of such a face can get, so a lamp no longer pours most of itself into the bloom over its
  neighbours; the lens and the rim keep their difference. `Scripts/LookCabinLight.cs` sets the value (`Cap` 1.5; a round
  lamp in a ship's cabin may reach twice that), `UrpScenePost.ApplyGradeNow` applies it. Under the open sky nothing
  changes. `BbtsPaleIndoors` does the same for white furniture under lamps.
- **Panes** (`BlockAtlasTransparent.shader`): plain glass is milky (alpha 0.58 with frost, teal and darker by day from
  outside). In a ship, `BbtsCabinPane` clears it from inside; on Medium and High with a steel frame. At night the panes
  of houses are lit (`_Sc_WindowGlow`, `Scripts/Sky.Windows.cs`; a lamp right behind a pane counts through
  `MeshLight.LampBehindPane`), by day hardly. Dyed and painted panes keep their look.
- Aboard, the bloom keeps its classic values (§1).

**Tiers.** The cabin's light, the lamp limit, clear panes and lit windows: every tier and the browser. Lamps as lamps, the light line, the steel frame
and windows that differ from room to room: Medium and High. The mirrored room: High.

**Known limits.** The lamp limit also dims light strips, torches, lanterns, fire and lava under a roof, force fields,
`data_cache` and glowing plants in caves — anything strongly glowing under a roof.

## 16. The editors (#3939, #3940, #3941)

**What the player sees.** The three editors show a work as the world will show it.

- **Texture editor.** A block tile is shown as a wall of 3×3 blocks built by the real chunk mesher on a tiny chunk and
  drawn with the block shader — the eight ground kinds turned and in their variants, with relief and soft edges — and
  follows the canvas while you paint. Plant tiles show as three crossed pictures; tiles the world tints get a "World
  colour n of 3" button. A toggle switches every editor's preview between *As in the world* and *Pixels only*. Soft
  tools: a soft brush, a smoothing brush, *Smooth all*, *Calm all*, *Make seamless*, *Brightness only* (for tiles the
  world tints — plants, leaves, bark — the canvas shows grey), and a *Calm when saving* stepper.
- **Avatar designer.** The figure stands in the look's light (switchable) with the world's rounded edges.
- **Form editors** (the small in-world editor and the main-menu Form Editor): the form with its block's tile and the block
  shader; the in-world editor shows the material of the crafting window, stone without one. A colour-slot palette
  (main, second, accent, dark, glow) paints slots into the cells.
- **Ship editor.** The hull wears its engine bells and raised plates (§28) while it is built.

**How.**

- **Shared preview** (`Scripts/LookPreview.cs` — the toggle, one setting for all editors for the session;
  `Scripts/LookPreviewLight.cs` — on every preview camera it sets the look's globals before that camera renders and
  restores them after, so a work looks the same in the main menu and in a world. The preview follows the look slider
  (§18); its hour is a fixed full day without a cabin or a lava lake, and glossy parts mirror that day's sky
  (`PublishMirroredSky`)). The wall: `Scripts/LookBlockWall.cs`, its own small preview atlas
  `Scripts/LookPreviewAtlas.cs`, `Scripts/TexturePreviewRig.Look.cs`, cells from
  `src/BlocksBeyondTheStars.Client.Core/Textures/LookPreviewCells.cs` (a painted ground tile shows as after saving: not
  calmed, not mirrored, only the brightness step). Shapes: `Scripts/LookShapePreview.cs`, `ShapeEditor.LookPreview.cs`,
  `FormEditor.LookPreview.cs`. Avatar: `Scripts/AvatarPreviewRig.cs`.
- **Painted tiles and "calm when saving"** (`Scripts/TextureEditor.Calm.cs`): the canvas model always holds what was
  painted; saved, published, exported and submitted is the calmed version (0–100 % in steps of ten). The draft carries the
  value (older drafts read 0). Because saving clears the draft, the original is kept locally in
  `AppPaths.Root/texture_originals/<key>.json` (never sent to a server) and comes back when the editor reopens a tile the game
  still shows in exactly that saved version. In the world a painted tile is exempt from the calming (§3).
- **Soft tools** (`Scripts/TextureEditor.Soft.cs`; Unity-free `src/BlocksBeyondTheStars.Client.Core/Textures/TileFilters.cs`,
  `SeamFft.cs`, `PixelCanvasModel.Soft.cs`): every action is one undo step. *Make seamless* bends the brightness near the
  edges with the method of `tools/ai-assets/heal_seams.py` (without its grid alignment; alpha untouched) and reports the
  seam before and after.
- **Colour slots** (`Scripts/ShapeSlotPalette.cs`, `ShapeEditor.Slots.cs`, `FormEditor.Slots.cs`, the model
  `src/BlocksBeyondTheStars.Client.Core/Forms/FormCanvasModel.cs` keeps the values through paint, mirror, shift, load, save
  and undo). The budget line counts the larger of the two box counts (slot version and collision).

**Tiers.** Preview cells: High and Medium 64-texel cells with relief, Low and Potato 32-texel cells, the browser 32-texel
cells without heights. Everything else: every tier.

**Known limits.** The preview shows leaves as the cut-out leaf picture, not as a cube crown, and plants as crossed
pictures, not bodies; the three sample world colours are fixed tones; the new buttons cannot be reached with a gamepad;
*Pixels only* shows a form in one colour. It was never checked on screen that the per-camera values stay with the preview
camera (URP is assumed to submit a camera's draws before `endCameraRendering`).

## 17. Terrain steps (#3964)

**What the player sees.** Natural ground is no longer a field of smooth cubes. Some of its edges and walls are broken in
steps that run through several blocks at once, so near rock and soil read as a few large blocks with a bright rim:

- **Edges** (top open, one or two sides open): one step runs along two to four blocks of the edge, a quarter to three
  eighths of a block deep; about every third edge block has one. On rock it is three or four eighths high, on soil and grass
  two or three. Where the wall goes on under the edge, about half the steps of rock and a third of those of soil go on half a
  block down into the block below; on a ledge one block high the step stays low. Where a corner block has two open sides,
  the steps of both edges meet there. A step ends inside a block, so the last piece of the edge stands whole, or runs out
  into the open.
- **Walls** (top covered, a side open): two or three blocks by two stand back together by a quarter of a block, on rock
  and soft ground, never directly under an edge.
- **Flat ground and ceilings stay whole blocks.** The material's tile and its relief carry the surface there.

Every free edge of a step is cut at 45° like the edge of a whole block, at the same 6 cm, so the rim of the blocks beside
it runs on over the step and catches the same light. Steps come in rough and calm regions (a smooth field 24 blocks wide;
about a fifth of the ground is calm), and each world has its own strength from its seed. Walking, mining, aiming and
building are unchanged: **the collision is the cube**.

**Which cells.** `TerrainForms.FamilyOf` (`src/BlocksBeyondTheStars.Client.Core/TerrainForms/TerrainForms.cs`): rock (stone,
basalt, granite, sandstone, moss stone, deepslate, dark and blackened sandstone, coral rock, sulfur stone, tainted stone,
ice, red rock), soft ground (dirt, mud, peat, ash, salt, sand, black sand, red sand, snow) and grass (grass, alien grass, mycelium). Never
formed: a cell with an edited mark (placed, stamped or weather snow, #3118), a shape, front or paint descriptor or a dye;
ores, devices, plants, wood, leaves, glass; a cell beside water or lava (shores and sea floors stay cubes); and a cell with an
open side into a **dug cell** (#4011) — natural rock, soil or ore that a stored edit touched (`ChunkData.IsDugLocal`,
the rule in `Shared/World/DugCells.cs`), so the walls of a tunnel or a room a player cut out of a mountain stay flat. The
server rebuilds the dug marks from the edit rows when it loads a chunk (any edit over counting terrain) and on every live
change (`ServerWorld.SetBlock`), and streams them as `ChunkDataMessage.DugRuns`; the client marks a live change itself with
the same rule (`ClientWorld.ApplyBlockChange`). The mark works once the cell is air, so rock that was replaced, dyed or
shaped first and mined later counts as well (#4353). Picked plants, felled trees, drained water and melted weather snow leave
the cell natural. Existing worlds are covered — every mined cell already has its row. Rock that faces **natural** air — a
cave, an old hillside somebody built over — keeps its steps. The choice is a
hash of the world cell and the world seed (`GameLook.TerrainFormsSalt`, set on join), so every client draws the same.

**How.**

- **Rules** (`TerrainSteps.TrySelect`, Client.Core, no Unity): the blocks along an edge are taken in windows of four,
  aligned with the chunks. The window's hash — place, side, world seed — says whether it has a step, where it starts, how
  long, deep and high it is; the chance per family (`StepChance`, `WallChance`) is multiplied by the region field, the
  world's strength and `GameLook.TerrainFormsDensity`. Blocks that cannot take the step (covered, edited, another material)
  cut it short; a dent in a single block is dropped. Integer geometry and plain float products only, identical on every
  platform. The result is at most two boxes missing from the cell, in micro cells (eight per block edge).
- **Self-contained.** A missing piece ends two or three micro cells before a neighbour that does not have it, and is the
  same on both sides of a border between two blocks that do. So no face has to be drawn for a neighbour, and a step never
  reaches into another chunk, whose edited marks the build cannot see: no holes, no cross walls.
- **Surface** (`TerrainStepMesh`, Client.Core): the cube bevel (`ChunkMesher.EmitBevel`) carried over the whole form —
  each flat face is pulled in along its free edges, a strip closes an edge, a triangle a corner, and a strip that stops
  against matter gets the closing triangle (#4358). It works on the few planes the boxes span, without allocations.
- **Mesher** (`Scripts/ChunkMesher.TerrainSteps.cs`; `AddTerrainCell` in `Scripts/ChunkMesher.CellKinds.cs`, called
  right after the device forms in `ChunkMesher.BuildGeometry`, with the six-face probe the device forms share): only the
  planet streamer passes `terrainForms: true`; ships, stations, editors and miniatures keep the cube (the classic
  mesher golden does too; the tier goldens pin a formed scene on every tier, CLIENT_TESTING.md). The formed cell records
  its collider faces with the cube rule. A face on the cell's border is the cube's face, only smaller: its tile, corner AO,
  light and parallax relief. The floor and the walls of a step show the tile of the side they look to, take that side's light
  (block light by corner, §4) and darken only into the angle where they meet. The cuts take the light of the brighter
  face beside them. The slanted ones are marked in the packed normal's w (`ChunkMeshData.MarkCut`): the block shader knows
  a cube's strip by its place at the cell's border, a step's may lie anywhere. A closing triangle is not marked, it lies flat
  in the block beside it and is no edge.
- **Grass on a broken edge** (#4615): a step in a cell's top edge reports the missing piece (`TopNotch`,
  Client.Core), and the mesher hands it on with the top (`ChunkMeshData.GrassNotches`, in step with `GrassTops`). Grass takes
  a step on one side only, because its details know one piece. The
  carpet draws the cell twice, on the top and on the lower step; the shader reads the piece's box from `_ShellInfo.w` and
  keeps each strand on the level its root stands on. The clumps move together onto the ground behind the piece, the
  fringe hangs over every straight part of the edge that is left and over the piece's inner edge
  (`TopNotch.EdgePieces`), a tuft stands behind it (the dry tufts of bare soil too), and a flower that would stand over the
  gap moves to the other half of the cell. Pebbles stay off a broken edge: their group is nearly as wide as the block. Until #4615 such a cell had no grass at all: a flat green square in the meadow.
- **Tier** (`GameLook.TerrainFormsNow`, part of `MeshTierKey`): a preset change across Medium remeshes the loaded chunks.

**The older forms.** Until the steps came, every cell rolled a form of its own: small steps, missing corners and an undercut
sod at the edges, strata grooves, niches, ledges and chips in walls, breakouts in ceilings, and flagstone joints, cracks,
ripples and dips on flat ground, all with hard edges. Up close that read as thin ledges and dark joints. They are still there
(`TerrainForms.TrySelect` and `BuildFaces`, `Scripts/ChunkMesher.TerrainForms.cs`) behind the switch.

**Switch.** `LookProbe.BevelOff` (`bevel=off`) draws the older forms again, bit for bit, and the cone of the crystal plants
(§5) with them. It is read when a chunk is meshed (`MeshBuild`).

**Files.** `src/BlocksBeyondTheStars.Client.Core/TerrainForms/TerrainSteps.cs` (the rules), `TerrainStepMesh.cs` (the
surface), `TerrainForms.cs` (families, region field, the older forms), `Scripts/ChunkMesher.TerrainSteps.cs`,
`Scripts/ChunkMesher.TerrainForms.cs`,
`Scripts/ChunkMesher.cs`, `Scripts/GameLook.TerrainForms.cs`, `Scripts/GameLook.Tiers.cs`, `Scripts/GameBootstrap.cs`,
`Scripts/GameBootstrap.ChunkStreaming.cs`. Tests: `tests/BlocksBeyondTheStars.Client.Tests/TerrainStepsTests.cs` (a missing
piece never lies against a block that does not have it, a step runs on into the next block or into the open, the reported
notch is the missing piece, flat ground stays whole, a ledge one block high has its steps like the edge of a high wall, the
surface of a whole landscape is closed and costs less than the older forms), `TerrainFormsTests.cs` (the older forms), `TopNotchTests.cs` (nothing grows over the gap) and the EditMode
`ChunkMesherTerrainStepsEditModeTests` (same collision as the plain cubes, streams in step, marks and switch).

**Tiers.** Desktop class on Medium and High, the same mesh on both. Low, Potato and the browser keep the cube; the mesher
does not look for forms.

**Cost.** Counted in a model of the rules over nine sample landscapes, not measured in play: a block with a step has about 55
to 75 vertices with its cuts, a formed block of the older kind had 45 to 50, but far fewer blocks are formed now; the formed
blocks together have about 65 % fewer vertices than before, the whole visible natural surface about 36 % fewer.

**Known limits.** Nobody has tuned them by eye yet. The surface has no gap, but where a step begins, the corner of a short
edge lies on the long edge of a neighbour's face (a T-junction), and single background pixels may flicker there while the
camera moves. Counted in the same model on one test landscape: about 6,400 such places, 1,600 with plain cubes, 34,000 with
the older forms. A block at a corner reports only the first of its two missing pieces to the ground details, so on soil a tuft
can stand at the brink of the second. Shadows, sky light and corner AO treat the cell as a cube. On a step
you stand up to half a block above the drawn form, and beside a tall one the drawn wall lies up to three eighths of a block
behind the one you bump into. The windows of four are aligned with the chunks, so no step crosses a chunk border. Across the
world's X seam the hash sees other coordinates, so the steps may
jump there. A clump behind a broken edge is squeezed by up to three eighths; on Medium, which has no carpet, the lower
step itself stays bare.

## 18. The look slider (#4597)

**What the player sees.** *Settings → Graphics* has a row *Look*: from *Realistic* over *Standard* (the default) to
*Candy*, in steps of 10 %. It applies at once, also while a world runs.

**What it moves** (`Scripts/GameLook.Style.cs`, each value with a mark for realistic / standard / candy):

| Property | What it is | Realistic | Standard | Candy |
|---|---|---|---|---|
| `CalmNow` | how far a natural tile painted in code fades to its mean colour (§3) | 0.2 | 0.85 | 0.97 |
| `SoftEdgeNow` | the width of the rounded edge, in tiles (§4) | 0.05 | 0.13 | 0.18 |
| `JointNow` | how dark the crease between two blocks is | 0.2 | 0.55 | 0.6 |
| `GrainNow` | the fine grain on natural faces | 1.35 | 1 | 0.55 |
| `NearVector` (`_Sc_LookNear`) | up close: the materials' forms, calm joints of open ground, ground patches, worn metal (§4) | 1.25, 1, 0.6, 1.2 | 1, 1, 0.5, 1 | 0.25, 0.7, 0.4, 0.4 |
| `RimNow` | the light on edges and rims | 0.22 | 0.6 | 1.0 |
| `AmbSatNow` | how much of the sky's hue the shade takes | 0.6 | 0.95 | 1 |
| `AmbShareNow` / `SunShareNow` | shade and sun by day (§1) | 0.6 / 2 | 0.78 / 1.95 | 0.8 / 1.72 |
| `ShadowStrengthNow` | how much of the sun a shadow keeps out by day | 0.94 | 0.90 | 0.86 |
| `CounterHueNow`, `HazeHueNow` | how far shade and haze lean to their own hue | 0.6, 0.45 | 0.85, 0.7 | 0.9, 0.8 |
| `EyeAdaptNow` | how far a white to yellow star's light is evened out | 0.3 | 0.1 | 0 |
| `ZenithSatNow` | the saturation of the zenith | 1.15 | 1.5 | 1.7 |
| `WaterGlitterNow`, `GlowHazeNow` | the sun's glitter on water, the glowing haze | 0.7, 0.55 | 1, 0.8 | 1.5, 1 |
| `BloomGainNow`, `BloomThresholdNow` | bloom outdoors | 1.05, 1.3 | 1.3, 1.15 | 2.1, 0.95 |
| `GradeSaturation`, `GradeContrast` | added to the frame's saturation and contrast | −24, +7 | 0, 0 | +12, −3 |
| `StyleVector` (`_Sc_LookStyle`) | hold on the strongest colours, relief, gloss, light that wraps around a body | 0.75, +0.6, 0, 0 | 0.35, 0, 0, 0 | 0, −0.4, +0.3, 1 |

Between two marks the value runs in a straight line (`GameLook.Styled`).

**What stays fixed.** The world's own hues: the slider picks none, it only sets how far shade and haze lean to theirs,
so a world keeps its colour mood at each setting. The shape of everything — chunk meshes, crowns, plants, fur, figures
and tools read the constants in `GameLook.cs`, never a `…Now` value of the slider. The shares of sun and shade at night,
before sunrise and in stations. The bloom aboard. The menu (`UrpScenePost.StyleShare` is 0 there); the previews of the
editors do follow it (§16).

**Why it costs nothing.** The slider only changes numbers the shaders and the colour grade read anyway: no shader
variant, no chunk meshed again, no texture rebuilt. That is why it may be moved while a world runs and why it is on
every preset and in the browser. Keep it that way: a value the mesher or a model builder reads must not follow the
slider.

**How.** `ClientSettings.LookStyle` holds the setting; `UiSettings.Graphics.cs` (`SetLookStyle`) draws the row and
applies it through `ModelGloss.Publish` (sets `GameLook.Style` and `_Sc_LookStyle`) and `UrpScenePost.SetLookStyle` (the
grade). `WorldRig.cs` sets it when a world is built, and `Sky.PublishLook` publishes the rest every frame. *Reset
graphics* brings the standard back (`UiSettings.Reset.cs`).

**Tiers.** Every tier and the browser.

## 19. Far terrain: steps, trees, rock caps with stems (#4600)

**What the player sees.** The hills of the far view are built in steps like the blocks they stand for, with lit tops and
darker sides, and trees stand on them. Mushroom rocks, hoodoos, sea stacks, pillar islands and rock arches stand on
their stems instead of floating as slabs in the air. The far land melts into the haze at its end instead of stopping at
an edge.

**How.** The far view samples the world generator in patches of two levels (`FarTerrainLayout`): cells of 8 blocks up to
384 blocks away, cells of 32 beyond. The builder is Unity-free (`src/BlocksBeyondTheStars.Client.Core/FarTerrain/`), and
everything below goes into the patch's own mesh — no draw call of its own.

- **Steps** (`FarPatchBuilder.Terraces.cs`): each cell is split into 2×2 columns with a flat top — 4 blocks wide near,
  16 far — in steps of 2 or 4 blocks of height, with upright sides in a darker shade of the ground. Under one block of snow a
  side higher than one step shows the rock, the more of it the higher it is. Flat ground and the
  sea keep their exact height and one quad per cell. Floating islands get a belly (`AddHangingSlab`).
- **Trees** (`FarPatchBuilder.Trees.cs`, `FarTreePlan`): silhouettes for the horizon, not the world's real trees. A world made without
  plants shows none (`FarTerrainWorldInfo.NoPlants`).
  `FarTerrainView.PrepareTrees` takes the planet's own tree density and the colour its crowns have near the player; they
  stand on grass, earth, mud, alien grass and sand (on mycelium worlds on mycelium too), never on a steep slope. In the near level a tree is two or three boxes on
  a stem — on mycelium worlds a cap on a tall stem — in the far one a grove is two low boxes. Real chunks hide them
  where they are loaded.
- **Woods on the horizon** (`FarPatchBuilder.SampleWood`, `FarTerrainSource.Woods.cs`): the trees gather where the generator's own woods
  are, on worlds of every generation. They used to lie evenly, on more than half of the cells, whatever the land was like.
  - *Where.* `WorldGenerator.TreeFactorFor` gives the factor on the tree chance: 9 in a wood, 2 on its fringe, 0.15 on open land, and from
    generation 62 on the stands and clearings. The near level asks at the very spot the tree would stand on, because a stand is
    no wider than a few cells; the far one asks for the mean round its 32-block cell.
  - *What grows there.* The column's biome decides (`TreeGrowth`): its ground, its own tree density and its flora theme. Ground under
    snow counts as what it is, down to the tree line of −4 °C. The far view used to read the snow, so the lowland woods of a cold world ended
    where the chunks end. Sand bears the share of a theme's trees that root there: palms, dead snags, saguaros
    (`FloraThemes.Theme.SandShareFor`).
  - *Whether it can stand there.* A cell is sampled at its corner, its tree stands up to a cell away. A cell that won a tree
    therefore asks for the very spot (`RootsAt`): no tree in a pond or a river, on a beach without palms or snags, on a bare rock cap.
    The far level looks for the sea and the caps only; a grove there may still stand on a beach.
  - *How many.* Open land shows a good half of the few trees it has. A wood has ten times more than a cell can show, so it stays at
    `MaxTreeShare` as before and its crowns grow up to 30 % wider (`WoodCrownSpread`), without a triangle more.
  - *Cost.* Only the cells whose roll can win a tree ask the generator, about 60 of a near patch's 256; without far trees nobody asks.
  - Mushroom worlds keep the even scatter, their caps do not follow the woods. `fargroves=off` brings it back everywhere; the
    switch is read when a patch is built, and a change builds them all again.
- **Lone great trees** (`FarPatchBuilder.GreatTrees.cs`, terrain generation 62) are real ones: they stand where the generator roots them, at
  their true size, because a player walks to them. Known limit: the far view learns only the highest block a player left, not what was
  taken away. So a felled great tree still stands on the horizon, through a house on its spot too, and is gone when its chunks arrive. A test for
  builds near it would take away trees that still stand and have a hut or a lamp at their foot.
- **Rock caps and stems** (`FarPatchBuilder.Caps.cs`, `FarCap.cs`, `FarTerrainSource.Stems.cs`): a far cell reads one
  column and can meet a cap's overhang without the stem beside it. `FarTerrainSource.PlaceCaps` looks around the cap's
  middle for what carries it and notes a `FarCap` with up to two `FarStem`s; a small cap is drawn at its own size, a
  wide crown keeps the slabs of its cells and gets its stems. A slab whose stem cannot be found is left out. What a
  player built on a cap stands on the cap.
- **Light and colour** (`Shaders/FarTerrain.shader`): the same light functions as the blocks (§1), the same water (§11),
  charcoal in lava worlds (§22). On crystal ground (Medium and High, not in the browser) the steps take the light and the tone of
  the ground on them from 160 m to 600 m away: without air nothing pales them, and they stood like pencil strokes on far
  hills. A mountain that stands up into the sky keeps a part of its own light in the haze, an island over open sea less of it.
  `FarEdge` lets the land melt into the haze over the last stretch of the view;
  `FarHaze.EdgeAir` decides how much haze of its own a world's air gives the far land — little in thin air.
- **Upload**: a finished patch with steps is built into a mesh in one frame and shown in another
  (`FarTerrainView._upload`), so it does not cost a long frame; a smooth one goes up at once.

**Files.** As above, plus `Scripts/FarTerrainView.cs`. Tests: `FarTerrainStepsTests.cs`, `FarTerrainCapTests.cs`,
`FarTerrainTests.cs`, `FarTerrainWoodsTests.cs` in `tests/BlocksBeyondTheStars.Client.Tests/`.

**Tiers.** Steps, trees and bellies: desktop class on Medium and High (`FarTerrainView.RichNow`). Low, Potato and the
browser keep the smooth height field. Rock caps, stems and the melting edge: wherever the far view runs. A preset change
across Low builds every patch again.

**Known limits.** The woods stand where the real ones do, but not each tree: a wood changes its trees when its chunks load, and
hides about a third of its ground from above where the real one hides nearly all of it. The dead forests of snow, bare rock and
mycelium (toxica_maxima, titas, badlands, hollow_world) are not on the horizon.

## 20. Mountain ranges at the horizon (#4599)

**What the player sees.** In clear air three to four rows of block mountains stand behind the last land of the far view,
each a clear step paler than the one before it. The rows are closed: they run from one edge of the picture to the other,
stand on the land in front of them and sink into the same mist that land ends in. They are a picture, not land one can reach.

**How.** `Scripts/FarRanges.cs` puts a ring around the camera; `RangeRows` in `Shaders/Atmosphere.shader` draws the rows
on it, in the colour of the sky behind them, only darker and cooler, so they fit every world at every hour. What the ring and
the last land have in common stands in `Shaders/FarAir.hlsl`.

- **Where they stand comes from the world.** The script asks the world generator in 64 directions, at five places beyond
  the far view each, whether there is land and how high it is, and at three places inside it for the height of the last
  land they stand on. Six places a frame, and again after 220 m of walking. Over open sea there is nothing.
- **They stand on the land's edge** (`_Sc_RangeEdge`). Kept as a height, handed over as a slope from the eye, so it follows the
  eye at once. Seen from a hill the edge of the land lies *below* the level line, 23 pixels in a full-HD picture from 28 m up at
  a range of 1 km; the edge was once never let below that line, and the rows hung over a bright empty strip. The farther a
  row, the nearer its foot to the level line. A row is solid from its crest to the ring's lower end, so an edge that is guessed
  a little wrong shows more mountain and never a gap.
- **Their shape** follows the planet's data: the amplitude sets the height, the terrain style whether they rise in peaks
  or lie as tables (`FarRanges.Peaks`).
- **The rows** (`RangeRows`, `AirLook.RangeStyle`): drawn from the front row to the back one, so most pixels need one row
  only. The crest of the first row keeps 60 % of the sky's light (linear; about four fifths on the screen), that of the last
  88 %, the others lie evenly between. A crest never sinks to nothing, so no row breaks into islands; a low one is pale,
  because it is all foot.
- **The mist at their feet** (`BbtsRangeMist`): 86 % of the sky's light and a little cooler. The land in front runs into the same
  colour over its last 40 % (`FarFoot` in `FarTerrain.shader`), and so does the silhouette of a landmark that stands on it, so
  there is no bright strip between the two and no pale block before them. Toward open sea both run out into the plain air.
- **Never paler than what stands behind them** (`BbtsCloudBehind`): before the dark side of a large cloud (`_Sc_CloudCard`, §11)
  the rows darken with it, and so does a high mountain of the far land itself. Only toward the crest: the mist at the foot lies before the
  cloud too, and a dark foot ended in a hard edge on the pale land in front.
- A pixel is mountain or sky, nothing in between: the ring hides what lies behind it, and an edge blended with the plain sky
  stood as a bright outline before every cloud. While the air closes, the ring dissolves in a fine grain instead of growing
  transparent, so no cloud shows through a mountain.
- **Nothing stands on their crests.** Trees and pillars were tried: at that distance a tree of its own size is smaller than a
  pixel, and larger ones read as toys on thin air.
- `rangelayers=off` brings back the former three ranges on the level line (`FarRanges` in the shader). Gotcha: choose between
  the two with a branch, never with `a ? b : c`. HLSL works out both sides, the `clip` of each included, and each look cut its
  shape out of the other.
- The number of rows (`_Sc_RangeStyle`, 0 = the former look) is handed over every frame, whether ranges stand there or not: the
  far land asks for it as well, and after a change to Low or Potato it must have its own look back.
- **When they show**: only with the far view on, on worlds with air (`AtmosphereDensity` above 0.05), not in space or in
  a station, and only as far as the air is clear (`_Sc_AirFar.w`, §1). Bad weather dissolves them; from high above they
  sink with the land they stand on.

They cover the sun and the moons but never land: the ring stands behind everything the far view shows and in front of
clouds and moons.

**Tiers.** Medium (three rows) and High (four) on a desktop, with the far view on. Low, Potato and the browser draw none
and do not ask the generator; there the far land ends in the haze of §1.

**Known limits.** The ring moves with the player, so walking toward the ranges does not bring them closer.

## 21. Lamp light and glow halos (#4605)

**What the player sees.** At night a lamp makes a pool of golden light: bright under it, softly running out at its rim,
over everything alike — ground, grass, plants, walls. Crystals and glowing plants carry a ball of lit air with a point
of light in its heart, and light the ground below.

**How — lamps** (`AtmosphereCommon.hlsl`). `BbtsLampLight` is the one function every world shader sends its baked block
light through:

- `BbtsLampHue` gives a golden lamp its colour back. The flood fill counts light down in equal steps per colour channel,
  so green and blue run out first and a golden lamp's pool ended red. Red lamps, embers, melt and white lamps stay as
  they are.
- At night under the open sky the pool gets its fall-off: brighter close to the lamp, darker toward the rim
  (`BbtsLampRim`, `BbtsLampSky`).
- Close to a lamp the light runs into a shoulder, so a wall keeps its colour and pattern instead of burning out.
- On desktop, Medium and High (`_Sc_LookEdge.z`), the middle of such a pool is up to 1.9 times as bright on every surface (`BbtsLampLight`), so street
  lamps light the street and the walls across it; the last two cells still run out softly. Wet and polished ground mirrors the lamp
  as a soft streak. A crystal's light lies on natural ground in its deep hue.
- **Windows** (`ChunkMesher.LightWindows`, `GameLook.WindowLevel`; desktop on Medium and High): a lamp in the ceiling has a level or two
  left when it comes through a pane. So every pane a lamp reaches starts a small flood of its own in the open cell before it, in the
  lamp's hue, and it runs out in the fifth cell. Only under the open sky: a street lamp lights the rooms it shines into no more
  than before. `brightglows=off`, set before the world is entered, leaves it out.
- By day the sun outshines lamps, crystals and glowing plants in the open (`BbtsLampDay`, `BbtsOpenDayGlow`). On desktop, Medium
  and High, the two or three blocks of natural ground right around a crystal or a glowing plant keep most of its light.

**How — crystal blocks** (`BbtsCrystalGlow` in `BlockAtlas.shader`; desktop on Medium and High). A crystal block is a clear body
in the deep colour of its stone: two cuts through each face part it into light and dark planes, the light gathers in the
middle, no two blocks are cut alike, and the rounded edges are the palest part. The sun, the sky and its own baked light give
it less than they give stone, or it is a white box. Its top is calmer and darker than its sides: on a crystal world the whole
ground is crystal, and what stands on it has to stand out; there the cuts of the steps' sides are faint too. The cut goes by the
block's cell in its own mesh, so it stays put on a ship that moves. Its halo is about half as strong as a crystal plant's would be by day; by night it is nearly as strong.

**How — halos** (`Scripts/GlowHalos.cs`, `BbtsGlowBall` in `Shaders/ParticleAlpha.shader`). The glow is added to the
picture, in a deep hue and before the tone curve: what lies behind it gets brighter and keeps its own colours, and snow,
which has room left above it there, still takes the hue. It ends well before the rim of its ball and lights the air
alone; the pool on the ground and the rock is the block light's. Under the traced light 72 % of that stays at night on
natural ground, as against 35 % for melt (`IndirectLightRules.NaturalNightShare`). It is meant for crystals and glowing
plants, but the baked light does not say what it comes from, so a white or a blue lamp on natural ground keeps as much;
house walls and snow stay at 35 %. Until then the glow was laid over the picture with a pool of its own, and that showed
as a milky disc in the outline of the blocks it met; `brightglows=off` brings that back, and with it the plain crystal
blocks, pools and cabins. The sources come from the
world's light index within 128 blocks; placed lamps, lava and machines are left out. Sources within a cube of four
blocks share one glow; 16 or more
crystal blocks in such a cube are ground and get none. Where many glows stand together each is smaller and weaker. Only
sources in sight count — lines of sight are followed a few at a time — and by day a plant keeps only a trace of its
glow, a crystal most of it. The work is spread over the frames.

**Tiers.** Lamp light: every tier and the browser. Halos: desktop class, at most 160 on High and 80 on Medium, together never more picture
than 8 and 2.5 screens (`GraphicsTierRules.HaloScreens`), and only
with *Soft particles* on; Low, Potato and the browser draw none.

**Known limits.** The baked light keeps only the brightest lamp per colour channel, so two lamps of different colours do
not add up where they meet.

## 22. Lava worlds: hot mist and charcoal rock (#4602)

**What the player sees.** Over a lava lake hangs a hot, orange mist that fills the canyon up to its rims and leaves the
plateaus clear. The rock around it takes the glow from below, and black stone reads as blue-grey charcoal instead of a
hole.

**How.**

- **The mist** (`MeltAir` in `Scripts/Sky.GlowHaze.cs`, `BbtsMeltMist` in `AtmosphereCommon.hlsl`): counted from the
  lava alone, in the same scan as the glowing haze (§1). A pond makes none, a lake the full mist (`Pond` 60, `Lake` 300
  of the scan's weight), and it ends 18 m above the lake. The first eight metres around the eye stay free, and the mist
  never closes altogether.
- **Charcoal** (`BbtsCharcoal`): in the whole of a lava world — a world with air, no water and lava in its basins
  (`Sky.LavaWorld`) — black stone takes a stronger blue-grey light by its own pattern. Blocks (`BbtsBlackStoneSky`) and
  far terrain ask the same function.
- **The glow on rock** (`GlowFromBelow`, `BbtsMeltOnRock` in `BlockAtlas.shader`): walls and undersides up to about 22 m
  above the lights take their light, orange at the foot and red above; tops are left alone.
- **A lake lights its canyon** (`BbtsLakeLight`, `BbtsMeltHue`, `_Sc_LookEdge.y`; desktop on Medium and High): around a lake of
  melt that glow goes by the height over the lake itself (`_Sc_LookMelt2.x`), not over the mean of all lights, which crystals and
  fire plants on the plateaus pull up. It is strongest at the foot, half of that five blocks up and ends at 24. The baked light
  reaches eight blocks and lost its green after three, so what was left of it on black rock came out blood red; melt's light on
  dark stone now has one warm orange hue at any distance. It needs the open sky,
  or melt's own light on the face, so a cave under the canyon stays dark, and it fades out where the streamed blocks end. On High
  the traced light says which walls look at the lake; elsewhere the baked light does. A wall that sees none keeps a trace.
  Dark rock keeps its pattern in it, taken from the stone against the mean of its tile.
- **The seam** (`BbtsMeltSeam`, `_Sc_LookEdge.y`, desktop on Medium and High): where dark rock stands in the melt, its last
  half metre glows, uneven like the stone, and so does the rim of a shore that lies level with the lake. It goes by the
  baked light, which is at its strongest there, near the lake's own height. Fire plants give as much light and stand all along
  the shores, so a wall counts only where the block before its foot is solid (melt is, a plant is not) and the light does
  not come from above, and a level shore only where the light has no trace of blue left. A crystal within about five blocks
  takes the seam off a level shore. A world entered on Low draws none until it is entered again: its melt reaches half as far.
- **Melt in the traced light** (High on Windows, `IndirectLightRules.MeltRayGain`): melt shines four times as strong into the
  rays as its own face looks, for the picture of it has to stay below white to show its crust. Dark rock takes that light
  with the same lifted colour as the baked one, fading with the baked light, so a cliff glows at its foot and is dark rock
  above. Pale sand by day takes less than half of it. Crystals and glowing plants shine 2.5 times as strong after sunset
  and while the player is under rock (`NaturalRayGain`), and as they look by day until the sun has set
  (`IndirectLightRules.GlowDay`, the rule `BbtsLampDay` has for their baked light). On a world whose ground is crystal they
  always shine as they look.
- The lava itself is in §4.

Switch for the last three and for the crystals' share at night: `meltlight=off`.

On another world mist and charcoal end at once (`MeltAir.Enter`).

**Tiers.** Every tier and the browser, but for a lake's light on its canyon, the seam and the traced light. The mist goes with the *ground mist* setting
(`Sky.HeightFogEnabled`).

## 23. Cold worlds (#4598, #4603)

**What the player sees.** Snow and ice lie in a cool, slightly dimmer light with blue shade, so the steps of a snowfield
show instead of burning into one white sheet. The light on them never turns golden.

**How.** `Sky.ColdWorld` (`Scripts/Sky.StarLight.cs`) reads the planet type's own base temperature: nothing at −10 °C
and above, everything from −30 °C down. `Sky.GoldenLight` then takes `FrostHue` instead of the gold, and
`Sky.PublishLook` gives the shade a colder hue. A world whose sky is painted in its data (`skyColor`) keeps the light it
was painted for. Clear ice and glints of frost are in §4; far ice has its own colours in `Shaders/FarTerrain.shader`.

**Tiers.** The light: every tier and the browser. Clear ice, glints and the far ice's colours: Medium and High.

## 24. Space (#4606)

**What the player sees.** Space is a deep blue with a coloured nebula of its own in every star system and a band of fine
stars. Ships, stations, rocks and suits have a bright side toward the system's star and a dark, cool one away from it, on
which the nearest world lies as a soft glow. A big wreck or station is a body too: warm toward the star, cool or in the colour
of the world below on the other sides, and from afar with a thin bright edge where the star stands behind it. Globes are round wherever they stand in the picture; they wear a thin line of
air that shines where the star stands on it, clouds with wisps, and coasts with bays. Rings are bright on the star's side
and dim on the other, with thin divisions and a grain that glints. Engines burn with a white-hot heart in a blue cone, lit
cabins shine through their panes, and ships carry a red, a green and a white light. The star is a place: from afar the
glowing disc it always was, on the way there a growing ball with cells of gas, bands that turn at different speeds and dark
spots, and near by with storms whose arms turn, eruptions that swell and sink, and arcs of gas on its edge. A ship slows down softly
before it and slides round it.

**How.**

- **The nebula** (`Scripts/NebulaField.cs`, `Shaders/Nebula.shader`): the sky of a system — six clouds of gas in one of
  eight sets of hues, all from the system's name — is drawn once into a cube map when the system is entered, 1024 pixels
  a face on High (about 25 MB), 512 on Medium (about 6 MB). It is then one read per pixel. `MaxBrightness` 0.36 keeps it
  behind the HUD and the ships. In deep space `_Depth` lets the thin gas sink back into the dark and the dense banks stand
  out, so the sky has a near and a far. Elsewhere the clouds are painted into the vertices of the dome and the shader
  carves their wisps.
- **The stars** (`Scripts/Starfield.cs`): 3600 fine ones, two in five in a band, against 1500 larger ones on the lower
  tiers. Most are finer than a pixel and faint, a few are large and bright; six in ten have a colour.
- **The star's light** (`StarLight` in `Scripts/SpaceView.Sun.cs`, `Sky.PublishSpaceLook` in `Scripts/Sky.Space.cs`):
  one light for hulls, models and suits. The light on a globe that hangs between the ship and the star comes round
  (`StarLight.OnGlobe`), so half of its disc still lies in the day; the planet the ship is at keeps the true direction.
  Within 150 units of the star's limit it grows by up to a quarter (`StarLight.Gain`), but not while a big hull's blocks are drawn:
  its far skin has the plain light in its colours, and the hull would jump where the blocks take over.
- **The star as a ball** (#4725; `Scripts/SpaceStar.cs`, `Scripts/StarBall.cs`, `Shaders/StarBall.shader`, `StarCorona.shader`,
  `StarSurface.hlsl`; the rules without Unity in `Client.Core`):
  - *Its place* (`StarPlace`): the ball has a radius of up to 48 and stands where the system has its star; nobody gets nearer than
    10 units to it. Its radius is at most a quarter of its distance from the launch point (#4757), so from there it fills 29 degrees at
    most; the full 48 stand from 800 system units on. It takes the room that the launch column, the planets and the stations leave;
    moons and rocks give way (`SystemBodyLayout.SeparateXZ` holds them out of the limit), a planet by 15 units at most. The scene is built before the hulls
    arrive, so `RoomBesideStation` reads a hull's reach off the place the server gives it (stations ahead, wrecks behind). Where not even a ball of 12 has room, on
    a rare moon close to its star and in the finale, the star stays a picture in the sky. Only the client knows of it.
  - *Its limit* (`StarApproach`): the shell is one more sphere in `SpaceView._keepOut`. Over the last 20 units the speed toward
    the star, and only that, goes down to a quarter of the top speed, except in a planet's landing zone. The autopilot steers at a point
    beside the limit while the star is in its way.
  - *The change from picture to ball* (`StarSight`): it goes by the angle the ball fills, at 2000 to 1400 units for a full-sized
    one, where the ball is a little larger than the picture's disc and shaded like the picture of the same tier: a white-hot disc on
    Medium and High, a soft glow without an edge on the others (`StarFromAfar`, `StarBall.PlainGlowFar`). The gas comes in later,
    from 1600 to 300 units, the storms from 800 to 170, and on the lower tiers the ball gets its edge with the gas.
  - *Drawing*: the ball is a quad in the plane of its outline, and the shader finds the surface on the ray from the eye. What hides the
    ball is always nearer than that plane and what it hides always farther, so the quad's depth sorts planets, ships and stars
    without a depth per pixel. It is opaque but for its soft edge and the change from the picture. The glow is drawn before
    every body, so it lies over no planet. As an angle it grows by 60 % at most.
  - *The gas* (`StarSurface.hlsl`): noise on the ball in its own frame, laid out by `StarWeather` from the star's id. Bands at different
    speeds would draw a pattern out into threads, so it is drawn twice, followed for 44 seconds each, half a turn apart. Hot gas
    wells up in bright threads between darker cells. All colours are powers of the star's own (`StarColour`), each channel with its own
    power, so a cream star is gold in its cells and white only in its threads. A storm winds the gas up inside its rim and travels with
    its band; the storms lie within 32 degrees of the equator, each a golden angle on from the one before, so that the three of the
    lower tiers also face every side. An arc is laid flat into the glow's quad on the CPU (`StarSight.ArcOnOutline`). Sixteen stand all
    round; the strongest five of those on the edge are drawn (`StarWeather.Strongest`), and one fades before it loses its place.
  - *Calm*: nothing blinks; an eruption lasts 20 to 35 seconds, an arc about a minute. Reduced effects: a third of the pace,
    paler contrasts, no eruptions, arcs or wisps. Reduced flashes: no eruptions.
- **Bright side, dark side** (`Scripts/SpaceLook.cs`): 2.00 from the star and 0.38 from around, against 1.20 and 0.86 on the
  lower tiers, where nothing else lights the dark side. Two soft lights of `FxLights` keep it readable and give it a form:
  the gas clouds' cool one (0.50) from across the star and a little from one side, and that of the worlds around in the
  colour of their ground and air. A world shines as strongly as it fills the sky and shows its day side; the light is the
  sum over all worlds, at most 0.85, so it passes from a planet to its moon without a jump. The two hang 300 m from the ship
  and reach 3000 m, so a rock beside the ship is lit like the ship, and they take two of the eight effect lights. The panes of
  a hull glow by the lamps behind them (`SpaceLook.WindowGlow`), and the lit edges of blocks stay visible until a block is a
  few pixels wide (`_Sc_SpaceEdges`).
- **Big hulls** (`HullLight` and `HullForm` in `Client.Core`, `Scripts/HullSkinLight.cs`, `BbtsHullLight` in `FxCommon.hlsl`): a
  station of 96 blocks and more and every giant wreck take more light from around than a ship or a rock, by its direction: cool from
  across the star, in the world's colour from below, a warm haze on the star's side. In luminance factors on the block's colour, for
  a wreck in front of the star over a planet of middling size: 3.1 on the wall toward the star, 2.3 on the roof, 1.5 on the wall
  across from it, 1.1 on the side and 0.7 on the underside. A world far off is a weak light (an eighth of the star's), so its share goes
  by the root of its strength. Up close the shader adds this light to the blocks inside the hull's box, not in its closed rooms, and
  one hull has it at a time (`SpaceView.LightNearHull`). Beyond 200 m, and while its blocks are built, a hull is a skin of squares, four
  blocks wide. Nothing in it moves, so the same light is worked out once and goes into its colours, less what the skin's shader adds
  itself; blocks and skin differ by a tenth, at most a quarter, so that a hull does not jump where they swap. The skin has two things
  more: a wall's direction leans toward the way the hull bulges there and a recess is darker (the filled cells within three round each
  corner), and where a wall in the shade ends in the open with the star behind that edge, a strip one block wide shines (+4.5). The form
  is read on the worker thread that builds the skin. A skin is made anew when the star's colour or that of a world near by arrives.
  Without `SpaceLook` the skin has `StarLight.OnSkin` and the blocks nothing.
- **Hulls** (`StarLight.CalmHulls`, `_Sc_SpaceCalm`): from 6 to 16 m on a hull's tiles fade about halfway to their mean
  colour, so a ship does not break up into stripes; a painted design stays.
- **Globes** (`Scripts/OrbitBodyBuilder.cs`, `Shaders/SkyBodyPhase.shader`): the map of a world has 256 cells round the
  globe on High, and one cell is 40 pixels wide when the ship is near. Noise in several sizes (`OrbitFbm`, none finer than
  two pixels) bends the lookup by more than a cell, so a square becomes an island with bays. The same noise tilts the
  light, which shows as hills along a soft evening line.
- **Clouds and air** (`Shaders/PlanetLimb.shader`): one shader for both shells. The clouds read the small weather texture for
  where they are and which hue they have; the noise eats into their thin parts. The air is a thin bright line all along the day
  side, 1.5 times as bright where the star stands on the rim, half as bright where the day ends, and faintly blue on the night
  side.
- **Rings** (`Shaders/PlanetRing.shader`, `Scripts/PlanetRings.cs`): the planet's shadow lies on them, its edge the wider the
  farther behind the planet and red from the last light through the air. Their light runs from the star's side to the
  far one; bands lean to warm or cold; the hues, the lumps and the sparks of ice melt away before they are finer than a
  pixel. Seen flat along its plane a ring is a thin veil, and both rims end softly.
- **Round globes in a wide picture** (`BbtsRoundBody` in `Shaders/OrbitBody.hlsl`): a camera with 80° of view draws a ball at
  the side as an egg, 1.4 times as long as wide at 43° from the middle. The vertex shader takes that back on the screen for
  globe, clouds, air and ring alike. The middle, the depth and the world position stay, so targets, names, the way
  there and the light still fit. It fades out from a globe that fills 14° to one that fills 35° of the view: a landing keeps
  the lens' own picture. It also fades from 49° to 66° off the middle, before a globe is out of the picture whose ring
  still reaches into it. Lightning and meteors take the same move on the CPU (`SpaceLook.OnRound`), and the two have to keep the
  same numbers. The star lies in the picture's plane instead of facing the eye, for the same reason.
- **Engines** (`Scripts/EngineFlameCore.cs`): a white-hot ball, a mantle and a white heart half as long as the flame on the
  existing jet, longer with throttle and boost — on the player's ship and on others.
- **Navigation lights** (`Scripts/ShipNavLights.cs`): red to port, green to starboard, white at the stern, on the
  outermost blocks of the hull. The places follow the forms (`Client.Core/Hulls/HullLampPlaces.cs`): a side light lies round its lamp, which on the
  ready-made ships is half a block high, the stern light 0.12 over the real surface of the roof's rear edge, in the middle of the
  ship (between a pair of fins on the body below them, never on one tip); a vent, an antenna or a pipe never carries one. The white one swells and shrinks slowly (not with reduced effects or flashes), the
  coloured ones are steady; they light nothing.

**The menu, the title and the start film** (#4768) have this light too. No `Sky` runs there, so `ShellLight` says it for their one camera:
right before it draws it sets the flight view's values (`Sky.PublishSpaceLight`, the same method), right after it puts back what it
found. So the menu looks the same before the first world and after the tenth, and an editor's preview sees nothing of it. `Sky.ResetLook`
clears both amounts of the look (`_Sc_LookModel` for models, `_Sc_Look` for blocks) when a world ends. Desktop Medium and High get a sun
light that lets the hull throw its own shadows, on only while that camera draws. For that the menu is built at one unit per block, as a
hull is in space: the shadow reach (70 and 150 m), the calm hulls and the engine's light fit without a factor. The low presets and the
browser have the plain even light of their flight view and no shadows.

Over a planet the same nebula shows faintly at night (`NebulaField.NightFactor`), and so do the stars. The planet of the
menu, of the intro film and of the story's vista is built by the same `OrbitBodyBuilder` and wears the same coasts, clouds, air
and ring; so is the planet outside the windows of a station or a wreck (`StationBackdrop.cs`, #4731) — the host the star map
names, found by `StationHost` in Client.Core, the same rule by which `SkyBodiesView` leaves that body out of the sky. It is
built once and kept, its map is asked for in the background, and without a host nothing is drawn. The globe stands in the sky's
depth there (`_SkyDepth`), so it does not hide the far half of its cloud shell: the shell draws its near side only (`_Cull` of
`Cloud.shader`). The automatic quality choice measures the menu picture.

**Switch.** `SpaceLook.Off` (`space=off` in a capture or measuring run) gives the one even light, the plain globes, clouds
and rings, the lens' own eggs and the former flames, stars and navigation lights. The stars, the rim of the coloured lenses and
the far skin of a hull keep what they were built with: for a before/after pair give the switch at the start.

**Tiers.** Nebula map, fine stars, engine cores, navigation lights, calm hulls and everything in `SpaceLook`: desktop class on
Medium and High; the noise has four sizes on High and two on Medium. Low, Potato and the browser: painted clouds, 1500
stars, plain engine flames, globes and rings, and the one even light. The star's ball: High reads five noises a pixel (three values
each) and up to six storms, Medium three and four; the others one plain noise and three storms, without arcs and streamers
(`BBTS_STAR_FINE`; a WebGL 2 tab compiles the short surface only).

**Known limits.** A planet behind the star's glow is not veiled by it. The nebula is a picture of the system, not a place: one cannot fly into it. The soft lights and the light on a big hull throw no shadow.
Of two big hulls close together only the nearer one has its light, and the shining edge belongs to the far skin alone.
Stations and rocks at the side of the picture keep the lens' stretch: they are near, and the ship can touch them.

## 25. The light of the place a figure stands in

**What the player sees.** An animal, another player, a robot or a trader beside a lamp, a campfire or a pool of lava is lit
on the side that faces it, in the light's colour, and dim on the other. Behind a wall the lamp does nothing. Somebody
deep in a cave is dark even when the player looks in from the sunlit meadow, and somebody out in the sun is lit even when
the player looks out of the cave. In a house without windows people, doors and furniture are dimmer by day than outside.
The tool in the hand takes the light of the player's own place too, that of a lamp more softly. By day in the open
hardly anything changes: the day outshines a lamp, only melt still shows.

**Why it needed something of its own.** A block carries its lamp light and its skylight in its corners, put there by the
mesher. A figure moves and has no such corners: it took one brightness for the whole picture, by the place of the
*camera* (`_Sc_ModelLight`), and no lamp light at all. Plants and grass clumps do carry the lamp light of their cell, but
not where it comes from.

**How.**

- **The box** (`src/BlocksBeyondTheStars.Client.Core/FigureLightField.cs`): 64 × 48 × 64 cells around the eye, moved in
  steps of eight. Its light is the mesher's own flood — the same start levels, steps, reach and light-stopping blocks —
  so a figure is as bright as the ground it stands on and a wall stops the light for both. Every lit cell also knows the
  way to its light: straight to the source it sees, or round the corner to where it is brighter (rock beside the
  cell does not count, or every wall would push the way off itself). The skylight comes from the mesher's
  `SkylightField`; a closed room keeps a little of it (`RoomSky`), a place under rock — three light-stopping blocks on top of
  each other — none. Any number of lamps or lava cells costs the same.
- **The feed** (`Scripts/FigureLight.cs`, attached in `WorldRig`): the main thread hands over chunks and light sources in
  parts of a frame, a worker compares them with the last round and works the box out only when something changed, and the
  main thread uploads two small 3D textures (786 KB each). A placed or mined lamp shows after about a fifth of a second; the
  skylight of an edited place follows within a second.
- **The lookup** (`Shaders/FigureLight.hlsl`): `BbtsFigureAt` reads both textures between cells. The light's alpha is 0 in
  rock and divides the rock out of the mean, so a figure at a wall gets neither the wall's dark nor the light behind it.
  The light then goes through `BbtsLampLight` like every other (§21). `BbtsFigureLamp` gives the near side all of it and
  the far side about a fifth, and less where the figure is brightly lit already. Over the last six cells of the box it
  all fades back to the picture without it.
- **Who reads it.** `LitColor` (animals, avatars, robots, doors, tools, furniture) per pixel, with a soft patch of shine on
  polished parts; `CreatureCoat` once per blade, at its root; `CritterBody` and `CritterFine` once per vertex; `PlantBody` only the
  direction, for it has the light already. Grass, clumps and tufts are left alone: they take their cell's light, and a
  direction on a blade would flicker.
- **The figure's own daylight.** `_Sc_FigureShade` holds the models' light in a cave and under the open sky as multiples
  of the camera's; the skylight of the figure's cell chooses between them, at any distance from the eye. A crown or a
  roof's edge keeps most of it, a closed room about a fifth of the way from a cave to daylight, a cave nothing, wherever the
  player stands. Critters follow the sky of their place the same way, but never below what a creature keeps in a cave.
- **The traced light** (High on Windows, ADR 0023). It is computed for figures anyway, because they are part of the depth
  and normals prepass, and nobody read it. `BbtsFigureTraced` pulls the light from all around toward it: strongly where it
  is brighter (melt, a sunlit wall), weakly where it is darker, so an animal in the shade stays readable. The lamps' own
  share is 0.65 there. Fur asks at the pixel of its root, because the coat is in no depth pass.
- **Nothing twice.** Furniture with a picture of its room (§14) takes neither the lamps nor the traced light, only the
  daylight of its place, so it is as bright as the people beside it. In a parked ship's cabin this field has no lamps: there
  furniture, people and the hand ask the cabin's own (§15). The previews take nothing at all, and the bright fill of a station leaves the
  lamps about a third.

**Switch.** `LookProbe.FigureLightOff` turns all of it off, the traced share included.

**Tiers.** Desktop class on Medium and High. On Low and Potato the shaders skip the lookup behind one comparison; for the
browser it is not even compiled (`BBTS_FIGURE_LIGHT`).

**Known limits.** Two lamps on two sides give one direction, that of the stronger or a mean of both. A figure throws no
shadow in lamp light. Beyond about thirty metres figures look as they did before. A figure lights nobody: a lamp that
an entity carries is no light source of the world.

## 26. The weather's particles

**What the player sees.** Snow falls as flakes with six arms and as small clumps that turn and sway; farther away they stay
soft dots. Hail is cut ice that glints. Ash is irregular crumbs of dull grey and black char that come down calmly; right before
the eye a thin edge still glows, and far away two in five stay the warm dots they were. Spores are small rough balls. Rain is slim and long, about half as wide as the old bars, with a
bright head. Where a drop lands a few droplets jump and a ring runs outward, clear on water and faint on land. A sandstorm carries
grains, fine lines and faint wisps. No weather has more particles than before, and nothing new is in the air.

**As strong as before.** Finer drops must not make a weather look weak. In a preview of the real shader at 1920 × 1080 each
kind changes the picture by 0.9 to 1.3 times as much as the old dots and bars did (sum of the luminance differences to the
same scene without weather, looking level), and at night by 0.8 to 1.1 times; hail at night reaches just under 0.8. Looking down at
the ground the finer drops are weaker, about 0.7 to 0.9 times. What a streak loses in width it gets back in length, opacity
and a brighter core. The one exception is a drop within a metre of the eye: it used to be a broad smear over a large part of the
picture and is now a slim streak that fades, by the nearest point of the line and not by its head. Acid rain, whose old bars were
mostly such smears, therefore reaches only about half of the old sum. At night falling water, snow and hail keep `WeatherBitRules.NightLight` (0.85) of their light. The
old ones took no light from the world at all, so with less a night's rain would have been gone.

**How it works.** `WeatherFx3D` moves the drops, `WeatherBits` draws them; the rules, the forms and the shader are described in
[VFX.md](VFX.md) (*Weather drops with forms*). The colours are the weather's own, or the world's for water and grit.

**Switch.** `WeatherBits.Off` (`weatherbits=off`) draws the soft dots and bars again, with the straight swirl and the puff of a drop.

**Tiers.** Desktop class on Medium and High; the density of the preset thins them as before. Low, Potato and the browser keep the
old look, drawn as before, and never make the sheet of forms. Only the spores (next paragraph) changed there.

**Spores on flat ground (every tier and the browser).** Spores are the one weather that rises, and they used to start 4 to 8 m below
the eye. On flat ground that is inside the ground, so a spore bloom showed nothing there. Where the ground is higher than that
start, a spore now rises from the ground or a crown on it (`SporeRise`, Client.Core); their number is the same.

**Known limits.** The ring of a splash lies level, also on a slope. A form shows within a few metres; most of a snowfall is dots.
The pale streaks of `WeatherFx` on the screen itself are as they were, and so are the ambient motes (`AmbientParticles`): on
average fewer than one of them is close enough to show a form.

## 27. The cockpit in first person (#4676)

In space the first-person view (**V**) looks out through a cockpit window; a Guardian ship shows its AI's display instead
([GUARDIAN_SHIPS.md](GUARDIAN_SHIPS.md) §6).

**When.** `Scripts/FlightCockpitView.cs` hangs on the space view (`FlightCockpitView.Attach`, one line in `SpaceView.Enter`)
and shows in free flight at the helm in first person only: no spacewalk, no cinematic camera, no cutscene, no screen menu.
The 3D cockpit is part of the ship and stays under F10, but its displays go dark; the Guardian display hides with the HUD. The setting *Cockpit in
first person* (`ClientSettings.FlightCockpit`, Accessibility) turns both off.

**Layout.** `Client.Core/FlightCockpit/CockpitLayout.cs` places every part by its spot in the picture (half picture heights
from the middle) and a depth between 0.56 and 1.05 m: two struts, a slim upper frame with rounded-off corners, the
dashboard with a raised console, up to five displays, buttons and two lamps. The middle 70 % × 65 % stays free, leaning
included. The displays stand beside the HUD's flight strip and over its line of keys, at every UI scale; on a touch screen they stand in a slim row under the buttons;
in a narrow window there are four instead of five, and none where they would not fit. `CockpitLayoutTests` projects every
face for fields of view from 50 to 100, pictures from 0.6 to 2.4 and all ways of leaning — move a number there and the test
says what now sticks into the view.

**Drawing.** `Scripts/FlightCockpitModel.cs` makes two meshes on the camera, one draw call each: the parts with
`VertexColorOpaque`, the displays with `WorldText` and a plain white texture (both are in every build; there is no shader of
its own). Digits are seven-segment quads (`CockpitDisplayMesh`), so the displays need no font and no translation. The
holder is stretched by the tangent of half the field of view: one mesh fits every setting, and a boost that widens the
view does not move the frame. The star's light is worked out per face when the ship has turned by about two degrees
(`CockpitPalette.Shade`); there is no light source and no shadow. The camera's near plane (0.1 m) is untouched.

**Own hull.** The first-person camera sits close to or inside the bow of most hulls. While either view shows, the player's
own hull is not drawn (`Renderer.forceRenderingOff`); lamps, flames and the shield bubble keep their own switches.

**Motion blur** steps aside while the cockpit shows (`CockpitShown` in `SpaceView.ShipFx.cs`): the frame rides with the
camera and would smear.

**Lens flare.** The star's flare is drawn on the HUD, over the cockpit. `CockpitLayout.Window` says how open the view is at
the star's place in the picture; `SpaceView.UpdateLensFlare` fades the flare with it, so the star does not shine through a
strut or the dashboard.

**Tiers.** The same on all of them, Potato and the browser included: under 1 200 vertices, no texture, no post effect.

### An open cockpit (#4785, #4786)

A ship with an open cockpit (the Guard Fighter) shows its pilot, and its first-person view is the view from the pilot's seat.

**The seat** is read from the blocks (`Client.Core/OpenSeat.cs`), so it works for the own ship, another player's and a landing one
alike: a seat form that faces the helm console two cells ahead, room for the legs between them, nothing above the seat. A chair in
a closed cabin has a roof over it and is no such seat. `OpenSeatTests` holds that exactly the ships with `openCockpit` in
`data/ships.json` have one, and that it is the seat the server means (`OpenCockpitRules`).

**The pilot** (`Scripts/OpenCockpitPilot.cs`) is a seated `PlayerAvatar` that hangs on the hull object and flies, leans and sinks with
it. Your own wears your colours, face, paintings and gear; another player's the colours of the pose the server sends and the face and
paintings that player sent before (`RemotePlayers.PilotLook.cs`). When somebody sits there says `Client.Core/OpenPilotRules.cs`:

| Where | Pilot |
|---|---|
| Flight, chase camera | sits there |
| Flight, first person | your own is hidden: you look out of its eyes; the others see it |
| Spacewalk, or the ship floats parked | the seat is empty |
| Landing and lift-off | sits there in the shots from outside; the shots from inside are taken from the seat; another player's standing figure stays hidden until the ship is down |
| Parked on a pad, the Ship tab's preview | empty |
| A cutscene that shows your ship in flight | sits there |

A hull that is destroyed together with its meshes (`ShipCinematicFx.DestroyWithMeshes`) lets its pilot go first: every figure in the
game shares the meshes of its parts.

**First person.** `OpenCockpitPilot.PlaceEye` puts the camera 1.6 blocks over the floor of the seat's cell, just over the edge of the
windscreen. There is no 3D cockpit, and the own hull stays drawn. It leans only as much as the view does: a ship that did its whole
bank or a barrel roll round the lens would put its nose across the window. The other players still see the full lean. The flight
instruments are those of the HUD, and the crosshair, the keys and the touch buttons are the same as ever. The lens flare goes out
behind the ship's own blocks (`SeesPast`; glass lets it through). With *Cockpit in first person* off the bare view ahead of the ship
is back here too.

**Tiers.** The figure is drawn in some forty pieces. Farther than 90 blocks of ship length (40 on Low, on Potato, on a tablet and
in the browser) its small parts, about a quarter, go and it sits still, farther than 240 (120) it is gone. The own ship in the
chase camera is about 28 away and always has the whole figure.

## 28. Ship hulls: engine bells and raised plates (#4763, #4764)

**What the player sees.** Engine blocks that touch form one engine, and every engine has one bell: a mounting plate, a collar, a
round rim and a glowing throat deep inside, pointing astern, with the flame in its middle. A block next to another one never shows
a nozzle of its own sideways. Over the plain metal of the hull lie raised plates of up to 3 × 2 blocks, about an eighth of a block
thick, some with a groove, with slats or with a second, smaller sheet on top. A hull part dyed in another colour looks like the same painted plate in
that colour. From below a ship shows hull metal and not the coloured floors of its rooms. All of it is a picture: feet, shots, the air of a room and the server know nothing of it.

**Where.** Every ship: your own, other players', landed, in flight, docked, in the menu, on the way down or up, traders, bandits,
Guardian ships, the escort cruiser, stations, wrecks and giant ships in space, and the preview of the ship editor. A station a player
built gets bells but no plates. The standard vehicles have the plan of a small ship. Planets, bases, trains, vehicles built at a workshop and other items in the hand are meshed without a plan, so they are what they were. One thing on a planet and
inside a giant wreck does have bells: a ship that stands there as blocks, see *Standing ships* below.

**How.**

- **The plan** (`Client.Core/Hulls/HullDetailPlan.cs`, no Unity, tested headless): made once from all cells of a hull, read chunk by
  chunk by the mesher. So a detail never depends on the chunk grid, and every view of a ship shows the same one.
  - *Bells* (`EngineGroups`): blocks that share a side are one engine. The bell sits on the largest full rectangle of blocks that are
    open astern, and `ShipExhausts` takes the same rectangle, so the plume starts in the throat. An engine block with a shape is a gun
    and has neither. The giant ships' engines are bells built of many blocks: they keep those and get no second one.
  - *Outside* (`HullCellGrid.Outdoors`): the cell in front of a face has a free straight way out of the hull in at least three of the
    six directions. A cabin with an open hatch or a hole in a wreck has fewer.
  - *Plates*: whole cubes of iron wall, metal panel, iron, aluminium or titanium. Steel wall and steel floor carry none, their
    pictures have a motif. A side is cut into fields with shifted joints, counted from the middle of the hull outward, so left mirrors right; 72 % of the fields
    have a plate, on big hulls half of that. No plate lies under a poster, on glass, before or beside a door or an open hatch, or behind a bell.
  - *Belly* (`HullCellGrid.Belly`, `WearsHullBelow`): a room's floor is laid in the room's own material, and that block is the ship's outside as
    well. Its lower side is drawn as painted iron wall, on every level: the mesher only rewrites the picture of the face, so it
    costs no vertex. Raised plates lie on it too. It holds for an undyed whole block of `medbay_panel`, `lab_panel`, `cargo_floor`,
    `engine_panel`, `metal_panel` or `steel_floor` under a room, and for the same block where that floor runs on under a wall. A dyed floor, a floor on top of hull blocks, a poster's place, stations and big hulls keep
    their picture, and the ship editor shows the blocks as they were laid.
- **The faces** (`HullDetailGeometry.cs`): a plate stands 0.12 off the hull, on top only 0.05, because people walk there. The bell
  stands behind the engine block, which stays a cube in a plain dark casing (`ChunkMesher.WearCasing`), so its collider and its neighbours do not change.
- **The mesher** (`Scripts/ChunkMesher.HullDetail.cs`): the chunk with a detail's lowest block draws the whole detail. All details
  use the plain piece of their tile, without rivets or seams, so nothing is stretched. `PaintDyedPlate` paints a dyed iron wall
  the way the ship's own colour is painted, at twice the colour's own value (`HullDyeLift`), because the tile below it is dark. A wall a
  player dyed is about as bright as before this rule and has more colour. Without a plan (a base, a planet) a dyed wall is what it was.
- **The callers** (`Scripts/HullDetails.cs`): `PlanFor` for a ship's cells, `LandedHullDetails` for parked ships (a new poster or a new
  block meshes only the chunks that change), `StructureHullDetails` for stations and wrecks (the plan is made on a worker; after a block is changed,
  the details beside it go until the structure is next built as a whole), `EditorHullDetails` for the ship editor.
- **Standing ships** (#4891: crashed on a planet, parked in the giant carrier; `ChunkMesher.StandingBells.cs`,
  `Client.Core/Hulls/StandingEngines.cs`). They are world blocks and have no plan. The server stores in each of their engine blocks the side its
  exhaust leaves through (`StandingShipEngines`), and touching blocks with the same side are one engine, by the same rule as in flight
  (`EngineGroups`), across chunk borders too. The chunk with the engine's lowest block draws the bell, turned by `EngineFrame`. A block behind the
  engine takes the bell away, a mined engine block makes it smaller. The throat is dark, because a wreck has no power, unless somebody
  gave the block a glow. An engine block without a side is somebody's building block and stays the plain cube. Where a hull's plan draws the
  bell already (a parked ship seen from outside the wreck) there is no second one. Raised plates are not drawn on standing ships.
  An edit where chunks meet in an edge or corner re-meshes the diagonal chunks too when an engine is beside it (`MarkBellReachDirty`).

**Tiers.** High: round bells with soft edges, plates with soft edges in four patterns. Medium: the same bells, plates with hard sides, no
second sheet. Low and the browser: bells with hard edges, half of the plates, no slats. Potato: a plain ring for a bell and the old flat panels instead of plates;
only the escort cruiser, which never had the flat panels, stays plain there (`HullDetailOptions.FlatPanels`). On every level a bell is closed from its foot to its throat.
A new level counts from the next time a ship is built.

**Cost.** Vertices of a whole hull with its cabin, counted with the real mesher:

| Hull | Bells | Plates High and Medium / Low | Plain hull on High | High | Medium | Low, browser | Potato |
|---|---|---|---|---|---|---|---|
| starter | 2 | 16 / 8 | 7 979 | 9 731 | 9 247 | 5 289 | 5 041 |
| scout | 2 | 9 / 6 | 5 234 | 6 582 | 6 390 | 3 526 | 3 290 |
| courier | 2 | 16 / 8 | 6 822 | 8 598 | 8 114 | 4 724 | 4 580 |
| corvette | 2 | 12 / 6 | 8 705 | 10 173 | 9 845 | 5 725 | 5 625 |
| hauler | 2 | 14 / 7 | 7 016 | 8 608 | 8 196 | 5 670 | 5 570 |
| thunderbolt | 2 | 31 / 17 | 14 968 | 17 408 | 16 484 | 9 098 | 8 930 |
| deathblock | 2 | 51 / 26 | 16 580 | 19 972 | 18 696 | 10 348 | 10 332 |
| hammerhead | 4 | 58 / 30 | 18 850 | 23 158 | 21 894 | 13 382 | 13 170 |
| Guard Fighter | 2 | 26 / 14 | not counted | 6 862 | 5 994 | 4 854 | 4 450 |
| Guardian drone | 2 | 6 / 4 | 3 734 | 5 166 | 4 926 | 2 854 | 2 542 |
| commander drone | 4 | 49 / 25 | 2 790 | 7 562 | 6 214 | 4 474 | 3 270 |
| Guardian UFO | 2 | 8 / 4 | 6 898 | 8 530 | 8 298 | 4 986 | 4 674 |
| hunter shuttle | 2 | 10 / 5 | 5 016 | 6 892 | 6 520 | 3 652 | 3 344 |
| escort cruiser, near | 0 | 406 / 203 | 96 636 | 120 868 | 109 896 | 94 910 | 89 710 |
| Worst scene | | | 206 044 | 294 036 | 264 752 | 196 758 | 179 302 |

"Worst scene" is a hammerhead with three more as traders, eight commander drones, three UFOs and the escort cruiser. The ceiling for
a ship a player flies is 25 000 on High. Bells and plates add nothing to the hull's collider. A plan takes about a millisecond for a
ship and up to 60 ms for a giant ship, on a worker.

**Known limits.** Far hulls (`SpaceView.HullLod.cs`) keep their plain skin without plates and bells. A plate has one material and one
colour, so a hull of many small colour fields has few. Bells, plates and bellies were looked at in rendered
pictures of the ships on High and Low, not yet in the running game.

## Frame cost

### The look as it is now

Frame times on a laptop, preset High, 1600 × 900, median of three runs each, before and after the look package of #4612:

| Scene | Before | Now |
|---|---|---|
| Ship cabin | 16.3 ms | 18.6 ms |
| Walking | 19.7 ms | 24.4 ms |
| Open land | 26.8 ms | 30.7 ms |

Medium, Low, Potato and the browser were not measured. The material up close (§4), the clean air, the night's rim, the range layers, the thin glow and
the finer cloud light (§1, §10, §20) came after this table and are not measured yet; `neardetail`, `cleanair`, `nightrim`, `rangelayers`,
`thinglow`, `cloudlight`, `weatherbits` (the weather's particles, §26), `critters` (the modelled small creatures, §7), `bigplanet` (the great body of the sky), `smallmoons` (the discs beside it) and `fargroves` (the far trees in their woods, §19)
switch each of them off for a comparison (`PerfProbe`, `-lookOff`), and so do `lakeice` and `frostpoints` (§4). What High pays for on top of Medium and Low is in the table at
the top of this doc; the cheap paths of Low, Potato and the browser are part of each section.
`growthforms` takes away the bodies of the growth forms (`data/growth.json`), which `growth` (the ground cover in groups) and
`plants` (every plant body) do not answer; it leaves gaps near the eye and is for measuring only. `nearshadows` now also keeps the
camera's own chunk out of the shadow map, so it saves a little more than in older runs.

⚠ The long sweep on High of the second look round (December 2026) counts only up to `clouds`: after it rain set in, night fell and a
creature killed the player, so the later parts were measured in the ship's cabin. Since then a sweep holds its scene.

The measurements below are older than the look package. They are kept because they show what the parts of a frame cost
against each other and where the processor's time goes; read their absolute numbers with that in mind.

### Against the look before 2026-11-23

Measured 2026-11-23 (#3947) with PerfProbe on the release builds v2026.11.26 (before the look) and v2026.11.27 (the look),
one run each, seed 424242, 30 s idle + 30 s walk, quiet machine. ⚠ Both builds predate #3954, so the probe sampled the
prologue's camera flight, not the player's view: the comparison is fair (the same scene on both sides), the absolute
numbers are not the cost in play.

**Desktop** — reference laptop (Ryzen 9 PRO 7940HS, RTX 2000 Ada Laptop GPU, Direct3D 12), view distance 8, VSync on;
idle phase, GPU p90 and main-thread p50:

| Preset | v2026.11.26 | v2026.11.27 |
|---|---|---|
| Potato | 60 fps · GPU 3.1 ms · main 5.4 ms | 60 fps · GPU 3.9 ms · main 5.5 ms |
| Low | 60 fps · GPU 5.5 ms · main 5.5 ms | 60 fps · GPU 8.9 ms · main 5.7 ms |
| Medium | 60 fps · GPU 13.7 ms · main 6.4 ms | 40 fps · GPU 19.6 ms · main 10.6 ms |
| High | 37 fps · GPU 24.4 ms · main 7.3 ms | 28 fps · GPU 34.2 ms · main 15.9 ms |

Walking: Medium 55 → 43 fps, High 35 → 30 fps; Potato and Low stay at 60. So Potato and Low keep their frame rate; on
Medium and High the look costs about 40 % more GPU time and nearly twice the main-thread time — Medium and High are where
the near drawers (crown clusters, grass clumps, plant bodies) run. This laptop calibrates itself to Medium, so it drops
from 60 to about 40 fps there. The extra cost was accepted (2026-11-23); no optimisation is planned for it.

**Browser** — headless Chromium on the same laptop (it renders on the Radeon 780M integrated GPU through ANGLE/D3D11),
view distance 3, the browser's 60 fps cap, no GPU timer: Potato and Low, WebGPU and WebGL 2, 58–60 fps idle and 53–57 fps
walking on both builds, differences within run-to-run noise. No new console error; WebGL 2 logs the same 187 shader
warm-up warnings as v2026.11.26 (all before the join). The preset stays at Low (#3946), where v2026.11.26 still rose to
Medium. At the cap these numbers show that the frame fits, not how much room is left.

The block shader reads one texture more than before (the plants' far atlas), and the browser limits textures per shader;
the browser runs above logged no shader or texture error on WebGPU or WebGL 2. #3947 was closed on 2026-11-23.

### In the play view, and where the processor's time goes (2026-11-26, epic #4051)

Measured again with PerfProbe after #3954 — the player's view, not the prologue — on the same laptop: 16 logical
processors, Direct3D 12, view distance 8, VSync at 60 Hz, seed 424242, a quiet machine. The game fills the laptop's own
panel: **3840 × 2400**, with MSAA 4× on High, 2× on Medium, and render scale 0.75 without MSAA on Potato. A 1080p
display has less than a quarter of those pixels, so the GPU times below are this panel's, not a typical player's.
"Idle" stands where the player spawns, aboard the starter ship, after the view has settled; one run each unless a range
is given.

| Preset | Before (main `a061a77f`) | After this package |
|---|---|---|
| Potato | 60 fps · GPU 4.0 ms · main 4.2 ms · render 1.7 ms | 60 fps · GPU 4.0 ms · main 4.1 ms · render 2.0 ms |
| Medium | 40 fps · GPU 19.6 ms · main 9.9 ms · render 3.1 ms | 40 fps · GPU 18.8 ms · main 7.5 ms · render 3.1 ms |
| High | 27–28 fps · GPU 33.6–34.0 ms · main 13.4–13.8 ms · render 5.8 ms (two runs) | 28–30 fps · GPU 30.6–32.9 ms · main 10.4–13.1 ms, median 11.2 · render 5.0–6.1 ms (five runs) |

(GPU and main thread are medians; the main thread's time excludes its wait for the picture to be shown.) On Medium and
High the graphics card is the limit on this panel, so the frame rate barely moves; the GPU time itself swings by about
1.5 ms between runs. The main thread lost about a quarter of its work on Medium and a sixth on High. What the package
bought shows where the processor is the limit — in how fast the world appears:

| High, view distance 8 | Rule before (four builds a frame) | This package |
|---|---|---|
| The loading veil lifts after | 13.1 s | 11.3 s |
| The view is fully meshed after | 17.6 s | 9.8 s |
| Walking: a chunk waits for its first mesh — median / 90th percentile / longest | 0.9 s / 2.9–4.4 s / 9.5 s | 0.2 s / 0.8 s / 1.2 s |
| Cores the mesher keeps busy while the view fills | 1.4 | 3.3 |
| The far view (1024 blocks, 104 patches) is complete after | 10.0–10.4 s (one worker) | 7.3–8.4 s (three workers) |

Both columns come from the same build: PerfProbe's `-perfFeature meshbudget=frame,loadbudget=off` runs the rule before
(#4045). The view's last chunk arrives after about 8 s — that is the server's stream, the floor for any client. Medium:
veil 11.3 s, meshed 9.9 s, a chunk waits 0.15 s (median) and 0.55 s (90th percentile) while walking. Potato: veil 9.5 s,
meshed 8.0 s (10.1 s with the rule before), 0.05 s and 0.08 s (0.22 s and 0.55 s before).

Where the main thread's time went on High, from profiler captures of a Development player (their absolute times are
higher than a release player's):

- **The near drawers.** Before, each of the five drawers ran an `Update()` on every loaded chunk that had data for it:
  2150 calls a frame, 4.6 ms. Now one pass walks the chunks in reach (#4046): 2.2–3.1 ms with 86–130 chunks in reach,
  and nothing on Potato and Low. What is left is handing the instanced calls to the engine.
- **The far view's `Update()`**: 2.6 ms → 0.1 ms. Its column mask asked the world generator for every drawn chunk's
  surface four times a second, and the generator's calibration lookup allocated on every call (#4052).
- **Allocations on the main thread**: 38 300 a second → 6 300 (3.0 → 1.6 MB a second); the far view's share fell from
  32 700 a second to 130.
- **The chunk pass** (uploads and the copies a dispatch makes): about 1 ms per frame while walking, unchanged per chunk;
  an upload takes 0.3–0.6 ms, a large one 3 ms.
- **Receiving chunks**: 0.13–0.26 ms per frame while walking, of which the envelope's decode is 0.02 ms — measured and
  left on the main thread (#4047).

A chunk's geometry takes the mesher about 1 ms on its thread when the chunk is air or rock (the median) and 30–45 ms
when it is full of surface detail (the 90th percentile; the longest took 130 ms).

**Graphics Jobs** (#4049), the same code built with and without them, main-thread and render-thread medians, idle:

| | Direct3D 12 (native jobs, split threading) | Direct3D 11 (legacy jobs) |
|---|---|---|
| High | main 10.8 → 7.8 ms · render 5.6 → 1.7 ms | main 12.0 → 8.1 ms · render 4.2 → 4.4 ms |
| Medium | main 7.5 → 5.9 ms · render 3.1 → 1.4 ms | — |
| Potato | main 4.1 → 2.9 ms · render 2.0 → 0.7 ms | main 3.9 → 3.3 ms · render 1.0 → 1.1 ms |
| Potato held to four logical processors | main 4.3 → 4.5 ms; walking 55 → 52 fps; the world ready after 14.1 → 15.2 s | — |

No extra long frames in any run. They win on a large machine on both graphics APIs — the measurement of 2026-09-04 that
switched them off no longer holds — but the one run on four logical processors showed no gain, and Potato exists for
such machines; Linux is unmeasured. They stay off until a real small machine has been checked (`BuildScript.cs` carries
the numbers; `BBS_GRAPHICS_JOBS=1` builds a player with them).

Not measured here: the far view's 2048-block range, the browser, Linux, and any machine but this one.

### The near drawers' instance data on the graphics card (2026-11-27, #4046 part b)

After the one pass per frame, what was left of the detail pass was the hand-over itself: every instanced call
(`Graphics.DrawMeshInstanced`) copied its matrices and per-instance vectors to the engine again each frame, although a
chunk bakes them once per mesh build. Now a batch uploads them once into a structured buffer (`Scripts/GpuInstances.cs`)
and a frame only names that buffer (`Graphics.RenderMeshPrimitives`); the shaders of the five drawers read the
instance in their procedural instancing variant (`Shaders/GpuInstances.hlsl` — the pipeline's instancing header turns
the instanced properties into plain variables there, so a pass only has to fill them and the object matrices). The
arrays stay: they draw on a graphics API without structured buffers in a vertex shader, with the start option
`-instanceArrays`, and for a chunk of tufts that crossed the world's seam until its next mesh.

Same laptop, a 1600 × 900 window this time, Direct3D 12, view distance 8, seed 424242, a fresh probe world per run,
one run each; "before" is the same build with `-perfFeature instances=arrays`:

| | High: arrays | High: buffers | Medium: arrays | Medium: buffers |
|---|---|---|---|---|
| Detail pass, idle (129 chunks in reach) | 2.70 ms | 1.45 ms | 1.64 ms | 0.73 ms |
| Detail pass, walking (80–83 chunks) | 2.02 ms | 1.14 ms | 0.87 ms | 0.54 ms |
| Detail pass, outdoors (86 chunks) | 2.39 ms | 1.32 ms | 0.97 ms | 0.69 ms |
| Main thread, idle (median) | 11.5 ms | 9.5 ms | 7.9 ms | 6.4 ms |
| Main thread, outdoors | 11.8 ms | 10.1 ms | 8.5 ms | 7.6 ms |
| Render thread, idle / outdoors | 5.7 / 6.0 ms | 6.8 / 6.6 ms | 3.6 / 4.5 ms | 3.8 / 4.5 ms |
| GPU, idle / outdoors | 12.1 / 12.0 ms | 12.5 / 12.0 ms | 7.6 / 7.0 ms | 7.9 / 7.1 ms |
| Frame rate, idle / outdoors | 72 / 70 | 72 / 71 | 105 / 101 | 108 / 102 |

- **The main thread** loses 1.7–1.9 ms on High and 0.9–1.6 ms on Medium. The frame rate does not move: the graphics
  card sets it here.
- **The render thread** takes 0.7–1.1 ms more on High in these single runs and nothing more on Medium. It stays well
  under the main thread. Not explained; a guess is the buffer each draw binds, in every pass.
- **What is left** of the detail pass is the calls themselves: about 1200 buffer draws a frame on High outdoors (480
  on Medium), one per chunk, drawer and mesh. Fewer draws — one buffer per mesh across chunks — would be the next step;
  not built.
- **The same picture, in numbers.** At the end of the outdoor phase the probe compares three frames in a row
  (`PerfProbe.Instances.cs`): drawn from the buffers, from the arrays, from the buffers again. Buffers and arrays differ
  by 0.22 % of full scale on High (1.0 % of the pixels moved by more than 16 of 255) and 0.17 % on Medium (0.6 %); two
  buffer frames differ by 0.37 % (1.6 %) and 0.23 % (0.9 %) — wind and sky alone. The way of drawing changes less than
  one frame of wind does. Nobody has looked at the picture.
- A buffer draw is culled as a whole by the box of its instances, per camera and shadow cascade; an array draw never
  was. Potato, Low and the browser draw none of this.

### What High's GPU time is made of (2026-11-26, #4050)

A sweep with PerfProbe's `-perfFeature` switches: desktop High on the same laptop and panel (3840 × 2400, MSAA 4×),
standing still on open ground beside a wood (the probe's outdoor phase, seed 424242, at 28 / 90 / 80), one cost-bearing
part switched off per run, 15 s each. The two runs without a switch, first and last of the series, read 27.4 and
27.6 ms, so a difference of half a millisecond is real here.

| Switched off (or changed) | GPU time, median | Saved | Frame rate |
|---|---|---|---|
| nothing | 27.5 ms | — | 33 fps |
| render scale 0.5 — a quarter of the pixels | 12.2 ms | 15.3 ms (56 %) | 59 fps |
| every shadow (`shadowdist=0`) | 19.2 ms | 8.3 ms (30 %) | 40 fps |
| the near crown clusters (`crowns`) | 23.6 ms | 3.9 ms (14 %), and 1.2 ms of the main thread | 37 fps |
| ambient occlusion (`ssao`) | 23.9 ms | 3.6 ms (13 %) | 36 fps |
| volumetric light (`volumetric`) | 24.0 ms | 3.5 ms (13 %) | 36 fps |
| MSAA 4× → none (`msaa=1`) | 24.7 ms | 2.8 ms (10 %) | 36 fps |
| every post effect (`post`) | 25.4 ms | 2.1 ms (8 %) | 35 fps |
| Medium's shadow tier: 70 m, two cascades (`shadowdist=70,cascades=2`) | 25.6 ms | 1.9 ms (7 %) | 35 fps |
| crowns and plants cast no shadow of their own (`nearshadows`) | 26.4 ms | 1.1 ms | 34 fps |
| the sun's soft shadow with 9 taps instead of 16 (`sunshadow=pipeline`) | 26.9 ms | 0.6 ms | 34 fps |
| the visor HUD's camera and composite (`visor`) | 27.2 ms | 0.3 ms | — |
| relief, plant bodies, grass clumps, the grass carpet | 27.3–27.6 ms | under 0.3 ms each at this spot | — |

The savings overlap (the crowns' share includes their shadows), so they do not add up to the frame.

What the table says:

- **The pixel count is the largest single item.** From the two resolutions, about 20 ms of the 27.5 scale with the
  pixels and about 7 ms do not (an estimate from two points: `27.5 = a + b`, `12.2 = a + b / 4`). The same picture on a
  1080p display would then need about 12 ms, on 2560 × 1440 about 15 ms — an estimate, not a measurement. High is limited
  by the graphics card on this laptop because its panel has 9.2 million pixels, more than four 1080p screens.
- **Shadows are the largest effect**, 8.3 ms. Neither their reach nor their softness is the bulk of it: Medium's reach
  and cascade count save 1.9 ms, the smaller soft-shadow kernel 0.6 ms. The rest is drawing the casters into the shadow
  map and sampling it; the shadow map's size on its own was not swept.
- **Ambient occlusion, volumetric light and the near crowns** cost about 3.5–4 ms each; MSAA about 3 ms; all post
  effects together 2 ms.
- The spot is a wood's edge: crowns in reach, little meadow. The carpet and the clumps therefore read as free here; on a
  meadow they are not, and that picture was not measured.
- The visor's second camera is cheap (0.3 ms, the glow and the composite included). It did record the full
  ambient-occlusion pass, since no renderer was set for it and the pipeline's default is the one of High, but over an
  empty depth that pass costs next to nothing. Since 2026-12-25 it takes the renderer without ambient occlusion and looks
  for no shadow casters (`VisorUrpCompositor.KeepPlain`).

The options that follow, each a decision about the look and none built here, are listed on issue #4050.
