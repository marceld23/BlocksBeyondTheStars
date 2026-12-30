// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>One procedurally placed settlement on a world: its world-space bounds, tier, whether it is a ruin,
/// its inhabitant kind, its interaction markers (in world coords) and its mission-board id window. A world can
/// hold several (see <see cref="LoadedWorld.Settlements"/>), each re-derived deterministically from the seed.</summary>
internal sealed class SettlementInstance
{
    public Vector3i Min { get; set; }
    public Vector3i Max { get; set; }
    public bool Ruined { get; set; }
    public string Tier { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>#3983: the locale key of the name (a metropolis — shown in each player's language), empty = none.</summary>
    public string NameKey { get; set; } = string.Empty;

    public string Inhabitant { get; set; } = string.Empty;
    public bool OnIsland { get; set; } // stands on a floating sky island rather than the terrain surface
    public int GroundY { get; set; }   // world Y of structure-local y = 0 (the foundation row)
    /// <summary>The stamped layout, so protection can tell the settlement's own blocks from whatever else
    /// stands inside its box (a natural tree in a lane is not the village's — #1659).</summary>
    public SettlementStructure? Layout { get; set; }
    public List<(string Type, Vector3f Pos)> Markers { get; } = new();
    public HashSet<string> MissionIds { get; } = new();

    /// <summary>#2693: the settlement's place key (<c>settle_&lt;n&gt;</c>, body + name + world seed), computed once on first
    /// use by <c>GameServer.SettlementPlaceKey</c> — never set it elsewhere.</summary>
    public string? PlaceKey { get; set; }

    /// <summary>Terrain generation 39: the template says <c>open</c> — the settlement box rule lets this intact settlement go
    /// (its blocks are free to mine); false everywhere else.</summary>
    public bool Unguarded { get; set; }

    /// <summary>#3594: the markers that carry data (a road exit's side, a field's or a pen's size), world space.</summary>
    public List<(string Type, Vector3f Pos, string Data)> DataMarkers { get; } = new();

    /// <summary>#3592: a planned settlement's town-zone depth map (the box grown by the zone's margin), built on first use.</summary>
    public byte[]? TownDepth { get; set; }

    /// <summary>The lively places: where a villager can go and do something (<c>GameServer.PlaceAnchorsOf</c>), built on
    /// first use and again after <see cref="AnchorsUntil"/> — never set it elsewhere.</summary>
    public List<PlaceAnchor>? Anchors { get; set; }

    /// <summary>Server uptime until which <see cref="Anchors"/> are kept.</summary>
    public double AnchorsUntil { get; set; }

    /// <summary>#4682: the school's places (<see cref="SchoolDaySystem.SchoolOf"/>), read from the markers on first use — null
    /// with <see cref="SchoolBuilt"/> set means the settlement has none.</summary>
    public SchoolPlaces? School { get; set; }

    public bool SchoolBuilt { get; set; }

    /// <summary>The lively places: the far silhouette (<c>GameServer.PlaceSilhouetteOf</c>), built on first use — null with
    /// <see cref="SilhouetteBuilt"/> set means the settlement has none.</summary>
    public LandmarkSilhouette? Silhouette { get; set; }

    public bool SilhouetteBuilt { get; set; }

    /// <summary>#4191: the key of the city's spaceport (<c>CityLandingFields.KeyOf</c>), empty when the settlement has no
    /// landing fields — set by <c>GameServer.RegisterCityPads</c> when the settlements are committed, never elsewhere.</summary>
    public string Port { get; set; } = string.Empty;
}

/// <summary>One stamped factory on a world: an industrial hall with a production terminal and one or more
/// animated machines. Protected (read-only) until claimed with an access code. The roster is the seeded
/// subset of factory recipes this particular factory can produce — never all of them.</summary>
internal sealed class FactoryInstance
{
    public int Id { get; set; }
    public Vector3i Min { get; set; }
    public Vector3i Max { get; set; }
    public string Name { get; set; } = string.Empty;
    public Vector3f TerminalPos { get; set; }
    public List<string> Roster { get; } = new();                         // recipe keys this factory offers
    public List<(string Archetype, Vector3f Pos)> Machines { get; } = new();

    /// <summary>Stable per-world id (origin-derived) used to persist a claim across sessions.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Whether this factory can be claimed with an access code (seeded — not every structure is).</summary>
    public bool Claimable { get; set; }

    /// <summary>Owner once claimed (empty = unclaimed). A claimed factory is an editable base for owner + allies.</summary>
    public string OwnerId { get; set; } = string.Empty;
}

/// <summary>One stamped bandit camp on a world: a small hostile outpost (huts + palisade) guarded by
/// bandit NPCs. Blocks are unprotected (players may raze it) and the stamp is one-time-guarded, so a
/// razed camp stays razed; once every guard is dead the camp is persisted as cleared and its guards
/// never respawn.</summary>
internal sealed class BanditCampInstance
{
    public Vector3i Min { get; set; }
    public Vector3i Max { get; set; }
    public Vector3f Center { get; set; }

    /// <summary>Stable per-world key (origin-derived) used to persist the cleared state.</summary>
    public string Key { get; set; } = string.Empty;

    public bool Cleared { get; set; }
    public List<(string Type, Vector3f Pos)> Markers { get; } = new();
}

/// <summary>One stamped monument on a world: an eroded relic (arcade, gate, stone circle, obelisk or
/// altar) carrying runes. Blocks are unprotected like a ruin's, so the stamp is one-time-guarded and a
/// razed monument stays razed; the instance itself is re-derived from the seed on every load so the
/// scanner can still tell what the player is standing in front of.</summary>
internal sealed class MonumentInstance
{
    public Vector3i Min { get; set; }
    public Vector3i Max { get; set; }
    public Vector3f Center { get; set; }

    /// <summary>Which silhouette this is — one of <see cref="MonumentGenerator.Archetypes"/>. Also the
    /// scan ledger's subject, so a player is rewarded once per archetype per body.</summary>
    public string Archetype { get; set; } = string.Empty;

