// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Persistence;

// Serialization-friendly DTOs that decouple the JSON-on-disk shape from the runtime
// state types. The repository stores players/ship as JSON blobs built from these.

public sealed class InventorySlotDto
{
    public int Index { get; set; }
    public string Item { get; set; } = string.Empty;
    public int Count { get; set; }
}

public sealed class PlayerSnapshot
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Yaw { get; set; }
    public float Pitch { get; set; }
    public float RespawnX { get; set; }
    public float RespawnY { get; set; }
    public float RespawnZ { get; set; }

    // Player-chosen home spawn (heal tank in a base/station, issue #461). Empty body id = none set;
    // nullable-safe defaults keep pre-feature saves loading unchanged.
    public string CustomSpawnBodyId { get; set; } = string.Empty;
    public float CustomSpawnX { get; set; }
    public float CustomSpawnY { get; set; }
    public float CustomSpawnZ { get; set; }
    public string CustomSpawnLabel { get; set; } = string.Empty;
    public string CustomSpawnBed { get; set; } = string.Empty; // #4744: the player's own bed
    public string RemoteReceiver { get; set; } = string.Empty; // #2263
    public float Health { get; set; } = 100f;
    public float Oxygen { get; set; } = 100f;
    public float SuitEnergy { get; set; } = 100f;
    public float Hunger { get; set; } = 100f;
    public int SelectedHotbarSlot { get; set; }
    public bool AboardShip { get; set; } = true;
    public string CurrentLocationId { get; set; } = string.Empty; // the body the player was last on (load returns here)
    public string Role { get; set; } = "Player";
    public string NameTokenHash { get; set; } = string.Empty;
    public bool HostedWelcomeShown { get; set; }

    /// <summary>ISO-8601 UTC of the last join/save (admin "last seen"); empty in pre-#488 saves.</summary>
    public string LastSeenUtc { get; set; } = string.Empty;
    public int InventorySlotCount { get; set; } = 24;
    public List<string> UnlockedBlueprints { get; set; } = new();

    /// <summary>Achievement tallies and the keys already earned. Absent in pre-achievements saves, which then
    /// simply start every tally at zero — nothing to migrate.</summary>
    public Dictionary<string, int> AchievementCounters { get; set; } = new();
    public List<string> Achievements { get; set; } = new();
    public int KnowledgePoints { get; set; }

    /// <summary>The wallet (epic #4243). Null in a save from before the currency: the character then loads with
    /// <see cref="PlayerState.NoWallet"/> and the server hands it the starting balance once.</summary>
    public int? Credits { get; set; }
    public Dictionary<string, int> KnowledgeGivenTo { get; set; } = new();
    public Dictionary<string, NpcRelationship> NpcMemory { get; set; } = new();
    public List<string> Scanned { get; set; } = new();

    /// <summary>#3007: the packed cells this player scanned a block or plant at (distinct scans for the festival challenges).
    /// Absent in older saves ⇒ none remembered.</summary>
    public List<long> ScannedCells { get; set; } = new();

    /// <summary>#3023: the trunk feet of the trees this player scanned (distinct trees for the Christmas challenge). Absent in
    /// older saves ⇒ none remembered.</summary>
    public List<long> ScannedTrees { get; set; } = new();

    /// <summary>#3083: festival blocks laid for this player per <c>&lt;festival&gt;:&lt;year&gt;</c> (the spawn budget). Absent in
    /// older saves ⇒ nothing laid yet.</summary>
    public Dictionary<string, int>? FestivalSpawnsLaid { get; set; }

    /// <summary>Display name per <see cref="Scanned"/> entry, captured at scan time (#484). Absent in saves
    /// written before it existed — those entries just have no name.</summary>
    public Dictionary<string, string> ScannedNames { get; set; } = new();

    /// <summary>Where each <see cref="Scanned"/> entry was found (#1843): body + system ids and names captured
    /// at scan time. Absent in saves written before it existed — those entries just have no site.</summary>
    public Dictionary<string, ScanSite> ScannedWhere { get; set; } = new();

    /// <summary>The enemies met (#2971), the Codex's "Enemies" chapter. Absent in older saves ⇒ none met yet.</summary>
    public List<string> EnemiesMet { get; set; } = new();
    public List<InventorySlotDto> RationStore { get; set; } = new();

    /// <summary>#4198: the personal locker every parcel station opens. Absent in older saves ⇒ empty.</summary>
    public List<InventorySlotDto> ParcelLocker { get; set; } = new();
    public List<InventorySlotDto> Inventory { get; set; } = new();

    /// <summary>The worn suit gear by slot (#2110). Absent in older saves ⇒ empty, and
    /// <see cref="EquipmentInitialised"/> false, so the server migrates the pack's gear into the slots once.</summary>
    public List<InventorySlotDto> Equipment { get; set; } = new();
    public bool EquipmentInitialised { get; set; }
    public List<MissionProgress> Missions { get; set; } = new();
    public List<string> Milestones { get; set; } = new();

    /// <summary>The villagers' wishes per place (#2601, <see cref="PlayerState.Wishes"/>). Absent in older saves ⇒ none;
    /// null while empty. An older build drops it on re-save (the lanes start over; a held wish stays a mission).</summary>
    public Dictionary<string, WishLedger>? Wishes { get; set; }

    /// <summary>Running story-pack step counters (#2466, <see cref="PlayerState.StepProgress"/>). Absent in older saves ⇒
    /// none; null while empty, so a save without running steps does not grow. An older build drops it on re-save.</summary>
    public Dictionary<string, int>? StepProgress { get; set; }

    /// <summary>The pinned story (#2466, <see cref="PlayerState.TrackedStoryId"/>). Absent in older saves ⇒ automatic.</summary>
    public string TrackedStoryId { get; set; } = string.Empty;

    /// <summary>The player's choice for the guided path (#4868, <see cref="PlayerState.PathMode"/>). Absent ⇒ never chosen.</summary>
    public string? PathMode { get; set; }

    /// <summary>Seconds really played (#4866, <see cref="PlayerState.ActivePlaySeconds"/>). Absent in older saves ⇒ 0.</summary>
    public int ActivePlaySeconds { get; set; }

    /// <summary>When a story step was through (#4866, <see cref="PlayerState.StepTimes"/>). Absent in older saves ⇒ empty.</summary>
    public Dictionary<string, int>? StepTimes { get; set; }

    /// <summary>The training step that stands still, and for how long (#4832, <see cref="PlayerState.TrainingIdleStep"/>).
    /// Absent in older saves ⇒ the time starts at zero.</summary>
    public string? TrainingIdleStep { get; set; }

    public int TrainingIdleSeconds { get; set; }

    /// <summary>The settlement the story points at (#4909, <see cref="PlayerState.StorySettlement"/>). Absent in older saves ⇒
    /// the nearest one is named again.</summary>
    public StorySettlement? StorySettlement { get; set; }

    /// <summary>The <c>custom</c> anchors of owed cutscenes (#2459, <see cref="PlayerState.CutsceneAnchors"/>). Absent in older
    /// saves ⇒ none (a re-offered scene then frames the player, as before); null while empty.</summary>
    public Dictionary<string, CutsceneAnchor>? CutsceneAnchors { get; set; }
    public List<string> UnlockedGames { get; set; } = new();

    /// <summary>The player's custom pixel face (16×16 palette indices as a hex string; empty = none). Opaque
    /// to the server; the client owns the palette + rendering. Persisted so the face follows the player.</summary>
    public string FacePixels { get; set; } = string.Empty;

    // Avatar body paint (#874): per-part pixel paintings, same opaque-hex-string treatment as the face.
    // Absent in saves written before the feature — those parts are simply not painted.
    public string TorsoPixels { get; set; } = string.Empty;
    public string ArmPixels { get; set; } = string.Empty;
    public string LegPixels { get; set; } = string.Empty;
    public string HelmetPixels { get; set; } = string.Empty;

    /// <summary>Player tool looks (#1963): base item key → look payload. Absent in older saves.</summary>
    public Dictionary<string, string>? ToolLooks { get; set; }

    /// <summary>The player's own names for systems, planets and moons (#2952): place id → name. Absent in older saves.</summary>
    public Dictionary<string, string>? PlaceNames { get; set; }

    /// <summary>Celestial bodies this player has physically landed on (gates travel-screen quick-travel). Persisted
    /// so the "only travel where you've been" rule survives a reload.</summary>
    public List<string> LandedBodies { get; set; } = new();

    /// <summary>Star systems this player has entered (reveals their bodies + mini map on the travel screen).</summary>
    public List<string> KnownSystems { get; set; } = new();

    /// <summary>#3997: systems this player charted without entering them (the hidden star map). Additive.</summary>
    public List<string> ChartedSystems { get; set; } = new();

    /// <summary>Explored-map bitmaps per body (#1113; body id → cell bits, base64 in the JSON). Absent in
    /// older saves — the map then starts fogged, exactly as before, and nothing else is lost.</summary>
    public Dictionary<string, byte[]> ExploredCells { get; set; } = new();

    /// <summary>#4800: the map cells seen from the air per body, on the grid of <see cref="ExploredCells"/>, and the places known
    /// from there (1 seen, 2 been there). Absent in older saves ⇒ empty.</summary>
    public Dictionary<string, byte[]> AirSeenCells { get; set; } = new();
    public Dictionary<string, int>? PlaceSightings { get; set; }

    /// <summary>NPC radio-call preference (#1119): 0 All · 1 MissionsOnly · 2 Off. Absent in older saves ⇒ All.</summary>
    public int NpcCallsMode { get; set; }

    /// <summary>Per-player mode override (#1121): 0 None · 1 Survival · 2 Creative. Absent in older saves ⇒ None.</summary>
    public int ModeOverride { get; set; }

    /// <summary>Tamed creatures (companions) — named, bound to their home world. Persisted so they survive a
    /// reload (the wild fauna they came from does not — it is regenerated per visit).</summary>
    public List<TamedCreature> TamedCreatures { get; set; } = new();

    /// <summary>Species already tamed once (first-tame knowledge bookkeeping; signature "&lt;body&gt;:&lt;sp&gt;").</summary>
    public List<string> TamedSpecies { get; set; } = new();

    /// <summary>#2097: creature species scanned per world ("&lt;location&gt;:&lt;species&gt;"). Absent in older saves.</summary>
    public List<string> ScannedCreatureSites { get; set; } = new();

    /// <summary>The bio lab (#2201, #2202): the sample case, the running effects and what is left of the shield cushion.
    /// Absent in older saves ⇒ empty.</summary>
    public List<InventorySlotDto> SampleCase { get; set; } = new();
    public List<BlocksBeyondTheStars.Shared.Bio.ActiveEffect> Effects { get; set; } = new();
    public float Shield { get; set; }

    /// <summary>Deployed hover speeders (packable surface vehicles) — bound to their home body, restored on reload.</summary>
    public List<DeployedSpeeder> DeployedSpeeders { get; set; } = new();

    /// <summary>The player's own vehicle designs (#4260): vehicle kind → design code. Absent in older saves ⇒ empty.</summary>
    public Dictionary<string, string> VehicleDesigns { get; set; } = new();

    /// <summary>Named map markers (#1217) — per world, restored on reload. Absent in older saves ⇒ empty.</summary>
    public List<PlayerMarker> Markers { get; set; } = new();

    /// <summary>#2997: other players' bases this player found ("&lt;body&gt;|x|y|z"). Absent in older saves ⇒ empty.</summary>
    public List<string> DiscoveredBases { get; set; } = new();

    /// <summary>Player notes (#1844) — restored on reload. Absent in older saves ⇒ empty.</summary>
    public List<PlayerNote> Notes { get; set; } = new();

    /// <summary>The landing pad held on <see cref="CurrentLocationId"/> (#848), or -1 for none. Absent in
    /// pre-#848 saves, which then fall back to the first free pad exactly as before.</summary>
    public int LandingPadIndex { get; set; } = -1;
    public string LandingBasePad { get; set; } = string.Empty;

    /// <summary>#4795: the open ground the ship stands on ("&lt;bodyId&gt;|x,y,z"), whether the player was in the air over a planet when
    /// this was saved, and whether they have yet to land on the body they are at (#4790). Absent in older saves ⇒ none, on the
    /// ground, landed.</summary>
    public string LandingFreeSpot { get; set; } = string.Empty;
    public bool InAirFlight { get; set; }
    public bool BodyNotBooked { get; set; }

    /// <summary>The rune gate a player who is on the other side crossed through (#3904): its world, its centre (the
    /// marker) and where the player stood (the spot the next join puts them back on). Absent in older saves, and empty
    /// for everybody on our side ⇒ no entry gate.</summary>
    public string OtherSideGateLocation { get; set; } = string.Empty;
    public float OtherSideGateX { get; set; }
    public float OtherSideGateY { get; set; }
    public float OtherSideGateZ { get; set; }
    public float OtherSideEntryX { get; set; }
    public float OtherSideEntryY { get; set; }
    public float OtherSideEntryZ { get; set; }

    /// <summary>The fleet index (#848): the ids of every owned ship, each stored under its own
    /// <c>ship_&lt;playerId&gt;#&lt;shipId&gt;</c> row, plus which one was active. Empty in pre-#848 saves,
    /// which migrate through the legacy single-ship key.</summary>
    public List<string> FleetShipIds { get; set; } = new();
    public string ActiveShipId { get; set; } = string.Empty;
}

