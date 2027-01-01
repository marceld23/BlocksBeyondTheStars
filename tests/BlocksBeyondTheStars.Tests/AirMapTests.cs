// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The planet map from the air (#4800): flying uncovers it, more from high up; a place seen from the air is a question mark for the
/// one who saw it, its name and what it gives come on foot. A place nobody has been to is on nobody's map.
/// </summary>
public sealed class AirMapTests : IDisposable
{
    private const string TownName = "Fernhain";
    private const int TownHalf = 20;

    private readonly MemoryWorldRepository _repo = new(new SaveGamePaths(Path.GetTempPath(), "bbts_airmap_" + Guid.NewGuid().ToString("N")));
    private readonly RecordingTransport _transport = new();
    private readonly SvGameServer _server;
    private readonly PlayerSession _ada;
    private readonly PlayerSession _bea;
    private readonly string _here;
    private readonly int _around;

    /// <summary>The middle of the town, far from where everybody starts.</summary>
    private readonly Vector3i _town;

    public AirMapTests()
    {
        _server = Start();
        _ada = Join("Ada");
        _bea = Join("Bea");
        _here = _server.World.LocationId;
        _around = _server.World.Circumference;
        _town = Column(_ada, 1500, 0);
        FoundTown(_server);
    }

    public void Dispose()
    {
        _transport.Dispose();
        _repo.Dispose();
    }

    // --- Uncovering ---

    [Fact]
    public void Flying_UncoversTheGroundBelow_FurtherFromHighUp()
    {
        Fly(_ada, _town.X, _town.Z, AtmosphereFlightRules.CruiseBottom);
        int low = SeenCells(_ada);
        Assert.InRange(low, 1, 12);
        Assert.True(Seen(_ada, _town.X, _town.Z));
        Assert.False(Seen(_ada, _town.X + 600, _town.Z));

        Fly(_ada, _town.X, _town.Z, AtmosphereFlightRules.SeeRadiusFullHeight + 10f);
        int high = SeenCells(_ada);
        Assert.InRange(high, low * 3, 60);
        Assert.True(Seen(_ada, _town.X + 300, _town.Z));
        Assert.False(Seen(_ada, _town.X + 600, _town.Z));

        Assert.False(Seen(_bea, _town.X, _town.Z)); // each player sees for themselves
        Assert.False(_ada.State.ExploredCells.TryGetValue(_here, out var walked) && ExploredMap.GetBit(walked, Cell(_town.X, _town.Z)));
    }

    [Fact]
    public void TheMap_GoesOverOnce_ThenOnlyWhatIsNew()
    {
        _transport.Sent.Clear();
        Fly(_ada, _town.X, _town.Z, 100f);

        var delta = Assert.Single(_transport.To<SeenFromAirData>(_ada));
        Assert.Empty(delta.Cells);
        Assert.Equal(SeenCells(_ada), delta.Added.Length);
        Assert.Contains(Cell(_town.X, _town.Z), delta.Added);

        _transport.Sent.Clear();
        Fly(_ada, _town.X, _town.Z, 100f); // nothing new
        Assert.Empty(_transport.To<SeenFromAirData>(_ada));

        _server.EnterWorldForTest(_ada, _here, _ada.State.Position, airborne: true);
        var whole = _transport.To<SeenFromAirData>(_ada)[0];
        Assert.Equal(_here, whole.BodyId);
        Assert.Empty(whole.Added);
        Assert.Equal(ExploredMap.GridFor(_around), (whole.Cols, whole.Rows));
        Assert.True(ExploredMap.GetBit(whole.Cells, Cell(_town.X, _town.Z)));
        Assert.Empty(_transport.To<SeenFromAirData>(_bea));
    }

    [Fact]
    public void TheMap_IsSmallOnTheLargestBody()
    {
        var sizes = _server.Galaxy.AllBodies()
            .Select(b => WorldConstants.CircumferenceFor(b.Id, WorldConstants.SizeClassFor(b.Kind, b.PlanetType ?? string.Empty), 1f))
            .Append(_around)
            .Select(c => ExploredMap.GridFor(c))
            .Select(g => ExploredMap.ByteSize(g.Cols, g.Rows));

        Assert.All(sizes, bytes => Assert.InRange(bytes, 1, 985));
    }

