// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO.Compression;
using System.Text.Json;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>One persisted block edit as a serialization-friendly snapshot row.</summary>
public sealed class BlockEditRow
{
    public string Planet { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public ushort Block { get; set; }
    public int Tint { get; set; }
    public int Glow { get; set; }
    public int Shape { get; set; }

    /// <summary>Who placed the block (#2787) — empty for a server-internal write. Additive: an older snapshot reads back
    /// as unattributed, as before.</summary>
    public string Owner { get; set; } = string.Empty;

    /// <summary>When <see cref="Owner"/> placed it (#2787); null with no owner.</summary>
    public DateTime? EditedUtc { get; set; }
}

/// <summary>One flowing-water cell (#657) as a snapshot row (#2787).</summary>
public sealed class FluidCellRow
{
    public string Planet { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public byte Level { get; set; }
    public bool Falling { get; set; }
}

/// <summary>One burning cell (#784) as a snapshot row (#2787).</summary>
public sealed class FireCellRow
{
    public string Planet { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public double Remaining { get; set; }
    public int Generation { get; set; }
}

/// <summary>One scheduled flora regrowth as a snapshot row.</summary>
public sealed class FloraRegrowRow
{
    public string Planet { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public ushort Block { get; set; }
    public double Timer { get; set; }
    public int Tint { get; set; } // #2038: a fruit grows back in its colour
}

/// <summary>One weather-deposited cell (settled snow, #900) as a snapshot row.</summary>
public sealed class WeatherDepositRow
{
    public string Planet { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public ushort Block { get; set; }
    public double Timer { get; set; }
}

/// <summary>One player-placed water source (#2515) as a snapshot row.</summary>
public sealed class FluidSourceRow
{
    public string Planet { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
}

/// <summary>One persisted in-space structure edit as a snapshot row.</summary>
public sealed class StructureEditRow
{
    public string StructureId { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
    public ushort Block { get; set; }

    /// <summary>Packed shape + orientation of the edited cell (#1943); 0 = the plain cube older saves stored.</summary>
    public int Shape { get; set; }

    /// <summary>Dye and glow of the edited cell (#4344, 0xRRGGBB); 0 = undyed, which is what a snapshot written before
    /// them reads as.</summary>
    public int Tint { get; set; }

    public int Glow { get; set; }
}

/// <summary>
/// The whole world state of a <see cref="MemoryWorldRepository"/> as one JSON-serializable document —
/// the browser singleplayer's save format (gzip'd JSON blob instead of a world.db file). Mirrors the
/// SQLite tables one-to-one so a later converter can copy row-by-row in either direction.
/// </summary>
public sealed class MemoryWorldSnapshot
{
    public int Version { get; set; } = 1;
    public Dictionary<ushort, string> BlockPalette { get; set; } = new();
    public string? MetadataJson { get; set; }
    public List<BlockEditRow> BlockEdits { get; set; } = new();
    public List<FloraRegrowRow> FloraRegrow { get; set; } = new();
    public List<WeatherDepositRow> WeatherDeposits { get; set; } = new();
    public Dictionary<string, PlayerSnapshot> Players { get; set; } = new();
    public Dictionary<string, ShipSnapshot> Ships { get; set; } = new();
    public List<StoredContainer> Containers { get; set; } = new();
    public List<StoredDoor> Doors { get; set; } = new();
    public List<StoredBeacon> Beacons { get; set; } = new();
    public List<StoredBeam> Beams { get; set; } = new();
    public List<StoredCrystalCell> CrystalCells { get; set; } = new(); // #2046
    public List<StoredBase> Bases { get; set; } = new();
    public List<StoredBasePad> BasePads { get; set; } = new();
    public List<StoredPaintDesign> PaintDesigns { get; set; } = new();
    public List<StoredCustomShape> CustomShapes { get; set; } = new();

    /// <summary>World textures (#1958). Additive: a snapshot written before them reads back as an empty list.</summary>
    public List<StoredWorldTexture> WorldTextures { get; set; } = new();
    public List<StoredPaintReport> PaintReports { get; set; } = new();

    /// <summary>The world's own report list (#3508). Additive: a snapshot written before it reads back as an empty list.</summary>
    public List<StoredPlayerReport> PlayerReports { get; set; } = new();
    public List<StoredAlliance> Alliances { get; set; } = new();
    public List<StoredCrew> Crews { get; set; } = new();
    public List<StoredCrewMember> CrewMembers { get; set; } = new();
    public List<StoredStoryState> StoryStates { get; set; } = new();

    /// <summary>Named JSON documents (#2201). Additive: a snapshot written before them reads back as an empty map.</summary>
    public Dictionary<string, string> NamedBlobs { get; set; } = new();
    public List<StoredSpaceStructure> SpaceStructures { get; set; } = new();
    public List<StructureEditRow> StructureEdits { get; set; } = new();
    public Dictionary<string, string> LocationStatuses { get; set; } = new();
    public List<MissionDefinition> Missions { get; set; } = new();

    /// <summary>Player-placed water sources (#2515). Additive: a snapshot written before them reads back as an empty list.</summary>
    public List<FluidSourceRow> FluidSources { get; set; } = new();

    /// <summary>Flowing-water cells (#2787) — without them a reload froze running water into still blocks. Additive.</summary>
    public List<FluidCellRow> FluidCells { get; set; } = new();

    /// <summary>Burning cells (#2787) — without them a fire burning at save time never burned out. Additive.</summary>
    public List<FireCellRow> FireCells { get; set; } = new();

    /// <summary>The structure overlays (terrain generation 39): a landmark's cells, one blob per placed landmark. Additive:
    /// a snapshot written before them reads back as an empty list.</summary>
    public List<StoredStructureOverlay> StructureOverlays { get; set; } = new();

    /// <summary>The sound blocks of the other side (#3907). Additive: a snapshot written before them reads back as an
    /// empty list.</summary>
    public List<StoredSoundCell> SoundCells { get; set; } = new();

    /// <summary>The lamps of the light switches (#4587). Additive: a snapshot written before them reads back as an empty
    /// list.</summary>
    public List<StoredLightSwitch> LightSwitches { get; set; } = new();

    /// <summary>The posters of every world and ship (#4141, #4142). Additive: a snapshot written before them reads back
    /// as an empty list.</summary>
    public List<StoredPoster> Posters { get; set; } = new();
}

/// <summary>
/// Fully managed <see cref="IWorldRepository"/> — no SQLite, no native code — for hosts that cannot
/// load native libraries: the in-browser (WebGL) singleplayer server. State lives in dictionaries and
/// round-trips through <see cref="ExportSnapshotBlob"/>/<see cref="ImportSnapshotBlob"/> as a gzip'd
/// JSON <see cref="MemoryWorldSnapshot"/> (the cloud/IndexedDB save payload). Semantics mirror
/// <c>SqliteWorldRepository</c>: JSON-blob player/ship rows, upsert-by-key stores, and the same
/// block-palette remap on content shifts. <see cref="Flush"/> raises <see cref="Flushed"/> so the
/// host can persist the blob exactly when the server would have committed to disk.
/// </summary>
public sealed partial class MemoryWorldRepository : IWorldRepository
{
    // The converter keeps a container's position (#4306): a Vector3i is public fields, which the serializer skips.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        Converters = { new Vector3iJsonConverter() },
    };

    private readonly Lock _gate = new();
    private readonly SaveGamePaths _paths;