    /// <summary>#3906: the middle of the relic's rune group as it was generated — three or more rune stones close together,
    /// a rune gate of the other side — or null when its inscriptions stand alone. For the gate list
    /// (<c>GameServerOtherSide.GateList.cs</c>), which must know a far gate without loading its chunks.</summary>
    public Vector3f? RuneGate { get; set; }
}

/// <summary>
/// One loaded voxel world for a celestial body: the <see cref="ServerWorld"/>, the ids that identify it,
/// and its per-world runtime state (fauna, enemies, NPCs, flora, fluids, containers, stamped structures,
/// landing zones). GameServer reaches this state through forwarding properties pointing at the active
/// world, so several bodies can be resident at once (one per occupied location) with isolated content.
/// </summary>
/// <summary>#1821: one far-terrain tile on a world — the last built message and whether an edit invalidated it.</summary>
internal sealed class FarTerrainTileState
{
    public int Version;
    public bool Dirty = true;
    public BlocksBeyondTheStars.Networking.Messages.FarTerrainTile? Message;

    /// <summary>#4791: the highest edited block per chunk column of the tile (4×4), <see cref="short.MinValue"/> = none; null until
    /// the tile was built.</summary>
    public short[]? ColumnTops;
}

/// <summary>An abandoned SPS research station on the active world (2026-09, Titas) — re-derived every load.</summary>
internal sealed class SpsLabInstance
{
    public Vector3i Min { get; set; }
    public Vector3i Max { get; set; }
    public Vector3f Center { get; set; }
}

/// <summary>An abandoned monorail station on the active world (#2166) — re-derived every load from its placement record.</summary>
internal sealed class RailRuinInstance
{
    /// <summary>Structure-local (0, 0, 0) in world space; Y is the floor row.</summary>
    public Vector3i Origin { get; set; }
    public int Heading { get; set; }
    public int Width { get; set; }
    public int Length { get; set; }
    public string Seat { get; set; } = "flat";

    /// <summary>The footprint as later stampers reserve it (centre and half extents, one block of margin).</summary>
    public (int Cx, int Cz, int Hw, int Hl) Rect => (Origin.X + Width / 2, Origin.Z + Length / 2, Width / 2 + 1, Length / 2 + 1);

    /// <summary>The footprint's centre, one block over the floor.</summary>
    public Vector3f Centre => new(Origin.X + Width * 0.5f, Origin.Y + 1f, Origin.Z + Length * 0.5f);
}

/// <summary>A door a stamped structure asks for, measured on the structure's layout (#1994): the wall axis, the
/// width of the opening and the world position of its centre — everything the door registry would otherwise
/// have to re-measure against the world's blocks.</summary>
internal readonly struct AuthoredDoor
{
    public AuthoredDoor(bool axisX, float width, Vector3f centre)
    {
        AxisX = axisX;
        Width = width;
        Centre = centre;
    }

    /// <summary>True when the wall runs along X (the passage through it along Z).</summary>
    public bool AxisX { get; }

    /// <summary>Gap width in blocks along the wall axis.</summary>
    public float Width { get; }

    /// <summary>The doorway gap's centre in world space, at floor level.</summary>
    public Vector3f Centre { get; }
}

internal sealed class LoadedWorld
{
    public required ServerWorld World { get; init; }
    public required string LocationId { get; init; }
    public required string PlanetType { get; init; }

    /// <summary>#4789: the ground of the building sites is open to the stampers of this world's load.</summary>
    public bool SiteGroundOpen { get; set; }

    /// <summary>#4789: circuits a stamped building asked for, placed once this world's load gets to them.</summary>
    public List<(Vector3i Cell, string Data)> PendingWorldCircuits { get; } = new();

    /// <summary>#4789: the server's uptime since which nobody needs this world.</summary>
    public double IdleSince { get; set; }

    /// <summary>#4800: the places of this body that can be seen from the air, and how many placement records there were when the
    /// list was made; null until somebody flies.</summary>
    public List<AirPlace>? AirPlaces { get; set; }
    public int AirPlacesStamp { get; set; }

    /// <summary>#4790: the last list of flying ships sent here had a ship in it — one empty list is still owed.</summary>
    public bool FlyingShipsSent { get; set; }
    public double FlyingShipsAt { get; set; }

    // Per-world runtime state (was scattered across the GameServer partials).
    public List<CombatEntity> Creatures { get; } = new();

    /// <summary>#2226: the creature species of THIS world. The roster is what the world rolled from seed and body
    /// (plus its type's authored species, plus what an admin summon added); the id table is what its live animals
    /// resolve through — the roster, the giants, the guest species of clones grown from samples and the snapshots of
    /// companions; the profiles are the movement tuning per species id. The three were the server's once, refilled
    /// for whichever world loaded last — and the rolled ids ("sp0", "sp1", …) repeat from world to world, so with
    /// two worlds resident one world's animals ran on the other's species. Filled once per world load
    /// (<c>InitCreatures</c>), never refilled on activation, dropped with the world. A void world's stay empty.</summary>
    public CreatureSpecies[] SpeciesRoster { get; set; } = System.Array.Empty<CreatureSpecies>();
    public Dictionary<string, CreatureSpecies> SpeciesById { get; } = new();
    public Dictionary<string, LocomotionProfile> LocoProfiles { get; } = new();

    /// <summary>#3976: the Earth animals the people of THIS world keep — pets and pen animals, also where the roster does not
    /// hold them (their species then sit in <see cref="SpeciesById"/> only). Filled with the roster (<c>InitKeptAnimals</c>).</summary>
    public BlocksBeyondTheStars.WorldGeneration.KeptAnimals Kept { get; set; } = BlocksBeyondTheStars.WorldGeneration.KeptAnimals.None;

    /// <summary>#2868: the look this world gives its animals — its planet type key and its world look seed. Worked out on
    /// first need and kept for the residency: the creature list asks for it once per creature on every send.</summary>
    public (string Planet, int Seed)? FaunaLook { get; set; }

