// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Settlement NPCs — humanoid inhabitants stationed at an inhabited settlement's interaction markers
/// (a vendor at the market stall, a quartermaster at the mission board, settlers around town). They
/// are server-authoritative, non-hostile, and never damage the player: they idle and gently wander
/// within a short leash of their home marker, turning to face a nearby player. The client renders
/// them with its avatar renderer from the <see cref="NetNpc"/> projection. Ruined settlements are
/// abandoned and get no NPCs (only scavengeable loot caches).
/// </summary>
public sealed partial class GameServer
{
    private const double NpcBroadcastInterval = 0.2;  // position-sync cadence (client interpolates between)
    private const float NpcWanderLeash = 1.6f;        // how far an NPC drifts from its home marker
    private const float GuardianLeash = 14f;          // #1793: a G.D.S. guardian walks a beat, inside the walls and around them

    /// <summary>The client-side look key of a G.D.S. guardian (#1793): glowing red eyes and the red stripe band.</summary>
    internal const string GuardianLook = "gds_guard";
    private const int NpcStepUp = 1;                  // blocks a stroller steps up in one tick (#1775: a parapet is not a step)
    private const float NpcFaceRange = 6f;            // turn to face a player within this range
    private const float NpcFaceTurnRate = 6f;         // #2666: rad/s an NPC turns its body at (a half-turn in ~0.5 s, never a snap)
    private const double NpcMoveDtCap = 0.25;         // cap per-step movement so big ticks can't jump

    /// <summary>The inhabitants' shared gait: a slow stroll with frequent long pauses, so they stand around and potter
    /// rather than tracing an endless drift loop. Each NPC walks it at its own pace (<see cref="NpcPaceFactor"/>, #3887).</summary>
    private static readonly LocomotionProfile NpcProfile = new()
    {
        Style = LocomotionStyle.Grazer,
        CruiseSpeed = 0.7f,
        BurstSpeed = 0.9f,
        Accel = 2.5f,
        TurnRate = 3.0f,
        HoldMin = 1.2f,
        HoldMax = 3.0f,
        PauseChance = 0.6f,
        PauseMin = 2.0f,
        PauseMax = 5.0f,
        WeaveAmp = 0.15f,
        WeaveFreq = 1.0f,
        VertAmp = 0f,
        VertFreq = 0f,
    };

    /// <summary>The slowest and the fastest pace a villager walks at, as a factor on <see cref="NpcProfile"/> (#3887).</summary>
    internal const float NpcPaceMin = 0.85f, NpcPaceMax = 1.2f;

    /// <summary>A child walks this much faster than a grown-up of the same draw.</summary>
    internal const float ChildPaceFactor = 1.15f;

    /// <summary>#3887 ("every villager strolls at exactly the same pace"): this NPC's own pace, a factor on the shared gait.
    /// Drawn from the same id and name its face is drawn from (the client's <c>NpcLooks.FaceSeed</c>), so it is as stable
    /// as its look; some amble, some walk briskly, a child a little faster. Machines — androids and guardians — keep the
    /// even pace of the shared gait.</summary>
    internal static float NpcPaceFactor(int id, string? name, bool child, bool machine)
    {
        if (machine)
        {
            return 1f;
        }

        uint h = unchecked((uint)((id * 486187739) ^ AtmosphereTints.StableHash(name)));
        h ^= h >> 16;
        h = unchecked(h * 0x7FEB352Du);
        h ^= h >> 15;
        float pace = NpcPaceMin + ((NpcPaceMax - NpcPaceMin) * ((h & 0xFFFFu) / 65535f));
        return child ? pace * ChildPaceFactor : pace;
    }

    /// <summary>The shared gait at <paramref name="npc"/>'s own pace — but never faster than the shared gait's burst
    /// (0.9 blocks/s), the pace a walker on a route (<c>MoveMode.Seek</c>) always took: the route stepping and its world
    /// sweep are tuned to it, and a guard at 1.07 blocks/s wedged itself at the foot of a one-wide staircase until the
    /// fallback had to set it down (<c>BaseResidentsUpstairsTests</c>). So the stroll varies 0.6–0.84 (a child up to the
    /// burst) and a route 0.77–0.9; the brisk ones walk their routes at the burst as before.</summary>
    internal static LocomotionProfile PaceProfile(ServerNpc npc)
    {
        var p = NpcProfile;
        float f = NpcPaceFactor(npc.Id, npc.Name, npc.IsChild, npc.IsRobot);
        p.CruiseSpeed = System.Math.Min(NpcProfile.CruiseSpeed * f, NpcProfile.BurstSpeed);
        p.BurstSpeed = NpcProfile.BurstSpeed * System.Math.Min(f, 1f);
        return p;
    }

    /// <summary>A settlement inhabitant. Lives only on the server; the client sees a <c>NetNpc</c>.</summary>
    internal sealed class ServerNpc
    {
        public int Id;
        public string Role = string.Empty;
        public string Theme = string.Empty;
        public string Settlement = string.Empty; // name of the settlement this NPC belongs to (memory/greeting key)
        public int BaseId; // the founded base this settler belongs to (#1262) — a load-order id: the memory key is pinned in the plan (#2716); 0 = none
        public string CharacterId = string.Empty; // authored story character occupying this slot (#1128), "" = none

        /// <summary>#2598: this villager's own memory key, <c>settle_&lt;hash&gt;#&lt;slot&gt;:&lt;role&gt;</c> (the slot is
        /// their bed or post cell in the settlement layout) — friendship is per PERSON. "" = the NPC keeps the shared role
        /// key (the classic vendor and the quartermaster, guardians, station crew, base residents).</summary>
        public string PersonKey = string.Empty;
        public string LandmarkKey = string.Empty; // #3499: the inhabited landmark this keeper belongs to, "" = none
        public bool SellsOnlyInside; // #3499: a landmark keeper that only sells to a customer in its own closed room (the grocer's rule)
        public string NameKey = string.Empty;
        public string Name = string.Empty; // coined personal name (item 12)
        public Vector3f Home;
        public Vector3f Pos;
        public float Facing;
        public float Size;
        public uint SkinRgb;
        public uint OutfitRgb;
        public uint LegsRgb;
        public bool IsRobot;
        public string Look = string.Empty; // #1793: additive client look key ("" = the plain avatar)
        public bool OtherSideOnly; // #3905: lives on the other side — in the list of the players over there, and of nobody else
        public double WanderPhase;
        public LocomotionState Loco; // stop-and-go loiter/stroll state
        public TickVelocity TickVel; // #2666: the real velocity over the last tick — the client's interpolation tangent
        public float? FaceGoal;      // #2666: the yaw the NPC is turning toward (radians); null = hold its facing