    // Keyed exactly like the SQLite tables. Complex mutable POCOs are JSON-cloned on write AND read so
    // no caller ever aliases repository state (the DB round-trip gave that isolation for free).
    private readonly Dictionary<ushort, string> _palette = new();
    private readonly Dictionary<(string Planet, int X, int Y, int Z), (ushort Block, int Tint, int Glow, int Shape, string Owner, DateTime? EditedUtc)> _blockEdits = new();
    private readonly Dictionary<(string Planet, int Cx, int Cy, int Cz), List<(string Planet, int X, int Y, int Z)>> _blockEditsByChunk = new();
    private readonly Dictionary<(string Planet, int X, int Y, int Z), (ushort Block, double Timer, int Tint)> _flora = new();
    private readonly Dictionary<(string Planet, int X, int Y, int Z), (ushort Block, double Timer)> _deposits = new();
    private readonly Dictionary<(string Planet, int X, int Y, int Z), (byte Level, bool Falling)> _fluidCells = new();
    private readonly HashSet<(string Planet, int X, int Y, int Z)> _fluidSources = new(); // #2515
    private readonly Dictionary<(string Planet, int X, int Y, int Z), (double Remaining, int Generation)> _fireCells = new();
    private readonly Dictionary<string, string> _players = new();       // id → PlayerSnapshot JSON
    private readonly Dictionary<string, string> _ships = new();         // id → ShipSnapshot JSON
    private readonly Dictionary<string, string> _containers = new();    // id → StoredContainer JSON
    private readonly Dictionary<(string Planet, int X, int Y, int Z), StoredDoor> _doors = new();
    private readonly Dictionary<(string Planet, int X, int Y, int Z), StoredBeacon> _beacons = new();
    private readonly Dictionary<(string Planet, int X, int Y, int Z), StoredBeam> _beams = new();
    private readonly Dictionary<(string Planet, int X, int Y, int Z), StoredCrystalCell> _crystalCells = new(); // #2046
    private readonly Dictionary<(string Planet, int X, int Y, int Z), StoredBase> _bases = new();
    private readonly Dictionary<(string Planet, int X, int Y, int Z), StoredBasePad> _basePads = new();
    private readonly Dictionary<int, StoredPaintDesign> _paintDesigns = new();
    private readonly Dictionary<int, StoredCustomShape> _customShapes = new();
    private readonly Dictionary<string, StoredWorldTexture> _worldTextures = new(StringComparer.Ordinal);
    private readonly List<StoredPaintReport> _paintReports = new();
    private readonly List<StoredPlayerReport> _playerReports = new(); // #3508, oldest first
    private readonly Dictionary<(string A, string B), StoredAlliance> _alliances = new();
    private readonly Dictionary<string, StoredCrew> _crews = new();
    private readonly Dictionary<(string Crew, string Player), StoredCrewMember> _crewMembers = new();
    private readonly Dictionary<string, string> _storyStates = new();   // storyId → JSON
    private readonly Dictionary<string, string> _namedBlobs = new();    // key → JSON (#2201)
    private readonly Dictionary<string, string> _spaceStructures = new(); // id → JSON
    private readonly Dictionary<(string StructureId, int X, int Y, int Z), (ushort Block, int Shape, int Tint, int Glow)> _structureEdits = new();
    private readonly Dictionary<string, string> _locationStatuses = new();
    private readonly Dictionary<string, string> _missions = new();      // id → JSON

    private string? _metadataJson;

    // #1525: every mutator flips _dirty; ExportSnapshotBlob hands back the previous blob while nothing
    // changed (the browser host asks every 120 s and on every tab hide — most of those find a clean world).
    private bool _dirty = true;
    private byte[]? _lastBlob;

    public MemoryWorldRepository(SaveGamePaths paths) => _paths = paths;

    /// <summary>Raised by <see cref="Flush"/> — the moment the server would have committed durably.
    /// The browser host hooks this to serialize + store the snapshot blob (IndexedDB / cloud).</summary>
    public event Action? Flushed;

    public string WorldDirectory => _paths.WorldDirectory;

    public void Initialize() => _paths.EnsureDirectories();

    // ---------------- Snapshot blob (the save payload) ----------------

    /// <summary>Serializes the whole world state to a gzip'd JSON blob (the cloud/IndexedDB payload).
    /// Unchanged since the last export (or import) → the previous blob comes back as-is, no rebuild (#1525);
    /// callers must treat the array as read-only.</summary>
    public byte[] ExportSnapshotBlob()
    {
        lock (_gate)
        {
            if (!_dirty && _lastBlob != null)
            {
                return _lastBlob;
            }

            var snapshot = BuildSnapshotLocked();
            using var buffer = new MemoryStream();
            // Fastest: same gzip format (ImportSnapshotBlob and the peek reader are unchanged), a fraction of the
            // CPU of Optimal — this runs on the browser's render thread every two minutes (#1525).
            using (var gzip = new GZipStream(buffer, CompressionLevel.Fastest, leaveOpen: true))
            {
                using var writer = new Utf8JsonWriter(gzip);
                JsonSerializer.Serialize(writer, snapshot, JsonOptions);
            }

            _lastBlob = buffer.ToArray();
            _dirty = false;
            return _lastBlob;
        }
    }

    /// <summary>Replaces the whole world state from a blob produced by <see cref="ExportSnapshotBlob"/>.
    /// Call before <c>GameServer.Start()</c> — it rebuilds every table and index in place.</summary>
    public void ImportSnapshotBlob(byte[] blob)
    {
        using var input = new MemoryStream(blob);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        // Straight from the gzip stream — no inflated copy + ToArray() of the multi-MB JSON in between (#1525).
        var snapshot = JsonSerializer.Deserialize<MemoryWorldSnapshot>(gzip, JsonOptions)
            ?? throw new InvalidDataException("The save blob does not contain a world snapshot.");

        lock (_gate)
        {
            RestoreSnapshotLocked(snapshot);
            _lastBlob = blob; // the state IS this blob — the first export after a load is free
            _dirty = false;
        }
    }

    private MemoryWorldSnapshot BuildSnapshotLocked()
    {
        var snapshot = new MemoryWorldSnapshot
        {
            BlockPalette = new Dictionary<ushort, string>(_palette),
            MetadataJson = _metadataJson,
            Players = _players.ToDictionary(kv => kv.Key, kv => JsonSerializer.Deserialize<PlayerSnapshot>(kv.Value, JsonOptions)!),
            Ships = _ships.ToDictionary(kv => kv.Key, kv => JsonSerializer.Deserialize<ShipSnapshot>(kv.Value, JsonOptions)!),
            Containers = _containers.Values.Select(json => JsonSerializer.Deserialize<StoredContainer>(json, JsonOptions)!).ToList(),
            Doors = _doors.Values.Select(CloneDoor).ToList(),
            Beacons = _beacons.Values.Select(CloneBeacon).ToList(),
            Beams = _beams.Values.Select(CloneBeam).ToList(),
            CrystalCells = _crystalCells.Values.Select(CloneCrystalCell).ToList(),
            Bases = _bases.Values.Select(CloneBase).ToList(),
            BasePads = _basePads.Values.Select(CloneBasePad).ToList(),
            PaintDesigns = _paintDesigns.Values.Select(ClonePaintDesign).ToList(),
            CustomShapes = _customShapes.Values.Select(CloneCustomShape).ToList(),
            WorldTextures = _worldTextures.Values.Select(CloneWorldTexture).ToList(),
            PaintReports = _paintReports.Select(ClonePaintReport).ToList(),
            PlayerReports = _playerReports.Select(ClonePlayerReport).ToList(),
            Alliances = _alliances.Values.Select(a => new StoredAlliance { PlayerA = a.PlayerA, PlayerB = a.PlayerB, FormedUtc = a.FormedUtc }).ToList(),
            Crews = _crews.Values.Select(CloneCrew).ToList(),
            CrewMembers = _crewMembers.Values.Select(CloneCrewMember).ToList(),
            StoryStates = _storyStates.Values.Select(json => JsonSerializer.Deserialize<StoredStoryState>(json, JsonOptions)!).ToList(),
            NamedBlobs = new Dictionary<string, string>(_namedBlobs),
            SpaceStructures = _spaceStructures.Values.Select(json => JsonSerializer.Deserialize<StoredSpaceStructure>(json, JsonOptions)!).ToList(),
            LocationStatuses = new Dictionary<string, string>(_locationStatuses),
            Missions = _missions.Values.Select(json => JsonSerializer.Deserialize<MissionDefinition>(json, JsonOptions)!).ToList(),
            FluidSources = _fluidSources.Select(k => new FluidSourceRow { Planet = k.Planet, X = k.X, Y = k.Y, Z = k.Z }).ToList(),
            FluidCells = _fluidCells.Select(kv => new FluidCellRow
            {
                Planet = kv.Key.Planet,
                X = kv.Key.X,
                Y = kv.Key.Y,
                Z = kv.Key.Z,
                Level = kv.Value.Level,
                Falling = kv.Value.Falling,
            }).ToList(),
            FireCells = _fireCells.Select(kv => new FireCellRow
            {
                Planet = kv.Key.Planet,
                X = kv.Key.X,
                Y = kv.Key.Y,
                Z = kv.Key.Z,
                Remaining = kv.Value.Remaining,
                Generation = kv.Value.Generation,
            }).ToList(),
            StructureOverlays = SnapshotStructureOverlaysLocked(),
            SoundCells = SnapshotSoundCellsLocked(),
            LightSwitches = SnapshotLightSwitchesLocked(),
            Posters = SnapshotPostersLocked(),
        };

        foreach (var kv in _blockEdits)
        {
            snapshot.BlockEdits.Add(new BlockEditRow
            {
                Planet = kv.Key.Planet,
                X = kv.Key.X,
                Y = kv.Key.Y,
                Z = kv.Key.Z,
                Block = kv.Value.Block,
                Tint = kv.Value.Tint,
                Glow = kv.Value.Glow,
                Shape = kv.Value.Shape,
                Owner = kv.Value.Owner,
                EditedUtc = kv.Value.EditedUtc,
            });
        }

        foreach (var kv in _flora)
        {
            snapshot.FloraRegrow.Add(new FloraRegrowRow
            {
                Planet = kv.Key.Planet,
                X = kv.Key.X,
                Y = kv.Key.Y,
                Z = kv.Key.Z,
                Block = kv.Value.Block,
                Timer = kv.Value.Timer,
                Tint = kv.Value.Tint,
            });
        }

        foreach (var kv in _deposits)
        {
            snapshot.WeatherDeposits.Add(new WeatherDepositRow
            {
                Planet = kv.Key.Planet,
                X = kv.Key.X,
                Y = kv.Key.Y,
                Z = kv.Key.Z,
                Block = kv.Value.Block,
                Timer = kv.Value.Timer,
            });
        }

        foreach (var kv in _structureEdits)
        {
            snapshot.StructureEdits.Add(new StructureEditRow
            {
                StructureId = kv.Key.StructureId,
                X = kv.Key.X,
                Y = kv.Key.Y,
                Z = kv.Key.Z,
                Block = kv.Value.Block,
                Shape = kv.Value.Shape,
                Tint = kv.Value.Tint,
                Glow = kv.Value.Glow,
            });
        }

        return snapshot;
    }

