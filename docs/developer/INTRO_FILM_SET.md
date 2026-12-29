# The landscape set of the start film (#4770)

The second half of the first-start film (shots 5 to 9, [CUTSCENES.md](CUTSCENES.md)) plays on the ground: a shore at sunrise, a meadow,
a landing, a small town at blue hour. There is no server and no world at that moment, so the film brings its own piece of one: a baked
set of blocks, drawn live by the game's mesher and shaders. It is not a video and not a picture. It tells nothing of the story.

## What is in it

`client/FilmSet/shore.bytes` is a piece of the showcase planet, the world behind the menu and the film's space shots
(`ShowcaseMotif`: seed 32, body `showcase-p1`, type `varied`), as the real generator made it, plus a town built by the settlement
planner and one bush on a rock in the water for the camera to rise from behind (`FilmViews.Dressing`). Two things are put right while
baking: the giant tree behind the town is taken out (`FilmSetBaker.FellTheGiant`; its trunk lies outside the piece and only its crown
would hang in the sky), and plants that lost their ground to the town are cleared (`FilmGrowth.Loose`).

- **By name, not by number.** The file holds a table of block keys and, per chunk, indices into it, with form, dye and glow where a
  cell has them. Block ids may shift and the terrain of new worlds may change; the film's land stays as it was baked.
- **A key that is gone** is replaced by one of its sort (`FilmSetBlocks.Replacement`): leaves by `tree_leaves`, logs, wood and planks by
  `wood_log`, water by `water`, small plants by nothing, everything else by `stone`. The film still plays, and `FilmSetTests` fails with
  the names, so that somebody bakes again.
- **The town is a layer of its own.** The same land is shown without it in the shore shots and with it in the last one. Its lamps carry
  a step, 1 to 8: at step 0 it stands dark. The lamp that opens a step is always one the camera sees. Six wall lanterns were added to the
  planner's 23 lamps. The windows of the four houses at the water light up with their house's first lamp: the glass (frosted, a lamp behind it
  does not show) gives way to a plain block that glows in a deep orange, which the picture bleaches to lamp light.
  The roofs are warm tiles instead of blue (`FilmTownBuilder`).
- **The world's looks** (colours of sky, water and plants, mist, clouds, air, sea level) are stored in the head of the file.

`FilmSetFile` reads and writes it (deflated; a damaged file is an `InvalidDataException`, and the film then stays in space).

## Place

North is +z, blocks are world blocks, the sea's top water cell is y 74.

| What | Where |
|---|---|
| Lagoon, open water with lilies and two green islets | x 930 to 975, z 150 to 195 |
| Beach, flat; landing place | x 930 to 985, z 200 to 240; `FilmViews.Landing`, the middle of the ship, 3 blocks above the sand |
| Forest and basalt hill | x from 984, z from 256; hill about 1040, 235 |
| Meadow with the animal, sea to the west and north | `FilmViews.Animal` |
| Town (`village_grown_2`, village, seed 7, 9 buildings, 29 lamps) | x 938 to 982, z 232 to 276, its water side to the north |
| Sunrise, sunset | 20° left of north; 20° left of south (`SunriseYaw`, `SunsetYaw`) |

## The shape follows the cameras

The shots are `IntroFilm.Surface` (`GroundShots`); `FilmViews.All` holds a few more fixed cameras of them. The baker takes every shot's
camera each quarter second, and its held one, casts its picture over the land (every screen from 4:3 to 21:9) and keeps the chunk
columns they see: up to 144 blocks away for the full set, up to 80 for the small one (`Reach`, `SmallReach`). Of a column it keeps the
chunks from just under the visible surface to the top of the crowns. Each kept column gets its neighbours as a margin, stored and not
drawn, so that the mesher has right faces and light at the seam.

What lies beyond is the game's far land (`FarTerrainView`), grown from the same seed: hills, the sea to the horizon, and the haze that
closes over it. `FilmSetTests.TheWatersEdge_IsWhereTheFarLandPutsIt` says so when a new terrain generation no longer fits the baked
land; then bake again.

## Commands

From the root of the repository:

```bash
dotnet run --project src/BlocksBeyondTheStars.Tools -c Release -- filmset bake
dotnet run --project src/BlocksBeyondTheStars.Tools -c Release -- filmset check
dotnet run --project src/BlocksBeyondTheStars.Tools -c Release -- filmset view 950.5,81,168.2,10,8,45 [--town] [--small] [--aspect 2.33]
dotnet run --project src/BlocksBeyondTheStars.Tools -c Release -- filmset ground "944,219;988,274"
```

- `bake` writes the file. `--disc x,z,r` takes a round piece instead of the cameras' view, to look for new places.
- `check` puts every camera into the full and the small set on three screens. `!!` marks one that stands in a block or sees the edge of the set.
- `view x,y,z,yaw,pitch,lens` answers for one camera and draws the picture in letters: `#` ground, `~` water, `%` leaves, `"` plants, `H` town,
  `=` and `-` the far land and the far sea. Yaw 0 looks north, plus turns to the right; the lens is the vertical angle.