    [Fact]
    public void FlyingAcrossTheSeam_UncoversBothSides()
    {
        Fly(_ada, 2, _town.Z, 100f);

        Assert.True(Seen(_ada, 2, _town.Z));
        Assert.True(Seen(_ada, _around - 40, _town.Z));
    }

    // --- Places ---

    [Fact]
    public void ATownNobodyHasBeenTo_IsOnNobodysMap()
    {
        Assert.Empty(Marks(_ada));
        Assert.Empty(Marks(_bea));
    }

    [Fact]
    public void ATownNearTheStart_IsHiddenToo_UntilItIsWalkedTo()
    {
        var near = Column(_bea, 200, 0);
        _server.RegisterTestSettlementForTest("Nahdorf", new Vector3i(near.X - 5, 60, near.Z - 5), new Vector3i(near.X + 5, 80, near.Z + 5));
        Assert.DoesNotContain(Marks(_bea), m => m.Name == "Nahdorf");

        _server.MarkExploredForTest(_bea, near.X, near.Z);

        Assert.Contains(Marks(_bea), m => m is { Type: "settlement", Name: "Nahdorf" });
        Assert.DoesNotContain(Marks(_ada), m => m.Name == "Nahdorf");
    }

    [Fact]
    public void ATownSeenFromTheAir_IsAQuestionMark_ForTheOneWhoSawIt()
    {
        _transport.Sent.Clear();
        Fly(_ada, _town.X + 60, _town.Z, 100f);

        var mark = Assert.Single(Marks(_ada));
        Assert.Equal((AirMapSystem.UnknownPoi, string.Empty, string.Empty), (mark.Type, mark.Name, mark.State));
        Assert.InRange(mark.X, _town.X - 1, _town.X + 1);
        Assert.InRange(mark.Z, _town.Z - 1, _town.Z + 1);
        Assert.Contains(_transport.To<PlanetPoiList>(_ada), l => l.Pois.Any(p => p.Type == AirMapSystem.UnknownPoi));
        Assert.Empty(Marks(_bea));
        Assert.DoesNotContain(_transport.To<PlanetPoiList>(_bea), l => l.Pois.Length > 0);
    }

    [Fact]
    public void OnFoot_TheQuestionMarkBecomesTheTown_WithItsName()
    {
        Fly(_ada, _town.X, _town.Z, 100f);
        Assert.Equal(AirMapSystem.UnknownPoi, Assert.Single(Marks(_ada)).Type);

        Walk(_ada, _town.X + TownHalf + 10, _town.Z);

        var mark = Assert.Single(Marks(_ada));
        Assert.Equal(("settlement", TownName), (mark.Type, mark.Name)); // the town's own mark; no second one beside it
        Assert.Empty(Marks(_bea));
    }

    [Fact]
    public void TheMissionBoard_ComesWithItsTown_AndNotBefore()
    {
        var board = new Vector3f(_town.X + 4, 64f, _town.Z - 7); // #4894
        _server.AddSettlementMarkerForTest(TownName, "mission_board", board);
        Fly(_ada, _town.X, _town.Z, 100f);
        Assert.Empty(_server.MissionBoardsForTest(_ada)); // a question mark names no board

        _transport.Sent.Clear();
        Walk(_ada, _town.X + TownHalf + 10, _town.Z);

        var mark = Assert.Single(_server.MissionBoardsForTest(_ada));
        Assert.Equal(("mission_board", TownName, true), (mark.Type, mark.Name, mark.HasY));
        Assert.Equal((board.X, board.Y, board.Z), (mark.X, mark.Y, mark.Z));
        Assert.Single(_transport.To<PlanetPoiList>(_ada)[^1].Boards);
        Assert.DoesNotContain(_server.PlanetPoisForTest(_ada.State.PlayerId), p => p.Type == "mission_board"); // an older client would draw it as a station
        Assert.Empty(_server.MissionBoardsForTest(_bea));

        _server.SetSettlementRuinedForTest(TownName, true);
        Assert.Empty(_server.MissionBoardsForTest(_ada)); // nobody hands out jobs in a ruin
    }