    private void RestoreSnapshotLocked(MemoryWorldSnapshot snapshot)
    {
        _palette.Clear();
        _blockEdits.Clear();
        _blockEditsByChunk.Clear();
        _flora.Clear();
        _deposits.Clear();
        _players.Clear();
        _ships.Clear();
        _containers.Clear();
        _doors.Clear();
        _beacons.Clear();
        _beams.Clear();
        _bases.Clear();
        _basePads.Clear();
        _paintDesigns.Clear();
        _customShapes.Clear(); // was missing: an import over a used repository kept the old forms
        _worldTextures.Clear();
        _paintReports.Clear();
        _playerReports.Clear();
        _alliances.Clear();
        _crews.Clear();
        _crewMembers.Clear();
        _storyStates.Clear();
        _namedBlobs.Clear();
        _spaceStructures.Clear();
        _structureEdits.Clear();
        _locationStatuses.Clear();
        _missions.Clear();
        _fluidSources.Clear();
        // #2788: these three were missing — an import over a used repository kept the old world's crystal-net cells,
        // flowing water and fires.
        _crystalCells.Clear();
        _fluidCells.Clear();
        _fireCells.Clear();
        RestoreStructureOverlaysLocked(snapshot.StructureOverlays);
        RestoreSoundCellsLocked(snapshot.SoundCells);
        RestoreLightSwitchesLocked(snapshot.LightSwitches);
        RestorePostersLocked(snapshot.Posters);

        foreach (var kv in snapshot.BlockPalette)
        {
            _palette[kv.Key] = kv.Value;
        }

        _metadataJson = snapshot.MetadataJson;
        foreach (var row in snapshot.BlockEdits)
        {
            SetBlockLocked(row.Planet, new Vector3i(row.X, row.Y, row.Z), row.Block, row.Tint, row.Glow, row.Shape);
            if (!string.IsNullOrEmpty(row.Owner))
            {
                // #2787: the attribution as saved — SetBlockLocked would stamp "now" on an owned write.
                var key = (row.Planet, row.X, row.Y, row.Z);
                var edit = _blockEdits[key];
                _blockEdits[key] = (edit.Block, edit.Tint, edit.Glow, edit.Shape, row.Owner, row.EditedUtc);
            }
        }

        foreach (var row in snapshot.FloraRegrow)
        {
            _flora[(row.Planet, row.X, row.Y, row.Z)] = (row.Block, row.Timer, row.Tint);
        }

        foreach (var row in snapshot.WeatherDeposits)
        {
            _deposits[(row.Planet, row.X, row.Y, row.Z)] = (row.Block, row.Timer);
        }

        foreach (var kv in snapshot.Players)
        {
            _players[kv.Key] = JsonSerializer.Serialize(kv.Value, JsonOptions);
        }

        foreach (var kv in snapshot.Ships)
        {
            _ships[kv.Key] = JsonSerializer.Serialize(kv.Value, JsonOptions);
        }

        foreach (var container in snapshot.Containers)
        {
            _containers[container.Id] = JsonSerializer.Serialize(container, JsonOptions);
        }

        foreach (var door in snapshot.Doors)
        {
            _doors[(door.Planet, door.X, door.Y, door.Z)] = CloneDoor(door);
        }

        foreach (var beacon in snapshot.Beacons)
        {
            _beacons[(beacon.Planet, beacon.X, beacon.Y, beacon.Z)] = CloneBeacon(beacon);
        }

        foreach (var beam in snapshot.Beams)
        {
            _beams[(beam.Planet, beam.X, beam.Y, beam.Z)] = CloneBeam(beam);
        }

        foreach (var cell in snapshot.CrystalCells)
        {
            _crystalCells[(cell.Planet, cell.X, cell.Y, cell.Z)] = CloneCrystalCell(cell);
        }

        foreach (var basePoint in snapshot.Bases)
        {
            _bases[(basePoint.Planet, basePoint.X, basePoint.Y, basePoint.Z)] = CloneBase(basePoint);
        }

        foreach (var pad in snapshot.BasePads ?? new List<StoredBasePad>())
        {
            _basePads[(pad.Planet, pad.X, pad.Y, pad.Z)] = CloneBasePad(pad);
        }

        foreach (var design in snapshot.PaintDesigns)
        {
            _paintDesigns[design.Id] = ClonePaintDesign(design);
        }

        foreach (var shape in snapshot.CustomShapes)
        {
            _customShapes[shape.Id] = CloneCustomShape(shape);
        }

        foreach (var texture in snapshot.WorldTextures ?? new List<StoredWorldTexture>())
        {
            _worldTextures[texture.Key] = CloneWorldTexture(texture);
        }

        foreach (var report in snapshot.PaintReports)
        {
            _paintReports.Add(ClonePaintReport(report));
        }

        foreach (var report in snapshot.PlayerReports ?? new List<StoredPlayerReport>())
        {
            _playerReports.Add(ClonePlayerReport(report));
        }

        foreach (var alliance in snapshot.Alliances)
        {
            PutAllianceLocked(alliance); // an older blob may hold a pair unsorted, or twice — this folds it to one row
        }

        foreach (var crew in snapshot.Crews)
        {
            _crews[crew.CrewId] = CloneCrew(crew);
        }

        foreach (var member in snapshot.CrewMembers)
        {
            _crewMembers[(member.CrewId, member.PlayerId)] = CloneCrewMember(member);
        }

        foreach (var state in snapshot.StoryStates)
        {
            _storyStates[state.StoryId] = JsonSerializer.Serialize(state, JsonOptions);
        }

        foreach (var blob in snapshot.NamedBlobs ?? new Dictionary<string, string>())
        {
            _namedBlobs[blob.Key] = blob.Value;
        }

        foreach (var structure in snapshot.SpaceStructures)
        {
            _spaceStructures[structure.Id] = JsonSerializer.Serialize(structure, JsonOptions);
        }

        foreach (var row in snapshot.StructureEdits)
        {
            _structureEdits[(row.StructureId, row.X, row.Y, row.Z)] = (row.Block, row.Shape, row.Tint, row.Glow);
        }

        foreach (var kv in snapshot.LocationStatuses)
        {
            _locationStatuses[kv.Key] = kv.Value;
        }

        foreach (var mission in snapshot.Missions)
        {
            _missions[mission.Id] = JsonSerializer.Serialize(mission, JsonOptions);
        }

        foreach (var row in snapshot.FluidSources ?? new List<FluidSourceRow>())
        {
            _fluidSources.Add((row.Planet, row.X, row.Y, row.Z));
        }

        foreach (var row in snapshot.FluidCells ?? new List<FluidCellRow>())
        {
            _fluidCells[(row.Planet, row.X, row.Y, row.Z)] = (row.Level, row.Falling);
        }

        foreach (var row in snapshot.FireCells ?? new List<FireCellRow>())
        {
            _fireCells[(row.Planet, row.X, row.Y, row.Z)] = (row.Remaining, row.Generation);
        }
    }