    /// <summary>#2226: the plant identities of THIS world, for the same reason — the flora and tree species by block id
    /// (the coined name and the edible/toxic trait a scan, a harvest and a sample read), the fruit kinds its trees bear
    /// in catalog order, the type's guaranteed fruit and the roster seed the fruit shapes and colours are rolled from.
    /// Filled once per world load (<c>InitFlora</c>).</summary>
    public Dictionary<ushort, FloraSpecies> FloraSpeciesByBlock { get; } = new();
    public Dictionary<ushort, TreeSpecies> TreeSpeciesByBlock { get; } = new();
    public List<string> ActiveFruitKeys { get; } = new();
    public string? GuaranteedFruit { get; set; }
    public long FruitRosterSeed { get; set; }

    public List<CombatEntity> PlanetEnemies { get; } = new();
    public List<CombatEntity> Bandits { get; } = new();               // lone robbers + camp guards on this world
    public List<BanditCampInstance> BanditCamps { get; } = new();     // 0..N stamped bandit camps
    public List<GameServer.LodgeInstance> Lodges { get; } = new();    // #2640: 0..6 stamped lodges (wilderness huts)
    public List<SpsLabInstance> SpsLabs { get; } = new();
    public GiantWorldState Giants { get; } = new();                   // the colossus, the sandworms and the thumpers (#1998)
    public SreekmakraState Sreekmakra { get; } = new();                // the one shapeshifter of a Valuma world (2026-09)             // 0..N abandoned SPS research stations (2026-09, Titas)
    public List<MonumentInstance> Monuments { get; } = new();         // 0..N stamped rune monuments
    public List<GameServer.TextMonumentInstance> TextMonuments { get; } = new(); // #3310: the stone text tablets (KuBa-W)
    public List<GameServer.ServerNpc> Npcs { get; } = new();
    public List<GameServer.BaseGuest> BaseGuests { get; } = new(); // #2602: friendly visitors at the bases of this world (RAM only)
    public List<GameServer.ServerDoor> Doors { get; } = new();
    public List<GameServer.ServerDataCube> DataCubes { get; } = new(); // minigame download cubes scattered on the surface
    public List<GameServer.ServerBeacon> Beacons { get; } = new(); // placed radio beacons (item 37)
    public GameServer.PosterState Posters { get; } = new(); // #4141/#4142: the posters on this world's walls and in its parked ships
    public List<GameServer.ServerBeam> Beams { get; } = new(); // placed beam blocks (teleporter pads)
    public GameServer.CrystalNetState CrystalNet { get; } = new(); // #2046: conduit networks + devices of this world
    public GameServer.RailWorldState Rails { get; } = new(); // #2113: the monorail's pylons, lines and trains of this world
    public GameServer.IntercityRailState IntercityRail { get; } = new(); // #2125: the generated line between two towns (stations, pylons, protection)
    public List<ServerSpeeder> Speeders { get; } = new(); // deployed hover speeders (materialised per present owner)
    public List<GameServer.ServerNetFragment> NetFragments { get; } = new(); // story net fragments scattered on the surface (P2)
    public List<(string Type, Vector3f Pos)> SettlementMarkers { get; } = new(); // union of EVERY settlement's markers (doors + proximity)
    public HashSet<Vector3i> GuestBeds { get; } = new(); // #2986: canonical head cells of the taverns' guest beds — no NPC takes them
    public List<GameServer.SettlementFarmArea> SettlementFields { get; } = new(); // #3596: the fields of the intact planned settlements
    public List<GameServer.SettlementFarmArea> SettlementPens { get; } = new(); // #3597: their pens (inner area, product crates)

    /// <summary>
    /// #1986/#1994: the door a stamped structure asks for, by its block cell — the wall it was cut into and
    /// how wide the opening is, both read off the structure's own layout while it is in hand.
    /// <para>The door registry used to measure this against the WORLD, which meant 232 block probes across a
    /// city at every boot and pulled the whole footprint's chunks into memory for 4.8 s. The layout says the
    /// same thing for free — it is what the blocks were stamped from.</para>
    /// </summary>
    public Dictionary<Vector3i, AuthoredDoor> SettlementDoorFits { get; } = new();
    public List<(int BaseId, string Type, Vector3f Pos)> BaseMarkers { get; } = new(); // #1865: staffed trading posts + boards of planet bases
    public Queue<int> NpcPathQueue { get; } = new(); // #1866: NPC ids waiting for a path search (one per tick)
    public List<SettlementInstance> Settlements { get; } = new();                 // 0..N settlements on this world
    public List<(string Type, Vector3f Pos)> WreckMarkers { get; } = new();
    public Dictionary<Vector3i, (ushort FloraId, double Timer, int Tint)> FloraRegrow { get; } = new();

    /// <summary>#2209: the species seed of every bred plant on this world, by cell — so a harvest yields its sample and the
    /// regrowth puts the same plant back. Persisted as one named blob per world.</summary>
    public Dictionary<Vector3i, uint> BredPlants { get; } = new();

    /// <summary>#1507: the far-column streaming band per chunk column (see <c>GameServer.FarColumnBand</c>). The
    /// band is a pure function of the column's terrain surface and the world's sea level, so it is computed once
    /// per column instead of once per player per tick (a SurfaceHeight call = a full noise chain each).</summary>
    public Dictionary<(int Cx, int Cz), (int LoCy, int HiCy)> FarColumnBands { get; } = new();

    /// <summary>#3859: the highest chunk Y the tall flora (a tree, a giant tree) of a chunk column reaches, or
    /// <c>int.MinValue</c> — a pure function of the generator, cached per column like <see cref="FarColumnBands"/>.</summary>
    public Dictionary<(int Cx, int Cz), int> FloraTopChunks { get; } = new();