public sealed class ShipSnapshot
{
    public List<string> Modules { get; set; } = new();
    public string CurrentLocationId { get; set; } = string.Empty;
    public int CargoSlotCount { get; set; } = 48;
    public List<InventorySlotDto> Cargo { get; set; } = new();
    public float Hull { get; set; } = 100f;
    public float Shield { get; set; }
    public string ShipType { get; set; } = "starter";

    /// <summary>#3520: a user ship's literal name (<see cref="ShipState.DisplayName"/>). Absent in older saves ⇒ empty.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Wreck flag (<see cref="ShipState.Downed"/>): the ship was lost under KeepShipOnDeath=false and
    /// is grounded until repaired. Persisted so a restart/rejoin doesn't hand back a flight-ready ship for free.</summary>
    public bool Downed { get; set; }

    /// <summary>Self-built ship geometry (<see cref="ShipState.BuiltCells"/>) — empty for content ships.</summary>
    public string BuiltCells { get; set; } = string.Empty;

    /// <summary>Commissioning state of a self-built ship. Defaults true so pre-feature saves (and every
    /// content ship) deserialize as flight-ready.</summary>
    public bool Commissioned { get; set; } = true;

    /// <summary>Construction-site anchor of an un-commissioned self-built ship.</summary>
    public string BuildLocationId { get; set; } = string.Empty;
    public int BuildX { get; set; }
    public int BuildY { get; set; }
    public int BuildZ { get; set; }
}