    // ---------------- Block-id palette (content-shift migration) ----------------

    public void EnsureBlockPalette(IReadOnlyDictionary<ushort, string> currentPalette)
    {
        lock (_gate)
        {
            _dirty = true;
            if (_palette.Count == 0)
            {
                WritePaletteLocked(currentPalette);
                return;
            }

            var remap = BlockPaletteMigration.BuildRemap(_palette, currentPalette);
            if (remap.Count > 0)
            {
                RemapLocked(remap);
            }

            WritePaletteLocked(currentPalette);
        }
    }

    public bool BlockPaletteNeedsRemap(IReadOnlyDictionary<ushort, string> currentPalette)
    {
        lock (_gate)
        {
            return _palette.Count > 0 && BlockPaletteMigration.BuildRemap(_palette, currentPalette).Count > 0;
        }
    }

    public IReadOnlyDictionary<ushort, string> LoadBlockPalette()
    {
        lock (_gate)
        {
            return new Dictionary<ushort, string>(_palette);
        }
    }

    private void WritePaletteLocked(IReadOnlyDictionary<ushort, string> palette)
    {
        _palette.Clear();
        foreach (var kv in palette)
        {
            _palette[kv.Key] = kv.Value;
        }
    }

    private void RemapLocked(IReadOnlyDictionary<ushort, ushort> remap)
    {
        foreach (var key in _blockEdits.Keys.ToList())
        {
            var value = _blockEdits[key];
            if (remap.TryGetValue(value.Block, out ushort nb) && nb != value.Block)
            {
                _blockEdits[key] = (nb, value.Tint, value.Glow, value.Shape, value.Owner, value.EditedUtc);
            }
        }

        foreach (var key in _structureEdits.Keys.ToList())
        {
            var cell = _structureEdits[key];
            if (remap.TryGetValue(cell.Block, out ushort nb) && nb != cell.Block)
            {
                _structureEdits[key] = (nb, cell.Shape, cell.Tint, cell.Glow);
            }
        }

        foreach (var key in _flora.Keys.ToList())
        {
            var value = _flora[key];
            if (remap.TryGetValue(value.Block, out ushort nb) && nb != value.Block)
            {
                _flora[key] = (nb, value.Timer, value.Tint);
            }
        }

        foreach (var key in _deposits.Keys.ToList())
        {
            var value = _deposits[key];
            if (remap.TryGetValue(value.Block, out ushort nb) && nb != value.Block)
            {
                _deposits[key] = (nb, value.Timer);
            }
        }

        foreach (var id in _spaceStructures.Keys.ToList())
        {
            var structure = JsonSerializer.Deserialize<StoredSpaceStructure>(_spaceStructures[id], JsonOptions)!;
            string remapped = BlockPaletteMigration.RemapCellString(structure.Blocks, remap);
            if (remapped != structure.Blocks)
            {
                structure.Blocks = remapped;
                _spaceStructures[id] = JsonSerializer.Serialize(structure, JsonOptions);
            }
        }

        // #2221: the hull of a self-built ship lives inside its row (BuiltCells, "x:y:z:block" like a station).
        foreach (var id in _ships.Keys.ToList())
        {
            var ship = JsonSerializer.Deserialize<ShipSnapshot>(_ships[id], JsonOptions)!;
            string remapped = BlockPaletteMigration.RemapCellString(ship.BuiltCells, remap);
            if (remapped != ship.BuiltCells)
            {
                ship.BuiltCells = remapped;
                _ships[id] = JsonSerializer.Serialize(ship, JsonOptions);
            }
        }

        RemapStructureOverlaysLocked(remap);
    }

    // ---------------- Metadata ----------------

    public WorldMetadata? LoadMetadata()
    {
        lock (_gate)
        {
            return _metadataJson is null ? null : JsonSerializer.Deserialize<WorldMetadata>(_metadataJson, JsonOptions);
        }
    }

    public void SaveMetadata(WorldMetadata metadata)
    {
        lock (_gate)
        {
            _dirty = true;
            _metadataJson = JsonSerializer.Serialize(metadata, JsonOptions);
        }
    }

    // ---------------- Block edits ----------------

    public void SetBlock(string planet, Vector3i worldPosition, ushort block, int tint = 0, int glow = 0, int shape = 0, string owner = "")
    {
        lock (_gate)
        {
            _dirty = true;
            SetBlockLocked(planet, worldPosition, block, tint, glow, shape, owner);
        }
    }

    private void SetBlockLocked(string planet, Vector3i worldPosition, ushort block, int tint, int glow, int shape, string owner = "")
    {
        var key = (planet, worldPosition.X, worldPosition.Y, worldPosition.Z);
        if (!_blockEdits.ContainsKey(key))
        {
            var chunkKey = ChunkKeyOf(planet, worldPosition.X, worldPosition.Y, worldPosition.Z);
            if (!_blockEditsByChunk.TryGetValue(chunkKey, out var bucket))
            {
                _blockEditsByChunk[chunkKey] = bucket = new List<(string, int, int, int)>();
            }

            bucket.Add(key);
        }

        // Mirrors the SQL repositories: a server-internal write (no owner) must not erase an existing
        // attribution, so the previous editor is kept (issue #490).
        string keptOwner = owner;
        DateTime? stamp = string.IsNullOrEmpty(owner) ? null : DateTime.UtcNow;
        if (string.IsNullOrEmpty(owner) && _blockEdits.TryGetValue(key, out var prev))
        {
            keptOwner = prev.Owner;
            stamp = prev.EditedUtc;
        }

        _blockEdits[key] = (block, tint, glow, shape, keptOwner ?? string.Empty, stamp);
    }

    public (string Owner, DateTime? EditedUtc)? GetBlockAttribution(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            var key = (planet, worldPosition.X, worldPosition.Y, worldPosition.Z);
            return _blockEdits.TryGetValue(key, out var value) ? (value.Owner, value.EditedUtc) : null;
        }
    }

    public IReadOnlyList<BlockEdit> LoadChunkEdits(string planet, ChunkCoord chunk)
    {
        lock (_gate)
        {
            var origin = WorldConstants.ChunkOrigin(chunk);
            if (!_blockEditsByChunk.TryGetValue(ChunkKeyOf(planet, origin.X, origin.Y, origin.Z), out var bucket))
            {
                return Array.Empty<BlockEdit>();
            }

            var list = new List<BlockEdit>(bucket.Count);
            foreach (var key in bucket)
            {
                if (_blockEdits.TryGetValue(key, out var value))
                {
                    list.Add(new BlockEdit(new Vector3i(key.X, key.Y, key.Z), value.Block, value.Tint, value.Glow, value.Shape));
                }
            }

            return list;
        }
    }

    public IReadOnlyList<EditColumnTop> LoadEditColumnTops(string planet, int minX, int minZ, int maxX, int maxZ)
    {
        lock (_gate)
        {
            var minChunk = WorldConstants.WorldToChunk(new Vector3i(minX, 0, minZ));
            var maxChunk = WorldConstants.WorldToChunk(new Vector3i(maxX, 0, maxZ));
            var tops = new Dictionary<(int X, int Z), EditColumnTop>();
            foreach (var bucketEntry in _blockEditsByChunk)
            {
                var ck = bucketEntry.Key;
                if (ck.Planet != planet || ck.Cx < minChunk.X || ck.Cx > maxChunk.X || ck.Cz < minChunk.Z || ck.Cz > maxChunk.Z)
                {
                    continue;
                }

                foreach (var key in bucketEntry.Value)
                {
                    if (key.X < minX || key.X > maxX || key.Z < minZ || key.Z > maxZ
                        || !_blockEdits.TryGetValue(key, out var value) || value.Block == 0)
                    {
                        continue;
                    }

                    if (!tops.TryGetValue((key.X, key.Z), out var top) || key.Y > top.Y)
                    {
                        tops[(key.X, key.Z)] = new EditColumnTop(key.X, key.Y, key.Z, value.Block, value.Tint);
                    }
                }
            }

            return new List<EditColumnTop>(tops.Values);
        }
    }