        // --- #1865: base residents ---
        public int BaseSlot; // 0 = the base's founding settler; 1..4 = the residents its beds brought

        /// <summary>How far this NPC strolls around <see cref="Home"/> while idle (was one constant for everyone).</summary>
        public float Leash = NpcWanderLeash;

        // --- #1866: pathfinding ---
        public Vector3f? Goal;            // where the NPC is walking to (null = idle around Home)
        public NpcArrival Arrival;        // what to do on reaching the goal
        public float GoalLeash = NpcWanderLeash; // the leash around the goal once reached
        public List<Vector3f>? Path;      // waypoints (feet positions) toward the goal
        public int PathIndex;
        public bool PathQueued;
        public int PathFailures;
        public double PathRetryAt;
        public Vector3f LastProgressPos;
        public double LastProgressAt;

        // --- #1867: the daily routine ---
        public bool RoutineEnabled;       // base residents, villagers and station crew; never guardians or visiting traders
        public NpcPhase Phase = NpcPhase.Unset;
        public double PhaseCheckedAt = double.NegativeInfinity;
        public Vector3f Work;             // the day anchor (defaults to the spawn home)
        public bool HasWork;
        public Vector3f Rest;             // where the NPC idles when not at work (its spawn home)
        public Vector3i? Bed;             // head cell of the bed this NPC sleeps in
        public Vector3i? Seat;            // chair / bench cell for the evening
        public Vector3i? SickSeat;        // the chair of its sick day (SickDaySystem.cs); null = well, or ill in bed
        public int SickLine;              // which of the ill people's answers comes next
        public int GuardianLine;          // #4741: which of a repaired Guardian's answers comes next
        public bool SeatWait;             // #2122: somebody sat on the seat (#4573: lies in the bed) — resting beside it, looking again each check
        public long FurnitureGen;         // #2655: the world's furniture generation of this NPC's last look around (0 = never looked)
        public double BedlessSince;       // #2655: uptime since which it has had no bed — the fair queue: the longest-bedless picks first
        public bool CabinBed;             // #2655: a kit station resident — bed and chair are its own cabin's (CabinFurnitureReach of Rest)
        public double FurnitureRetryAt;   // #2657: a free station bed stood in a room without air (yet) — look again then; 0 = no retry
        public byte Pose;                // 0 stand, 1 sit, 2 lie (NetNpc.Pose)
        public string ActivityKey = string.Empty;
        public string Held = string.Empty;

        // --- #1868: jobs ---
        public string Job = string.Empty; // "", "vendor", "quartermaster", "guard", "gardener", "craftsman"
        public int SiteCursor;
        public double SiteUntil;
        public double NextYieldAt;
        public List<Vector3f>? Patrol;
        public int PatrolIndex;
        public double NextSightAt;

        // --- #2593: passing greetings ---
        public Dictionary<string, long>? GreetedDay; // player id → the in-game day (MarketDay) of today's hello; lazy
        public double StartledUntil;                  // #3769: uptime until which a startled NPC stands still (a walker too) and looks at AttendPos
        public double StartleReadyAt;                 // #3769: uptime from which this NPC can be startled again
        public double LookUpReadyAt;                  // #4107: uptime from which this NPC looks up at a firework again
        public double AttendUntil;                    // uptime until which the NPC stands still and looks at AttendPos
        public Vector3f AttendPos;                    // where the player it just greeted stood (#2616: or is talking with it)

        // --- #2616: talking with a player (GameServerNpcDialogs.cs) ---
        public double TalkHoldUntil; // uptime until which a player's conversation holds the NPC: no walk, no routine (≤ 60 s per talk)

        // --- #2600: villagers talking to each other (GameServerVillageLife.cs) ---
        public ServerNpc? TalkWith;  // the neighbour this NPC is chatting with (null = nobody); both stand still and face each other
        public double TalkUntil;     // uptime the facing ends at the latest (the conversation ends it earlier)
        public double ChatRestUntil; // uptime before which this NPC starts no new conversation

        // --- #2602: friendly visitors at the base (GameServerBaseGuests.cs) ---
        public bool VisitingAway;               // a villager away visiting a base: not sent, not moved, no routine
        public string GuestKey = string.Empty;  // a merchant/traveller guest's memory key ("guest:<name>", never saved); "" = none
        public int FaceSeed;                    // a fixed client face seed (a neighbour guest wears its villager's face); 0 = derived

        // --- #2640/#2641: the wilderness folk (GameServerLodges*.cs, GameServerNpcWork.cs) ---
        public string LodgeKey = string.Empty;  // the lodge this resident lives at ("x:z" of its origin); "" = none
        public NpcWorkState? WorkState;         // the shared job state machine's state (lodge residents, wanderers); lazy

        // --- #3445: riding a train as a passenger (GameServerRailPassengers.cs) ---
        public string TrainId = string.Empty;   // the train it rides ("" = on foot); the train places it every tick
        public string RideFrame = string.Empty; // its frame (RailRules.FrameId) — NetNpc.FrameId
        public Vector3f RideLocal;              // the wagon-local offset (a seat or a standing spot)
        public float RideYaw;                   // its facing in the wagon (radians, 0 = toward the cab)

        // --- #3446: a trip by train between two places (GameServerRailTrips.cs) ---
        public RailTrip? Trip;                  // the trip it is on (null = none): its routine, chatter and jobs pause

        // --- the lively places: a villager's errand rounds by day (GameServerNpcErrands.cs) ---
        public bool OnErrand;                   // walking to an anchor of its settlement, or standing at one
        public PlaceAnchorKind ErrandKind;      // which kind of anchor
        public double ErrandUntil;              // uptime its stay at the anchor ends (0 = still on the way)
        public double ErrandNextAt;             // uptime before which it starts no new errand (0 = not scheduled yet)
        public int ErrandCount;                 // errands done in the current round — a round ends at home
        public int ErrandRound;                 // how many errands the current round has (0 = no round drawn)
        public string? ErrandHeld;              // what it held before an errand put something in its hand (null = nothing changed)
        public double ErrandWeatherAt;          // uptime of the next look at the sky while it stands outside
        public double NodReadyAt;               // uptime from which it nods to a neighbour again
        public bool HomeChore;                  // it walks home after a round and will sweep there until the next one