/// <summary>Maps between runtime state objects and their persisted snapshots.</summary>
public static class StateMapper
{
    private static List<InventorySlotDto> DumpInventory(Inventory inv)
    {
        var list = new List<InventorySlotDto>();
        for (int i = 0; i < inv.SlotCount; i++)
        {
            if (inv.Slots[i] is { } s && !s.IsEmpty)
            {
                list.Add(new InventorySlotDto { Index = i, Item = s.Item, Count = s.Count });
            }
        }

        return list;
    }

    private static Inventory RestoreInventory(int slotCount, List<InventorySlotDto> slots)
    {
        var inv = new Inventory(slotCount);
        foreach (var dto in slots)
        {
            if (dto.Index >= 0 && dto.Index < slotCount && dto.Count > 0)
            {
                inv.SetSlot(dto.Index, new ItemStack(dto.Item, dto.Count));
            }
        }

        return inv;
    }

    public static PlayerSnapshot ToSnapshot(PlayerState p) => new()
    {
        Id = p.PlayerId,
        Name = p.Name,
        X = p.Position.X,
        Y = p.Position.Y,
        Z = p.Position.Z,
        Yaw = p.Yaw,
        Pitch = p.Pitch,
        RespawnX = p.RespawnPoint.X,
        RespawnY = p.RespawnPoint.Y,
        RespawnZ = p.RespawnPoint.Z,
        CustomSpawnBodyId = p.CustomSpawnBodyId,
        CustomSpawnX = p.CustomSpawnPoint.X,
        CustomSpawnY = p.CustomSpawnPoint.Y,
        CustomSpawnZ = p.CustomSpawnPoint.Z,
        CustomSpawnLabel = p.CustomSpawnLabel,
        CustomSpawnBed = p.CustomSpawnBed,
        RemoteReceiver = p.RemoteReceiver,
        Health = p.Health,
        Oxygen = p.Oxygen,
        SuitEnergy = p.SuitEnergy,
        Hunger = p.Hunger,
        SelectedHotbarSlot = p.SelectedHotbarSlot,
        AboardShip = p.AboardShip,
        CurrentLocationId = p.CurrentLocationId,
        Role = p.Role.ToString(),
        NameTokenHash = p.NameTokenHash,
        HostedWelcomeShown = p.HostedWelcomeShown,
        LastSeenUtc = p.LastSeenUtc,
        InventorySlotCount = p.Inventory.SlotCount,
        UnlockedBlueprints = p.UnlockedBlueprints.ToList(),
        AchievementCounters = new Dictionary<string, int>(p.AchievementCounters),
        Achievements = p.Achievements.ToList(),
        KnowledgePoints = p.KnowledgePoints,
        Credits = p.Credits < 0 ? null : p.Credits,
        KnowledgeGivenTo = new Dictionary<string, int>(p.KnowledgeGivenTo),
        NpcMemory = CloneNpcMemory(p.NpcMemory),
        NpcCallsMode = (int)p.NpcCallsMode,
        ModeOverride = (int)p.ModeOverride,
        Scanned = p.Scanned.ToList(),
        ScannedCells = p.ScannedCells.ToList(),
        ScannedTrees = p.ScannedTrees.ToList(),
        FestivalSpawnsLaid = p.FestivalSpawnsLaid.Count > 0 ? new Dictionary<string, int>(p.FestivalSpawnsLaid) : null, // #3083
        ScannedNames = new Dictionary<string, string>(p.ScannedNames),
        ScannedWhere = CloneScanSites(p.ScannedWhere),
        EnemiesMet = p.EnemiesMet.ToList(),
        RationStore = DumpInventory(p.RationStore),
        ParcelLocker = DumpInventory(p.ParcelLocker), // #4198
        Inventory = DumpInventory(p.Inventory),
        Equipment = DumpInventory(p.Equipment),
        EquipmentInitialised = p.EquipmentInitialised,
        Missions = p.Missions.Select(CloneProgress).ToList(),
        Milestones = p.Milestones.ToList(),
        Wishes = p.Wishes.Count > 0 ? CloneWishes(p.Wishes) : null, // #2601
        StepProgress = p.StepProgress.Count > 0 ? new Dictionary<string, int>(p.StepProgress, System.StringComparer.Ordinal) : null,
        TrackedStoryId = p.TrackedStoryId,
        PathMode = p.PathMode.Length > 0 ? p.PathMode : null, // #4868
        ActivePlaySeconds = p.ActivePlaySeconds, // #4866
        StepTimes = p.StepTimes.Count > 0 ? new Dictionary<string, int>(p.StepTimes, System.StringComparer.Ordinal) : null,
        TrainingIdleStep = p.TrainingIdleStep.Length > 0 ? p.TrainingIdleStep : null, // #4832
        TrainingIdleSeconds = p.TrainingIdleSeconds,
        StorySettlement = p.StorySettlement?.Clone(), // #4909
        CutsceneAnchors = p.CutsceneAnchors.Count > 0 ? CloneCutsceneAnchors(p.CutsceneAnchors) : null,
        UnlockedGames = p.UnlockedGames.ToList(),
        LandedBodies = p.LandedBodies.ToList(),
        KnownSystems = p.KnownSystems.ToList(),
        ChartedSystems = p.ChartedSystems.ToList(),
        ExploredCells = CloneExploredCells(p.ExploredCells),
        AirSeenCells = CloneExploredCells(p.AirSeenCells),
        PlaceSightings = p.PlaceSightings.Count > 0 ? new Dictionary<string, int>(p.PlaceSightings, System.StringComparer.Ordinal) : null,
        TamedCreatures = p.TamedCreatures.Select(CloneTamed).ToList(),
        TamedSpecies = p.TamedSpecies.ToList(),
        ScannedCreatureSites = p.ScannedCreatureSites.ToList(),
        SampleCase = DumpInventory(p.SampleCase),
        Effects = p.Effects.Select(e => e.Clone()).ToList(),
        Shield = p.Shield,
        DeployedSpeeders = p.DeployedSpeeders.Select(CloneSpeeder).ToList(),
        VehicleDesigns = new Dictionary<string, string>(p.VehicleDesigns),
        Markers = p.Markers.Select(CloneMarker).ToList(),
        DiscoveredBases = p.DiscoveredBases.ToList(),
        Notes = p.Notes.Select(CloneNote).ToList(),
        LandingPadIndex = p.LandingPadIndex,
        LandingBasePad = p.LandingBasePad ?? string.Empty,
        LandingFreeSpot = p.LandingFreeSpot ?? string.Empty,
        InAirFlight = p.InAirFlight,
        BodyNotBooked = p.BodyNotBooked,
        OtherSideGateLocation = p.OtherSideGateLocation ?? string.Empty, // #3904
        OtherSideGateX = p.OtherSideGate.X,
        OtherSideGateY = p.OtherSideGate.Y,
        OtherSideGateZ = p.OtherSideGate.Z,
        OtherSideEntryX = p.OtherSideEntry.X,
        OtherSideEntryY = p.OtherSideEntry.Y,
        OtherSideEntryZ = p.OtherSideEntry.Z,
        FleetShipIds = new List<string>(p.FleetShipIds),
        ActiveShipId = p.ActiveShipId,
        FacePixels = p.FacePixels,
        TorsoPixels = p.TorsoPixels,
        ArmPixels = p.ArmPixels,
        LegPixels = p.LegPixels,
        HelmetPixels = p.HelmetPixels,
        ToolLooks = p.ToolLooks.Count > 0 ? new Dictionary<string, string>(p.ToolLooks) : null,
        PlaceNames = p.PlaceNames.Count > 0 ? new Dictionary<string, string>(p.PlaceNames) : null,
    };

