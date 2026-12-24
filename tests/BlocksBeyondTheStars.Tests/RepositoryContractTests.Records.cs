// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The records of <see cref="RepositoryContractTests"/>: containers, placed things, designs, reports, the
/// server-wide rows, overlays and posters, transactions and backups.</summary>
public sealed partial class RepositoryContractTests
{
    [Theory]
    [MemberData(nameof(Kinds))]
    public void ContainersAndDoors_RoundTrip(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SaveContainer(new StoredContainer
        {
            Id = "crate1",
            Planet = "ice",
            Kind = "drop",
            Position = A,
            Items = { new ItemStack("iron_ore", 3) },
            Filter = { "iron_ore" },
            LifetimeLeft = 1.5,
            Owner = "pilot",
            OwnerName = "Pilot",
        });
        store.Repo.SaveContainer(new StoredContainer { Id = "crate2", Planet = "ice", Position = B });
        store.Repo.SaveDoor(new StoredDoor { Planet = "ice", X = 1, Y = 2, Z = 3, Kind = "slide", AxisX = true, Owner = "pilot" });
        store.Repo.SaveDoor(new StoredDoor { Planet = "lava", X = 4, Y = 5, Z = 6, Kind = "wood", Owner = "pilot", LockId = 0xFEDCBA98, Locked = true });

        var repo = store.Reopen();
        var crate = repo.ListContainers("ice").Single(c => c.Id == "crate1");
        Assert.Equal(("drop", 1.5, "pilot", "Pilot"), (crate.Kind, crate.LifetimeLeft, crate.Owner, crate.OwnerName));
        Assert.Equal(A, crate.Position); // the in-memory repository too (#4306): it keeps the record as JSON text
        Assert.Equal(("iron_ore", 3), (Assert.Single(crate.Items).Item, crate.Items[0].Count));
        Assert.Equal("iron_ore", Assert.Single(crate.Filter));
        var door = Assert.Single(repo.ListDoors("ice"));
        Assert.Equal(("slide", true, "pilot"), (door.Kind, door.AxisX, door.Owner));
        Assert.Equal((0u, false), (door.LockId, door.Locked));
        var locked = Assert.Single(repo.ListDoors("lava")); // #4620: the id uses all 32 bits
        Assert.Equal((0xFEDCBA98u, true), (locked.LockId, locked.Locked));

        repo.DeleteContainer("crate1");
        repo.DeleteDoor("ice", 1, 2, 3);
        repo = store.Reopen();
        Assert.Equal("crate2", Assert.Single(repo.ListContainers("ice")).Id);
        Assert.Empty(repo.ListDoors("ice"));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void BeaconsBeamsAndCrystalCells_RoundTrip(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SaveBeacon(new StoredBeacon { Planet = "ice", X = 1, Y = 1, Z = 1, Label = "Home", OwnerId = "pilot" });
        store.Repo.SaveBeacon(new StoredBeacon { Planet = "rock", X = 2, Y = 2, Z = 2, Label = "Mine", OwnerId = "pilot" });
        store.Repo.SaveBeam(new StoredBeam { Planet = "ice", X = 3, Y = 3, Z = 3, Name = "Pad", OwnerId = "wing" });
        store.Repo.SaveCrystalCell(new StoredCrystalCell { Planet = "ice", X = 4, Y = 4, Z = 4, Kind = "Switch", OwnerId = "pilot", Mode = 2, Config = "p=5", Label = "Gate" });

        var repo = store.Reopen();
        Assert.Equal("Home", Assert.Single(repo.ListBeacons("ice")).Label);
        Assert.Equal(2, repo.ListAllBeacons().Count);
        var beam = Assert.Single(repo.ListBeams("ice"));
        Assert.Equal(("Pad", "wing"), (beam.Name, beam.OwnerId));
        Assert.Single(repo.ListAllBeams());
        var cell = Assert.Single(repo.ListCrystalCells("ice"));
        Assert.Equal(("Switch", "pilot", 2, "p=5", "Gate"), (cell.Kind, cell.OwnerId, cell.Mode, cell.Config, cell.Label));

        repo.DeleteBeacon("ice", 1, 1, 1);
        repo.DeleteBeam("ice", 3, 3, 3);
        repo.DeleteCrystalCell("ice", 4, 4, 4);
        repo = store.Reopen();
        Assert.Equal("Mine", Assert.Single(repo.ListAllBeacons()).Label);
        Assert.Empty(repo.ListAllBeams());
        Assert.Empty(repo.ListCrystalCells("ice"));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void LightSwitches_RoundTrip_PerScope(string kind) // #4587
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        var lamps = new List<Vector3i> { new(4, 5, 6), new(-7, 8, -9) };
        store.Repo.SaveLightSwitch(new StoredLightSwitch { Planet = "ice", X = 1, Y = 2, Z = 3, Lamps = "1,1,1" });
        store.Repo.SaveLightSwitch(new StoredLightSwitch { Planet = "ice", X = 1, Y = 2, Z = 3, Lamps = StoredLightSwitch.Pack(lamps) });
        store.Repo.SaveLightSwitch(new StoredLightSwitch { Planet = "ship:pilot", X = 1, Y = 2, Z = 3, Lamps = "2,2,2" });

        var repo = store.Reopen();
        var row = Assert.Single(repo.ListLightSwitches("ice"));
        Assert.Equal((1, 2, 3), (row.X, row.Y, row.Z));
        Assert.Equal(lamps, StoredLightSwitch.Unpack(row.Lamps));
        Assert.Equal("2,2,2", Assert.Single(repo.ListLightSwitches("ship:pilot")).Lamps);
        Assert.Empty(repo.ListLightSwitches("rock"));

        repo.DeleteLightSwitch("ice", new Vector3i(1, 2, 3));
        repo = store.Reopen();
        Assert.Empty(repo.ListLightSwitches("ice"));
        Assert.Single(repo.ListLightSwitches("ship:pilot"));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void BasesAndBasePads_RoundTrip(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SaveBase(new StoredBase { Planet = "ice", X = 1, Y = 1, Z = 1, Name = "Base", OwnerId = "pilot" });
        store.Repo.SaveBasePad(new StoredBasePad { Planet = "ice", X = 2, Y = 1, Z = 1, Name = "Pad", OwnerId = "pilot", Access = 2 });
        store.Repo.SaveBasePad(new StoredBasePad { Planet = "ice", X = 2, Y = 1, Z = 1, Name = "Pad two", OwnerId = "pilot", Access = 0 });

        var repo = store.Reopen();
        var basePoint = Assert.Single(repo.ListAllBases());
        Assert.Equal(("ice", "Base", "pilot"), (basePoint.Planet, basePoint.Name, basePoint.OwnerId));
        var pad = Assert.Single(repo.ListAllBasePads());
        Assert.Equal(("Pad two", 0), (pad.Name, pad.Access));

        repo.DeleteBase("ice", 1, 1, 1);
        repo.DeleteBasePad("ice", 2, 1, 1);
        repo = store.Reopen();
        Assert.Empty(repo.ListAllBases());
        Assert.Empty(repo.ListAllBasePads());
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void SpaceStructures_RoundTrip(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SaveSpaceStructure(new StoredSpaceStructure
        {
            Id = "pstation:1",
            OwnerId = "pilot",
            Name = "Station",
            Location = "sys0-p1",
            PosX = 1.5f,
            PosY = -2.25f,
            PosZ = 3f,
            Boardable = true,
            Blocks = "0:0:0:42",
            Stamped = true,
            StampMinX = -1,
            StampMinY = 2,
            StampMinZ = -3,
        });
        store.Repo.SaveSpaceStructure(new StoredSpaceStructure { Id = "pstation:2", OwnerId = "wing", Name = "Other", Location = "sys0-p2" });

        var repo = store.Reopen();
        var station = repo.ListSpaceStructures().Single(s => s.Id == "pstation:1");
        Assert.Equal(("pilot", "Station", "sys0-p1", "0:0:0:42"), (station.OwnerId, station.Name, station.Location, station.Blocks));
        Assert.Equal((1.5f, -2.25f, 3f, true), (station.PosX, station.PosY, station.PosZ, station.Boardable));
        Assert.Equal((true, -1, 2, -3), (station.Stamped, station.StampMinX, station.StampMinY, station.StampMinZ));

        repo.DeleteSpaceStructure("pstation:1");
        Assert.Equal("pstation:2", Assert.Single(store.Reopen().ListSpaceStructures()).Id);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void PaintDesignsShapesAndTextures_RoundTrip(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SavePaintDesign(new StoredPaintDesign { Id = 1, OwnerId = "pilot", OwnerName = "Pilot", Pixels = "00ff" });
        store.Repo.SavePaintReport(new StoredPaintReport { ReporterId = "wing", OwnerId = "pilot", DesignId = 1, Kind = "shape", Planet = "ice", X = 1, Y = 2, Z = 3, CreatedUnix = 1_790_000_000 });
        store.Repo.SaveCustomShape(new StoredCustomShape { Id = 70, OwnerId = "pilot", OwnerName = "Pilot", Name = "Arch", Voxels = "ff00" });
        store.Repo.SaveWorldTexture(new StoredWorldTexture { Key = "stone", Frames = 1, Data = "AAAA", OwnerId = "pilot", OwnerName = "Pilot", CreatedUnix = 1 });
        store.Repo.SaveWorldTexture(new StoredWorldTexture { Key = "stone", Frames = 2, Fps = 4, Data = "BBBB", OwnerId = "admin", OwnerName = "Admin", CreatedUnix = 1_790_000_000 });

        var repo = store.Reopen();
        var design = Assert.Single(repo.ListPaintDesigns());
        Assert.Equal((1, "pilot", "Pilot", "00ff"), (design.Id, design.OwnerId, design.OwnerName, design.Pixels));
        var report = Assert.Single(repo.ListPaintReports());
        Assert.Equal(("wing", "shape", 1, 3, 1_790_000_000L), (report.ReporterId, report.Kind, report.DesignId, report.Z, report.CreatedUnix));
        var shape = Assert.Single(repo.ListCustomShapes());
        Assert.Equal((70, "Arch", "ff00"), (shape.Id, shape.Name, shape.Voxels));
        var texture = Assert.Single(repo.ListWorldTextures());
        Assert.Equal((2, 4, "BBBB", "admin", 1_790_000_000L), (texture.Frames, texture.Fps, texture.Data, texture.OwnerId, texture.CreatedUnix));

        repo.DeletePaintDesign(1);
        repo.DeleteCustomShape(70);
        repo.DeleteWorldTexture("stone");
        repo = store.Reopen();
        Assert.Empty(repo.ListPaintDesigns());
        Assert.Empty(repo.ListCustomShapes());
        Assert.Empty(repo.ListWorldTextures());
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void PlayerReports_GetTheirIds_AndKeepTheirState(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        long first = store.Repo.AddPlayerReport(new StoredPlayerReport
        {
            Kind = "player",
            ReporterId = "wing",
            ReporterName = "Wing",
            TargetId = "pilot",
            TargetName = "Pilot",
            Note = "rude",
            Planet = "ice",
            HasPosition = true,
            X = 1.5f,
            Y = -2f,
            Z = 3f,
            Evidence = "a\nb",
            CreatedUnix = 1_790_000_000,
        });
        long second = store.Repo.AddPlayerReport(new StoredPlayerReport { Kind = "help", ReporterId = "pilot", Note = "stuck" });
        Assert.True(second > first && first > 0);
        store.Repo.SetPlayerReportState(first, "done", "admin", 1_790_000_100);

        var reports = store.Reopen().ListPlayerReports();
        Assert.Equal(new[] { first, second }, reports.Select(r => r.Id));
        var report = reports[0];
        Assert.Equal(("player", "Pilot", "rude", "a\nb"), (report.Kind, report.TargetName, report.Note, report.Evidence));
        Assert.Equal((true, 1.5f, -2f, 3f), (report.HasPosition, report.X, report.Y, report.Z));
        Assert.Equal(("done", "admin", 1_790_000_100L), (report.State, report.HandledBy, report.HandledUnix));
        Assert.Equal(("open", false), (reports[1].State, reports[1].HasPosition));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void AlliancesAndCrews_RoundTrip(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SaveAlliance(new StoredAlliance { PlayerA = "wing", PlayerB = "pilot", FormedUtc = "2026-12-07T10:00:00Z" });
        store.Repo.SaveAlliance(new StoredAlliance { PlayerA = "ace", PlayerB = "pilot", FormedUtc = "2026-12-07T11:00:00Z" });
        store.Repo.SaveCrew(new StoredCrew { CrewId = "crew1", Name = "Crew", OwnerId = "pilot", CreatedUtc = "2026-12-07T12:00:00Z" });
        store.Repo.SaveCrewMember(new StoredCrewMember { CrewId = "crew1", PlayerId = "pilot", JoinedUtc = "2026-12-07T12:00:00Z" });
        store.Repo.SaveCrewMember(new StoredCrewMember { CrewId = "crew1", PlayerId = "wing", JoinedUtc = "2026-12-07T12:05:00Z" });

        var repo = store.Reopen();
        var alliance = repo.ListAlliances().Single(a => a.PlayerA == "pilot"); // stored as the ordered pair
        Assert.Equal(("wing", "2026-12-07T10:00:00Z"), (alliance.PlayerB, alliance.FormedUtc));
        var crew = Assert.Single(repo.ListCrews());
        Assert.Equal(("Crew", "pilot"), (crew.Name, crew.OwnerId));
        Assert.Equal(new[] { "pilot", "wing" }, repo.ListCrewMembers().Select(m => m.PlayerId).OrderBy(p => p, StringComparer.Ordinal));

        repo.DeleteAlliance("wing", "pilot"); // either order names the pair
        repo.DeleteCrewMember("crew1", "wing");
        repo = store.Reopen();
        Assert.Equal("ace", Assert.Single(repo.ListAlliances()).PlayerA);
        Assert.Equal("pilot", Assert.Single(repo.ListCrewMembers()).PlayerId);
        repo.DeleteCrewMember("crew1", "pilot");
        repo.DeleteCrew("crew1");
        Assert.Empty(store.Reopen().ListCrews());
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void StoryNamedBlobsLocationsAndMissions_RoundTrip(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SaveStoryState(new StoredStoryState { StoryId = "main", FragmentsFound = 2, FoundFragmentKeys = { "f1", "f2" }, Active = true });
        store.Repo.SaveNamedBlob("bio:register", "{\"species\":[]}");
        store.Repo.SaveNamedBlob("space:floating_salvage", "[1]");
        store.Repo.SaveNamedBlob("space:floating_salvage", "[1,2]");
        store.Repo.SetLocationStatus("sys0-p1", "visited");
        store.Repo.SetLocationStatus("sys0-p1", "claimed");
        store.Repo.SaveMission(new MissionDefinition { Id = "admin_1", Title = "First" });
        store.Repo.SaveMission(new MissionDefinition { Id = "admin_2", Title = "Second" });

        var repo = store.Reopen();
        var story = Assert.Single(repo.ListStoryStates());
        Assert.Equal(("main", 2, true), (story.StoryId, story.FragmentsFound, story.Active));
        Assert.Equal(new[] { "f1", "f2" }, story.FoundFragmentKeys);
        Assert.Equal("{\"species\":[]}", repo.LoadNamedBlob("bio:register"));
        Assert.Equal("[1,2]", repo.LoadNamedBlob("space:floating_salvage"));
        Assert.Null(repo.LoadNamedBlob("nothing"));
        Assert.Equal("claimed", Assert.Single(repo.LoadLocationStatuses()).Value);
        Assert.Equal(new[] { "First", "Second" }, repo.ListMissions().Select(m => m.Title).OrderBy(t => t, StringComparer.Ordinal));

        repo.DeleteMission("admin_1");
        Assert.Equal("admin_2", Assert.Single(store.Reopen().ListMissions()).Id);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void StructureOverlaysAndPosters_RoundTrip(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SaveStructureOverlay(new StoredStructureOverlay { Planet = "ice", Key = "landmark:1", Data = new byte[] { 1, 2, 3 } });
        store.Repo.SaveStructureOverlay(new StoredStructureOverlay { Planet = "ice", Key = "landmark:0", Data = new byte[] { 9 } });
        store.Repo.SaveStructureOverlay(new StoredStructureOverlay { Planet = "ice", Key = "landmark:0", Data = new byte[] { 0, 255, 7 } });
        store.Repo.SavePoster(new StoredPoster { Scope = "ice", Id = 2, X = 1, Y = 2, Z = 3, Face = 4, W = 2, H = 1, Palette = "ff0000", Pixels = "01", OwnerId = "pilot", OwnerName = "Pilot", CreatedUnix = 1_790_000_000 });
        store.Repo.SavePoster(new StoredPoster { Scope = "ice", Id = 1, X = 5, Y = 6, Z = 7, W = 1, H = 1, Kind = 1, Text = "Hi", Dir = 3, Style = 2 });
        store.Repo.SavePoster(new StoredPoster { Scope = "ship:pilot", Id = 1, W = 1, H = 1 });

        var repo = store.Reopen();
        var overlays = repo.ListStructureOverlays("ice");
        Assert.Equal(new[] { "landmark:0", "landmark:1" }, overlays.Select(o => o.Key).OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal(new byte[] { 0, 255, 7 }, overlays.Single(o => o.Key == "landmark:0").Data);
        var posters = repo.ListPosters("ice").OrderBy(p => p.Id).ToList();
        Assert.Equal(2, posters.Count);
        Assert.Equal((1, "Hi", 3, 2), (posters[0].Kind, posters[0].Text, posters[0].Dir, posters[0].Style));
        Assert.Equal((4, 2, "ff0000", "01", "Pilot", 1_790_000_000L), (posters[1].Face, posters[1].W, posters[1].Palette, posters[1].Pixels, posters[1].OwnerName, posters[1].CreatedUnix));

        repo.DeleteStructureOverlay("ice", "landmark:1");
        repo.DeletePoster("ice", 2);
        repo = store.Reopen();
        Assert.Equal("landmark:0", Assert.Single(repo.ListStructureOverlays("ice")).Key);
        Assert.Equal(1, Assert.Single(repo.ListPosters("ice")).Id);
        Assert.Single(repo.ListPosters("ship:pilot"));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void RunInTransaction_CommitsTheBatch_AndJoinsANestedOne(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        int begunBefore = (store.Repo as SqlWorldRepository)?.TransactionsBegun ?? 0;
        store.Repo.RunInTransaction(() =>
        {
            store.Repo.SetBlock("ice", A, 5, owner: "pilot");
            store.Repo.RunInTransaction(() => store.Repo.SetLocationStatus("sys0-p1", "visited"));
        });
        if (store.Repo is SqlWorldRepository sql)
        {
            Assert.Equal(begunBefore + 1, sql.TransactionsBegun); // the nested call joined the batch
        }

        Assert.Throws<InvalidOperationException>(() => store.Repo.RunInTransaction(() => throw new InvalidOperationException("boom")));

        var repo = store.Reopen();
        Assert.Single(repo.LoadChunkEdits("ice", new ChunkCoord(0, 0, 0)));
        Assert.Equal("visited", repo.LoadLocationStatuses()["sys0-p1"]);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Backups_AreWrittenIntoTheBackupsFolder(string kind)
    {
        using var store = Store.Open(kind);
        if (store is null)
        {
            return;
        }

        store.Repo.SaveMetadata(new WorldMetadata { WorldName = "Alpha", Seed = 7, DefaultPlanetType = "ice" });
        store.Repo.SetBlock("ice", A, 5, owner: "pilot");
        store.Repo.Flush();

        string backup = store.Repo.CreateBackup(BackupRotation.Label(BackupRotation.AutoPrefix, new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc)));
        Assert.True(File.Exists(backup), backup);
        Assert.Equal(Path.GetFullPath(store.Paths.BackupsDirectory), Path.GetDirectoryName(Path.GetFullPath(backup)));
        Assert.Empty(Directory.GetFiles(store.Paths.BackupsDirectory, "*" + BackupRotation.TempSuffix));

        string? background = store.Repo.CreateBackgroundBackup("background_copy");
        Assert.Equal(kind != "memory", store.Repo.SupportsAutomaticBackups);
        if (store.Repo.SupportsAutomaticBackups)
        {
            Assert.True(File.Exists(background), background);
        }
        else
        {
            Assert.Null(background);
        }

        Assert.Equal("Alpha", store.Reopen().LoadMetadata()!.WorldName); // taking a copy leaves the save as it was
    }
}