        // The lively places, the children (GameServerChildren.cs): a villager who lives in a bed with a child marker.
        public bool IsChild;                    // role "child": plays by day, has no wish, no trade, no friendship, no AI line
        public bool Playing;                    // on a short run to a playmate, a parent or a spot on the plaza
        public double PlayNextAt;               // uptime of its next run
        public double ChildWaveAt;              // uptime from which it waves at a passing player again
        public int ChildLine;                   // which of its answers comes next when a player speaks to it
        public SchoolChild? School;             // its school day (SchoolDaySystem.cs), null until it has looked at the clock once
        public bool HasPet;                     // one of the households that keep a small animal (GameServerHouseholdPets.cs)
        public bool VisitingPilot;              // the merchant of a trader ship moored at this station (GameServerDockedTraders.cs)
        public bool ServiceRounds;              // the one of a kit station's crew that walks the posts by day (GameServerStationRounds.cs)
        public int RoundStop;                   // … and the stop of the round it walked to last
        public bool BenchSeat;                  // its evening seat is a bench on the plaza: only in dry weather
        public bool BenchWet;                   // … and the weather its evening was last decided in (a change decides again)
    }

    /// <summary>What an NPC does when it reaches its walk goal (#1867).</summary>
    internal enum NpcArrival : byte { None, LieInBed, SitOnSeat }

    /// <summary>The routine phase an NPC is in (#1867); <c>Festival</c> = in the ring of a village festival (#2604),
    /// <c>Sick</c> = at home with a cold until bedtime (SickDaySystem.cs), <c>NightRound</c> = a police officer or a repaired
    /// Guardian on the night watch's round (#4741, PoliceNightSystem.cs).</summary>
    internal enum NpcPhase : byte { Unset, Day, Evening, Night, Festival, Sick, NightRound }

    private List<ServerNpc> _npcs => _worlds.Active.Npcs;
    private double _npcBroadcastTimer { get => _worlds.Active.NpcBroadcastTimer; set => _worlds.Active.NpcBroadcastTimer = value; }
    private readonly List<PlayerSession> _npcTargets = new(); // reused per tick (no per-tick LINQ alloc)
    private int _nextNpcId { get => _worlds.Active.NextNpcId; set => _worlds.Active.NextNpcId = value; }

    /// <summary>Read-only view of live settlement NPCs (id/role/current/home) for tests + inspection.</summary>
    public IReadOnlyList<(int Id, string Role, Vector3f Pos, Vector3f Home)> NpcSnapshots
        => _npcs.Select(n => (n.Id, n.Role, n.Pos, n.Home)).ToList();

    /// <summary>Number of NPCs currently populating the world's settlement.</summary>
    public int NpcCount => _npcs.Count;

    /// <summary>
    /// Populates every inhabited settlement (#1887): one resident per bed of its stamped layout, capped per size, the
    /// posts (vendor, quartermaster, gardener, craftsman, innkeeper) staffed by them, the G.D.S. guardians extra — see
    /// <see cref="SpawnSettlementResidents"/>. Deterministic from the world's seeded RNG. No-op for ruins.
    /// </summary>
    private void SpawnSettlementNpcs(System.Random rng)
    {
        _npcs.Clear();
        _npcBroadcastTimer = 0;
        _nextNpcId = 1;

        // Every inhabited settlement on this world gets its own residents (ruins are abandoned).
        foreach (var settlement in _settlements)
        {
            if (settlement.Ruined)
            {
                continue;
            }

            // #1887: the beds are the residents (capped per size), the posts are staffed by them, guardians stay extra.
            SpawnSettlementResidents(settlement, rng);
        }

        // #3983: the landmarks stamped before the settlements (the given ones — a city's landmarks among them) lost their
        // residents to the clear above: staff them again (idempotent; a world without such a landmark spawns nothing more).
        foreach (var lm in _landmarks)
        {
            SpawnLandmarkResidents(lm);
        }

        SpawnRepairedGuardians(); // #4741: last, with ids and a generator of their own

        if (_npcs.Count > 0)
        {
            _log.Info($"Spawned {_npcs.Count} NPCs across {_settlements.Count(s => !s.Ruined)} inhabited settlement(s).");
        }
    }

    private ServerNpc MakeNpc(string role, string theme, bool robotic, Vector3f home, System.Random rng)
    {
        // Human skin tones, deliberately SPREAD across the range rather than sampled from one tan band.
        // The old five (F2C9A0, D9A066, 8D5524, C68642, FFDBAC) had four neighbours in the same light-to-mid
        // tan, so a settlement full of NPCs read as one skin tone — a player reported exactly that ("sie
        // sollten wie Menschen 2 verschiedene Hautfarben haben") while the variety technically existed.
        // Ordered light → dark with visible gaps between steps so adjacent rolls are told apart at
        // gameplay distance, not just in a colour picker.
        uint[] skinTones =
        {
            0xFFE0C4, 0xF2C9A0, 0xE8B98A, 0xD9A066, 0xC68642,
            0xA9713A, 0x8D5524, 0x6B3F1E, 0x4A2A15,
        };
        // Android chassis tones — a small spread so robots aren't one stamped grey either (#711).
        uint[] chassisTones = { 0xBFC7CF, 0xD5DBE1, 0xA8B2BC, 0xC9CCB8 };
        // Six outfit tones per theme (was three), lifted out of the mud: the client multiplies these by the
        // greyscale suit texture, so anything authored dark lands near black on screen (#711).
        // (A station's own exchange dresses as the trade it belongs to — StationPurposes.LookOf.)
        uint[] outfitByTheme = BlocksBeyondTheStars.WorldGeneration.StationPurposes.LookOf(theme) switch
        {
            "miners" => new uint[] { 0xD97B29, 0xA8ADB5, 0x8A6A45, 0xE0B23C, 0x6E7B8A, 0xB5651D },
            "traders" => new uint[] { 0x3D7EBF, 0x8A63BF, 0xD9AE33, 0x2FA48E, 0xC24B5A, 0x2E5E8C },
            "researchers" => new uint[] { 0xECECEC, 0x5FB6E0, 0xBFD7EA, 0x9AD9C0, 0xC9C2E8, 0xE8D9A0 },
            "medics" => new uint[] { 0xF2F4F5, 0x9AD9C0, 0xE6F0F7, 0x7FC8A9 },
            "grocer" => new uint[] { 0xC24B5A, 0xE0B23C, 0x5C9950, 0xF2E3C6 },
            "arms" => new uint[] { 0x3E4A3D, 0x5C5346, 0x2F3640, 0x7A5C3A },
            "sage" => new uint[] { 0x5E3391, 0x2E5E8C, 0x8A63BF, 0xB5A36B },
            "tamer" => new uint[] { 0x8A6A45, 0x6E8F3A, 0xA37B4F, 0x5C7A4A },
            "blocks" => new uint[] { 0xD97B29, 0x8A8F96, 0x6B5C4A, 0xE0B23C },
            "gatherers" => new uint[] { 0x6E8F3A, 0xA37B4F, 0xB3A05C, 0x5C7A4A }, // #2641: the wilderness folk
            "woodcutters" => new uint[] { 0xA8432F, 0x6B5C4A, 0x3E6B3A, 0x8A6A45 },
            "hunters" => new uint[] { 0x5C5346, 0x6E7B4A, 0x7A5C3A, 0x4E5A3E },
            _ => new uint[] { 0x5C9950, 0xA37B4F, 0x7C9950, 0xB3A05C, 0x6B8FA3, 0x9C6B3C }, // settlers (default)
        };

        // Trousers are picked independently of the top, so two NPCs sharing a jacket colour still differ.
        uint[] legsTones = { 0x4A4E57, 0x5C5346, 0x3E4A5C, 0x6B5C4A, 0x777C85, 0x4E3D30 };

        // #1793: a planet type may dictate its inhabitants' wardrobe — the G.D.S. city dresses in purple and red.
        var wardrobe = _world.Planet?.NpcOutfitRgb;
        if (wardrobe is { Length: > 0 })
        {
            outfitByTheme = wardrobe;
        }

        string nameKey = role switch
        {
            "vendor" => "npc.role.vendor",
            "quartermaster" => "npc.role.quartermaster",
            "guardian" => "npc.role.guardian",
            _ => ThemeNameKey(theme), // #3768: the place's theme — but nobody who cannot trade is called a trader
        };

        // A deterministic personal name from the same seeded rng (robots get a unit designation).
        string name = robotic ? BlocksBeyondTheStars.WorldGeneration.NameGenerator.Robot(rng) : BlocksBeyondTheStars.WorldGeneration.NameGenerator.Person(rng);

        return new ServerNpc
        {
            Id = _nextNpcId++,
            Role = role,
            Theme = theme,
            NameKey = nameKey,
            Name = name,
            Home = home,
            Pos = home,
            Rest = home, // #1867: where it idles when not at work (a base resident's is re-assigned by the base scan)
            Facing = (float)(rng.NextDouble() * System.Math.PI * 2),
            Size = 0.92f + (float)rng.NextDouble() * 0.16f, // people vary a little (±8 %), not like fauna (#711)
            SkinRgb = robotic ? chassisTones[rng.Next(chassisTones.Length)] : skinTones[rng.Next(skinTones.Length)],
            OutfitRgb = outfitByTheme[rng.Next(outfitByTheme.Length)],
            LegsRgb = legsTones[rng.Next(legsTones.Length)],
            IsRobot = robotic,
            WanderPhase = rng.NextDouble() * System.Math.PI * 2,
            BedlessSince = _uptime, // #2655: everyone starts without a bed — in the queue from the moment they arrive
        };
    }