    /// <summary>Copies the explored-map bitmaps so a snapshot doesn't alias the live arrays, dropping
    /// null/oversized entries (a tampered save can then never balloon the player blob, #1113).</summary>
    private static Dictionary<string, byte[]> CloneExploredCells(Dictionary<string, byte[]>? cells)
    {
        var copy = new Dictionary<string, byte[]>();
        if (cells == null)
        {
            return copy;
        }

        foreach (var kv in cells)
        {
            if (!string.IsNullOrEmpty(kv.Key) && kv.Value is { Length: > 0 }
                && kv.Value.Length <= BlocksBeyondTheStars.Shared.World.ExploredMap.MaxBytesPerBody)
            {
                copy[kv.Key] = (byte[])kv.Value.Clone();
            }
        }

        return copy;
    }

    /// <summary>Copies a map marker so a snapshot doesn't alias the live list (#1217).</summary>
    private static PlayerMarker CloneMarker(PlayerMarker m) => new()
    {
        Id = m.Id,
        LocationId = m.LocationId,
        X = m.X,
        Y = m.Y,
        Z = m.Z,
        Label = m.Label,
        Icon = m.Icon,
        Color = m.Color,
        Shared = m.Shared,
        CreatedUtc = m.CreatedUtc,
    };

    /// <summary>Copies a player note so a snapshot doesn't alias the live list (#1844).</summary>
    private static PlayerNote CloneNote(PlayerNote n) => new()
    {
        Id = n.Id,
        Title = n.Title,
        Body = n.Body,
        CreatedUtc = n.CreatedUtc,
        UpdatedUtc = n.UpdatedUtc,
    };