    [Fact]
    public void APlaceWithoutAMarkOfItsOwn_IsNamedByItsKind_OnceOneHasBeenThere()
    {
        var tower = Column(_ada, -1400, 300);
        AddPlace(_server, "monument", 0, tower, 5);
        Fly(_ada, tower.X, tower.Z, 100f);
        Assert.Equal(AirMapSystem.UnknownPoi, Assert.Single(Marks(_ada)).Type);

        Walk(_ada, tower.X + 20, tower.Z);

        var mark = Assert.Single(Marks(_ada));
        Assert.Equal((AirMapSystem.PlacePoi, "monument"), (mark.Type, mark.State));
        Assert.Contains(mark.Name, new[] { "Monument", "Denkmal" });
        Assert.Equal(AirMapSystem.BeenThere, _ada.State.PlaceSightings.Single(s => s.Key.StartsWith(_here + "|monument", StringComparison.Ordinal)).Value);
    }

    [Fact]
    public void ALateFlight_DoesNotTakeAwayWhatIsKnown()
    {
        Walk(_ada, _town.X, _town.Z);
        Assert.Equal(TownName, Assert.Single(Marks(_ada)).Name);

        Fly(_ada, _town.X, _town.Z, 100f);

        Assert.Equal(TownName, Assert.Single(Marks(_ada)).Name);
    }

    [Fact]
    public void SomebodyWhoNeverFlies_GetsNoNewKindOfMark_AndNoMapFromTheAir()
    {
        var tower = Column(_bea, -1400, 300);
        AddPlace(_server, "monument", 0, tower, 5);
        _transport.Sent.Clear();

        Walk(_bea, tower.X, tower.Z);
        Walk(_bea, _town.X, _town.Z);

        Assert.Equal(TownName, Assert.Single(Marks(_bea)).Name);
        Assert.Empty(_transport.To<SeenFromAirData>(_bea));
        Assert.False(_bea.State.AirSeenCells.ContainsKey(_here));
    }

    [Fact]
    public void AnOlderClient_IsToldNothingItDoesNotKnow()
    {
        Fly(_ada, _town.X, _town.Z, 100f);
        _ada.ClientFeatures.Clear();
        _transport.Sent.Clear();

        Fly(_ada, _town.X + 900, _town.Z, 100f);

        Assert.Empty(Marks(_ada));
        Assert.Empty(_transport.To<SeenFromAirData>(_ada));
    }

    [Fact]
    public void SomebodyWhoOnlyWatches_VisitsNoPlaces()
    {
        _ada.Spectating = true;
        Walk(_ada, _town.X, _town.Z, explored: false);

        Assert.Empty(_ada.State.PlaceSightings);
    }

    // --- What the ground remembers ---

    [Fact]
    public void GroundOnlySeenFromTheAir_IsNoTargetForTheSuitTeleporter()
    {
        Fly(_ada, _town.X, _town.Z, 100f);
        Walk(_ada, _town.X - 1500, _town.Z, explored: false);
        _ada.State.Inventory.Add(TeleportRules.SuitTeleporterItem, 1, 1);
        _ada.State.SuitEnergy = 100f;
        _server.SetMarkerForTest("Ada", _town.X, 80f, _town.Z, "Far");
        string id = _server.VisibleMarkersForTest("Ada").Single(m => !m.Ping).Id;
        var before = _ada.State.Position;

        _server.TeleportToPointForTest(_ada, TeleportRules.KindMarker, 0, 0, 0, id);
        Assert.Equal(before, _ada.State.Position);

        _server.MarkExploredForTest(_ada, _town.X, _town.Z);
        _server.TeleportToPointForTest(_ada, TeleportRules.KindMarker, 0, 0, 0, id);
        Assert.Equal(_town.X + 0.5f, _ada.State.Position.X);
    }

    /// <summary>A save from before there were flights has the walked map and none of the new fields.</summary>
    [Fact]
    public void AnOldSave_KeepsTheTownsItHadFound_AndHidesTheRest()
    {
        var other = Column(_bea, 0, 700);
        Walk(_bea, _town.X, _town.Z);
        _server.Stop();
        var state = _repo.LoadPlayer(_bea.State.PlayerId)!;
        state.AirSeenCells.Clear();
        state.PlaceSightings.Clear();
        _repo.SavePlayer(state);

        var server = Start();
        FoundTown(server);
        server.RegisterTestSettlementForTest("Fremdorf", new Vector3i(other.X - 5, 60, other.Z - 5), new Vector3i(other.X + 5, 80, other.Z + 5));
        var bea = server.AddLocalPlayer("Bea");

        Assert.Equal(TownName, Assert.Single(server.PlanetPoisForTest(bea.State.PlayerId), IsPlaceMark).Name);
    }