    public bool HasPlayerBlockEdits(string planet, Vector3i min, Vector3i max)
    {
        // Asked per cell by the weather, the miners and the spawns, so it goes by the chunk index: a walk over the whole store
        // (a visited city alone is hundreds of thousands of rows) would be a hitch in the browser (#4677).
        lock (_gate)
        {
            var lo = WorldConstants.WorldToChunk(min);
            var hi = WorldConstants.WorldToChunk(max);
            if (hi.X < lo.X || hi.Y < lo.Y || hi.Z < lo.Z)
            {
                return false;
            }

            if ((hi.X - lo.X + 1.0) * (hi.Y - lo.Y + 1.0) * (hi.Z - lo.Z + 1.0) > _blockEditsByChunk.Count)
            {
                return _blockEditsByChunk.Any(e => e.Key.Planet == planet && e.Key.Cx >= lo.X && e.Key.Cx <= hi.X
                    && e.Key.Cy >= lo.Y && e.Key.Cy <= hi.Y && e.Key.Cz >= lo.Z && e.Key.Cz <= hi.Z
                    && AnyPlayerEditLocked(e.Value, min, max));
            }

            for (int cx = lo.X; cx <= hi.X; cx++)
                for (int cy = lo.Y; cy <= hi.Y; cy++)
                    for (int cz = lo.Z; cz <= hi.Z; cz++)
                    {
                        if (_blockEditsByChunk.TryGetValue((planet, cx, cy, cz), out var bucket) && AnyPlayerEditLocked(bucket, min, max))
                        {
                            return true;
                        }
                    }

            return false;
        }
    }

    /// <summary>Whether one of a chunk's edits lies in the box and is a player's.</summary>
    private bool AnyPlayerEditLocked(List<(string Planet, int X, int Y, int Z)> bucket, Vector3i min, Vector3i max)
    {
        foreach (var k in bucket)
        {
            if (k.X >= min.X && k.X <= max.X && k.Y >= min.Y && k.Y <= max.Y && k.Z >= min.Z && k.Z <= max.Z
                && _blockEdits.TryGetValue(k, out var value) && !string.IsNullOrEmpty(value.Owner))
            {
                return true;
            }
        }

        return false;
    }

    public bool HasPlayerBuiltBlocks(string planet, Vector3i min, Vector3i max, IReadOnlyCollection<ushort> passable)
        => HasBlocksBuiltByOthers(planet, min, max, passable, Array.Empty<string>());

    public bool HasBlocksBuiltByOthers(string planet, Vector3i min, Vector3i max, IReadOnlyCollection<ushort> passable, IReadOnlyCollection<string> ownPlayerIds)
    {
        lock (_gate)
        {
            foreach (var kv in _blockEdits)
            {
                var k = kv.Key;
                var v = kv.Value;
                if (k.Planet == planet
                    && k.X >= min.X && k.X <= max.X
                    && k.Y >= min.Y && k.Y <= max.Y
                    && k.Z >= min.Z && k.Z <= max.Z
                    && v.Block != 0 && !passable.Contains(v.Block) && !string.IsNullOrEmpty(v.Owner) && !ownPlayerIds.Contains(v.Owner)
                    && !(_deposits.TryGetValue(k, out var deposit) && deposit.Block == v.Block)) // #3176: tracked weather snow is the sky's
                {
                    return true;
                }
            }

            return false;
        }
    }

    public bool TryGetPlayerBlockEditBounds(string planet, Vector3i min, Vector3i max, out Vector3i lo, out Vector3i hi)
    {
        lock (_gate)
        {
            bool any = false;
            lo = new Vector3i(int.MaxValue, int.MaxValue, int.MaxValue);
            hi = new Vector3i(int.MinValue, int.MinValue, int.MinValue);
            foreach (var kv in _blockEdits)
            {
                var k = kv.Key;
                if (k.Planet != planet
                    || k.X < min.X || k.X > max.X
                    || k.Y < min.Y || k.Y > max.Y
                    || k.Z < min.Z || k.Z > max.Z
                    || string.IsNullOrEmpty(kv.Value.Owner))
                {
                    continue;
                }

                any = true;
                lo = new Vector3i(Math.Min(lo.X, k.X), Math.Min(lo.Y, k.Y), Math.Min(lo.Z, k.Z));
                hi = new Vector3i(Math.Max(hi.X, k.X), Math.Max(hi.Y, k.Y), Math.Max(hi.Z, k.Z));
            }

            if (!any)
            {
                lo = hi = default;
            }

            return any;
        }
    }

    public IReadOnlyList<ChunkCoord> ListPlayerEditedChunks(string planet, Vector3i min, Vector3i max, int limit)
    {
        var result = new List<ChunkCoord>();
        if (limit <= 0)
        {
            return result;
        }

        var seen = new HashSet<ChunkCoord>();
        lock (_gate)
        {
            foreach (var kv in _blockEdits)
            {
                var k = kv.Key;
                if (k.Planet != planet
                    || k.X < min.X || k.X > max.X
                    || k.Y < min.Y || k.Y > max.Y
                    || k.Z < min.Z || k.Z > max.Z
                    || string.IsNullOrEmpty(kv.Value.Owner))
                {
                    continue;
                }

                var chunk = WorldConstants.WorldToChunk(new Vector3i(k.X, k.Y, k.Z));
                if (seen.Add(chunk))
                {
                    result.Add(chunk);
                    if (result.Count >= limit)
                    {
                        break;
                    }
                }
            }
        }

        return result;
    }

    public IReadOnlyList<BlockEdit> ListBlockEditsMatching(string planet, Vector3i min, Vector3i max,
        IReadOnlyCollection<ushort> blocks, IReadOnlyCollection<int> shapeIndices, int limit)
    {
        var result = new List<BlockEdit>();
        lock (_gate)
        {
            foreach (var kv in _blockEdits)
            {
                if (result.Count >= limit)
                {
                    break;
                }

                var k = kv.Key;
                var v = kv.Value;
                if (k.Planet != planet || v.Block == 0
                    || k.X < min.X || k.X > max.X
                    || k.Y < min.Y || k.Y > max.Y
                    || k.Z < min.Z || k.Z > max.Z
                    || !(blocks.Contains(v.Block) || shapeIndices.Contains(ShapeCode.ShapeOf(v.Shape))))
                {
                    continue;
                }

                result.Add(new BlockEdit(new Vector3i(k.X, k.Y, k.Z), v.Block, v.Tint, v.Glow, v.Shape));
            }
        }

        return result;
    }

    public bool HasAnyBlockEdits(string planet)
    {
        lock (_gate)
        {
            if (HasStructureOverlayLocked(planet))
            {
                return true; // a structure overlay is a worldgen stamp too (generation 39)
            }

            foreach (var kv in _blockEdits)
            {
                if (kv.Key.Planet == planet)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public void DeleteBlockEdits(string planet, Vector3i min, Vector3i max)
    {
        lock (_gate)
        {
            _dirty = true;
            var doomed = _blockEdits.Keys
                .Where(k => k.Planet == planet
                    && k.X >= min.X && k.X <= max.X
                    && k.Y >= min.Y && k.Y <= max.Y
                    && k.Z >= min.Z && k.Z <= max.Z)
                .ToList();
            foreach (var key in doomed)
            {
                _blockEdits.Remove(key);
                if (_blockEditsByChunk.TryGetValue(ChunkKeyOf(key.Planet, key.X, key.Y, key.Z), out var bucket))
                {
                    bucket.Remove(key);
                }
            }
        }
    }

    private static (string, int, int, int) ChunkKeyOf(string planet, int x, int y, int z)
    {
        var chunk = WorldConstants.WorldToChunk(new Vector3i(x, y, z));
        return (planet, chunk.X, chunk.Y, chunk.Z);
    }

    // ---------------- Flora regrowth ----------------

    public void SaveFloraRegrow(string planet, Vector3i worldPosition, ushort block, double timer, int tint = 0)
    {
        lock (_gate)
        {
            _dirty = true;
            _flora[(planet, worldPosition.X, worldPosition.Y, worldPosition.Z)] = (block, timer, tint);
        }
    }

    public IReadOnlyList<StoredFloraRegrow> ListFloraRegrow(string planet)
    {
        lock (_gate)
        {
            return _flora
                .Where(kv => kv.Key.Planet == planet)
                .Select(kv => new StoredFloraRegrow(new Vector3i(kv.Key.X, kv.Key.Y, kv.Key.Z), kv.Value.Block, kv.Value.Timer, kv.Value.Tint))
                .ToList();
        }
    }

    public void DeleteFloraRegrow(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            _dirty = true;
            _flora.Remove((planet, worldPosition.X, worldPosition.Y, worldPosition.Z));
        }
    }

    // ---------------- Weather deposits (#900) ----------------

    public void SaveWeatherDeposit(string planet, Vector3i worldPosition, ushort block, double timer)
    {
        lock (_gate)
        {
            _dirty = true;
            _deposits[(planet, worldPosition.X, worldPosition.Y, worldPosition.Z)] = (block, timer);
        }
    }

    public IReadOnlyList<StoredWeatherDeposit> ListWeatherDeposits(string planet)
    {
        lock (_gate)
        {
            return _deposits
                .Where(kv => kv.Key.Planet == planet)
                .Select(kv => new StoredWeatherDeposit(new Vector3i(kv.Key.X, kv.Key.Y, kv.Key.Z), kv.Value.Block, kv.Value.Timer))
                .ToList();
        }
    }

    public void DeleteWeatherDeposit(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            _dirty = true;
            _deposits.Remove((planet, worldPosition.X, worldPosition.Y, worldPosition.Z));
        }
    }

    // ---------------- Flowing fluid cells (#657) ----------------

    public void SaveFluidCell(string planet, Vector3i worldPosition, byte level, bool falling)
    {
        lock (_gate)
        {
            _dirty = true;
            _fluidCells[(planet, worldPosition.X, worldPosition.Y, worldPosition.Z)] = (level, falling);
        }
    }

    public IReadOnlyList<StoredFluidCell> ListFluidCells(string planet)
    {
        lock (_gate)
        {
            return _fluidCells
                .Where(kv => kv.Key.Planet == planet)
                .Select(kv => new StoredFluidCell(new Vector3i(kv.Key.X, kv.Key.Y, kv.Key.Z), kv.Value.Level, kv.Value.Falling))
                .ToList();
        }
    }

    public void DeleteFluidCell(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            _dirty = true;
            _fluidCells.Remove((planet, worldPosition.X, worldPosition.Y, worldPosition.Z));
        }
    }