    /// <summary>Copies a deployed speeder record so a snapshot doesn't alias the live list.</summary>
    private static DeployedSpeeder CloneSpeeder(DeployedSpeeder s) => new()
    {
        Id = s.Id,
        HomeBodyId = s.HomeBodyId,
        X = s.X,
        Y = s.Y,
        Z = s.Z,
        Yaw = s.Yaw,
        Hull = s.Hull,
        HullMax = s.HullMax,
        Fuel = s.Fuel,
        FuelMax = s.FuelMax,
        HullColor = s.HullColor,
        Kind = s.Kind,
        Design = s.Design ?? string.Empty,
    };

    /// <summary>Copies a tamed creature so a snapshot doesn't alias the live list. The species descriptor is
    /// treated as immutable once tamed, so the reference is shared (it is never mutated in place).</summary>
    private static TamedCreature CloneTamed(TamedCreature t) => new()
    {
        Id = t.Id,
        HomeBodyId = t.HomeBodyId,
        Name = t.Name,
        SpeciesId = t.SpeciesId,
        Species = t.Species,
        SizeScale = t.SizeScale,
        AnimalSeed = t.AnimalSeed, // #3972: the companion keeps its coat
        Bond = t.Bond,
        LastFedUtc = t.LastFedUtc,
        TamedAtUtc = t.TamedAtUtc,
        NameTag = t.NameTag, // #3035
        Kind = t.Kind ?? string.Empty, // #3314: the robot (and Rudolpho) must stay what they are across save + load
        Roams = t.Roams,
        Travels = t.Travels, // #4025: the duel-won Soundi comes along to every world
        KnockedOut = t.KnockedOut,
        Following = t.Following, // #3344: who follows, who stays home or waits on board
        HasHomeSpot = t.HasHomeSpot,
        HomeX = t.HomeX,
        HomeY = t.HomeY,
        HomeZ = t.HomeZ,
        GearWeapon = t.GearWeapon ?? string.Empty, // #3398: the robot's weapon — nothing given to it is ever lost
        GearJetpack = t.GearJetpack ?? string.Empty, // #3399: its jetpack
    };

    /// <summary>#4580: a robot saved by v2026.11.8 comes back as a robot. That release forgot <see cref="TamedCreature.Kind"/> and
    /// <see cref="TamedCreature.Roams"/> when it saved a companion (#3314), and the later fix could not bring back what was gone:
    /// such a robot stayed an animal of one world that gave no answer, and "release" deleted it without giving the item back.
    /// Its species id is the robot's own, so the record says what it was. Name, gear and every choice stay; every other
    /// record passes unchanged.</summary>
    private static TamedCreature RepairRobotRecord(TamedCreature t)
    {
        if (t.Kind.Length == 0 && string.Equals(t.SpeciesId, TamedCreature.RobotSpeciesId, System.StringComparison.Ordinal))
        {
            t.Kind = TamedCreature.RobotKind;
            t.Roams = true;
            t.Bond = 100; // the robot's bond is fixed; as an animal it had been sinking
        }

        return t;
    }