    [Fact]
    public void WhatWasSeen_IsStillThereAfterARestart()
    {
        Fly(_ada, _town.X, _town.Z, 100f);
        int seen = SeenCells(_ada);
        _ada.Flight.Phase = AirFlightPhase.None;
        _server.Stop();

        var server = Start();
        FoundTown(server);
        var ada = server.AddLocalPlayer("Ada");

        Assert.Equal(seen, SeenCells(ada));
        Assert.Equal(AirMapSystem.UnknownPoi, Assert.Single(server.PlanetPoisForTest(ada.State.PlayerId), IsPlaceMark).Type);
    }

    // --- Helpers ---

    private SvGameServer Start()
    {
        var config = new ServerConfig
        {
            WorldName = "airmap",
            Seed = 3,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            ViewDistanceChunks = 1,
        }.Lean();
        var server = new SvGameServer(config, TestContent.Shared, _transport, _repo);
        server.Start();
        return server;
    }

    private PlayerSession Join(string name)
    {
        var session = _server.AddLocalPlayer(name);
        session.State.AboardShip = false;
        return session;
    }

    /// <summary>The column this far from where a player stands.</summary>
    private Vector3i Column(PlayerSession who, int dx, int dz)
        => WorldConstants.CanonicalBlock(
            new Vector3i((int)MathF.Floor(who.State.Position.X) + dx, 0, (int)MathF.Floor(who.State.Position.Z) + dz), _around);

    private void FoundTown(SvGameServer server)
    {
        server.RegisterTestSettlementForTest(
            TownName, new Vector3i(_town.X - TownHalf, 60, _town.Z - TownHalf), new Vector3i(_town.X + TownHalf, 90, _town.Z + TownHalf));
        AddPlace(server, "settlement", 0, _town, TownHalf);
    }

    private static void AddPlace(SvGameServer server, string kind, int index, Vector3i middle, int half)
    {
        if (server.Metadata.Placements.Exists(r => r.LocationId == server.World.LocationId && r.Kind == kind && r.Index == index && r.Placed))
        {
            return; // a restarted world remembers it
        }

        server.Metadata.Placements.RemoveAll(r => r.LocationId == server.World.LocationId && r.Kind == kind && r.Index == index);
        server.Metadata.Placements.Add(new StructurePlacementRecord
        {
            LocationId = server.World.LocationId,
            Kind = kind,
            Index = index,
            Placed = true,
            X = middle.X - half,
            Z = middle.Z - half,
            GroundY = 60,
            Width = half * 2,
            Length = half * 2,
        });
    }

    /// <summary>The ship over a column, this high above the land, until the map has been looked at.</summary>
    private void Fly(PlayerSession who, int x, int z, float height)
    {
        who.Flight.Phase = AirFlightPhase.Airborne;
        var at = new Vector3f(x + 0.5f, 0f, z + 0.5f);
        float land = -(_server.HeightOverLandForTest(new Vector3f(at.X, 1000f, at.Z)) - 1000f);
        who.State.Position = new Vector3f(at.X, land + height, at.Z);
        _server.TickAirMapForTest(2);
    }

    /// <summary>On foot at a column; the ground there is streamed, so it counts as walked.</summary>
    private void Walk(PlayerSession who, int x, int z, bool explored = true)
    {
        who.Flight.Phase = AirFlightPhase.None;
        float land = -(_server.HeightOverLandForTest(new Vector3f(x + 0.5f, 1000f, z + 0.5f)) - 1000f);
        who.State.Position = new Vector3f(x + 0.5f, land, z + 0.5f);
        if (explored)
        {
            _server.MarkExploredForTest(who, x, z);
        }

        _server.TickAirMapForTest(2);
    }

    private List<NetPoi> Marks(PlayerSession who) => _server.PlanetPoisForTest(who.State.PlayerId).Where(IsPlaceMark).ToList();

    private static bool IsPlaceMark(NetPoi poi) => poi.Type is "settlement" or AirMapSystem.UnknownPoi or AirMapSystem.PlacePoi;

    private int Cell(int x, int z) => AirMapSystem.CellOf(x, z, _around);

    private bool Seen(PlayerSession who, int x, int z)
        => who.State.AirSeenCells.TryGetValue(_here, out var map) && ExploredMap.GetBit(map, Cell(x, z));

    private int SeenCells(PlayerSession who) => who.State.AirSeenCells[_here].Sum(b => System.Numerics.BitOperations.PopCount(b));
}