    private void TickNpcs(double dt)
    {
        if (_npcs.Count == 0)
        {
            return;
        }

        // Reuse a field list instead of allocating a fresh Where(...).ToList() every tick (15 Hz).
        _npcTargets.Clear();
        foreach (var s in JoinedInActiveWorld())
        {
            // #2713: an owner aboard still watches a guest of theirs walk home — the NPCs keep moving meanwhile.
            if ((!_shipPlaced || !s.State.AboardShip || WatchesGuestLeave(s)) && !InSpace(s.State.PlayerId))
            {
                _npcTargets.Add(s);
            }
        }

        var targets = _npcTargets;
        if (targets.Count == 0)
        {
            return; // nobody on the surface — freeze NPCs (no need to sim/broadcast)
        }

        MoveNpcs(targets, dt);

        _npcBroadcastTimer += dt;
        if (_npcBroadcastTimer >= NpcBroadcastInterval)
        {
            _npcBroadcastTimer = 0;
            BroadcastNpcs();
        }
    }

    private void MoveNpcs(List<PlayerSession> targets, double dt)
    {
        double moveDt = System.Math.Min(dt, NpcMoveDtCap);
        // #1530: area of interest — an NPC farther than every player's streamed radius (+ a two-chunk margin)
        // stands still: nobody can see it, its leash keeps it within 1.6 blocks of home anyway, and the ground
        // column scan + O(n²) separation + wall sweep it would pay are the whole cost of a far settlement.
        float aoi = MaxStreamRadiusBlocks(targets) + 2 * BlocksBeyondTheStars.Shared.World.WorldConstants.ChunkSize;
        float aoiSq = aoi * aoi;
        var crewStation = ActivePlayerStation(); // #1775: on a player station the crew is kept to its sealed pocket
        foreach (var npc in _npcs)
        {
            if (npc.VisitingAway || npc.TrainId.Length > 0)
            {
                continue; // #2602: away visiting a base — the guest walking there is this villager; #3445: the train carries it
            }

            // #1775: the net — a crew member outside the pocket its post breathes in (a legacy spawn inside the hull,
            // a wall built around it, a door it slipped through) is set back home rather than left in the vacuum.
            if (crewStation != null && OutsideCrewPocket(crewStation, npc.Home, npc.Pos))
            {
                npc.Pos = npc.Home;
                npc.Loco.ModeTimer = 0f;
                continue;
            }

            bool inReach = false;
            foreach (var t in targets)
            {
                if (WrapDistSq(t.State.Position, npc.Pos) <= aoiSq)
                {
                    inReach = true;
                    break;
                }
            }

            if (!inReach)
            {
                continue;
            }

            // #2666: every look-at below only sets where the NPC turns to; the body turns there at a person's pace.
            TurnNpcToFaceGoal(npc, moveDt);

            // #1867: someone sitting on a chair or lying in bed stays put (a seated one still looks at a visitor).
            if (npc.Pose != 0)
            {
                if (npc.Pose == 1 && TalkPartner(npc) is { } tablemate)
                {
                    FaceTowards(npc, tablemate.Pos); // #2600: two villagers chatting at the tavern table look at each other
                }
                else if (npc.Pose == 1 && NearestPlayerPosition(targets, npc.Pos) is { } visitor
                    && WrapDistSq(visitor, npc.Pos) <= NpcFaceRange * NpcFaceRange)
                {
                    FaceTowards(npc, visitor);
                }

                continue;
            }

            // #2616: talking with a player — stand still and look at them; a walk the NPC was on waits (its route is kept,
            // and the pause is no "stuck"). The hold lapses after a minute per talk — then the routine may walk it on.
            if (_uptime < npc.TalkHoldUntil)
            {
                FaceTowards(npc, npc.AttendPos);
                npc.LastProgressAt = _uptime;
                continue;
            }

            // #3769: startled by a shot or a swing — stand still and look at the shooter. On a route too: the walk waits
            // as it does in a talk (the attend below only holds an NPC that stands anyway).
            if (_uptime < npc.StartledUntil)
            {
                FaceTowards(npc, npc.AttendPos);
                npc.LastProgressAt = _uptime;
                continue;
            }

            // #2604: at the village festival — stand at the ring spot and look at the middle of the square.
            if (npc.Goal is null && npc.Phase == NpcPhase.Festival && FestivalPlaceOf(npc) is { } festival)
            {
                FaceTowards(npc, festival.Anchor);
                continue;
            }

            // #2600: chatting with a neighbour — stand still and look at them (walking off, a dialogue or bedtime ends it).
            if (npc.Goal is null && TalkPartner(npc) is { } partner)
            {
                FaceTowards(npc, partner.Pos);
                continue;
            }

            // #2593: an NPC that just greeted a passer-by pauses for a moment and looks at them (never one on a route —
            // walkers don't greet).
            if (_uptime < npc.AttendUntil && npc.Goal is null)
            {
                npc.FaceGoal = (float)System.Math.Atan2(
                    WorldConstants.WrapDeltaX((double)npc.AttendPos.X - npc.Pos.X, _world.Circumference), npc.AttendPos.Z - npc.Pos.Z);
                continue;
            }

            // #2627: a trading keeper at work stays at the counter while a customer is near — back to its spot, then it
            // stands there facing them instead of strolling off mid-trade (GameServerVendorTrade.cs).
            bool backToCounter = false;
            if (KeeperCustomer(npc, targets) is { } customer)
            {
                if (KeeperAtSpot(npc))
                {
                    FaceTowards(npc, customer);
                    continue;
                }

                backToCounter = true;
            }

            MoveMode intent;
            Vector3f? target;
            bool following = false;
            if (npc.Goal is { } goal)
            {
                // #1866: walking somewhere — along a route, through doors.
                if (GoalStep(npc, goal, targets) is not { } step)
                {
                    continue; // waiting for a route, or just arrived
                }

                intent = step.Intent;
                target = step.Target;
                following = true;
            }
            else
            {
                // Loiter ↔ stroll around home: stand a while, then potter to a new spot within the leash, then stand
                // again (instead of forever tracing one closed drift loop). Stray past the leash → head straight home.
                float hx = (float)WorldConstants.WrapDeltaX((double)npc.Pos.X - npc.Home.X, _world.Circumference), hz = npc.Pos.Z - npc.Home.Z;
                float leash = npc.Role == "guardian" && !IsRepairedGuardian(npc) ? GuardianLeash : npc.Leash; // #1793: guardians patrol; #1865: residents stroll wider
                bool beyondLeash = backToCounter || hx * hx + hz * hz > leash * leash;
                intent = beyondLeash ? MoveMode.Seek : leash <= 0.05f ? MoveMode.Pause : MoveMode.Roam;
                target = beyondLeash ? Unwrapped(npc.Pos, npc.Home) : (Vector3f?)null;
                if (intent == MoveMode.Pause)
                {
                    continue; // a zero leash: stand exactly here (the vendor behind the counter)
                }
            }

            var res = LocomotionController.Step(npc.Loco, PaceProfile(npc), npc.Pos, intent, target, moveDt, (uint)npc.Id); // #3887
            npc.Loco = res.State;

            // Follow the REAL floor instead of freezing Y at spawn forever (#711): when the block column is
            // loaded and has a standable cell near the NPC, use it — so a doorstep lifts them and a mined-out
            // floor drops them instead of leaving them hanging in mid-air. Capped at ±2 blocks per step (a
            // strolling settler doesn't climb cliffs). When the column has no answer (chunk unloaded
            // server-side, someone walled the cell in, or only a far-off cell) fall back to the home marker's
            // floor Y — never the noise surface, which inside a stamped settlement can be metres off. Up is
            // one block at most (#1775): the upward probe used to lift a stroller onto any wall whose top sat two
            // above its feet — a station's one-block parapet — from where the next step dropped it outside. The top of
            // furniture is no floor (#1895): the probe does not find it, so the table stays a wall at the feet.
            int gx = (int)System.Math.Floor(res.Position.X), gz = (int)System.Math.Floor(res.Position.Z);
            int refY = (int)System.Math.Floor(npc.Pos.Y);
            float nextY = TryNpcGroundFeetYAt(gx, gz, refY, out int feet) && feet - refY <= NpcStepUp && refY - feet <= 2
                ? feet : following ? npc.Pos.Y : npc.Home.Y;
            var raw = new Vector3f(res.Position.X, nextY, res.Position.Z);

            // #1866: a walker on its route passes other people instead of shoving them back into a doorway (two
            // settlers meeting in a one-wide corridor used to push each other to a standstill).
            var next = following ? raw : SeparateFromNpcs(npc, raw, moveDt);

            // NPCs don't wander into the player's ship — or through their building's walls/doors. The world
            // check sweeps the whole step (not just the endpoint) so an NPC can't tunnel through a one-block
            // wall or station glass pane when its wander arc clears it on the far side. On a player station a
            // step that would leave the sealed pocket of the NPC's post is a wall too (#1775): the crew walks
            // from room to room through the station's doors, never out into the vacuum.
            bool blocked = EntityBlockedByShip(next) || PathBlockedByTerrain(npc.Pos, next)
                || (crewStation != null && OutsideCrewPocket(crewStation, npc.Home, next));
            if (!blocked && ClosedDoorOnStep(npc.Pos, next) is { } door)
            {
                blocked = true;
                if (following)
                {
                    OpenDoorForNpc(door); // #1866: a hinge/wooden door swings open; a slide door opens by itself next tick
                }
            }

            if (!blocked)
            {
                npc.Pos = next;
            }
            else
            {
                npc.Loco.ModeTimer = 0f; // blocked by a wall → re-pick a heading next tick rather than pushing in
            }

            // Face the nearest player if one is close; else face the way it's walking (and keep the last facing
            // while standing still, so a paused NPC doesn't snap back to a default heading).
            // Someone walking somewhere (#1866) looks where they are going, not over the shoulder at a passer-by.
            var nearest = following ? null : NearestPlayerPosition(targets, npc.Pos);
            if (nearest is { } np && WrapDistSq(np, npc.Pos) <= NpcFaceRange * NpcFaceRange)
            {
                FaceTowards(npc, np);
            }
            else if (res.Moving)
            {
                // controller heading is math-convention (dirX=cos, dirZ=sin); NPC facing yaw is atan2(dirX, dirZ).
                npc.FaceGoal = (float)System.Math.Atan2(System.Math.Cos(res.Facing), System.Math.Sin(res.Facing));
            }
        }
    }