    private static MissionProgress CloneProgress(MissionProgress m) => new()
    {
        MissionId = m.MissionId,
        Status = m.Status,
        ObjectiveProgress = new List<int>(m.ObjectiveProgress),
        ChainId = m.ChainId,               // #1212: a snapshot must not strand a chain mid-way
        AcceptedFrom = m.AcceptedFrom,
        AcceptedBodyId = m.AcceptedBodyId,
        AcceptedSystemId = m.AcceptedSystemId, // #1291: the survey orders' "not where you took it" check
    };

    /// <summary>A deep copy of the villagers' wish ledgers (#2601) — every field by hand; null entries/lanes of a
    /// hand-edited save are dropped.</summary>
    private static Dictionary<string, WishLedger> CloneWishes(Dictionary<string, WishLedger>? wishes)
    {
        var clone = new Dictionary<string, WishLedger>(System.StringComparer.Ordinal);
        if (wishes is null)
        {
            return clone;
        }

        foreach (var (place, ledger) in wishes)
        {
            if (ledger is null || string.IsNullOrEmpty(place))
            {
                continue;
            }

            clone[place] = new WishLedger
            {
                Done = ledger.Done,
                Lanes = (ledger.Lanes ?? new List<WishLane>()).Where(l => l is not null).Select(l => new WishLane
                {
                    N = l.N,
                    Giver = l.Giver ?? string.Empty,
                    LastGiver = l.LastGiver ?? string.Empty,
                    LastTemplate = l.LastTemplate ?? string.Empty,
                    Village = l.Village ?? string.Empty,                     // #2714: where the held wish is handed over
                    VillageLocationId = l.VillageLocationId ?? string.Empty,
                    VillageX = l.VillageX,
                    VillageY = l.VillageY,
                    VillageZ = l.VillageZ,
                }).ToList(),
            };
        }

        return clone;
    }

    /// <summary>Deep-clones the per-NPC memory (item 14) so a snapshot doesn't alias the live state.</summary>
    /// <summary>Deep-copies the scan-site map (#1843) so a snapshot never aliases the live state's entries.</summary>
    /// <summary>A copy of the owed cutscenes' anchors (#2459); null entries of a hand-edited save are dropped.</summary>
    private static Dictionary<string, CutsceneAnchor> CloneCutsceneAnchors(Dictionary<string, CutsceneAnchor>? anchors)
    {
        var clone = new Dictionary<string, CutsceneAnchor>(System.StringComparer.Ordinal);
        if (anchors is null)
        {
            return clone;
        }

        foreach (var (key, at) in anchors)
        {
            if (at is null || string.IsNullOrEmpty(key))
            {
                continue;
            }

            clone[key] = new CutsceneAnchor { LocationId = at.LocationId ?? string.Empty, X = at.X, Y = at.Y, Z = at.Z };
        }

        return clone;
    }

    private static Dictionary<string, ScanSite> CloneScanSites(Dictionary<string, ScanSite>? sites)
    {
        var clone = new Dictionary<string, ScanSite>();
        if (sites is null)
        {
            return clone;
        }

        foreach (var (key, site) in sites)
        {
            if (site is null)
            {
                continue; // a hand-edited or truncated save: no site is better than a null entry
            }

            clone[key] = new ScanSite
            {
                BodyId = site.BodyId ?? string.Empty,
                BodyName = site.BodyName ?? string.Empty,
                SystemId = site.SystemId ?? string.Empty,
                SystemName = site.SystemName ?? string.Empty,
            };
        }

        return clone;
    }

    private static Dictionary<string, NpcRelationship> CloneNpcMemory(Dictionary<string, NpcRelationship>? memory)
    {
        var clone = new Dictionary<string, NpcRelationship>();
        if (memory is null)
        {
            return clone;
        }

        foreach (var (key, rel) in memory)
        {
            clone[key] = new NpcRelationship
            {
                Name = rel.Name,
                Role = rel.Role,
                Place = rel.Place,
                Value = rel.Value,
                Log = rel.Log.Select(i => new NpcInteraction { Kind = i.Kind }).ToList(),
                LastSeenUtc = rel.LastSeenUtc ?? string.Empty, // #2595 — every field by hand, or the save drops it
                LastGiftAt = rel.LastGiftAt,                    // #2598
            };
        }

        return clone;
    }

    /// <summary>
    /// Deserializes and validates a persisted player JSON row, then maps it to runtime state.
    /// Malformed JSON, a null payload, wrong property types, and a missing/empty Name are all
    /// corruption: they throw <see cref="InvalidDataException"/> so callers reject the load
    /// instead of replacing the damaged row with a fresh player.
    /// </summary>
    public static PlayerState PlayerFromJson(string json, string playerId, JsonSerializerOptions options)
    {
        PlayerSnapshot snapshot;
        try
        {
            snapshot = JsonSerializer.Deserialize<PlayerSnapshot>(json, options)
                ?? throw new JsonException("Player JSON deserialized to null.");

            if (string.IsNullOrWhiteSpace(snapshot.Name))
            {
                throw new JsonException("Player JSON is missing a player name.");
            }
        }
        catch (Exception ex)
        {
            throw new InvalidDataException(
                $"Failed to load player '{playerId}': persisted player JSON is invalid.",
                ex);
        }

        return FromSnapshot(snapshot);
    }