    /// <summary>#3211: the chunks this world keeps resident away from its players (Crystal Nets, lift shafts, base builds)
    /// and the ones still waiting to be loaded — see <c>GameServerChunkAnchors.cs</c>.</summary>
    public GameServer.ChunkAnchorState ChunkAnchors { get; } = new();

    // #1530: entity-list dirty flags — every Broadcast* call marks, GameServer.FlushEntityLists sends each list at
    // most ONCE per tick (TickCreatures alone used to emit up to five CreatureLists in one tick, and the enemy +
    // bandit sync timers published the same combined list twice per 0.2 s).
    public bool EnemyListDirty { get; set; }

    /// <summary>The last machine list sent had somebody moving in it, so a closing one is due when all of them stand.</summary>
    public bool EnemyListShowsMotion { get; set; }

    public bool CreatureListDirty { get; set; }
    public bool NpcListDirty { get; set; }

    /// <summary>#2665: server uptime of this world's last creature motion frame (the 7.5 Hz stream).</summary>
    public double CreatureMotionSentAt { get; set; } = double.NegativeInfinity;

    /// <summary>#1532: the encoded ChunkDataMessage per chunk, valid for one chunk version and codec format —
    /// co-located players and a re-stream after a sweep reuse the bytes instead of re-encoding.</summary>
    public Dictionary<ChunkCoord, (long Version, bool Json, byte[] Payload)> ChunkPayloads { get; } = new();

    /// <summary>#1531: the same per-version cache for the decoded chunk MESSAGE, handed over as an object on the
    /// in-process loopback (no encoding at all). Read-only once cached — the client never writes into it.</summary>
    public Dictionary<ChunkCoord, (long Version, BlocksBeyondTheStars.Networking.Messages.ChunkDataMessage Message)> ChunkMessages { get; } = new();

    /// <summary>#3907: the sound blocks of the other side on this world — a sparse second layer beside the block grid, and
    /// the cache of the chunk variant that carries them (<c>GameServerSoundLayer*.cs</c>).</summary>
    public GameServer.SoundLayerState SoundLayer { get; } = new();

    /// <summary>#1530: the per-world fauna jitter of <c>WorldCreatureCap</c> (a pure function of seed + location,
    /// documented "stable per world") — hashed once instead of an interpolated string 15× per second.</summary>
    public double? FaunaJitter { get; set; }

    /// <summary>#2583: the top cell of this world's gas sea (a gas giant's sea level), or <see cref="int.MinValue"/> on every
    /// world whose sea is not gas — a pure function of the body, resolved once on first use (the creature probes read it
    /// for every airborne animal every tick).</summary>
    public int? GasSeaTop { get; set; }

    /// <summary>#2024: the traits this world rolled (<see cref="WorldTraits"/>) — a pure function of seed, body, type and
    /// generation, resolved once on first use (the vitals tick reads it every tick).</summary>
    public WorldTraits? Traits { get; set; }

    /// <summary>#1530: signature of the joined set (ids + spectate flags) as of the last presence beat; a change
    /// forces a full presence resend so a joiner / un-spectating admin sees everyone at once.</summary>
    public long PresenceViewerSignature { get; set; }
    public Dictionary<Vector3i, byte> FluidLevel { get; } = new();
    public HashSet<Vector3i> ActiveFluid { get; } = new();

    /// <summary>#1821: far-terrain tile summaries built on request, by tile index; rebuilt when an edit dirties them.</summary>
    public Dictionary<(int Tx, int Tz), FarTerrainTileState> FarTiles { get; } = new();

    /// <summary>#1824: woken fluid cells whose neighbourhood reaches into an unloaded chunk. They sit out the
    /// automaton (it must never generate terrain) until a chunk load makes their neighbourhood whole again.</summary>
    public HashSet<Vector3i> ParkedFluid { get; } = new();

    /// <summary>#1824: <see cref="ServerWorld.ChunkLoads"/> when the parked set was last re-checked.</summary>
    public long ParkedFluidCheckedAt { get; set; } = -1;
    public HashSet<Vector3i> FallingFluid { get; } = new(); // flowing cells filled from above (feed a waterfall)

    /// <summary>#2515: water cells a player placed — bottomless sources, persisted in <c>fluid_source</c>.</summary>
    public HashSet<Vector3i> PlacedFluidSources { get; } = new();

    /// <summary>#2515: whether <see cref="PlacedFluidSources"/> was read from the save yet — loaded on first use, so a
    /// station (void) world, which never runs the planet fluid boot, gets its marks too.</summary>
    public bool PlacedFluidSourcesLoaded { get; set; }

    /// <summary>#2515: still water found at rest within the current second — a wake of it waits in
    /// <see cref="SettleDeferred"/> until the memo clears, so one pond is planned at most about once a second.</summary>
    public HashSet<Vector3i> SettleRestMemo { get; } = new();

    /// <summary>#2515: wakes held back by the rest memo; woken again when it clears.</summary>
    public HashSet<Vector3i> SettleDeferred { get; } = new();

    /// <summary>#2515: the fluid step the rest memo was last cleared on.</summary>
    public long SettleRestMemoStep { get; set; }

    /// <summary>#2515: cells whose settle met a body another settle owns — woken again when a settle ends.</summary>
    public HashSet<Vector3i> SettleWaiting { get; } = new();

    /// <summary>#2515: finite still water that is settling or draining right now, and the jobs that move it. Transient:
    /// a restart leaves whole cells behind, and the next wake settles them again.</summary>
    public List<GameServer.FluidSettle> FluidSettles { get; } = new();

    /// <summary>#2515: every cell an active settle owns (its body and the cells it fills) — the step leaves them alone.</summary>
    public HashSet<Vector3i> SettlingFluid { get; } = new();

    /// <summary>#2515: cells an active drain has emptied — a draining pond's own stream must not run back into them.</summary>
    public HashSet<Vector3i> DrainedFluid { get; } = new();

    /// <summary>#2515: water bodies bigger than the settle cap count as reservoirs — remembered per cell so the feed test
    /// and the step agree without collecting the body again.</summary>
    public HashSet<Vector3i> ReservoirFluid { get; } = new();