- `ground` lists what stands on a place, from the top down.

**Moving a camera:** change the shot in `GroundShots` (and its view in `FilmViews`), run `view`, then `bake`, then `check`, then `IntroFilmGroundTests`.

## Framing in numbers

`FilmFraming` casts a grid of rays from a camera into the set and reports the share of sky, sea, land, leaves, plants and town, how
much of the picture is far land, the nearest thing, where the far land begins (`EdgeSeen(blocks)`) and what the camera stands in.
`Between(eye, ship)` says what hides something that has to be in the picture. A plant counts as a whole block, so its share is
too high rather than too low.

## Light

A shot on the ground takes a `FilmDaylight`: an hour that moves with the shot, clouds, wind, and a share of the world's mist. It makes
the `WorldEnvironment` a server would send, and the client's own `Sky` does the rest.

| Table | Hour (0.25 sunrise, 0.75 sunset) | For |
|---|---|---|
| `Descent` | 0.285 | through the clouds |
| `Sunrise` | 0.268 to 0.272 | shore, meadow |
| `Landing` | 0.278 to 0.281 | dust and steam against the low sun |
| `BlueHour` | 0.785 to 0.815 | the town's lamps, then the stars |

## The stage in the client

`FilmLandscape` is the set as a stage. It knows no shot; `FilmGroundStage` plays them in it ([CUTSCENES.md](CUTSCENES.md) § "The first-start film").

1. `new FilmSetReading(shell)` reads the file, asks for the measures of the far land and paints the pictures of the clouds
   (`Clouds.PaintAhead`), all on workers. The film starts it under the
   studio logo, so most of it is done when the first picture comes. `new FilmLandscape(shell, root, camera, reading)` takes it over.
2. `Step(seconds)` once per frame, with the length of the last frame, until `Ready` or `Failed`; `Progress` runs from 0 to 1. A slice takes 4 to
   10 ms: more on a machine whose frames are long anyway, so that it is ready in time there too. The land is meshed on workers by
   `ChunkMesher.BuildGeometry` and uploaded in small slices, with crowns, grass, water, clouds, stars and ring from the parts a real world
   uses (`WorldRig`).
3. `Draw(light, share, town)` once per frame of a shot, after the camera stands. `town` is `NoTown`, 0 (dark) or the number of steps that are
   lit. While `Settled` is false (the first two frames) the views start: keep the picture white. The descent's cloud does that.
   `NeedsDark` says that the views have not been started yet. While the set is open the camera asks for a copy of the drawn picture
   (`requiresColorOption`): the water shows its bed and mirrors the shore from it, and both are black without.
4. `Leave()` at the end or on a skip, in any state. It destroys everything and puts the shader globals, the fog, the ambient light and
   the camera back (`ShaderGlobalsKeeper`), so the first real world starts untouched.

The mesher and the views need a game to ask. `GameBootstrap.FilmGame` gives them an inactive one, with the set as its world and without a
network, a player or a server.

| Preset | Set |
|---|---|
| High, Medium | full, far land to 1024 blocks |
| Low | small, far land to 512 blocks |
| Potato, browser | none; the film ends in orbit |

If the set is not ready when the film asks, the film stays in space. Nothing waits.

**Files.** `scripts/sync-client-libs` copies `client/FilmSet/*.bytes` to `StreamingAssets/film_set/`. `BuildScript` takes that folder
out of a WebGL build again, so the browser's first download does not grow. In the editor the stage reads the tracked file.

## Numbers

| | Full | Small |
|---|---|---|
| Chunk columns drawn | 330 | 178 |
| Chunks drawn | 795 | 403 |
| Open faces of ground and crowns, the town not counted | 263,000 | 129,000 |

The file has 324 KB with 1,079 chunks, 115 blocks and 6,249 cells of the town. Baking takes about 8 s. The measures of the whole world that the far land
asks for first take about 1.7 s on a worker. An open face is two triangles at most, before the mesher joins flat ones and before it adds
grass, bent leaves and rounded edges: the stage counted 2.4 million triangles in 943 chunks for the full set and 1.3 million in 532 for the
small one, ready 6 s after the film began (editor, development machine). It writes these numbers to the log (`[FilmSet] ready`), with the
opening step (about 1 to 2 s, under the black before the first picture: it paints the blocks' pictures) and the longest later one (about 0.1 s). `[Film]` says how long the film ran, which
ending it took and what its longest frame was.

## Not checked

The framing, the seam and the content are proved by calculation, and the full set was looked at in still pictures of the editor (High and
Medium, 16:9). How long it takes to build in a player on a weak machine and what it costs per picture was not measured. The far land plans again while the camera comes down,
as it does for a player in flight. The set has no indirect light and no biome sound.

## Tests

Client.Tests: `FilmSetTests` (keys, replacement, file, town steps, cameras, animal, landing place, seam, packaging), `FilmFramingTests` (the rays),
`FilmLandscapeWiringTests` (what the stage changes it puts back).