    // ---------------- Player-placed water sources (#2515) ----------------

    public void SaveFluidSource(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            _dirty = true;
            _fluidSources.Add((planet, worldPosition.X, worldPosition.Y, worldPosition.Z));
        }
    }

    public IReadOnlyList<Vector3i> ListFluidSources(string planet)
    {
        lock (_gate)
        {
            return _fluidSources.Where(k => k.Planet == planet).Select(k => new Vector3i(k.X, k.Y, k.Z)).ToList();
        }
    }

    public void DeleteFluidSource(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            _dirty = true;
            _fluidSources.Remove((planet, worldPosition.X, worldPosition.Y, worldPosition.Z));
        }
    }

    public int MarkPlacedWaterSources(ushort waterBlock)
    {
        lock (_gate)
        {
            int marked = 0;
            foreach (var kv in _blockEdits)
            {
                if (kv.Value.Block == waterBlock && !string.IsNullOrEmpty(kv.Value.Owner)
                    && !_fluidCells.ContainsKey(kv.Key) && _fluidSources.Add(kv.Key))
                {
                    marked++;
                }
            }

            _dirty |= marked > 0;
            return marked;
        }
    }

    // ---------------- Burning cells (#784) ----------------

    public void SaveFireCell(string planet, Vector3i worldPosition, double remaining, int generation)
    {
        lock (_gate)
        {
            _dirty = true;
            _fireCells[(planet, worldPosition.X, worldPosition.Y, worldPosition.Z)] = (remaining, generation);
        }
    }

    public IReadOnlyList<StoredFireCell> ListFireCells(string planet)
    {
        lock (_gate)
        {
            return _fireCells
                .Where(kv => kv.Key.Planet == planet)
                .Select(kv => new StoredFireCell(new Vector3i(kv.Key.X, kv.Key.Y, kv.Key.Z), kv.Value.Remaining, kv.Value.Generation))
                .ToList();
        }
    }

    public void DeleteFireCell(string planet, Vector3i worldPosition)
    {
        lock (_gate)
        {
            _dirty = true;
            _fireCells.Remove((planet, worldPosition.X, worldPosition.Y, worldPosition.Z));
        }
    }

    // ---------------- Players & ships (JSON rows, like the SQLite blob columns) ----------------

    public PlayerState? LoadPlayer(string playerId)
    {
        lock (_gate)
        {
            if (!_players.TryGetValue(playerId, out var json))
            {
                return null;
            }

            return StateMapper.PlayerFromJson(json, playerId, JsonOptions);
        }
    }

    public void SavePlayer(PlayerState player)
    {
        lock (_gate)
        {
            _dirty = true;
            _players[player.PlayerId] = JsonSerializer.Serialize(StateMapper.ToSnapshot(player), JsonOptions);
        }
    }

    public IReadOnlyList<string> ListPlayerIds()
    {
        lock (_gate)
        {
            return _players.Keys.ToList();
        }
    }

    public ShipState? LoadShip(string shipId)
    {
        lock (_gate)
        {
            return _ships.TryGetValue(shipId, out var json)
                ? StateMapper.FromSnapshot(JsonSerializer.Deserialize<ShipSnapshot>(json, JsonOptions)!)
                : null;
        }
    }

    public void SaveShip(string shipId, ShipState ship)
    {
        lock (_gate)
        {
            _dirty = true;
            _ships[shipId] = JsonSerializer.Serialize(StateMapper.ToSnapshot(ship), JsonOptions);
        }
    }

    // ---------------- Containers ----------------

    public void SaveContainer(StoredContainer container)
    {
        lock (_gate)
        {
            _dirty = true;
            _containers[container.Id] = JsonSerializer.Serialize(container, JsonOptions);
        }
    }

    public IReadOnlyList<StoredContainer> ListContainers(string planet)
    {
        lock (_gate)
        {
            return _containers.Values
                .Select(json => JsonSerializer.Deserialize<StoredContainer>(json, JsonOptions)!)
                .Where(c => c.Planet == planet)
                .ToList();
        }
    }

    public void DeleteContainer(string id)
    {
        lock (_gate)
        {
            _dirty = true;
            _containers.Remove(id);
        }
    }

    // ---------------- Doors / beacons / beams / bases (flat keyed rows) ----------------

    private static StoredDoor CloneDoor(StoredDoor d)
        => new() { Planet = d.Planet, X = d.X, Y = d.Y, Z = d.Z, Kind = d.Kind, AxisX = d.AxisX, Owner = d.Owner, LockId = d.LockId, Locked = d.Locked };

    private static StoredBeacon CloneBeacon(StoredBeacon b)
        => new() { Planet = b.Planet, X = b.X, Y = b.Y, Z = b.Z, Label = b.Label, OwnerId = b.OwnerId };

    private static StoredBeam CloneBeam(StoredBeam b)
        => new() { Planet = b.Planet, X = b.X, Y = b.Y, Z = b.Z, Name = b.Name, OwnerId = b.OwnerId };

    private static StoredCrystalCell CloneCrystalCell(StoredCrystalCell c)
        => new() { Planet = c.Planet, X = c.X, Y = c.Y, Z = c.Z, Kind = c.Kind, OwnerId = c.OwnerId, Mode = c.Mode, Config = c.Config, Label = c.Label };

    private static StoredBase CloneBase(StoredBase b)
        => new() { Planet = b.Planet, X = b.X, Y = b.Y, Z = b.Z, Name = b.Name, OwnerId = b.OwnerId };

    private static StoredBasePad CloneBasePad(StoredBasePad p)
        => new() { Planet = p.Planet, X = p.X, Y = p.Y, Z = p.Z, Name = p.Name, OwnerId = p.OwnerId, Access = p.Access };

    private static StoredPaintDesign ClonePaintDesign(StoredPaintDesign d)
        => new() { Id = d.Id, OwnerId = d.OwnerId, OwnerName = d.OwnerName, Pixels = d.Pixels };

    private static StoredCustomShape CloneCustomShape(StoredCustomShape s)
        => new() { Id = s.Id, OwnerId = s.OwnerId, OwnerName = s.OwnerName, Name = s.Name, Voxels = s.Voxels };

    private static StoredWorldTexture CloneWorldTexture(StoredWorldTexture t)
        => new()
        {
            Key = t.Key,
            Frames = t.Frames,
            Fps = t.Fps,
            Data = t.Data,
            OwnerId = t.OwnerId,
            OwnerName = t.OwnerName,
            CreatedUnix = t.CreatedUnix,
        };

    private static StoredPaintReport ClonePaintReport(StoredPaintReport r)
        => new()
        {
            ReporterId = r.ReporterId,
            OwnerId = r.OwnerId,
            DesignId = r.DesignId,
            Planet = r.Planet,
            X = r.X,
            Y = r.Y,
            Z = r.Z,
            CreatedUnix = r.CreatedUnix,
            Kind = r.Kind,
        };

