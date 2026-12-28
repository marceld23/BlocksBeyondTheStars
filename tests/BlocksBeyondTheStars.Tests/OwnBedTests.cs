// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4744: a bed in the own base where a player sets the respawn point is that player's bed: no resident sleeps in it and
/// it does not count for how many live there, until it is taken away or the respawn point moves.</summary>
public sealed class OwnBedTests
{
    private const string Claimed = OwnBedText.Token;
    private const int X = NpcLifeWorld.Cx, Z = NpcLifeWorld.Cz;
    private readonly GameContent _content = TestContent.Shared;

    /// <summary>A base with beds in a row, its residents moved in.</summary>
    private NpcLifeWorld World(string name, int beds, out Vector3i[] cells)
    {
        var w = new NpcLifeWorld(_content, name);
        w.FoundBase();
        cells = Enumerable.Range(0, beds).Select(i => w.Bed(X - 6 + (2 * i), Z + 1)).ToArray();
        w.Server.ScanBaseLifeForTest();
        Assert.Equal(1 + beds, Beds(w).Count);
        return w;
    }

    private static Dictionary<int, Vector3i?> Beds(NpcLifeWorld w)
        => w.Server.BaseResidentsForTest(w.BaseId).ToDictionary(r => r.Slot, r => r.Bed);

    /// <summary>The player goes to the cell and presses E on it; returns what the server said.</summary>
    private static string Use(NpcLifeWorld w, PlayerSession p, Vector3i cell)
    {
        p.State.Position = new Vector3f(cell.X + 0.5f, cell.Y, cell.Z - 0.5f);
        w.Server.SetSpawnPoint(p.State.PlayerId, cell.X, cell.Y, cell.Z);
        return w.Transport.To<ServerMessage>(p).Last().Text;
    }

    private static PlayerSession Join(NpcLifeWorld w, string name, bool ally)
    {
        var p = w.Server.AddLocalPlayer(name);
        p.State.AboardShip = false;
        if (ally)
        {
            w.Server.RequestAlliance(w.Player.State.PlayerId, p.State.PlayerId);
            w.Server.RespondAlliance(p.State.PlayerId, w.Player.State.PlayerId, accept: true);
            Assert.True(w.Server.AreAllied(w.Player.State.PlayerId, p.State.PlayerId));
        }

        return p;
    }

    private static void RemoveBed(NpcLifeWorld w, Vector3i head)
    {
        w.Server.RemoveBlockForTest(head.X, head.Y, head.Z);
        w.Server.RemoveBlockForTest(head.X, head.Y, head.Z + 1);
    }

    [Fact]
    public void TheRespawnPointAtABed_MakesItTheirOwn_AndTheBaseCountsOneLess()
    {
        using var w = World("own_bed", 3, out _);
        var before = Beds(w);
        var (sleeper, bed) = before.First(r => r.Key != 0 && r.Value is not null);
        int rough = before.Single(r => r.Value is null).Key;
        Assert.NotEqual(0, rough); // the newest one waits for a bed, not the founding settler

        Assert.Equal(Claimed, Use(w, w.Player, bed!.Value));
        var after = Beds(w); // at once, not at the next scan
        Assert.Equal(3, after.Count);
        Assert.DoesNotContain(after.Values, b => b == bed);
        Assert.Equal(2, w.Server.BaseFurnitureForTest(w.BaseId).Beds);
        Assert.False(after.ContainsKey(rough));
        Assert.True(after.ContainsKey(sleeper), "whoever gave the bed to a player stays while somebody else sleeps rough");
        Assert.Null(after[sleeper]); // … and waits for one

        var another = w.Bed(X + 4, Z + 1);
        w.Server.ScanBaseLifeForTest();
        after = Beds(w);
        Assert.Equal(4, after.Count);
        Assert.Contains(after.Values, b => b == another);
        Assert.Equal(another, after[sleeper]);
        Assert.DoesNotContain(after.Values, b => b == bed);

        Assert.Equal(Claimed, Use(w, w.Player, bed.Value)); // once more changes nothing
        Assert.Equal(4, Beds(w).Count);
    }