    /// <summary>#2666: turns an NPC's body toward its <see cref="ServerNpc.FaceGoal"/> at <see cref="NpcFaceTurnRate"/> — a look at a
    /// visitor, a neighbour or the way it walks used to snap the body round in one tick.</summary>
    private static void TurnNpcToFaceGoal(ServerNpc npc, double dt)
    {
        if (npc.FaceGoal is not { } goal)
        {
            return;
        }

        float diff = (float)System.Math.IEEERemainder(goal - npc.Facing, 2 * System.Math.PI);
        float step = NpcFaceTurnRate * (float)dt;
        npc.Facing = System.Math.Abs(diff) <= step ? goal : npc.Facing + (System.Math.Sign(diff) * step);
    }

    /// <summary>Personal space between two people, as a fraction of their combined size (a 0.92–1.08 settler
    /// keeps ~0.8 m to the next). People used to have no separation at all — the creature boids (#651) kept
    /// herds apart while settlers and station folk stood inside each other (#1272).</summary>
    private const float NpcSeparationFactor = 0.8f;

    /// <summary>Nudges an NPC's next position away from the nearest other NPC when they are closer than their
    /// personal space. Applied BEFORE the world/ship path check, so a nudge into a wall is refused like any
    /// other step. Standing NPCs are nudged too, so an existing pile-up drifts apart on its own. O(n) per NPC
    /// against the world's short NPC list; plain coordinates (a seam-straddling pair just keeps overlapping for
    /// a moment, like the creature flocks).</summary>
    private Vector3f SeparateFromNpcs(ServerNpc self, Vector3f next, double dt)
    {
        ServerNpc? nearest = null;
        float nearestSq = float.MaxValue;
        foreach (var other in _npcs)
        {
            if (ReferenceEquals(other, self))
            {
                continue;
            }

            float dx = other.Pos.X - next.X, dz = other.Pos.Z - next.Z;
            float distSq = dx * dx + dz * dz;
            if (distSq < nearestSq)
            {
                nearestSq = distSq;
                nearest = other;
            }
        }

        if (nearest is null)
        {
            return next;
        }

        float sepDist = NpcSeparationFactor * 0.5f * (self.Size + nearest.Size);
        return NudgeApart(next, nearest.Pos, sepDist, (float)(NpcProfile.CruiseSpeed * dt));
    }