    public static PlayerState FromSnapshot(PlayerSnapshot s) => new()
    {
        PlayerId = s.Id,
        Name = s.Name,
        Position = new Vector3f(s.X, s.Y, s.Z),
        Yaw = s.Yaw,
        Pitch = s.Pitch,
        RespawnPoint = new Vector3f(s.RespawnX, s.RespawnY, s.RespawnZ),
        CustomSpawnBodyId = s.CustomSpawnBodyId ?? string.Empty,
        CustomSpawnPoint = new Vector3f(s.CustomSpawnX, s.CustomSpawnY, s.CustomSpawnZ),
        CustomSpawnLabel = s.CustomSpawnLabel ?? string.Empty,
        CustomSpawnBed = s.CustomSpawnBed ?? string.Empty,
        RemoteReceiver = s.RemoteReceiver ?? string.Empty,
        Health = s.Health,
        Oxygen = s.Oxygen,
        SuitEnergy = s.SuitEnergy,
        Hunger = s.Hunger,
        SelectedHotbarSlot = s.SelectedHotbarSlot,
        AboardShip = s.AboardShip,
        CurrentLocationId = s.CurrentLocationId,
        Role = Enum.TryParse<PlayerRole>(s.Role, out var role) ? role : PlayerRole.Player,
        NameTokenHash = s.NameTokenHash ?? string.Empty,
        HostedWelcomeShown = s.HostedWelcomeShown,
        LastSeenUtc = s.LastSeenUtc ?? string.Empty,
        // #2110: a pre-#2110 save stored 24 slots — widen to the grid's 36 (never narrow a wider save).
        Inventory = RestoreInventory(Math.Max(s.InventorySlotCount, BlocksBeyondTheStars.Shared.State.PlayerState.PersonalSlots), s.Inventory),
        Equipment = RestoreInventory(BlocksBeyondTheStars.Shared.State.EquipSlots.Count, s.Equipment ?? new List<InventorySlotDto>()),
        EquipmentInitialised = s.EquipmentInitialised,
        UnlockedBlueprints = new HashSet<string>(s.UnlockedBlueprints),
        AchievementCounters = new Dictionary<string, int>(s.AchievementCounters ?? new Dictionary<string, int>()),
        Achievements = new HashSet<string>(s.Achievements ?? new List<string>()),
        KnowledgePoints = s.KnowledgePoints,
        Credits = s.Credits is { } credits && credits >= 0 ? credits : PlayerState.NoWallet,
        KnowledgeGivenTo = new Dictionary<string, int>(s.KnowledgeGivenTo ?? new Dictionary<string, int>()),
        NpcMemory = CloneNpcMemory(s.NpcMemory),
        NpcCallsMode = System.Enum.IsDefined(typeof(NpcCallsMode), s.NpcCallsMode) ? (NpcCallsMode)s.NpcCallsMode : NpcCallsMode.All,
        ModeOverride = System.Enum.IsDefined(typeof(Shared.Configuration.PlayerModeOverride), s.ModeOverride)
            ? (Shared.Configuration.PlayerModeOverride)s.ModeOverride
            : Shared.Configuration.PlayerModeOverride.None,
        Scanned = new HashSet<string>(s.Scanned ?? new List<string>()),
        ScannedCells = (s.ScannedCells ?? new List<long>()).ToList(),
        ScannedTrees = (s.ScannedTrees ?? new List<long>()).ToList(),
        FestivalSpawnsLaid = s.FestivalSpawnsLaid != null
            ? new Dictionary<string, int>(s.FestivalSpawnsLaid, System.StringComparer.Ordinal)
            : new Dictionary<string, int>(System.StringComparer.Ordinal), // #3083
        ScannedNames = new Dictionary<string, string>(s.ScannedNames ?? new Dictionary<string, string>()),
        ScannedWhere = CloneScanSites(s.ScannedWhere ?? new Dictionary<string, ScanSite>()),
        EnemiesMet = new HashSet<string>(s.EnemiesMet ?? new List<string>()),
        RationStore = RestoreInventory(BlocksBeyondTheStars.Shared.State.PlayerState.RationStoreSlots, s.RationStore ?? new List<InventorySlotDto>()),
        ParcelLocker = RestoreInventory(BlocksBeyondTheStars.Shared.Definitions.ParcelLockers.Slots, s.ParcelLocker ?? new List<InventorySlotDto>()), // #4198
        Missions = s.Missions.Select(CloneProgress).ToList(),
        Milestones = new HashSet<string>(s.Milestones ?? new List<string>()),
        Wishes = CloneWishes(s.Wishes), // #2601
        StepProgress = s.StepProgress != null
            ? new Dictionary<string, int>(s.StepProgress, System.StringComparer.Ordinal)
            : new Dictionary<string, int>(System.StringComparer.Ordinal),
        TrackedStoryId = s.TrackedStoryId ?? string.Empty,
        PathMode = s.PathMode ?? string.Empty, // #4868
        ActivePlaySeconds = s.ActivePlaySeconds, // #4866
        StepTimes = s.StepTimes != null
            ? new Dictionary<string, int>(s.StepTimes, System.StringComparer.Ordinal)
            : new Dictionary<string, int>(System.StringComparer.Ordinal),
        TrainingIdleStep = s.TrainingIdleStep ?? string.Empty, // #4832
        TrainingIdleSeconds = s.TrainingIdleSeconds,
        StorySettlement = s.StorySettlement?.Clone(), // #4909
        CutsceneAnchors = CloneCutsceneAnchors(s.CutsceneAnchors),
        UnlockedGames = new HashSet<string>(s.UnlockedGames ?? new List<string>()),
        LandedBodies = new HashSet<string>(s.LandedBodies ?? new List<string>()),
        KnownSystems = new HashSet<string>(s.KnownSystems ?? new List<string>()),
        ChartedSystems = new HashSet<string>(s.ChartedSystems ?? new List<string>()),
        ExploredCells = CloneExploredCells(s.ExploredCells),
        AirSeenCells = CloneExploredCells(s.AirSeenCells),
        PlaceSightings = new Dictionary<string, int>(s.PlaceSightings ?? new Dictionary<string, int>(), System.StringComparer.Ordinal),
        TamedCreatures = (s.TamedCreatures ?? new List<TamedCreature>()).Select(t => RepairRobotRecord(CloneTamed(t))).ToList(),
        TamedSpecies = new HashSet<string>(s.TamedSpecies ?? new List<string>()),
        ScannedCreatureSites = new HashSet<string>(s.ScannedCreatureSites ?? new List<string>()),
        SampleCase = RestoreInventory(BlocksBeyondTheStars.Shared.Bio.BioRules.SampleCaseSlots, s.SampleCase ?? new List<InventorySlotDto>()),
        Effects = (s.Effects ?? new List<BlocksBeyondTheStars.Shared.Bio.ActiveEffect>()).Where(e => e is not null).Select(e => e.Clone()).ToList(),
        Shield = s.Shield,
        DeployedSpeeders = (s.DeployedSpeeders ?? new List<DeployedSpeeder>()).Select(CloneSpeeder).ToList(),
        VehicleDesigns = new Dictionary<string, string>(s.VehicleDesigns ?? new Dictionary<string, string>()),
        Markers = (s.Markers ?? new List<PlayerMarker>()).Select(CloneMarker).ToList(),
        DiscoveredBases = new HashSet<string>(s.DiscoveredBases ?? new List<string>()),
        Notes = (s.Notes ?? new List<PlayerNote>()).Select(CloneNote).ToList(),
        LandingPadIndex = s.LandingPadIndex,
        LandingBasePad = s.LandingBasePad ?? string.Empty,
        LandingFreeSpot = s.LandingFreeSpot ?? string.Empty,
        InAirFlight = s.InAirFlight,
        BodyNotBooked = s.BodyNotBooked,
        OtherSideGateLocation = s.OtherSideGateLocation ?? string.Empty, // #3904
        OtherSideGate = new Vector3f(s.OtherSideGateX, s.OtherSideGateY, s.OtherSideGateZ),
        OtherSideEntry = new Vector3f(s.OtherSideEntryX, s.OtherSideEntryY, s.OtherSideEntryZ),
        FleetShipIds = new List<string>(s.FleetShipIds ?? new List<string>()),
        ActiveShipId = s.ActiveShipId ?? string.Empty,
        FacePixels = s.FacePixels ?? string.Empty,
        TorsoPixels = s.TorsoPixels ?? string.Empty,
        ArmPixels = s.ArmPixels ?? string.Empty,
        LegPixels = s.LegPixels ?? string.Empty,
        HelmetPixels = s.HelmetPixels ?? string.Empty,
        ToolLooks = s.ToolLooks != null ? new Dictionary<string, string>(s.ToolLooks, System.StringComparer.Ordinal) : new Dictionary<string, string>(System.StringComparer.Ordinal),
        PlaceNames = s.PlaceNames != null ? new Dictionary<string, string>(s.PlaceNames, System.StringComparer.Ordinal) : new Dictionary<string, string>(System.StringComparer.Ordinal),
    };

