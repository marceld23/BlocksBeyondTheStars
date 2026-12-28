# Bases and teleports — several bases, discovery, settlers, yield, teleporter places

**Status:** implemented 2026-10-29 (epic #2992: #2993–#2999); base landing pads 2026-11-01 (epic #3074, §8). How the second generation of player bases and the teleporter's
destinations work, and why they are built this way. The base *air* (core zone, sealed rooms, the shared air engine) is
[BASE_LIFE_SUPPORT.md](BASE_LIFE_SUPPORT.md); the player-facing rules are in the user manual (*Bases*, *Suit teleporter*,
*Map markers*, *Scanning*).

## 1. Coordinates (#2993)

The client's scene position runs on unbounded as the player laps a round world (`GameBootstrap.PlayerPosition`), so every
readout wraps it back first: `Client.Core/CoordinateText` turns a scene position into the world's own block cell — X into
`[0, circumference)`, Z into the latitude band (`WorldConstants.WrapX/WrapZ`), Y floored — and prints
`X 812 · Y 71 · Z -1904` with invariant digits. Three places use it: the planet map's info box, the opt-in HUD line under the
clock (`ClientSettings.ShowCoordinates`, default off; `HudUi.Coordinates.cs`) and the local chat command `/pos`
(`ChatUi.PositionLine`). All three stay silent aboard, in a station, in space and on a spacewalk — those scenes share their
interior coordinates.

Map markers used to be stored with the waypoint's scene X/Z as sent. `GameServer.HandleMarkerAction` now wraps a set or a
ping into the canonical range and normalises the player's markers on the current world whenever they list or set one.

**Names (#4732).** A base nobody named is stored as `<owner>'s Base` and a wreck on a planet as `Wreck of the <sign>`,
`Derelict <sign>` or `Guardian <sign>`: English texts that saves and other rules read. They never change in the save. Where a
name leaves the server, `GameServerCoinedNames.cs` turns it into the receiver's language (`CoinedNames` in Shared knows the
forms, the keys are `srv.base.name_of` and `srv.wreck.name_*`). A name somebody typed goes out as typed — also one that
only looks like a default name (`Dragon's Base` of a player called Alex): the server compares it with the owner of the base. A
rename card sent back with the shown default name leaves the stored one alone.

## 2. Teleporter places (#2994) and the Quantum Teleporter (#2995)

Three teleport systems exist side by side; the numbers live in `Shared/Definitions/TeleportRules` so the server's gates and
the client's cost labels can never drift apart.

| System | Reach | Cost |
|---|---|---|
| Beam pads (`beam_block`) | pad → pad, own and allied, same body | 6 energy, 6 s |
| Suit teleporter | ship, an ally on this body, and **the places of this body** | 10 energy, 30 s |
| Quantum Teleporter | everything above, plus **a free point** (typed X/Z or the map waypoint) | fixed places 10 / 30 s, free point 20 energy / 60 s |

The cooldown is shared by every teleporter jump (`_teleportCooldown`); the pads keep their own.

**`TeleportToPointIntent { Kind, X, Y, Z, TargetId }`** (NetCodec 310) carries one jump. The client only *names* the place;
`GameServerTeleportPoints.TryResolveTeleportPoint` finds it and checks it:

| Kind | Found by | Allowed when | Arrival |
|---|---|---|---|
| `base` | the core's canonical cell on this body | own, an ally's or crew mate's (admins: any) | beside the core (`ArrivalBeside`: 8 neighbour columns, a floor and two clear cells), else on top |
| `beam` | the pad's cell | `CanUseBeam` (owner / ally / admin) | `BeamArrivalSpot` (on the pad, climbing out of a low ceiling) |
| `beacon` | the beacon's cell | own, an ally's or crew mate's (admins: any) | beside it |
| `marker` | the marker id — `MarkerSystem.FindJumpMarker`: own markers on this body or markers an ally shared | on ground the player explored (the planet map's cells, `ExploredByPlayer`); elsewhere only with the Quantum Teleporter, at its free-jump price | `SurfaceSpot` of the wrapped column; refused over lava |
| `coords` / `waypoint` | X/Z, wrapped | Quantum Teleporter in the inventory | `SurfaceSpot`; refused over lava or above the build height (`@srv.tp.unsafe`) |

Pings, VEGA's story flags and wish marks are not saved markers, so `FindJumpMarker` can never return them. A marker is a
point the player picked on the map, so without the explored-ground rule the suit teleporter would be a free jump in disguise.
Of several bases, "the base a thing belongs to" is one rule everywhere (`BaseOwnsCell`/`BaseCountingCell`): another base of
the partner group takes a thing only where its own index would count it. The snap rides the
`RespawnNotice` channel like every server teleport (a plain position update is discarded by the client), and the ground is
streamed ahead (`StreamFootingNow`). A ship guest is refused like for every teleport (`RefusedForGuest`). The intent is not
pause-whitelisted: the picker does not hold the world.

**Why a second tier:** typed coordinates for everyone would make the pad network and the beacons pointless and skip the
exploration. The Quantum Teleporter is late (blueprint after `suit_teleporter` and `quantum_scanner`; the recipe consumes the
suit teleporter), dearer and slower to recharge; the map waypoint is its kid-friendly path (click on the map, jump).

Client: `TeleporterUi` (sections, nearest first, at most 8 rows per kind; `TeleporterUi.Places.cs`) opens for either device
(`TeleportRules.IsTeleporter`).

## 3. Several bases per world (#2996)

`GameRules.BasesPerWorld` (1/2/3/5/8/12, default 5; `--bases-per-world` takes only these steps) replaces the one-base rule in the placement rule
`BaseCoreRule`. The `base_claim` table was always keyed by the core cell, so no schema change was needed. What several bases
needed (`GameServerBasesMulti.cs`):

- **One base per thing.** A bed, post, crate or machine inside the reach of two bases of one *partner group* (the owner and
  their allies) counts for the base whose core is nearest; ties go to the lower core cell, so the answer never depends on load
  order (`BaseOwnsCell`, applied in the base index and the founding-machine count; `NearestBaseCovering` for the bed and post
  messages). A stranger's base never takes anything — otherwise a core planted beside a yard would pull its beds away.
- **Residents per body.** The server runs every resident, so `BaseRules.ResidentCapPerBody` (32) is shared by one player's
  bases on one body (`BaseResidentRoom`: the per-base cap minus the other bases' saved plans, never below the founder).
- **Addressed by the cell.** `SetBaseNameIntent`, `RequestBaseResidentsIntent` and `BaseResidentList` gained the core cell,
  `NetMapBase` too (additive; a request without a cell takes the player's first base on the body, as an older client expects).

Touching bases need nothing else: protection, walls and the air engine already iterate over every base (the air engine fills
per partner group, the union of their boxes).

## 4. Discovery (#2997)

The base list is filtered per recipient on the server (`SendBases` → `SeesBase`): own and allied (or crew) bases always,
anyone else's only once discovered. Discoveries are saved per player (`PlayerState.DiscoveredBases`, `"body|x|y|z"`). Two ways
in: walking within `BaseRules.DiscoveryRadius` (64 blocks since #3207, horizontal) of a core — checked every 2 s per occupied world in the
`TickBaseVisits` step, which also runs the friendly guests — and a Quantum (tier 3) planet scan of the body
(`DiscoverAllBasesOn`). `NetBase.Relation` tells the client whose base it is (the map's teal / green / amber). An alliance or
crew change re-sends the lists of both players (piggybacked on `RefreshMarkersFor`). Unchanged on purpose: anyone may still
walk into a base and breathe there, and admins keep `/builds` and `/tp base`.

## 5. The planet scan's settlers (#2998)

`PlanetScanResult.Settlers` (`NetPlanetSettler { Name, Bases, Stations, Relation }`, additive with `SettlersKnown` so an older
server shows no block) is built from the server-wide base registry and the player stations' host bodies
(`GameServerPlanetScanSettlers.cs`), sorted most bases → most stations → the viewer → allies → name. Every scanner tier sends
it — it is a count, not a location. `Client.Core/PlanetSettlerText` words it once for the overview card and the Map tab.

## 6. Base and station yield (#2999)

Every base core and every commissioned player station has a **yield store** (`WorldMetadata.BaseYields`, keys
`base:<body>|x|y|z` and `station:<id>`; `Shared/State/BaseYieldStore`). It is **lazy**: whenever the store is read — the core
screen, a collect, the owner's base list — `BaseRules.Accrue` turns the real time since the last read into items, so nothing
ticks while nobody plays and a singleplayer world earns while the game is closed. Rules:

- Rate `BaseRules.YieldPerHour`: 6 per hour plus 2 per resident (base) or crew member aboard (station), at most 8 helpers,
  scaled by `GameRules.BaseYieldPercent` (Off / Half / Normal / Double; `--base-yield` takes only these steps). Every store
  is brought up to now before the rule changes, so a change never pays backwards.
- Capacity 64; a full store does not accrue (it stops — nothing is lost, nobody has to log in daily). A gap is capped at 30
  days and a clock that went back credits nothing. The first read only starts the clock; founding and commissioning start it.
- What: a base gathers its body's **non-rare** ore veins, weighted by density, from the same `SurveyResources` the planet
  scanner reads (fallback stone); a station gathers orbital salvage (`BaseRules.StationYield`). The picks are deterministic per
  store (`PickWeighted` over the store key and a running index), so a crash never changes what lay ready.
- Collect (`YieldIntent` 311 → `YieldStatus` 312): the owner at the core (within reach) or aboard their station; items go into
  the backpack as far as it holds, the rest stays; the metadata is saved right after a collect. The status read is
  pause-whitelisted (the core screen can be opened while a singleplayer world is held). Mining a core hands its rest to the
  owner's backpack when they are on that world; whatever does not fit (or everything, with the owner away) falls to the ground
  at the core as a drop packet.
- **The base jobs bank into it too.** The Lumberjack's woodcutter (§7) and, since #3477, the **gardener** put what no base
  crate takes into the store (`StoreInBaseCore`, never past the capacity; the gardener brings the store up to now first and
  checks the room before it picks — no crate and a full core leave the plant standing). Neither depends on
  `BaseYieldPercent`: it is work, not the core's own gathering.

**Why lazy and not a catch-up like #2269:** the machine catch-up has to *simulate* work (drills dig real blocks), so it runs on
return under a per-tick budget. A yield store only counts, so it can be computed in O(1) at read time — no tick cost at all,
which matters on a Raspberry Pi and in a browser tab. The economy rule "never mint rare metals from nothing" holds: only
common, planet-native ores and salvage — except a Miner base (§7), whose players dug down to the rare veins themselves.

### The gardener's farm around the base (#3477)

A tester turned a drained field beside his base into a garden and asked for a farmer whose harvest pays into the base. The
#1868 gardener worked only crops *inside* the base (`BaseCellInside`); `GameServerBaseGarden.cs` adds the owner's own garden
around it, collected into `BaseIndex.OwnerGarden` at every index rebuild (no cadence of its own):

- **Query.** One `ListBlockEditsMatching` for the crops, `flora_pumpkin` and every fruit id (`_fruitIds`: the tree fruit, the
  Fifi berries) in the core's ±32 (`BaseFocus.LumberjackRadius`) × ±32 (`BaseIndexHalfY`) box, at most 512 rows. A wild
  plant the world generated is never a store row, so the store is the right place to look.
- **Cheap filters first.** Within the 32 disc horizontally, standing and loaded, not regrowing, not already one of the crops
  inside, not settlement-protected, not in a stranger's base zone or pad (`IsBaseProtected` for the owner), not a festival
  deposit, and not a partner base's (`BaseOwnsCell`). Nearest the core first.
- **The owner rule.** A crop or pumpkin counts when the owner is the cell's last editor (`GetBlockAttribution`; planting writes
  the planter and server writes keep it). A fruit counts when the trunk it hangs from — the nearest sapling-kind log within 3
  beside and 8 below, walked down to its foot — stands on a cell the owner edited: a grown sapling's cell keeps its planter,
  a wild tree's root has no editor. At most 48 point lookups per rebuild (roots cached per rebuild), at most 24 sites kept.
- **Work.** `GardenSites` appends the owner's garden after the inside sites (the 24-site cap holds), `BaseJobs` offers the
  gardener for it, and `TendGardenSite` asks the owner rule once more before a pick (the index may be seconds old). The pick
  is the shared `BreakBlockCore` without a player (drops, a fruit's colour into its regrow on the leaf); a crate first, else
  the core store. The walk to a site also looks beside the column under a fruit (`GardenApproachSpot`). Pacing (90 s per
  base), the day shift and the player-near rule are unchanged; a walled base needs a door for the gardener to get out.

## 7. A base's focus (#3036–#3040)

Justus (2026-10-30): "a base can only have one upgrade, which can be changed". `Shared/Definitions/BaseFocus` names the five
(none, `market`, `miner`, `lumberjack`, `radio`) and their numbers; the server keeps the focus in the core's yield store
(`BaseYieldStore.Focus`, saved with the metadata JSON — no schema or save-version change). The core screen's row of five
buttons sends `YieldIntent` with action `focus` (additive, no new tag); switching is free (Marcel) and accrues the store
first, so the old focus pays the time it ran for. `NetBase.Focus` and `YieldStatus.Focus/Depth/NextOre/NextOreDepth/NoTrees`
are additive fields.

- **No merchants by default** (#3036): the friendly-visitor roll gives the travelling merchant weight only at a Market base
  (`PickGuestKind`), and the trader-ship pull of a base — base worlds preferred, the ×0.75 gap, "a base is the only reason in
  a quiet system", the pad near the core — counts Market bases only (`GameServerSpaceTraders`).
- **Market** (#3039, `GameServerBaseMarket`): merchants weigh 120 in the roll and the quiet spell halves; with 50 % a second
  merchant with one trade's theme comes along, and once both wait at the base they "trade" — they face each other, show
  *trading*, players near read *Market day!* and both stay two minutes longer.
- **Miner** (#3037, `GameServerBaseFocus`): the shaft depth is the core's Y minus the lowest **owned** block edit in the
  column under the core zone (`TryGetPlayerBlockEditBounds`, one query per seam piece, cached 10 s); the rate is
  × `MinerRateFactor` (+1 per 32 blocks, ≤ 3) and the table every vein whose `minDepth` the shaft reaches (rare-tier too).
- **Lumberjack** (#3038): `BaseJobs` puts the job `lumberjack` (not the lodges' `woodcutter`, so no lodge dialogue) first;
  `TickBaseWoodcutter` runs the shared `NpcWorkSystem` chop plan round the core (radius 32; the felling core already keeps
  out of every base zone and off player-edited trees, and replants). Logs go to a base crate, else the core's store. The
  store's table is `LumberjackYield` on a living world, ore elsewhere (`NoTrees`).
- **Radio centre** (#3040, `GameServerBaseRadio`): `NpcRadioReaches` is true for an owner in the system of their Radio base;
  `NpcRadioOnTraderLanded` hails Radio-base owners across the system; every 20 minutes on the base's body a VEGA system line
  names an unread, uncarved space wreck of the system with `ShipAiLine.SpaceWaypointId` = the wreck.
- **What the residents say** (#3089): the woodcutter talks under its job (`resident_lumberjack`), and a resident without a
  post in a Miner, Market or Radio base talks about the focus (`DialogJobOf` → dialogue job `focus_<focus>`,
  `resident_focus_*` in `data/dialogs.json`). See `NPC_ROUTINES.md` §16.

## 8. Base landing pads (#3069–#3073)

Marcel (2026-11-01): a player builds landing pads next to their base, with a setting for who may land, several per base,
shown on the landing map in space. The numbers live in `Shared/Definitions/BasePadRules` (server, client preview and
chooser read the same ones); the server side is `GameServerBasePads.cs`.

- **The pad.** A `base_pad` block plus a `ServerBasePad` (body, cell, name, owner, `BasePadAccess` Owner / Allies /
  Everyone, default Allies), table `base_pad`, loaded server-wide at start (`LoadAllBasePads`) because the land chooser asks
  about bodies that are not loaded. Up to `MaxPerBase` (4) per base; the block marks the middle of a 17 × 17 square, the
  size of a communal pad, so every ship fits.
- **Which base.** The owner's base core on the body nearest to the pad within `ReachXZ` 64 (48 before #3207) / `ReachY` 32 — worked out live
  (`BaseOfPad`), never stored. The 17³ core zone is exactly one landing square, so a pad cannot sit inside it; it sits in the
  base's reach instead and brings its own protection. A pad whose core was mined is **inactive**: listed to nobody, not
  claimable, a parked ship stays.
- **Placement** (`BasePadRule`, after `base_core`): a planet, moon or asteroid; an own core in reach; under the cap; the
  square touches no communal pad, no other base pad and no stranger's base zone; the volume (pad Y + 1 … + 16) holds no
  solid block and no fluid (`BlockedColumns`; open props do not count).
- **Protection.** The volume joins `IsOnLandingPad` — nobody builds there, the owner included (admins excepted, as on a
  communal pad). The square from two below the pad to the clearance joins `IsBaseProtected`: owner and admin everything,
  allies all but the pad block. A pad held by a ship (`BasePadBusy`) refuses mining and area tools.
- **Landing.** A session holds a communal pad (`AssignedPadIndex`) **or** a base pad (`AssignedBasePad`, persisted as
  `PlayerState.LandingBasePad` "x,y,z" through `Snapshots.cs`). `LeaveSpaceIntent` / `TravelIntent` carry the cell
  (`HasPadCell`); `ClaimPadOrReject` takes it, checks access and occupancy (`TryClaimBasePad`) and clears the other kind of
  claim. `PlayerPad` hands a held base pad out as an ordinary `LandingPad` (`BasePad = true`, `Index` -1), and
  `PadGroundY` / `PadSurfaceY` answer the pad block's height for its column — ship placement, respawn, speeder parking,
  transit effects and the admin teleport needed nothing else. `CleanLegacyStampResidueOnce` is skipped on a base pad (on an
  old save it would delete the player's builds around the hull). Occupancy is live like a communal pad's: a holder up in
  space keeps it (#957). Changing the access or ending an alliance never moves a parked ship.
- **The list.** `NetLandingPad` gained additive fields (`Base`, the cell, name, the base's core and name, owner, relation,
  access, `Locked`); `SendLandingPads` and the chooser reply append `BasePadsFor(body, receiver)`: every active pad the
  receiver may land on, and a locked one only when the receiver sees that base (#2997 discovery). `SetBasePadIntent` (314)
  sets name and access (owner or admin) and re-broadcasts the lists.
- **Coming home (#3072).** A landing with no pad picked (`PadIndex` -1, no cell — the star-map Travel, a same-body landing
  without a choice) takes the player's own free active base pad there first (`OwnFreeBasePad`, fixed order by cell).
- **Traders (#3073, #3175).** `GameServerTraderPads.cs`: `PickTraderPad` (planet-side and flight-scene arrivals alike) asks
  `MarketBasePadFor` first — a free pad of a Market base on **Allies or Everyone** (`BasePadRules.AdmitsTraders`, never
  Owner; owners present first) — and else `NearestFreeDryPad`, the communal pad nearest the anchors (present owners' Market
  cores, else the players there); with Market anchors only within `TraderCommunalPadReach` (250 blocks) — beyond it no
  trader comes that time — while a players-only anchor takes the nearest free pad however far (the toasts name the way).
  The decision is logged. Without a Market base pad, `HintMarketPadTrouble` tells each present Market base owner once per
  base and reason (`vega:hint:market_pad:<body>|x|y|z:<reason>` → `vega.hint.market_pad_<reason>`: `own_ship`,
  `built_over`, `owner_only`, `taken`, `none`) why the base's pads took none. The toasts (`srv.trader.approaching_far`,
  `srv.trader.landed_far`), the hail (`npc.call.trader_far`) and VEGA's relay (`vega.news.trader_far`) name distance and
  direction when the pad lies farther than `TraderNearbyRadius` (80 blocks) from the player or the owner's base.
  `NpcLandedTrader.BasePad` holds a base pad and the materialiser stands the hull on it.
- **Built over (#3146).** The no-build rule excepts admins — every singleplayer host is one — so a pad's square can be
  built in after all. `GameServerPadClearance.cs` asks the block-edit store (`HasPlayerBuiltBlocks`: an owned edit that
  leaves a solid block; open props, fluids and liquids are listed as passable, and a cell still holding the block its
  `weather_deposit` row tracks never counts, #3176 — server writes keep a cell's old owner, so weather snow or a flow step on
  a paved pad read as built) over the landing volume
  (ground + 1 … + 16, both seams split), so the answer is the same for an unloaded body. A built-over pad is skipped by
  the traders (`NearestFreeDryPad`, `MarketBasePadFor`, re-checked at touchdown like #1678's hull overlap), by the
  player's automatic pick (`PreferredFreePadIndex`, `OwnFreeBasePad`) and refused on a hand pick
  (`@srv.land.pad_built_over`); the lists carry `NetLandingPad.BuiltOver` (+ `Occupied` for older clients). The pad the
  player already holds is never closed to them, and nothing moves a parked ship. An admin placing such a block in a
  landing volume is told once per pad and session (#3147, `PlayerSession.PadBuildHints`).
- **Client.** `Client.Core/BasePadView` groups a list's base pads by base (the land map shows one marker per base at its
  core — four pads within 64 blocks are one pixel there — and a list on click) and finds a pad by cell; `BasePadUi` is the
  E dialog, `BasePadPreview` the green/red square while the pad is held, `WorldMap.BasePads` the world-map markers.

## Tests

`TeleportToPointTests` (places, the Quantum gate, lava, cooldown sharing, canonical markers, content), `SeveralBasesTests`
(the rule, touching bases, rename by cell, the nearest-core rule, the per-body cap, discovery, settlers, the yield store and
collect), `NetCodecTests` (tags 310–312), `BaseFocusTests` (#3036–#3040: the free switch, merchants only at a Market base,
the Miner's shaft, the woodcutter job, the Radio reach), `BasePadTests` (#3069–#3073: placement rules and the cap, the clear
volume, protection, the access matrix and locked listing, landing and holding, coming home, an inactive pad, the Market
merchants, a restart), `TraderPadChoiceTests` (#3175/#3176: an Allies pad takes the trader end to end, the own ship on the only
pad and an Only-me pad tell VEGA's reason, no pad beyond the reach, the far toast and relay, the store ignoring weather snow),
`BaseGardenTests` (#3477: a pumpkin, a grown tree's fruit and its regrow, the owner's field outside the base, nothing beyond
the reach / wild / another player's, the core store and its cap), `Client.Tests/BasePadViewTests` (grouping and lookup).
