// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4793: a dive changes the world while the player flies. What belongs to the old world goes, as with every change of
/// world; the flight and the picture of the clouds go on. The Unity side is read as text.</summary>
public sealed class WorldChangeSurvivalTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static string Reset()
    {
        string boot = Script("GameBootstrap.cs");
        int start = boot.IndexOf("private void OnWorldReset(", StringComparison.Ordinal);
        return boot[start..boot.IndexOf("\n        }\n", start, StringComparison.Ordinal)];
    }

    [Theory]
    [InlineData("LocationId = m.LocationId ?? string.Empty;")]
    [InlineData("_space.OnWorldReset(m.ShipOwnerId);")]
    [InlineData("EntityClock.Reset();")]
    [InlineData("RebuildFloraTints(m.PlanetType);")]
    [InlineData("SessionExploredCells.Clear();")]
    [InlineData("LandedShips.Clear();")]
    [InlineData("_entities.ResetWorld();")]
    [InlineData("_structures.ResetWorld();")]
    [InlineData("_knowledge.ClearMarkers();")]
    [InlineData("Crystal.Clear();")]
    [InlineData("ResetPosters();")]
    [InlineData("_story.ResetWorld();")]
    [InlineData("Waypoint = null;")]
    [InlineData("ShipPosition = null;")]
    [InlineData("SpaceWaypointId = null;")]
    [InlineData("_chunkObjects.Clear();")]
    [InlineData("_syncCooks.Clear();")]
    [InlineData("World.Clear();")]
    [InlineData("RetireAllChunkArrays();")]
    [InlineData("ServerSpawn = null;")]
    [InlineData("WorldEpoch++;")]
    [InlineData("WorldReady = false;")]
    public void TheOldWorld_Goes(string line) => Assert.Contains(line, Reset());

    /// <summary>Nothing in the reset asks for the clouds, the readiness or the bent land; only a change of world on foot ends a way.</summary>
    [Fact]
    public void TheEntry_IsToldOnly_WhenThePlayerArrivesOnFoot()
    {
        string reset = Reset();
        int told = reset.IndexOf("Views.Entry", StringComparison.Ordinal);
        int asked = reset.IndexOf("if (!m.Airborne)", StringComparison.Ordinal);
        Assert.InRange(told, asked, asked + 80);
        Assert.Equal(told, reset.LastIndexOf("Views.Entry", StringComparison.Ordinal));
        Assert.DoesNotContain("Views.FarSight", reset);
        Assert.DoesNotContain("Views.AirFlight", reset);
        Assert.DoesNotContain("WorldReset", Script("AtmosphereEntry.cs"));
        Assert.DoesNotContain("WorldReset", Script("EntryCloudBank.cs"));
    }

    /// <summary>The land built ahead takes over before the old world's blocks go.</summary>
    [Fact]
    public void TheLandAhead_IsKept()
    {
        string reset = Reset();
        Assert.True(reset.IndexOf("land.OnWorldReset(LocationId);", StringComparison.Ordinal) < reset.IndexOf("World.Clear();", StringComparison.Ordinal));
        Assert.Contains("_standby.Promote(seen);", Script("FarLandApproach.cs"));
    }

    [Fact]
    public void AFlight_GoesOnThroughItsOwnChangeOfWorld()
    {
        var air = Flying();
        int pose = air.PoseSerial;
        air.OnWorldReset(airborne: true);
        Assert.True(air.Airborne);
        Assert.True(air.CanFlyOver);
        Assert.Equal(pose, air.PoseSerial);
        Assert.Equal(320f, air.Ceiling);
    }

    /// <summary>The order of a dive's batch: the word about the dive must live until the flight begins.</summary>
    [Fact]
    public void ADive_KeepsItsWord_UntilTheFlightBegins()
    {
        var air = new AirborneClientState();
        air.OnJoin(new JoinAccepted { AtmosphereFlightSupported = true });
        air.BeginEntry("moon-1");
        air.OnEntry(new AtmosphereEntryState { BodyId = "moon-1", Phase = EntryPhases.Switching });
        air.OnWorldReset(airborne: true);
        Assert.Equal(EntryPhases.Switching, air.EntryPhase);
        Assert.Equal("moon-1", air.EntryBodyId);
        air.OnState(new AirborneState { Active = true, BodyId = "moon-1", Source = AirborneSources.Dive });
        Assert.Equal(AirborneClientState.NoEntryWord, air.EntryPhase);
        Assert.True(air.Airborne);
    }

    /// <summary>The messages of a dive's batch may be read in two frames, cut anywhere. Once the flight in space is closed the player
    /// either flies over the planet or is waited for: no frame on foot, which would make the sight begin as at a take-off.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)] // a dive back into the world he came from: no change of world
    public void ACutBatch_LeavesNoFrameOnFoot(bool otherWorld)
    {
        var air = new AirborneClientState();
        air.OnJoin(new JoinAccepted { AtmosphereFlightSupported = true });
        air.BeginEntry("moon-1");
        air.OnEntry(new AtmosphereEntryState { BodyId = "moon-1", Phase = EntryPhases.Loading });
        Assert.False(air.AwaitsFlight);
        air.OnEntry(new AtmosphereEntryState { BodyId = "moon-1", Phase = EntryPhases.Switching });
        Assert.True(air.AwaitsFlight); // SpaceClosed comes now
        if (otherWorld)
        {
            air.OnWorldReset(airborne: true);
            Assert.True(air.AwaitsFlight);
        }

        air.OnState(new AirborneState { Active = true, BodyId = "moon-1", Source = AirborneSources.Dive });
        Assert.True(air.Airborne);
        Assert.False(air.AwaitsFlight);
    }

    /// <summary>Nobody waits for a flight that cannot come any more.</summary>
    [Fact]
    public void AConnectionLostInTheBatch_HoldsNothing()
    {
        var air = new AirborneClientState();
        air.OnEntry(new AtmosphereEntryState { BodyId = "moon-1", Phase = EntryPhases.Switching });
        air.Reset();
        Assert.False(air.AwaitsFlight);
    }

    /// <summary>The server falls silent while it moves the player: the client gives up, and from then on nothing keeps the usual
    /// loading screen away. A flight that begins all the same is one.</summary>
    [Theory]
    [InlineData(EntryPhases.Loading)]
    [InlineData(EntryPhases.Switching)]
    public void AfterGivingUp_NoChangeOfWorldIsClaimed(byte phase)
    {
        var air = new AirborneClientState();
        air.OnJoin(new JoinAccepted { AtmosphereFlightSupported = true });
        air.BeginEntry("moon-1");
        air.OnEntry(new AtmosphereEntryState { BodyId = "moon-1", Phase = phase });
        air.GiveUpEntry();
        Assert.Equal(AirborneClientState.NoEntryWord, air.EntryPhase);
        Assert.False(air.AwaitsFlight);
        Assert.True(air.CanFlyOver);
        air.OnState(new AirborneState { Active = true, BodyId = "moon-1", Source = AirborneSources.Dive });
        Assert.True(air.Airborne);
        air.GiveUpEntry(); // too late: he flies
        Assert.True(air.Airborne);
    }

    /// <summary>Map travel, a jump, a death in the air: the usual loading screen comes, so nothing may claim the change.</summary>
    [Fact]
    public void AChangeOfWorldOnFoot_EndsTheFlightAndTheDive()
    {
        var air = Flying();
        air.OnEntry(new AtmosphereEntryState { BodyId = "moon-1", Phase = EntryPhases.Switching });
        air.OnWorldReset(airborne: false);
        Assert.False(air.Airborne);
        Assert.Equal(AirborneClientState.NoEntryWord, air.EntryPhase);
        Assert.True(air.CanFlyOver);
    }

    private static AirborneClientState Flying()
    {
        var air = new AirborneClientState();
        air.OnJoin(new JoinAccepted { AtmosphereFlightSupported = true });
        air.OnState(new AirborneState { Active = true, BodyId = "earth", Ceiling = 320f, Source = AirborneSources.Dive });
        return air;
    }
}