    [Fact]
    public void WhoSleptThere_GetsAFreeBed()
    {
        using var w = World("own_bed_free", 2, out _);
        var (sleeper, bed) = Beds(w).First(r => r.Value is not null);
        var free = w.Bed(X + 4, Z + 1); // stands since the last scan
        Assert.Equal(Claimed, Use(w, w.Player, bed!.Value));
        var after = Beds(w);
        Assert.Equal(3, after.Count);
        Assert.Contains(after.Values, b => b == free);
        Assert.True(after.ContainsKey(sleeper));
    }

    [Fact]
    public void TheFootHalf_IsTheSameBed()
    {
        using var w = World("own_bed_foot", 2, out var beds);
        Assert.Equal(Claimed, Use(w, w.Player, new Vector3i(beds[0].X, beds[0].Y, beds[0].Z + 1)));
        Assert.Equal($"{beds[0].X},{beds[0].Y},{beds[0].Z}", w.Player.State.CustomSpawnBed);
        Assert.DoesNotContain(Beds(w).Values, b => b == beds[0]);
        Assert.Equal(2, Beds(w).Count);
    }

    [Fact]
    public void ItEnds_WhenTheRespawnPointMoves_ToAnotherBedOrAHealTank()
    {
        using var w = World("own_bed_moves", 2, out var beds);
        w.Set(X + 6, w.Feet, Z + 2, "heal_tank");
        Use(w, w.Player, beds[0]);
        Assert.Equal(Claimed, Use(w, w.Player, beds[1]));
        w.Server.ScanBaseLifeForTest();
        Assert.Equal(2, Beds(w).Count);
        Assert.DoesNotContain(Beds(w).Values, b => b == beds[1]);
        Assert.Contains(Beds(w).Values, b => b == beds[0]);

        Assert.Equal("@spawn_set", Use(w, w.Player, new Vector3i(X + 6, w.Feet, Z + 2)));
        Assert.Empty(w.Player.State.CustomSpawnBed);
        w.Server.ScanBaseLifeForTest();
        Assert.Equal(3, Beds(w).Count);
    }

    [Fact]
    public void ItEnds_WhenTheBedIsTakenAway_AndABedPutThereAgainIsTheSettlers()
    {
        using var w = World("own_bed_mined", 2, out var beds);
        Use(w, w.Player, beds[0]);
        var point = w.Player.State.CustomSpawnPoint;
        RemoveBed(w, beds[0]);
        Assert.Empty(w.Player.State.CustomSpawnBed);
        Assert.Equal(point, w.Player.State.CustomSpawnPoint); // the respawn point stays, as before
        w.Bed(beds[0].X, beds[0].Z);
        w.Server.ScanBaseLifeForTest();
        Assert.Equal(3, Beds(w).Count);
    }

    [Fact]
    public void SeveralPlayers_EachKeepTheirOwnBed_AndOneBedHasOneOwner()
    {
        using var w = World("own_bed_two", 3, out var beds);
        var friend = Join(w, "Friend", ally: true);
        Assert.Equal(Claimed, Use(w, w.Player, beds[0]));
        Assert.Equal(Claimed, Use(w, friend, beds[1]));
        var after = Beds(w);
        Assert.Equal(2, after.Count);
        Assert.DoesNotContain(after.Values, b => b == beds[0] || b == beds[1]);

        Assert.Equal("@spawn_set", Use(w, friend, beds[0])); // that one is taken: a place to wake up at, no more
        Assert.Empty(friend.State.CustomSpawnBed);
        Assert.NotEmpty(w.Player.State.CustomSpawnBed);
        w.Server.ScanBaseLifeForTest();
        Assert.Equal(3, Beds(w).Count);
        Assert.DoesNotContain(Beds(w).Values, b => b == beds[0]);
    }