    /// <summary>#2515: the generator's endless water per column, memoised for the feed test and the settle (soft-capped).</summary>
    public Dictionary<(int X, int Z), BlocksBeyondTheStars.WorldGeneration.WaterColumnKinds> WaterColumns { get; } = new();

    /// <summary>#2561: every cell a door fills on this world (canonical; open or shut, any kind) — a wall to water and
    /// lava. Rebuilt from the door registry whenever <see cref="FluidDoorCellsVersion"/> lags the server's door version.</summary>
    public HashSet<Vector3i> FluidDoorCells { get; } = new();

    /// <summary>#2561: the server's door-registry version <see cref="FluidDoorCells"/> was built for (-1 = never built).</summary>
    public int FluidDoorCellsVersion { get; set; } = -1;

    public HashSet<Vector3i> ActiveGranular { get; } = new(); // loose blocks woken by a mutation (#1319) — transient, never saved
    public int FluidStep { get; set; } // fluid steps so far — lava advances on every second one (#1316)
    public Dictionary<Vector3i, float> FireTimer { get; } = new(); // burning cells → remaining burn time (item 30)
    public HashSet<Vector3i> ActiveFire { get; } = new();
    public Dictionary<Vector3i, int> FireGeneration { get; } = new(); // burning cells → hops from the ignition point (#791)
    public System.Random FireRng { get; set; } = new(1); // seeded per world: spread rolls + rain dousing (#791/#789)
    public Dictionary<Vector3i, GameServer.ArmedBlastCube> ArmedBlastCubes { get; } = new(); // #4096: counting down — transient, never saved
    public double BlastTokens { get; set; } = BlocksBeyondTheStars.Shared.Definitions.BlastCubeRules.MaxBlastsPerSecond; // #4097: the chain cap's bucket
    public List<GameServer.LandingPad> LandingPads { get; } = new(); // fixed, map-planned landing pads (item 38)
    public List<StoredContainer> Containers { get; } = new();

    // Per-player ships PARKED on THIS world as placed structure objects (one per player present, each at
    // their own landing pad). Interior/keep-out checks cover every player's ship; respawn/stations use
    // the player's own. Keyed by player id.
    public Dictionary<string, LandedShip> LandedShips { get; } = new();

    /// <summary>The landed-ship record for a player in this world, created empty on first access.</summary>
    public LandedShip LandedFor(string playerId)
    {
        if (!LandedShips.TryGetValue(playerId, out var ship))
        {
            ship = new LandedShip();
            LandedShips[playerId] = ship;
        }

        return ship;
    }

    // Placement-guarantee state (#586). VirginAtLoad: captured BEFORE the stamp chain runs — true when the
    // location held no persisted block edits at all, i.e. the world has never been materialised. Only then
    // may the placement search use the current (escalating) algorithm; a world with prior edits re-derives
    // through the frozen legacy search so structures stay attached to their already-stamped blocks.
    public bool VirginAtLoad { get; set; }

    // Per-kind requested/placed telemetry from this load's stamp chain (test seam + WARN logging).
    public List<(string Kind, int Requested, int Placed)> StampReport { get; } = new();

    // Wreck stamp state.
    public bool WreckStamped { get; set; }
    public Vector3i WreckOrigin { get; set; }
    public WreckStructure? Wreck { get; set; }
    public string WreckName { get; set; } = string.Empty;
    public bool WreckClaimed { get; set; }

    // Buried-vault stamp state ("Welten reicher" W-R3): surface entrances of this world's vault ruins.
    public bool VaultsStamped { get; set; }
    public List<Vector3i> VaultEntrances { get; } = new();

    // #3333/#3334 (generation 35): the underground structures (a G.D.S. ruin under the city, the rare roll) — 0 to 2,
    // re-derived every load from their placement records.
    public bool AncientRuinStamped { get; set; }
    public List<GameServer.AncientRuinSite> AncientRuins { get; } = new();

    // #3486 (generation 37): the landmark of this body — 0 or 1 giant authored building, re-derived every load from its
    // placement record.
    public bool LandmarksStamped { get; set; }
    public List<GameServer.LandmarkInstance> Landmarks { get; } = new();

    // #3610 (generation 42): the giant ship wrecks of this body — 0 or 1 rolled (plus an admin's hand stamps), stamped with
    // the landmark machinery and re-derived every load from their placement records (GameServerGiantWrecks.cs).
    public bool GiantWrecksStamped { get; set; }
    public List<GameServer.LandmarkInstance> GiantWrecks { get; } = new();

    // #3639 (generation 43): the civilization sites of this body — every site of every civilization whose home it is, stamped
    // with the landmark machinery and re-derived every load from their placement records (GameServerCivilizations.cs).
    public bool CivilizationsStamped { get; set; }
    public List<GameServer.LandmarkInstance> CivilizationSites { get; } = new();

    // #3680 (generation 44): whether this load ran the guardian giants' stamp (GameServerGuardianGiantStamp.cs) — their bodies
    // are ordinary block edits written once; their state lives in WorldMetadata.GuardianGiants.
    public bool GuardianGiantsStamped { get; set; }

    // #3893 (generation 47): the SPS guide tower ruins of this body — 0 or 1 rolled (plus an admin's hand stamps), stamped
    // with the landmark machinery and re-derived every load from their placement records (GameServerSpsTowerStamp.cs); what
    // the later systems need of a tower lives in WorldMetadata.SpsTowers.
    public bool SpsTowersStamped { get; set; }
    public List<GameServer.LandmarkInstance> SpsTowers { get; } = new();

    // Fallen-city ruin stamp state — ruins are mineable, so they are stamped ONCE (guarded by this flag)
    // and then live on as persisted block edits; they are NOT re-stamped on reload (that would resurrect
    // blocks the player has cleared). Ruins are not tracked as structures (just terrain + loot).
    public bool RuinsStamped { get; set; }