    public void SaveDoor(StoredDoor door)
    {
        lock (_gate)
        {
            _dirty = true;
            _doors[(door.Planet, door.X, door.Y, door.Z)] = CloneDoor(door);
        }
    }

    public IReadOnlyList<StoredDoor> ListDoors(string planet)
    {
        lock (_gate)
        {
            return _doors.Values.Where(d => d.Planet == planet).Select(CloneDoor).ToList();
        }
    }

    public void DeleteDoor(string planet, int x, int y, int z)
    {
        lock (_gate)
        {
            _dirty = true;
            _doors.Remove((planet, x, y, z));
        }
    }

    public void SaveBeacon(StoredBeacon beacon)
    {
        lock (_gate)
        {
            _dirty = true;
            _beacons[(beacon.Planet, beacon.X, beacon.Y, beacon.Z)] = CloneBeacon(beacon);
        }
    }

    public IReadOnlyList<StoredBeacon> ListBeacons(string planet)
    {
        lock (_gate)
        {
            return _beacons.Values.Where(b => b.Planet == planet).Select(CloneBeacon).ToList();
        }
    }

    public IReadOnlyList<StoredBeacon> ListAllBeacons()
    {
        lock (_gate)
        {
            return _beacons.Values.Select(CloneBeacon).ToList();
        }
    }

    public void DeleteBeacon(string planet, int x, int y, int z)
    {
        lock (_gate)
        {
            _dirty = true;
            _beacons.Remove((planet, x, y, z));
        }
    }

    public void SavePaintDesign(StoredPaintDesign design)
    {
        lock (_gate)
        {
            _dirty = true;
            _paintDesigns[design.Id] = ClonePaintDesign(design);
        }
    }

    public IReadOnlyList<StoredPaintDesign> ListPaintDesigns()
    {
        lock (_gate)
        {
            return _paintDesigns.Values.Select(ClonePaintDesign).ToList();
        }
    }

    public void DeletePaintDesign(int id)
    {
        lock (_gate)
        {
            _dirty = true;
            _paintDesigns.Remove(id);
        }
    }

    public void SaveCustomShape(StoredCustomShape shape)
    {
        lock (_gate)
        {
            _dirty = true;
            _customShapes[shape.Id] = CloneCustomShape(shape);
        }
    }

    public IReadOnlyList<StoredCustomShape> ListCustomShapes()
    {
        lock (_gate)
        {
            return _customShapes.Values.Select(CloneCustomShape).ToList();
        }
    }

    public void DeleteCustomShape(int id)
    {
        lock (_gate)
        {
            _dirty = true;
            _customShapes.Remove(id);
        }
    }

    public void SaveWorldTexture(StoredWorldTexture texture)
    {
        lock (_gate)
        {
            _dirty = true;
            _worldTextures[texture.Key] = CloneWorldTexture(texture);
        }
    }

    public IReadOnlyList<StoredWorldTexture> ListWorldTextures()
    {
        lock (_gate)
        {
            return _worldTextures.Values.OrderBy(t => t.Key, StringComparer.Ordinal).Select(CloneWorldTexture).ToList();
        }
    }

    public void DeleteWorldTexture(string key)
    {
        lock (_gate)
        {
            _dirty = true;
            _worldTextures.Remove(key);
        }
    }

    public void SavePaintReport(StoredPaintReport report)
    {
        lock (_gate)
        {
            _dirty = true;
            _paintReports.Add(ClonePaintReport(report));
        }
    }

    public IReadOnlyList<StoredPaintReport> ListPaintReports()
    {
        lock (_gate)
        {
            return _paintReports.Select(ClonePaintReport).ToList();
        }
    }

    public long AddPlayerReport(StoredPlayerReport report)
    {
        lock (_gate)
        {
            _dirty = true;
            long next = _playerReports.Count == 0 ? 1 : _playerReports.Max(r => r.Id) + 1;
            report.Id = next;
            _playerReports.Add(ClonePlayerReport(report));
            return next;
        }
    }

    public void SetPlayerReportState(long id, string state, string handledBy, long handledUnix)
    {
        lock (_gate)
        {
            if (_playerReports.FirstOrDefault(r => r.Id == id) is { } row)
            {
                _dirty = true;
                row.State = state;
                row.HandledBy = handledBy;
                row.HandledUnix = handledUnix;
            }
        }
    }

    public IReadOnlyList<StoredPlayerReport> ListPlayerReports()
    {
        lock (_gate)
        {
            return _playerReports.Select(ClonePlayerReport).ToList();
        }
    }

    private static StoredPlayerReport ClonePlayerReport(StoredPlayerReport r)
        => new()
        {
            Id = r.Id,
            Kind = r.Kind,
            ReporterId = r.ReporterId,
            ReporterName = r.ReporterName,
            TargetId = r.TargetId,
            TargetName = r.TargetName,
            Note = r.Note,
            Planet = r.Planet,
            HasPosition = r.HasPosition,
            X = r.X,
            Y = r.Y,
            Z = r.Z,
            Evidence = r.Evidence,
            CreatedUnix = r.CreatedUnix,
            State = r.State,
            HandledBy = r.HandledBy,
            HandledUnix = r.HandledUnix,
        };

    public void SaveBeam(StoredBeam beam)
    {
        lock (_gate)
        {
            _dirty = true;
            _beams[(beam.Planet, beam.X, beam.Y, beam.Z)] = CloneBeam(beam);
        }
    }

    public IReadOnlyList<StoredBeam> ListBeams(string planet)
    {
        lock (_gate)
        {
            return _beams.Values.Where(b => b.Planet == planet).Select(CloneBeam).ToList();
        }
    }

    public IReadOnlyList<StoredBeam> ListAllBeams()
    {
        lock (_gate)
        {
            return _beams.Values.Select(CloneBeam).ToList();
        }
    }

    public void DeleteBeam(string planet, int x, int y, int z)
    {
        lock (_gate)
        {
            _dirty = true;
            _beams.Remove((planet, x, y, z));
        }
    }

    // --- Crystal Net cells (#2046) ---

    public void SaveCrystalCell(StoredCrystalCell cell)
    {
        lock (_gate)
        {
            _dirty = true;
            _crystalCells[(cell.Planet, cell.X, cell.Y, cell.Z)] = CloneCrystalCell(cell);
        }
    }

    public IReadOnlyList<StoredCrystalCell> ListCrystalCells(string planet)
    {
        lock (_gate)
        {
            return _crystalCells.Values.Where(c => c.Planet == planet).Select(CloneCrystalCell).ToList();
        }
    }

    public void DeleteCrystalCell(string planet, int x, int y, int z)
    {
        lock (_gate)
        {
            _dirty = true;
            _crystalCells.Remove((planet, x, y, z));
        }
    }

    public void SaveBase(StoredBase basePoint)
    {
        lock (_gate)
        {
            _dirty = true;
            _bases[(basePoint.Planet, basePoint.X, basePoint.Y, basePoint.Z)] = CloneBase(basePoint);
        }
    }

    public IReadOnlyList<StoredBase> ListAllBases()
    {
        lock (_gate)
        {
            return _bases.Values.Select(CloneBase).ToList();
        }
    }

    public void DeleteBase(string planet, int x, int y, int z)
    {
        lock (_gate)
        {
            _dirty = true;
            _bases.Remove((planet, x, y, z));
        }
    }

    public void SaveBasePad(StoredBasePad pad)
    {
        lock (_gate)
        {
            _dirty = true;
            _basePads[(pad.Planet, pad.X, pad.Y, pad.Z)] = CloneBasePad(pad);
        }
    }

    public IReadOnlyList<StoredBasePad> ListAllBasePads()
    {
        lock (_gate)
        {
            return _basePads.Values.Select(CloneBasePad).ToList();
        }
    }

    public void DeleteBasePad(string planet, int x, int y, int z)
    {
        lock (_gate)
        {
            _dirty = true;
            _basePads.Remove((planet, x, y, z));
        }
    }

    // ---------------- Alliances / story / space structures / missions ----------------

    public void SaveAlliance(StoredAlliance alliance)
    {
        lock (_gate)
        {
            _dirty = true;
            PutAllianceLocked(alliance);
        }
    }

