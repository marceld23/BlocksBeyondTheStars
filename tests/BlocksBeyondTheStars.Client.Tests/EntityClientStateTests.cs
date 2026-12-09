// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4320: the living things around the player (<see cref="EntityClientState"/>, moved out of GameBootstrap) — the taming
/// prompt and the new-companion badge, the enemy and creature lists with their clock stamps, the world effect cap, the NPC
/// standings and wish marks, and the world reset.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class EntityClientStateTests
{
    [Fact]
    public void Taming_OnlyAnActiveAttemptShows_AndItsEndClosesThePrompt()
    {
        var entities = new EntityClientState();
        var attempt = new TameProgress { Active = true };
        entities.OnTameProgress(attempt);
        Assert.Same(attempt, entities.TameState);
        entities.OnTameProgress(new TameProgress { Active = false });
        Assert.Null(entities.TameState);

        entities.OnTameProgress(attempt);
        entities.OnTameEnded();
        Assert.Null(entities.TameState);
        entities.OnTameProgress(null);
        Assert.Null(entities.TameState);
    }

    [Fact]
    public void Companions_ATamingBadgesTheTab_UntilItIsSeen()
    {
        var entities = new EntityClientState();
        Assert.False(entities.NewCompanionUnseen);
        entities.OnCompanionTamed();
        Assert.True(entities.NewCompanionUnseen);
        entities.MarkCompanionsSeen();
        Assert.False(entities.NewCompanionUnseen);

        entities.OnCompanions(null);
        Assert.NotNull(entities.Companions);
    }

    [Fact]
    public void Lists_StampTheServerTickOnceOnTheRenderClock()
    {
        var entities = new EntityClientState();
        int calls = 0;
        double ToLocal(double server)
        {
            calls++;
            return server + 100;
        }

        var enemies = new[] { new NetCombatEntity() };
        entities.OnPlanetEnemies(new PlanetEnemyList { Enemies = enemies, ServerTime = 5 }, ToLocal);
        Assert.Same(enemies, entities.PlanetEnemies);
        Assert.Equal((5d, 105d), (entities.PlanetEnemiesServerTime, entities.PlanetEnemiesLocalTime));

        var creatures = new[] { new NetCreature(), new NetCreature() };
        entities.OnCreatures(new CreatureList { Creatures = creatures, ServerTime = 7 }, ToLocal);
        Assert.Same(creatures, entities.Creatures);
        Assert.Equal((7d, 107d), (entities.CreaturesServerTime, entities.CreaturesLocalTime));
        Assert.Equal(2, calls); // one stamp per list, not per entity
    }

    [Fact]
    public void WorldFx_AtMost64Wait_LaterOnesAreDropped()
    {
        var entities = new EntityClientState();
        var fx = Enumerable.Range(0, EntityClientState.WorldFxCap + 3).Select(_ => new WorldFx()).ToArray();
        foreach (var f in fx)
        {
            entities.OnWorldFx(f);
        }

        Assert.Equal(EntityClientState.WorldFxCap, entities.PendingWorldFx.Count);
        Assert.Same(fx[0], entities.PendingWorldFx[0]);
        Assert.Same(fx[EntityClientState.WorldFxCap - 1], entities.PendingWorldFx[^1]);
    }

    [Fact]
    public void Standings_ReplaceTheLastOnes_UnevenArraysPairUpToTheShorter()
    {
        var entities = new EntityClientState();
        entities.OnNpcStandings(new NpcStandingList { NpcIds = new[] { 1, 2, 3 }, StageKeys = new[] { "npc.stage.known", "npc.stage.friend" } });
        Assert.Equal(2, entities.NpcStandings.Count);
        Assert.Equal("npc.stage.friend", entities.NpcStandings[2]);

        entities.OnNpcStandings(new NpcStandingList { NpcIds = new[] { 9 }, StageKeys = new[] { "npc.stage.known" } });
        Assert.Equal(new[] { 9 }, entities.NpcStandings.Keys);
    }

    [Fact]
    public void WishMarks_AReadyWishWinsOverAnOffer_AnOlderServerSendsNone()
    {
        var entities = new EntityClientState();
        entities.OnNpcStandings(new NpcStandingList { WishNpcIds = new[] { 1, 2 }, WishReadyNpcIds = new[] { 2, 3 } });
        Assert.Equal((byte)1, entities.NpcWishMarks[1]);
        Assert.Equal((byte)2, entities.NpcWishMarks[2]);
        Assert.Equal((byte)2, entities.NpcWishMarks[3]);

        entities.OnNpcStandings(new NpcStandingList { WishNpcIds = null!, WishReadyNpcIds = null! });
        Assert.Empty(entities.NpcWishMarks);
    }

    [Fact]
    public void KnownNpcs_AMissingRosterReadsEmpty()
    {
        var entities = new EntityClientState();
        entities.OnKnownNpcs(new KnownNpcList { People = new[] { new NetKnownNpc() } });
        Assert.Single(entities.KnownNpcs);
        entities.OnKnownNpcs(new KnownNpcList { People = null! });
        Assert.Empty(entities.KnownNpcs);
    }

    [Fact]
    public void WorldReset_ClearsThePerWorldLists_KeepsTheCompanions()
    {
        var entities = new EntityClientState();
        var companions = new CompanionList();
        entities.OnCompanions(companions);
        entities.OnPlanetEnemies(new PlanetEnemyList { Enemies = new[] { new NetCombatEntity() } }, t => t);
        entities.OnCreatures(new CreatureList { Creatures = new[] { new NetCreature() } }, t => t);
        entities.OnNpcs(new NpcList { Npcs = new[] { new NetNpc() } });
        entities.OnNpcStandings(new NpcStandingList { NpcIds = new[] { 1 }, StageKeys = new[] { "k" }, WishNpcIds = new[] { 1 } });
        entities.OnWorldFx(new WorldFx());

        entities.ResetWorld();
        Assert.Empty(entities.PlanetEnemies);
        Assert.Empty(entities.Creatures);
        Assert.Empty(entities.Npcs);
        Assert.Empty(entities.NpcStandings);
        Assert.Empty(entities.NpcWishMarks);
        Assert.Single(entities.PendingWorldFx); // the creature view drains them itself
        Assert.Same(companions, entities.Companions);
    }
}