    /// <summary>Pushes <paramref name="pos"/> horizontally away from <paramref name="other"/> until they are
    /// <paramref name="sepDist"/> apart, moving at most <paramref name="maxStep"/> per call. Two bodies on exactly
    /// the same spot pick +X so they still come apart.</summary>
    internal static Vector3f NudgeApart(Vector3f pos, Vector3f other, float sepDist, float maxStep)
    {
        float dx = pos.X - other.X, dz = pos.Z - other.Z;
        float d = (float)System.Math.Sqrt(dx * dx + dz * dz);
        if (d >= sepDist)
        {
            return pos;
        }

        float gap = sepDist - d; // how much personal space is missing (measured before the fallback below)
        if (d < 1e-4f)
        {
            dx = 1f;
            dz = 0f;
            d = 1f;
        }

        float push = System.Math.Min(gap, System.Math.Max(0f, maxStep));
        return new Vector3f(pos.X + dx / d * push, pos.Y, pos.Z + dz / d * push);
    }

    /// <summary>True if moving from <paramref name="from"/> to <paramref name="to"/> would pass through (or end
    /// inside) a solid block. Samples the segment every ~quarter block so an NPC can't tunnel through a one-block
    /// wall or glass pane in a single wander step (the endpoint alone could land in open air on the far side).</summary>
    private bool PathBlockedByWorld(Vector3f from, Vector3f to)
        => PathBlockedByTerrain(from, to) || ClosedDoorOnStep(from, to) is not null;