    // The footprints of the ruins stamped during THIS load (#2166), so the abandoned monorail station that is decided
    // right after them keeps clear of them. Empty on every later load — the station's own spot is pinned by then.
    public List<(int Cx, int Cz, int Hw, int Hl)> RuinFootprints { get; } = new();

    // #3514: the footprint registry — every stamped structure's ground box (and the pads and the crash site), filled by the
    // structures stage on every load; terrain generation 38+ keeps clear through it.
    public StructureFootprints Footprints { get; } = new();

    // The abandoned monorail station of this world (#2166): 0 or 1, re-derived every load from its placement record.
    public List<RailRuinInstance> RailRuins { get; } = new();

    // Stamped factories on this world. Like settlements, they re-derive deterministically from the seed each
    // session (so the list is rebuilt on load) and are protected, so re-stamping their blocks is idempotent.
    public List<FactoryInstance> Factories { get; } = new();
    public int NextFactoryId { get; set; } = 1;

    // Finale (P6 Stage 2): the buried Guardian-core chamber on the guardian_finale-core body — stamped once,
    // its terminal centre is where the breach hack is gated (reach it by digging or down the aperture shaft).
    public bool GuardianCoreStamped { get; set; }
    public Vector3i CoreChamberCenter { get; set; }
    public bool HasCoreChamber { get; set; }

    // The composed cities of this world (#1793; several since #3983): each one's world-space footprint (inclusive X/Z
    // bounds), added in stamp order when the composer stamps or replays it. The temperature hazard reads the ones with cool
    // rooms (the G.D.S. city) — a roofed cell inside their walls is climate-controlled.
    public List<CityFootprint> CityFootprints { get; } = new();

    // Per-world simulation timers/counters (so each resident world ticks independently). Weather + time
    // stay global for now (all resident worlds share the sky — a temporary limitation, refined in P7).
    public double CreatureSpawnTimer { get; set; }
    public double CreatureClock { get; set; }
    public double CreatureBroadcastTimer { get; set; }
    public int CreatureSpawnRotor { get; set; }
    public int CreatureRingRotor { get; set; } // #470: ring slot counter, SEPARATE from the species rotor
    public double SinceBaseIntruderSweep { get; set; } // #2521: throttle of the wild-animals-in-a-base sweep
    public double EnemySpawnTimer { get; set; }
    // #740 enemy-spawn pacing: once a world has filled to its machine cap, refills switch from the quick
    // initial cadence to a slow jittered interval — the fields carry the "seen the cap" flag, the rolled
    // current interval and the ordinal that seeds the next roll (deterministic per world). #2517: the quick
    // start is counted in SPAWNS (EnemyQuickSpawns) — a player who destroyed every machine before the live
    // count reached the cap kept the world on the 5 s cadence for good.
    public bool EnemyCapSeen { get; set; }
    public double EnemyNextSpawnIn { get; set; }
    public int EnemySpawnOrdinal { get; set; }
    public int EnemyQuickSpawns { get; set; }
    public double SinceBanditSync { get; set; }  // bandit movement stream throttle (per-world, like SinceEnemySync)
    public double SinceFluid { get; set; }
    public double SinceGranular { get; set; } // granular settle cadence (#1319) — the fluid interval, own timer
    public double SinceFire { get; set; }
    public double SinceDropSweep { get; set; } // ground drop-packet auto-pickup throttle (#853)
    public double SinceDropResettle { get; set; } // packets near a player re-check their footing (#1752)
    /// <summary>#2018: the thrown piece of food this world's begging herds rush right now (null = none). Transient — a
    /// reload forgets it, and the packet itself is an ordinary creature-loot drop that ages out.</summary>
    public ThrownFood? ThrownFood { get; set; }
    // These three run once per occupied world each tick, so their accumulate-and-reset throttles MUST be
    // per-world — a single shared field lets whichever world is iterated first reset it before the others
    // reach their interval, starving every world but one of presence/enemy syncs and the void rescue.
    public double SincePresence { get; set; }
    public double SinceEnemySync { get; set; }
    public double SinceVoidCheck { get; set; }

    // #2226: the same rule for the plants and the animals. The regrow step's accumulator was one field for the whole
    // server — a second resident world with nothing to regrow zeroed it every tick, so the first world's plants never
    // came back. The three scans below are gated on the uptime, which stands still inside one server tick: one field
    // let the world that is ticked first take every turn (no gifts, no growl, no produce, no scouting on the others).
    public double SinceFloraStep { get; set; }
    public double NextGiftScanAt { get; set; }         // the calm-flowerling gift scan (1 Hz)
    public double NextCompanionPayoffAt { get; set; }  // companions growl, stall robbers, drop produce (1 Hz)
    public double NextCompanionScoutAt { get; set; }   // a deeply bonded companion shares a landmark

    // #2226: and two more gates of that kind. With one field each, only the world that is ticked first ever burned its
    // animals, robbers and machines or fired its sentry posts — it took every 2 Hz turn, base or no base.
    public double NextBurnAt { get; set; }             // lava, fire and the gas sea burn everybody (2 Hz)
    public double LastBurnAt { get; set; }             // …the uptime of this world's last burn pass (the step's real dt)
    public bool BurnPrimed { get; set; }               // …false until this world's first pass, which burns nothing
    public double NextSentryFireAt { get; set; }       // the base sentry posts of this world fire (2 Hz)

    // #2235: the boarded player station's re-staffing throttle. One field for the server ran at double speed with two
    // occupied stations, and the reset went to whichever world crossed the threshold first.
    public double SinceStationStaffCheck { get; set; }

    /// <summary>#2226: the feed-tames this world's creature tick queued for its next one (the meal is eaten inside the
    /// creature loop, the tame edits the list). One queue for the whole server was emptied by whichever world ticked
    /// next — it did not know the animal, so the tame was dropped and the meals were gone.</summary>
    public List<(string ThrowerId, string CreatureId, int Meals)> PendingFeedTames { get; } = new();
    public double NpcBroadcastTimer { get; set; }
    public int NextNpcId { get; set; } = 1;
    public int NextDoorId { get; set; } = 1;
    public int NextDataCubeId { get; set; } = 1;
    public int NextBeaconId { get; set; } = 1;
    public int NextBeamId { get; set; } = 1;
    public int NextNetFragmentId { get; set; } = 1;