    /// <summary>A friend's bed counts while they are one. Afterwards the settlers sleep there again, and the owner of the base may
    /// take it; the old claim does not come back.</summary>
    [Fact]
    public void AFormerFriendsBed_IsFree_AlsoForTheOwnerOfTheBase()
    {
        using var w = World("own_bed_former", 3, out var beds);
        string me = w.Player.State.PlayerId;
        var friend = Join(w, "Friend", ally: true);
        Assert.Equal(Claimed, Use(w, friend, beds[0]));
        Assert.Equal(3, Beds(w).Count);
        w.Server.DissolveAlliance(me, friend.State.PlayerId);
        w.Server.ScanBaseLifeForTest();
        Assert.Equal(4, Beds(w).Count);
        Assert.Equal(3, w.Server.BaseFurnitureForTest(w.BaseId).Beds);

        Assert.Equal(Claimed, Use(w, w.Player, beds[0]));
        Assert.Empty(friend.State.CustomSpawnBed);
        Assert.Equal(3, Beds(w).Count);
        w.Restart();
        w.Server.ScanBaseLifeForTest();
        Assert.Equal(3, Beds(w).Count);
        Assert.DoesNotContain(Beds(w).Values, b => b == beds[0]);
        Assert.Empty(w.Server.AddLocalPlayer("Friend").State.CustomSpawnBed);
    }

    [Fact]
    public void NoClaim_ForAStranger_ForACrewBunk_OrOutsideTheBase()
    {
        using var w = World("own_bed_none", 2, out var beds);
        var stranger = Join(w, "Stranger", ally: false);
        Assert.Equal("@spawn_set", Use(w, stranger, beds[0]));
        w.Set(X + 6, w.Feet, Z + 2, "crew_bunk");
        Assert.Equal("@spawn_set", Use(w, w.Player, new Vector3i(X + 6, w.Feet, Z + 2)));
        var outside = new Vector3i(X + 400, w.Feet, Z);
        w.Set(outside.X, outside.Y, outside.Z, "bed");
        Assert.Equal("@spawn_set", Use(w, w.Player, outside));
        Assert.Empty(w.Player.State.CustomSpawnBed);
        w.Server.ScanBaseLifeForTest();
        Assert.Equal(3, Beds(w).Count);
    }

    /// <summary>A world from before: the respawn point stands at a bed, and the bed is anybody's until it is used again.</summary>
    [Fact]
    public void AnOldWorld_GetsIt_TheNextTimeTheBedIsUsed_AndItSurvivesARestart()
    {
        using var w = World("own_bed_old", 2, out var beds);
        w.Player.State.CustomSpawnBodyId = w.Server.ActiveLocationId;
        w.Player.State.CustomSpawnPoint = new Vector3f(beds[0].X + 0.5f, beds[0].Y, beds[0].Z - 0.5f);
        w.Restart();
        w.Server.ScanBaseLifeForTest();
        Assert.Equal(3, Beds(w).Count);

        Assert.Equal(Claimed, Use(w, w.Player, beds[0]));
        w.Restart();
        w.Server.ScanBaseLifeForTest();
        Assert.Equal($"{beds[0].X},{beds[0].Y},{beds[0].Z}", w.Player.State.CustomSpawnBed);
        Assert.Equal(2, Beds(w).Count);
        Assert.DoesNotContain(Beds(w).Values, b => b == beds[0]);
    }

    [Fact]
    public void WhileItsOwnerIsAway_TheBedStaysTheirs_AndIsFreeWhenItIsTakenAway()
    {
        using var w = World("own_bed_offline", 3, out var beds);
        Use(w, Join(w, "Friend", ally: true), beds[1]);
        w.Restart(); // the friend does not come back at once
        w.Server.ScanBaseLifeForTest();
        Assert.Equal(3, Beds(w).Count);
        Assert.DoesNotContain(Beds(w).Values, b => b == beds[1]);

        RemoveBed(w, beds[1]);
        w.Bed(beds[1].X, beds[1].Z);
        w.Server.ScanBaseLifeForTest();
        Assert.Equal(4, Beds(w).Count);
        Assert.Empty(w.Server.AddLocalPlayer("Friend").State.CustomSpawnBed);
    }

    [Fact]
    public void TheClaim_IsSavedWithThePlayer_AndAnOldSaveHasNone()
    {
        var state = new PlayerState { PlayerId = "p", Name = "P", CustomSpawnBodyId = "body", CustomSpawnBed = "1,2,3" };
        Assert.Equal("1,2,3", StateMapper.FromSnapshot(StateMapper.ToSnapshot(state)).CustomSpawnBed);
        var old = System.Text.Json.JsonSerializer.Deserialize<PlayerSnapshot>("{}")!;
        Assert.Equal(string.Empty, StateMapper.FromSnapshot(old).CustomSpawnBed);
    }
}