    public static ShipSnapshot ToSnapshot(ShipState ship) => new()
    {
        Modules = ship.Modules.ToList(),
        CurrentLocationId = ship.CurrentLocationId,
        CargoSlotCount = ship.Cargo.SlotCount,
        Cargo = DumpInventory(ship.Cargo),
        Hull = ship.Hull,
        Shield = ship.Shield,
        ShipType = ship.ShipType,
        DisplayName = ship.DisplayName,
        Downed = ship.Downed,
        BuiltCells = ship.BuiltCells,
        Commissioned = ship.Commissioned,
        BuildLocationId = ship.BuildLocationId,
        BuildX = ship.BuildX,
        BuildY = ship.BuildY,
        BuildZ = ship.BuildZ,
    };

    public static ShipState FromSnapshot(ShipSnapshot s) => new()
    {
        Modules = s.Modules.ToList(),
        CurrentLocationId = s.CurrentLocationId,
        Cargo = RestoreInventory(s.CargoSlotCount, s.Cargo),
        Hull = s.Hull,
        Shield = s.Shield,
        ShipType = string.IsNullOrEmpty(s.ShipType) ? "starter" : s.ShipType,
        DisplayName = s.DisplayName ?? string.Empty,
        Downed = s.Downed,
        BuiltCells = s.BuiltCells ?? string.Empty,
        Commissioned = s.Commissioned,
        BuildLocationId = s.BuildLocationId ?? string.Empty,
        BuildX = s.BuildX,
        BuildY = s.BuildY,
        BuildZ = s.BuildZ,
    };
}