    /// <summary>True once the surface fragment roll ran for this residency (#1109). The old "list non-empty"
    /// guard re-rolled zero-fragment worlds on every visit, which would double-count the pity budget.</summary>
    public bool NetFragmentsStamped { get; set; }

    // Per-world weather/environment (TickWeather + BroadcastEnvironment are per-planet: day length, storm
    // chance, atmosphere/oxygen, clouds, weather RNG). time-of-day fraction included; admin time/weather
    // strings stay global on GameServer for now.
    public double DayFraction { get; set; } = 0.35;

    /// <summary>The days (parts of days) the players slept through here since the world was loaded (#4848). Not saved, like
    /// <see cref="DayFraction"/>: both start anew together.</summary>
    public double SkippedDays { get; set; }

    public double DayLength { get; set; } = 600.0;
    public double StormChance { get; set; } = 0.35;
    public string PlanetWeatherMode { get; set; } = "dynamic";
    public double SinceEnvBroadcast { get; set; }
    public int SunColor { get; set; } = 0xFFF6E8;
    public float DayLevel { get; set; } = 1f; // #4720: brighter near the star, dimmer far out
    public int CloudColor { get; set; } = 0xEDEFF2;
    public int SkyColor { get; set; } = 0x8CBFF2;
    public int FloraTint { get; set; } = 0xFFFFFF;
    public int WaterTint { get; set; } = 0x336BD9; // #1758: the water colour of this world (mode 1)
    public int WaterTintMode { get; set; }         // #1758: 0 classic, 1 tint, 2 rainbow
    public float CloudDensity { get; set; } = 0.45f;
    public bool Breathable { get; set; }
    public bool SpaceSky { get; set; }
    public string Biome { get; set; } = "rock";
    public double OxygenExtractability { get; set; }
    public double AtmosphereHeight { get; set; }
    public double AtmosphereDensity { get; set; }

    /// <summary>This world's mist profile (#3269): mist amount, colour, wispiness, fog frequency and the cloud band —
    /// computed once per load in <c>InitWeather</c> (<see cref="MistProfiles.For"/>), sent in the environment message.</summary>
    public MistProfile Mist { get; set; } = MistProfile.None;

    /// <summary>This world's live weather (#900): the current episode, its intensity envelope, wind, the
    /// season phase and the drifting fronts. Created in <c>InitWeather</c> from a seed salted with the
    /// world's <c>LocationId</c> — sharing one RNG stream across worlds was why every planet in a save
    /// used to run the very same weather sequence.</summary>
    public WeatherSim Weather { get; set; } = new(1);

    /// <summary>Per-world event weights from <c>planets.json</c> (acid rain, gale, …); null = catalogue defaults.</summary>
    public IReadOnlyDictionary<string, double>? WeatherEventWeights { get; set; }

    /// <summary>Absolute Y above which the weather reads one ladder step wetter — mountain tops sit in
    /// cloud/snow while the valley below stays clear. The base of the world's cloud band (#3269), else the planet's
    /// base height + amplitude (<see cref="MistProfiles.SummitLineY"/>).</summary>
    public double CloudLineY { get; set; } = double.MaxValue;

    /// <summary>Weather-deposited snow cells on this world (#900), with the seconds of warmth left before
    /// they melt. Tracked separately from ordinary block edits so the melt pass can NEVER remove snow a
    /// player placed themselves.</summary>
    public Dictionary<Vector3i, double> WeatherDeposits { get; } = new();

    /// <summary>#4677: the cells a sandstorm's drifts lie in, with the calm seconds left before the wind carries each away. The
    /// sand counterpart of <see cref="WeatherDeposits"/>, in the same <c>weather_deposit</c> table, told apart by the block.</summary>
    public Dictionary<Vector3i, double> SandDrifts { get; } = new();

    /// <summary>Throttle for the snow and sand pass.</summary>
    public double SinceWeatherDeposit { get; set; }

    /// <summary>Festival-placed cells on this world (#3006: the pumpkins of the harvest festivals) with the block each holds.
    /// Tracked like the weather snow — in the same <c>weather_deposit</c> table, told apart by the block — so the cleanup pass
    /// can NEVER remove a plant a player placed, and a harvested festival plant never regrows.</summary>
    public Dictionary<Vector3i, ushort> FestivalDeposits { get; } = new();

    /// <summary>Throttle for the festival spawn/cleanup pass.</summary>
    public double SinceFestivalDeposit { get; set; }

    /// <summary>Seconds since this world's expiring drop packets were last checkpointed to the store (#1312, per world since #1367).</summary>
    public double SinceLootCheckpoint { get; set; }

    /// <summary>This body's size class (asteroid/moon/planet), set on load — seeds the per-world gravity band.</summary>
    public WorldConstants.WorldSizeClass SizeClass { get; set; } = WorldConstants.WorldSizeClass.Planet;

    /// <summary>This world's seeded gravity multiplier (1.0 = baseline). Sent to clients in
    /// <see cref="WorldEnvironment.GravityFactor"/>; scales jump/walk/jetpack/fall on the client.</summary>
    public float GravityFactor { get; set; } = 1.0f;
}

/// <summary>One player's ship PARKED on a world as a placed voxel structure OBJECT (ship-as-object — the
/// hull is no longer stamped into the world grid). Each player gets their own at their own landing pad, so
/// two players on one planet never share a start point or ship. Gameplay anchors (heal-tank, stations,
/// doors) are pre-resolved to world coordinates from the structure-local cells + the origin.</summary>
internal sealed class LandedShip
{
    public bool Placed { get; set; }
    public Vector3i Origin { get; set; }              // world cell of the structure-local origin (0,0,0)
    public SpaceStructure Structure { get; set; } = new();
    public Vector3f HealTank { get; set; }            // medbay respawn point (world coords)
    public List<(string Type, Vector3f Pos)> Stations { get; } = new(); // world coords
    public List<(string Kind, Vector3f Pos)> Doors { get; } = new(); // door kind + doorway base centre (world coords)
    public LandingGear? Gear { get; set; }            // #4796: struts and ramp, ship-local; worked out when the ship is placed