    /// <summary>The wall half of <see cref="PathBlockedByWorld"/> (#1866): blocks only, no doors — the mover asks about
    /// doors separately, because a walking NPC opens a door where a wall stops it.</summary>
    private bool PathBlockedByTerrain(Vector3f from, Vector3f to)
    {
        float dx = to.X - from.X, dz = to.Z - from.Z;
        float dist = (float)System.Math.Sqrt(dx * dx + dz * dz);
        int steps = System.Math.Max(1, (int)System.Math.Ceiling(dist / 0.25f));
        for (int s = 1; s <= steps; s++)
        {
            float f = s / (float)steps;
            var at = new Vector3f(from.X + dx * f, to.Y, from.Z + dz * f);
            if (BlockedByWorld(at))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A closed door entity is a wall to a walking NPC (#1775): a doorway is air in the block grid — the
    /// door fills it as an entity — so the crew used to stroll through a shut airlock into the vacuum outside.
    /// Covers the door's gap (its width along the wall axis, one cell across it, three cells high). Creatures ask
    /// the same question since #1862; a companion asks with <paramref name="handOperatedOnly"/>, so a slide or
    /// energy door — which opens for its owner but never for the pet — can never strand it outside.</summary>
    private bool ClosedDoorBlocks(Vector3f pos, bool handOperatedOnly = false)
    {
        int y = (int)System.Math.Floor(pos.Y);
        int circ = _world.Circumference;
        foreach (var d in _doors)
        {
            int floor = (int)System.Math.Floor(d.Pos.Y);
            if (d.Open || y < floor || y > floor + 2 || (handOperatedOnly && !DoorBlocks.IsHandOperated(d.Kind)))
            {
                continue;
            }

            float cx = (float)(circ > 0 ? WorldConstants.WrapDeltaX((double)pos.X - d.Pos.X, circ) : pos.X - d.Pos.X);
            float cz = pos.Z - d.Pos.Z;
            float along = d.AxisX ? cx : cz, across = d.AxisX ? cz : cx;
            if (System.Math.Abs(across) < 0.5f && System.Math.Abs(along) < d.Width / 2f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when nothing solid stands between <paramref name="from"/> and <paramref name="to"/> (both
    /// lifted to roughly eye height). Unlike <see cref="PathBlockedByWorld"/> this samples the segment in 3D —
    /// the Y axis included — so a player who drops into a cave or puts a wall/ridge between themselves and a
    /// hunter genuinely breaks the sightline. Used to gate aggression/damage on line-of-sight: an enemy can't
    /// bite (or keep chasing) a target it can't see. Sampled in the target's unwrapped frame so it stays correct
    /// across the longitude seam; the world's block lookup canonicalises each cell, so raw coords are fine.</summary>
    private bool HasLineOfSight(Vector3f from, Vector3f to)
        => HasLineOfSight(from, to, SightEyeHeight, SightEyeHeight, skipToCell: false);

    /// <summary>How far above the feet a body's sight starts (both ends of <see cref="HasLineOfSight(Vector3f, Vector3f)"/>).</summary>
    private const float SightEyeHeight = 1.5f;

    /// <summary>The sightline with its own lift per end. <paramref name="skipToCell"/> ignores the cell the
    /// <paramref name="to"/> end sits in — for a sentry post (#2236) whose ray starts at its own block: lifting the
    /// post's end by an eye height put the last samples in the cell ABOVE the post, so a roof block (or a second
    /// post stacked on top) blinded it against everything standing on its own floor.</summary>
    private bool HasLineOfSight(Vector3f from, Vector3f to, float fromLift, float toLift, bool skipToCell)
        => HasLineOfSight(from, to, fromLift, toLift, skipToCell, walkThroughPasses: false);

    /// <summary>The PLAYER's line of fire (#2533): the plain sightline, except that every cell the player walks through —
    /// a tree crown, a grass tuft or other flora, a torch, a ladder (<see cref="Shared.Definitions.WalkThroughBlocks"/>) —
    /// is no cover. What you can walk through, you can shoot and hit through. Glass and walls still stop the shot, and
    /// fluids still eat it. Only the player's attack validation uses this: every enemy, creature, bandit, sentry and
    /// companion keeps <see cref="HasLineOfSight(Vector3f, Vector3f)"/>, so a bush or a crown stays cover against them.</summary>
    private bool HasAttackLineOfSight(Vector3f from, Vector3f to)
        => HasLineOfSight(from, to, SightEyeHeight, SightEyeHeight, skipToCell: false, walkThroughPasses: true);

    private bool HasLineOfSight(Vector3f from, Vector3f to, float fromLift, float toLift, bool skipToCell, bool walkThroughPasses)
    {
        var dst = Unwrapped(from, to);
        float ax = from.X, ay = from.Y + fromLift, az = from.Z;
        float dx = dst.X - ax, dy = (dst.Y + toLift) - ay, dz = dst.Z - az;
        float dist = (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
        int steps = System.Math.Max(1, (int)System.Math.Ceiling(dist / 0.25f));
        int px = int.MinValue, py = int.MinValue, pz = int.MinValue;
        int tx = (int)System.Math.Floor(dst.X), ty = (int)System.Math.Floor(dst.Y + toLift), tz = (int)System.Math.Floor(dst.Z);
        int fluidCells = 0;
        for (int s = 1; s < steps; s++) // skip both endpoints — the bodies themselves aren't occluders
        {
            float f = s / (float)steps;
            int x = (int)System.Math.Floor(ax + dx * f);
            int y = (int)System.Math.Floor(ay + dy * f);
            int z = (int)System.Math.Floor(az + dz * f);
            if (x == px && y == py && z == pz)
            {
                continue; // #1530: four samples per block land in the same cell most of the time — test it once
            }

            px = x;
            py = y;
            pz = z;
            if (skipToCell && x == tx && y == ty && z == tz)
            {
                continue; // the post's own block is the shooter, not cover
            }

            var id = _world.GetBlock(new Vector3i(x, y, z)); // #1530: one read for both tests below
            if (IsSolidBlock(id))
            {
                if (walkThroughPasses && _content.BlockById(id) is { } def
                    && Shared.Definitions.WalkThroughBlocks.IsWalkThrough(def.Key))
                {
                    continue; // #2533: the player's shot passes what the player walks through (leaves, flora, a torch)
                }

                return false; // a wall stops sight on the very first cell, as it always did
            }

            // #1698: a fluid does not wall sight off, it EATS it. Water blocking outright was right for
            // "no aggro across a lake" and wrong for everything at swimming distance: a player diving in her
            // own moat could not hit an animal three blocks away, because every cell between the two of them
            // was water. Now murk accumulates — a few cells of water are see-through, a lake still is not.
            if (IsFluid(id.Value) && ++fluidCells > FluidSightRange)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>How many fluid cells a sightline may cross before the murk closes it (#1698). Big enough for a
    /// fight in a moat, a pool or the shallows — small enough that a lake or an ocean still hides what is on
    /// the far side of it, which is what the original hard block was protecting. Shared with the client's
    /// render-side sight mirror so a tracer is never drawn for a shot the server refused (and vice versa).</summary>
    private const int FluidSightRange = WorldConstants.FluidSightRange;

    /// <summary>Test/util: expose the sightline check so the line-of-sight gating can be verified directly,
    /// without fighting the enemy/creature ground-snapping that would move a hand-placed combatant.</summary>
    public bool HasLineOfSightForTest(Vector3f from, Vector3f to) => HasLineOfSight(from, to);

    /// <summary>Test/util: the player's line of fire (#2533), which passes walk-through cells.</summary>
    public bool HasAttackLineOfSightForTest(Vector3f from, Vector3f to) => HasAttackLineOfSight(from, to);

    /// <summary>True if an NPC's body (feet + head) would sit inside a colliding block at this position — a wall,
    /// so it can't stroll there. A doorway opening stays air, so NPCs pass through doorways but not walls.
    /// Fluids block too (<c>fluidsPass: false</c>): settlement NPCs have no swim logic, so a pond must stay a
    /// wall to them even though a player swims straight in. A rug or a floor panel is walked through (#1895).</summary>
    private bool BlockedByWorld(Vector3f pos)
    {
        int x = (int)System.Math.Floor(pos.X);
        int y = (int)System.Math.Floor(pos.Y);
        int z = (int)System.Math.Floor(pos.Z);
        return NpcBodyBlockedAt(x, y, z)       // feet
            || NpcBodyBlockedAt(x, y + 1, z);  // head
    }

    /// <summary>Whether a block is a solid block. Keyed on the block's <c>Solid</c> flag, not just "non-air", so the
    /// two are kept distinct: <b>glass</b> is solid-but-transparent (blocks sight, you see through it), while a
    /// non-solid transparent block like <b>water</b> is passable. Air is never solid.</summary>
    private bool IsSolidBlock(BlockId id)
    {
        if (id.IsAir)
        {
            return false;
        }

        var def = _content.BlockById(id);
        return def == null || def.Solid; // unknown id → treat as solid (safe default)
    }

    /// <summary>The no-load cell form of <see cref="IsCollidingBlock"/> used by the creature gates: an unloaded chunk
    /// reads as air (permissive, matching <c>StandableAt</c>), so a per-tick movement check never generates chunks
    /// as a side effect. Fluids never block an animal — swimmers live in them — and flying species additionally
    /// pass through tree canopies (their hover altitude sits right inside the crown on forest worlds).</summary>
    private bool IsCollidingCellIfLoaded(int x, int y, int z, bool foliagePasses)
        => IsCollidingBlock(_world.GetBlockIfLoaded(new Vector3i(x, y, z)), fluidsPass: true, foliagePasses);

    /// <summary>Whether a block actually <b>collides</b> with a walking body. <see cref="IsSolidBlock"/> keys on
    /// the <c>Solid</c> flag alone, which defaults to <c>true</c> — so every cross-billboard prop (small flora,
    /// the torch/lantern, the walk-through ladder) counts as solid there even though the mesher gives it no
    /// collider and the player strolls straight through it. Movement must use this predicate instead, or a
    /// meadow would be an impassable wall for anything that isn't a player. Sight (<see cref="HasLineOfSight"/>)
    /// keeps the plain solid test. The block id alone: an NPC also asks the cell's form (<see cref="NpcBodyBlocked"/>).</summary>
    private bool IsCollidingBlock(BlockId id, bool fluidsPass, bool foliagePasses)
    {
        // Fluids are decided EXPLICITLY, not via the Solid flag: water is Solid=false in the content DB
        // (a submerged player must not read as entombed — see GameServerSpawnSafety), yet a pond must stay
        // a wall to a walking NPC (fluidsPass: false) while swimmers wade right through (fluidsPass: true).
        if (IsFluid(id.Value))
        {
            return !fluidsPass;
        }

        if (!IsSolidBlock(id))
        {
            return false;
        }

        var def = _content.BlockById(id);
        return def != null && !IsWalkThroughProp(def.Key, foliagePasses);
    }

    /// <summary>Blocks that are solid on paper but have <b>no collider</b> in the mesher, so bodies pass through
    /// them — the Shared prop list the client's <c>PlayerController.IsCollidingKey</c> reads too (#2533). This mirror
    /// used to miss fire, the energy gate and the unlit torch/lantern; all four are <c>Solid: false</c> in the data, so
    /// <see cref="IsCollidingBlock"/> already let bodies through them and adding them moved no NPC. <paramref name="foliagePasses"/> adds
    /// tree canopies for FLYING creatures — a winged animal weaves through a crown rather than bouncing off it.
    /// The player walks through crowns too since #2184, but ground NPCs and animals deliberately do not: this
    /// predicate also decides where they stand, where falling sand stops and where a supply drop may land, and a
    /// crown hangs above their heads anyway.</summary>
    private static bool IsWalkThroughProp(string key, bool foliagePasses)
        => BlocksBeyondTheStars.Shared.Definitions.WalkThroughBlocks.IsProp(key)
            || (foliagePasses && BlocksBeyondTheStars.Shared.Definitions.TreeFoliage.IsKey(key)); // every crown kind (it used to miss needles, fronds and the Fifi leaves)

    // NOTE: BroadcastNpcs runs on the 0.2 s position-sync cadence — per-receiver standings (#1118) must
    // NOT ride on it; they go out via SendNpcs (world entry) and explicitly when a relationship changes.
    private void BroadcastNpcs() => _worlds.Active.NpcListDirty = true; // #1530: flushed once per tick

    /// <summary>
    /// #1884: the list goes to every player of the world, but each receives only the NPCs within their streaming radius
    /// plus a two-chunk margin — the radius <see cref="MoveNpcs"/> simulates in. It used to carry every NPC of the
    /// world five times a second (324 on the G.D.S. city alone), and the client built an avatar for each. An NPC that
    /// leaves the radius drops out of the next list (the client removes what a list no longer names).
    /// </summary>
    private void SendNpcList()
    {
        foreach (var session in JoinedInActiveWorld())
        {
            Send(session, new NpcList { Npcs = NpcsInReachOf(session), ServerTime = SnapshotTime });
        }
    }

    private void SendNpcs(PlayerSession session)
    {
        Send(session, new NpcList { Npcs = NpcsInReachOf(session), ServerTime = SnapshotTime });
        MigrateSettlementMemory(session); // #2598: old shared villager entries become people (once per settlement)
        SendNpcStandings(session); // #1118: the receiver's relationship stages for these NPCs
    }

    /// <summary>The NPCs a player's client is sent (#1884): those within the player's streaming radius + two chunks.</summary>
    private NetNpc[] NpcsInReachOf(PlayerSession session)
    {
        double reach = (EffectiveViewRadius(session) + 1) * WorldConstants.ChunkSize + 2 * WorldConstants.ChunkSize;
        double reachSq = reach * reach;
        var list = new List<NetNpc>();
        foreach (var npc in _npcs)
        {
            if (!npc.VisitingAway && (!npc.OtherSideOnly || session.OtherSide) // #2602: away = not in the village; #3905
                && WrapDistSq(session.State.Position, npc.Pos) <= reachSq)
            {
                list.Add(ToNetNpc(npc));
            }
        }

        return list.ToArray();
    }

    /// <summary>Test seam (#1884): the ids of the NPCs this player's client is sent.</summary>
    public IReadOnlyList<int> NpcIdsSentToForTest(PlayerSession session) => NpcsInReachOf(session).Select(n => n.Id).ToList();

    private static NetNpc ToNetNpc(ServerNpc n) => new()
    {
        Id = n.Id,
        Role = n.Role,
        Theme = n.Theme,
        NameKey = n.NameKey,
        Name = n.Name,
        X = n.Pos.X,
        Y = n.Pos.Y,
        Z = n.Pos.Z,
        Facing = n.Facing,
        VelX = n.TickVel.Velocity.X, // #2666: the client's interpolation tangent (horizontal only)
        VelZ = n.TickVel.Velocity.Z,
        Size = n.Size,
        SkinRgb = n.SkinRgb,
        OutfitRgb = n.OutfitRgb,
        LegsRgb = n.LegsRgb,
        IsRobot = n.IsRobot,
        FaceVariant = n.FaceSeed != 0 ? n.FaceSeed : CharacterFaceVariant(n), // #1128: an authored character keeps one face everywhere; #2602: a neighbour guest its villager's
        Look = n.Look,
        Pose = n.Pose,               // #1867
        ActivityKey = n.ActivityKey, // #1867/#1868
        Held = n.Held,               // #1868
        FrameId = n.RideFrame,       // #3445: a passenger is drawn in its wagon's frame
        LocalX = n.RideLocal.X,
        LocalY = n.RideLocal.Y,
        LocalZ = n.RideLocal.Z,
        LocalYaw = n.RideYaw,
    };

    /// <summary>The G.D.S. guardian (#1793): a friendly machine in the city's colours — dark purple chassis and
    /// plating, the red stripe band and glowing eyes drawn by the client from <see cref="GuardianLook"/>. A head
    /// taller than the people it guards.</summary>
    private static void DressGuardian(ServerNpc npc)
    {
        npc.IsRobot = true;
        npc.SkinRgb = 0x3A1F5C;
        npc.OutfitRgb = 0x4B2A78;
        npc.LegsRgb = 0x2C1746;
        npc.Look = GuardianLook;
        npc.Size = 1.08f;
    }
}