    /// <summary>#2789: stores the pair sorted like the SQL repositories — one row per pair, whichever player asked.</summary>
    private void PutAllianceLocked(StoredAlliance alliance)
    {
        var (a, b) = StoredAlliance.NormalizePair(alliance.PlayerA, alliance.PlayerB);
        _alliances[(a, b)] = new StoredAlliance { PlayerA = a, PlayerB = b, FormedUtc = alliance.FormedUtc };
    }

    public IReadOnlyList<StoredAlliance> ListAlliances()
    {
        lock (_gate)
        {
            return _alliances.Values
                .Select(a => new StoredAlliance { PlayerA = a.PlayerA, PlayerB = a.PlayerB, FormedUtc = a.FormedUtc })
                .ToList();
        }
    }

    public void DeleteAlliance(string playerA, string playerB)
    {
        lock (_gate)
        {
            _dirty = true;
            // Order-independent, mirroring the SQL DELETE: every key is sorted (on save and on import).
            _alliances.Remove(StoredAlliance.NormalizePair(playerA, playerB));
        }
    }

    // --- Crews (#1216, server-wide like the alliance graph) ---

    private static StoredCrew CloneCrew(StoredCrew c)
        => new() { CrewId = c.CrewId, Name = c.Name, OwnerId = c.OwnerId, CreatedUtc = c.CreatedUtc };

    private static StoredCrewMember CloneCrewMember(StoredCrewMember m)
        => new() { CrewId = m.CrewId, PlayerId = m.PlayerId, JoinedUtc = m.JoinedUtc };

    public void SaveCrew(StoredCrew crew)
    {
        lock (_gate)
        {
            _dirty = true;
            _crews[crew.CrewId] = CloneCrew(crew);
        }
    }

    public void DeleteCrew(string crewId)
    {
        lock (_gate)
        {
            _dirty = true;
            _crews.Remove(crewId);
            foreach (var key in _crewMembers.Keys.Where(k => k.Crew == crewId).ToList())
            {
                _crewMembers.Remove(key);
            }
        }
    }

    public IReadOnlyList<StoredCrew> ListCrews()
    {
        lock (_gate)
        {
            return _crews.Values.Select(CloneCrew).ToList();
        }
    }

    public void SaveCrewMember(StoredCrewMember member)
    {
        lock (_gate)
        {
            _dirty = true;
            _crewMembers[(member.CrewId, member.PlayerId)] = CloneCrewMember(member);
        }
    }

    public void DeleteCrewMember(string crewId, string playerId)
    {
        lock (_gate)
        {
            _dirty = true;
            _crewMembers.Remove((crewId, playerId));
        }
    }

    public IReadOnlyList<StoredCrewMember> ListCrewMembers()
    {
        lock (_gate)
        {
            return _crewMembers.Values.Select(CloneCrewMember).ToList();
        }
    }

    public void SaveStoryState(StoredStoryState state)
    {
        lock (_gate)
        {
            _dirty = true;
            _storyStates[state.StoryId] = JsonSerializer.Serialize(state, JsonOptions);
        }
    }

    public IReadOnlyList<StoredStoryState> ListStoryStates()
    {
        lock (_gate)
        {
            return _storyStates.Values.Select(json => JsonSerializer.Deserialize<StoredStoryState>(json, JsonOptions)!).ToList();
        }
    }

    public void SaveNamedBlob(string key, string json)
    {
        lock (_gate)
        {
            _dirty = true;
            _namedBlobs[key] = json;
        }
    }

    public string? LoadNamedBlob(string key)
    {
        lock (_gate)
        {
            return _namedBlobs.TryGetValue(key, out var json) ? json : null;
        }
    }

    public void SaveSpaceStructure(StoredSpaceStructure structure)
    {
        lock (_gate)
        {
            _dirty = true;
            _spaceStructures[structure.Id] = JsonSerializer.Serialize(structure, JsonOptions);
        }
    }

    public IReadOnlyList<StoredSpaceStructure> ListSpaceStructures()
    {
        lock (_gate)
        {
            return _spaceStructures.Values.Select(json => JsonSerializer.Deserialize<StoredSpaceStructure>(json, JsonOptions)!).ToList();
        }
    }

    public void DeleteSpaceStructure(string id)
    {
        lock (_gate)
        {
            _dirty = true;
            _spaceStructures.Remove(id);
        }
    }

    public void SetStructureBlock(string structureId, Vector3i position, ushort block, int shape = 0, int tint = 0, int glow = 0)
    {
        lock (_gate)
        {
            _dirty = true;
            _structureEdits[(structureId, position.X, position.Y, position.Z)] = (block, shape, tint, glow);
        }
    }

    public IReadOnlyList<BlockEdit> LoadStructureEdits(string structureId)
    {
        lock (_gate)
        {
            return _structureEdits
                .Where(kv => kv.Key.StructureId == structureId)
                .Select(kv => new BlockEdit(new Vector3i(kv.Key.X, kv.Key.Y, kv.Key.Z), kv.Value.Block, kv.Value.Tint, kv.Value.Glow, kv.Value.Shape))
                .ToList();
        }
    }

    public void DeleteStructureEdits(string structureId)
    {
        lock (_gate)
        {
            _dirty = true;
            foreach (var key in _structureEdits.Keys.Where(k => k.StructureId == structureId).ToList())
            {
                _structureEdits.Remove(key);
            }
        }
    }

    public void SetLocationStatus(string locationId, string status)
    {
        lock (_gate)
        {
            _dirty = true;
            _locationStatuses[locationId] = status;
        }
    }

    public IReadOnlyDictionary<string, string> LoadLocationStatuses()
    {
        lock (_gate)
        {
            return new Dictionary<string, string>(_locationStatuses);
        }
    }

    public void SaveMission(MissionDefinition mission)
    {
        lock (_gate)
        {
            _dirty = true;
            _missions[mission.Id] = JsonSerializer.Serialize(mission, JsonOptions);
        }
    }

    public IReadOnlyList<MissionDefinition> ListMissions()
    {
        lock (_gate)
        {
            return _missions.Values.Select(json => JsonSerializer.Deserialize<MissionDefinition>(json, JsonOptions)!).ToList();
        }
    }

    public void DeleteMission(string id)
    {
        lock (_gate)
        {
            _dirty = true;
            _missions.Remove(id);
        }
    }

    // ---------------- Transactions / flush / backup ----------------

    public void RunInTransaction(Action body)
    {
        // No WAL to batch — the dictionaries are the storage. The gate is a reentrant monitor, so a
        // nested call from inside the body behaves exactly like the SQLite reentrant transaction.
        lock (_gate)
        {
            body();
        }
    }

    public void Flush() => Flushed?.Invoke();

    public string CreateBackup(string label)
    {
        // Right after an import nothing is dirty, so this is the imported blob itself, byte for byte — which is
        // what the copy before a block-id remap wants (#2223), at no cost.
        byte[] blob = ExportSnapshotBlob();
        Directory.CreateDirectory(_paths.BackupsDirectory);

        // One of the server's own copies keeps its label as the file name, so the rotation finds it by its
        // prefix; any other label gets the time in front, as before.
        string name;
        if (BackupRotation.IsRotationLabel(label))
        {
            name = label;
            foreach (var c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
        }
        else
        {
            string safe = string.Concat(label.Where(char.IsLetterOrDigit));
            name = $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{(safe.Length > 0 ? safe : "backup")}";
        }

        string path = Path.Combine(_paths.BackupsDirectory, name + ".world.json.gz");
        string temp = path + BackupRotation.TempSuffix;
        File.WriteAllBytes(temp, blob);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        File.Move(temp, path); // written beside the target and swapped in: a copy cut short never looks like a backup
        return path;
    }

    /// <summary>False: no rotating backups (#2223) — this save is a blob the host stores (IndexedDB / cloud), and
    /// the browser has no background thread to write copies on. The one copy before a block-id remap needs
    /// neither and is taken through <see cref="CreateBackup"/> like everywhere else.</summary>
    public bool SupportsAutomaticBackups => false;

    public string? CreateBackgroundBackup(string label) => null;

    // Test-only hooks: inject/inspect a raw player row to exercise the corruption contract.
    internal void SetRawPlayerJson(string playerId, string json)
    {
        lock (_gate)
        {
            _dirty = true;
            _players[playerId] = json;
        }
    }

    internal string? GetRawPlayerJson(string playerId)
    {
        lock (_gate)
        {
            return _players.GetValueOrDefault(playerId);
        }
    }

    public void Dispose()
    {
        // Nothing unmanaged to release; the host owns blob persistence via Flushed/ExportSnapshotBlob.
    }
}