    /// <summary>Maps a world cell into the structure-local grid (longitude wrap-aware on X).</summary>
    public Vector3i ToLocal(Vector3i world, int circumference)
        => new(WorldConstants.WrapDeltaX(world.X - Origin.X, circumference), world.Y - Origin.Y, world.Z - Origin.Z);
}

/// <summary>
/// Owns the voxel world(s) the server has resident. Today it tracks a single <see cref="Active"/> world and
/// (re)builds it on activation — behaviour-identical to the previous single-<c>_world</c> field — but it is
/// the seam the multi-world work grows from: a dictionary of loaded worlds keyed by location, loaded on
/// demand and unloaded when empty, with each player tracking which one they're in.
/// </summary>
internal sealed class WorldManager
{
    private readonly GameContent _content;
    private readonly WorldGenerator _generator;
    private readonly IWorldRepository _repo;

    public WorldManager(GameContent content, WorldGenerator generator, IWorldRepository repo)
    {
        _content = content;
        _generator = generator;
        _repo = repo;
    }

    private readonly Dictionary<string, LoadedWorld> _loaded = new();

    /// <summary>The worlds whose load has not come to its end yet: one that loads in steps, and now and then one that loads at once.</summary>
    private readonly Dictionary<string, LoadedWorld> _loading = new();

    /// <summary>The world the server is currently operating on (the "Active cursor"). In the multi-world
    /// tick it is set to each occupied world in turn, and to a player's world before handling their
    /// messages. Settable within the assembly so the tick can move the cursor.</summary>
    public LoadedWorld Active { get; set; } = null!;

    /// <summary>All currently resident worlds (one per occupied body once multi-world is on).</summary>
    public IEnumerable<LoadedWorld> Loaded => _loaded.Values;

    /// <summary>True if a world for this body is resident in memory.</summary>
    public bool IsLoaded(string locationId) => _loaded.ContainsKey(locationId);

    /// <summary>The resident world for a body without changing the Active cursor, or null if not loaded.</summary>
    public LoadedWorld? Find(string locationId) => _loaded.TryGetValue(locationId, out var w) ? w : null;

    /// <summary>How many worlds are currently resident.</summary>
    public int Count => _loaded.Count;

    /// <summary>Creates the world of a body whose load begins and makes it active WITHOUT listing it (#4789): until
    /// <see cref="Adopt"/>, <see cref="Loaded"/>, <see cref="IsLoaded"/>, <see cref="Find"/> and <see cref="Count"/> do not know it.</summary>
    public LoadedWorld CreateLoading(PlanetType planet, string locationId, int circumference)
    {
        var world = new LoadedWorld
        {
            World = new ServerWorld(_content, _generator, _repo, planet, locationId, circumference),
            LocationId = locationId,
            PlanetType = planet.Key,
        };
        _loading[locationId] = world;
        Active = world;
        return world;
    }

    /// <summary>The last step of its load is done: from here on everybody sees this world.</summary>
    public void Adopt(LoadedWorld world)
    {
        _loading.Remove(world.LocationId);
        _loaded[world.LocationId] = world;
    }

    /// <summary>The load of a body broke off: its half world is gone.</summary>
    public void DropLoading(string locationId) => _loading.Remove(locationId);

    /// <summary>Whether a body's world is resident or being built. Clean-ups of what worlds keep outside of themselves ask this,
    /// not <see cref="IsLoaded"/>: a half world still needs what its first steps have written.</summary>
    public bool IsLoadedOrLoading(string locationId) => _loaded.ContainsKey(locationId) || _loading.ContainsKey(locationId);

    /// <summary>Points the Active cursor at an already-resident world. Returns false if it isn't loaded.</summary>
    public bool SetActive(string locationId)
    {
        if (_loaded.TryGetValue(locationId, out var w))
        {
            Active = w;
            return true;
        }

        return false;
    }

    /// <summary>Drops a resident world from memory (its chunk edits are already persisted by the repo).
    /// No-op if it isn't loaded. If it is the active cursor, the cursor is first repointed to another
    /// resident world so the world under the cursor is never dropped; if it is the ONLY resident world it
    /// is kept (there must always be an active world). Returns whether the world was dropped.</summary>
    public bool Unload(string locationId)
    {
        if (!_loaded.TryGetValue(locationId, out var w))
        {
            return false;
        }

        if (ReferenceEquals(w, Active))
        {
            // Never drop the world under the cursor (that silently no-ops and leaks it). Repoint to any
            // other resident world first; if this is the only one, keep it — callers guarantee they never
            // unload the default/occupied world, so this branch only guards against a stuck cursor.
            LoadedWorld? other = null;
            foreach (var kv in _loaded)
            {
                if (!ReferenceEquals(kv.Value, w))
                {
                    other = kv.Value;
                    break;
                }
            }

            if (other is null)
            {
                return false;
            }

            Active = other;
        }

        _loaded.Remove(locationId);
        return true;
    }
}

/// <summary>A composed city's world-space footprint (inclusive X/Z bounds, #1793) and whether its roofed rooms are
/// climate-controlled (<see cref="CoolRooms"/>: the G.D.S. city of the lava desert, #1793 — no other city).</summary>
public readonly record struct CityFootprint(int MinX, int MinZ, int MaxX, int MaxZ, bool CoolRooms)
{
    /// <summary>Whether the column (<paramref name="x"/>, <paramref name="z"/>) lies inside the footprint.</summary>
    public bool Contains(int x, int z) => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;
}
