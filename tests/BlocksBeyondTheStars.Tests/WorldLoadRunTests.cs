// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>A world loaded in steps while others play on (#4789) is the same world as one loaded at once, and nobody sees it before
/// it is whole.</summary>
public sealed class WorldLoadRunTests
{
    // ------------------------------------------------------------------ the same world, bit for bit

    [Theory]
    [InlineData("crystal", CelestialKind.Moon)]   // an airless moon: craters, no plants, no animals
    [InlineData("crystal", CelestialKind.Planet)]
    [InlineData("varied", CelestialKind.Moon)]    // temperate, with villages
    public void ABody_LoadedStepByStep_EqualsOneLoadedAtOnce(string planetType, CelestialKind kind)
    {
        using var atOnce = new WorldLoadArena(Villages);
        string body = atOnce.Body(kind, planetType);
        var world = CompareBothWays(atOnce, body, planetType);

        Assert.Equal(kind == CelestialKind.Moon && planetType == "crystal", world.World.Cratered);
        if (planetType == "varied")
        {
            Assert.NotEmpty(world.Settlements); // the premise: people live here
            Assert.NotEmpty(world.Npcs);
        }
    }

    [Theory]
    [Trait("Category", "Slow")]
    [InlineData("rocky")]
    [InlineData("varied")]
    [InlineData("ocean")]
    [InlineData("lava")]
    [InlineData("sounder_world")]
    [InlineData("sol_earth")] // towns, lines and landmarks from a list
    public void APlanet_LoadedStepByStep_EqualsOneLoadedAtOnce(string planetType)
    {
        using var atOnce = new WorldLoadArena(Villages);
        string body = atOnce.Body(CelestialKind.Planet, planetType);
        CompareBothWays(atOnce, body, planetType);
        CompareInPieces(atOnce.Look(body), body, planetType);
    }

    /// <summary>A long step stops on its way (#4789): cut at every place where it can stop, it still builds the same world, and between
    /// two pieces nobody sees any of it.</summary>
    [Fact]
    public void ABody_LoadedInTheSmallestPieces_EqualsOneLoadedAtOnce()
    {
        using var atOnce = new WorldLoadArena(Villages);
        string body = Moon(atOnce, "varied");
        Assert.True(atOnce.Server.VisitBodyForTest(body));
        var cut = CompareInPieces(atOnce.Look(body), body, "varied");
        Assert.Contains("settlements", cut); // the premise
        Assert.Contains("intercity rail", cut);
        Assert.Contains("ruins", cut);
    }

    [Fact]
    [Trait("Category", "Slow")]
    public void TheGuardianCore_LoadedStepByStep_EqualsOneLoadedAtOnce()
    {
        using var atOnce = new WorldLoadArena();
        atOnce.Server.LoadGuardianCoreForTest();
        string core = atOnce.Server.World.LocationId;
        var expected = atOnce.Look(core);

        using var inSteps = new WorldLoadArena();
        var walker = inSteps.Server.AddLocalPlayer("Ada");
        inSteps.Server.JumpIntoGuardianSystemForTest(inSteps.Server.AddLocalPlayer("Ben")); // puts the system into the galaxy
        inSteps.LoadInSteps(core, walker);
        Assert.True(inSteps.Server.ResidentWorldForTest(core)!.HasCoreChamber);
        WorldLoadArena.AssertSame(expected, inSteps.Look(core));
    }

    /// <summary>A second visit to a saved world takes another way through the steps: everything is found, nothing is placed.</summary>
    [Fact]
    public void AKnownWorld_LoadedAgainInSteps_IsTheSame()
    {
        using var arena = new WorldLoadArena(Villages);
        var walker = arena.Server.AddLocalPlayer("Ada");
        string body = Moon(arena, "varied");
        arena.LoadInSteps(body, walker);
        Assert.True(arena.Server.VisitBodyForTest(arena.Home));
        Assert.True(arena.Server.UnloadWorldForTest(body));
        Assert.True(arena.Server.VisitBodyForTest(body));
        var expected = arena.Look(body);

        Assert.True(arena.Server.VisitBodyForTest(arena.Home));
        Assert.True(arena.Server.UnloadWorldForTest(body));
        arena.LoadInSteps(body, walker);
        var seen = arena.Look(body);
        WithoutSharedCounts(expected, seen);
        WorldLoadArena.AssertSame(expected, seen);
    }

    /// <summary>What has to live from one step to the next belongs to the world, not to the server: a normal load of a third body in
    /// the middle of the steps, or of one step, changes neither of the two.</summary>
    [Theory]
    [InlineData("ruins", false)] // the villages stand, more buildings will still ask for their ground
    [InlineData("settlements", true)]
    [InlineData("intercity rail", true)]
    public void AnotherWorldLoadedInBetween_ChangesNeither(string step, bool onItsWay)
    {
        using var reference = new WorldLoadArena(Villages);
        string body = Moon(reference, "varied");
        string other = Moon(reference, "varied", 1);
        Assert.True(reference.Server.VisitBodyForTest(body));
        var expected = reference.Look(body);
        using var otherReference = new WorldLoadArena(Villages);
        Assert.Equal(other, Moon(otherReference, "varied", 1));
        Assert.True(otherReference.Server.VisitBodyForTest(other));
        var expectedOther = otherReference.Look(other);

        using var arena = new WorldLoadArena(Villages);
        Moon(arena, "varied");
        Moon(arena, "varied", 1);
        SortedDictionary<string, string>? seenOther = null;
        if (onItsWay)
        {
            arena.CutEverywhere(tickMs: 5);
        }

        arena.LoadInSteps(body, arena.Server.AddLocalPlayer("Ada"), beforeTick: _ =>
        {
            var run = arena.Loads.Find(body)!;
            if (seenOther is null && run.StepName == step && run.LastCut.Length > 0 == onItsWay)
            {
                Assert.True(arena.Server.VisitBodyForTest(other));
                seenOther = arena.Look(other);
            }
        });

        Assert.NotNull(seenOther);
        WithoutSharedCounts(expected, expectedOther, seenOther);
        WorldLoadArena.AssertSame(expectedOther, seenOther);
        var seen = arena.Look(body);
        WithoutSharedCounts(seen);
        WorldLoadArena.AssertSame(expected, seen);
    }

    /// <summary>The two things that wait between steps: the permission to reserve ground, and the circuits of the buildings until the
    /// net is loaded. A whole load of another body used to take both away.</summary>
    [Fact]
    public void WhatWaitsBetweenSteps_SurvivesAnotherLoad()
    {
        using var arena = new WorldLoadArena(c => c.Lean());
        string body = Moon(arena, "varied"), other = Moon(arena, "varied", 1);
        LoadedWorld? half = null;
        arena.LoadInSteps(body, beforeTick: _ =>
        {
            var run = arena.Loads.Find(body)!;
            if (run.StepName == "ground closed")
            {
                half = run.World!;
                half.PendingWorldCircuits.Add((new Vector3i(1, 80, 1), string.Empty));
                Assert.True(arena.Server.VisitBodyForTest(other));
                Assert.True(half.SiteGroundOpen);
                Assert.Single(half.PendingWorldCircuits);
            }
        });

        Assert.NotNull(half);
        Assert.False(half.SiteGroundOpen);
        Assert.Empty(half.PendingWorldCircuits); // its own step has taken them
        Assert.False(arena.Server.ResidentWorldForTest(other)!.SiteGroundOpen);
    }

    // ------------------------------------------------------------------ nobody sees a half world

    [Fact]
    public void AHalfWorld_IsInvisible()
    {
        using var arena = new WorldLoadArena(c => c.Lean());
        var walker = arena.Server.AddLocalPlayer("Ada");
        string body = Moon(arena, "varied");
        int resident = arena.Server.ResidentWorldCount;
        int half = 0;
        arena.LoadInSteps(body, walker, _ =>
        {
            half += arena.Loads.Find(body)!.World is null ? 0 : 1;
            Assert.Null(arena.Server.WorldAt(body));
            Assert.Null(arena.Server.ResidentWorldForTest(body));
            Assert.Equal(resident, arena.Server.ResidentWorldCount);
            Assert.Equal(arena.Home, arena.Server.World.LocationId);
        });

        Assert.True(half > 5);
        Assert.NotNull(arena.Server.WorldAt(body));
        Assert.Equal(resident + 1, arena.Server.ResidentWorldCount);
        Assert.Equal(arena.Home, arena.Server.World.LocationId); // ready, and still nobody was moved there
    }

    /// <summary>Somebody arrives in another way — a quick travel, a join, a respawn — while the steps run: he does not wait, the rest
    /// of the steps runs at once — the one that stopped on its way from where it is — and nothing is built twice.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhoArrivesInBetween_GetsTheFinishedWorld(bool onItsWay)
    {
        using var atOnce = new WorldLoadArena(Villages);
        string body = Moon(atOnce, "varied");
        Assert.True(atOnce.Server.VisitBodyForTest(body));
        var expected = atOnce.Look(body);

        using var arena = new WorldLoadArena(Villages);
        arena.Server.AddLocalPlayer("Ada");
        Assert.Equal(body, Moon(arena, "varied"));
        Assert.True(arena.Loads.Begin(body));
        var run = arena.Loads.Find(body)!;
        if (onItsWay)
        {
            TickInto(arena, run, "settlements");
        }
        else
        {
            for (int i = 0; i < 15; i++)
            {
                arena.Tick();
            }
        }

        var half = run.World;
        Assert.NotNull(half);
        Assert.False(run.Ready);
        Assert.True(arena.Server.VisitBodyForTest(body));

        Assert.True(run.Ready);
        Assert.Same(run, arena.Loads.Find(body)); // who watched the steps finds the same run, ready
        Assert.Same(half, arena.Server.ResidentWorldForTest(body));
        WorldLoadArena.AssertSame(expected, arena.Look(body));
        arena.Tick();
        Assert.Equal(string.Empty, arena.Loads.Describe());
    }

    /// <summary>The ledger of taken beds lies outside the worlds and is cleaned up by the tick of every other world.</summary>
    [Fact]
    public void TheBedsOfAHalfWorld_SurviveTheCleanUpOfOtherWorlds()
    {
        using var arena = new WorldLoadArena(Villages);
        var walker = arena.Server.AddLocalPlayer("Ada");
        string body = Moon(arena, "varied");
        int since = 0;
        arena.LoadInSteps(body, walker, _ =>
        {
            if (since > 0 || arena.Server.FurnitureLedgerForTest(body))
            {
                since++;
                Assert.True(arena.Server.FurnitureLedgerForTest(body));
                arena.Tick(2.0); // the clean-up runs every few seconds
            }
        });

        Assert.True(since > 3, "no villager took a bed while the world was still loading"); // the premise
        Assert.True(arena.Server.FurnitureLedgerForTest(body));
    }

    /// <summary>Somebody comes into the system while the steps run and sees weather over the body: the finished world has that weather
    /// and no second one.</summary>
    [Fact]
    public void TheWeatherSeenFromOrbitMeanwhile_IsTheOneOfTheFinishedWorld()
    {
        using var arena = new WorldLoadArena(c => c.Lean());
        string body = Moon(arena, "varied", 0, arena.HomeSystem);
        Assert.True(arena.Loads.Begin(body));
        arena.Tick(); // the weather is the second step
        arena.Server.AddLocalPlayer("Ada");
        arena.LoadInSteps(body);
        var above = arena.Server.BodyWeatherSimForTest(body);
        Assert.NotNull(above);
        Assert.Same(above, arena.Server.ResidentWorldForTest(body)!.Weather);
    }

    // ------------------------------------------------------------------ when a step throws

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStepThatThrows_LeavesNoHalfWorld(bool inSteps)
    {
        using var arena = new WorldLoadArena(c => c.Lean());
        arena.Server.AddLocalPlayer("Ada");
        string body = Moon(arena, "varied");
        int resident = arena.Server.ResidentWorldCount;
        arena.Loads.FailWorldLoadAtStepForTest = 6;

        if (inSteps)
        {
            Assert.True(arena.Loads.Begin(body));
            for (int i = 0; i < 10; i++)
            {
                arena.Tick();
                Assert.Equal(arena.Home, arena.Server.World.LocationId);
            }

            Assert.True(arena.Loads.Find(body) is { Failed: true, Ready: false });
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => arena.Server.VisitBodyForTest(body));
        }

        Assert.Equal(arena.Home, arena.Server.World.LocationId);
        Assert.Equal(resident, arena.Server.ResidentWorldCount);
        Assert.Null(arena.Server.WorldAt(body));

        arena.Loads.FailWorldLoadAtStepForTest = -1; // it can be tried again
        Assert.True(arena.Loads.Begin(body));
        Assert.False(arena.Loads.Find(body)!.Failed);
        arena.LoadInSteps(body);
        Assert.NotNull(arena.Server.WorldAt(body));
    }

    [Fact]
    public void AStepThatThrowsOnItsWay_LeavesNoHalfWorld()
    {
        using var arena = new WorldLoadArena(Villages);
        arena.Server.AddLocalPlayer("Ada");
        string body = Moon(arena, "varied");
        int resident = arena.Server.ResidentWorldCount;
        Assert.True(arena.Loads.Begin(body));
        var run = arena.Loads.Find(body)!;
        TickInto(arena, run, "settlements");
        arena.Loads.FailWorldLoadAtStepForTest = run.StepIndex;
        arena.Tick();

        Assert.True(run.Failed);
        Assert.Empty(run.LastCut);
        Assert.Equal(arena.Home, arena.Server.World.LocationId);
        Assert.Equal(resident, arena.Server.ResidentWorldCount);
        Assert.Null(arena.Server.WorldAt(body));

        arena.Loads.FailWorldLoadAtStepForTest = -1;
        arena.LoadInSteps(body);
        Assert.NotNull(arena.Server.WorldAt(body));
    }

    /// <summary>A load that breaks off on a body players know takes nothing from them, whatever step it was.</summary>
    [Fact]
    public void AStepThatThrows_OnAKnownBody_DeletesNothing()
    {
        using var arena = new WorldLoadArena(Villages);
        string body = Moon(arena, "varied");
        Assert.True(arena.Server.VisitBodyForTest(body));
        var pad = arena.Server.ResidentWorldForTest(body)!.LandingPads[0];
        var built = new Vector3i(pad.CenterX + 30, pad.CenterY + 40, pad.CenterZ);
        var stone = TestContent.Shared.GetBlock("stone")!.NumericId;
        arena.Server.World.SetBlock(built, stone, owner: "Ada");
        var expected = arena.Look(body);
        foreach (int failAt in new[] { 5, 17, 29, StepCount() - 1 }) // from the containers to the last step
        {
            Assert.True(arena.Server.VisitBodyForTest(arena.Home));
            Assert.True(arena.Server.UnloadWorldForTest(body));
            arena.Loads.FailWorldLoadAtStepForTest = failAt;
            Assert.Throws<InvalidOperationException>(() => arena.Server.VisitBodyForTest(body));
            arena.Loads.FailWorldLoadAtStepForTest = -1;
            Assert.True(arena.Server.VisitBodyForTest(body));
        }

        Assert.Equal(stone, arena.Server.World.GetBlock(built));
        var seen = arena.Look(body);
        WithoutSharedCounts(expected, seen);
        WorldLoadArena.AssertSame(SaveOf(expected), SaveOf(seen));
    }

    private static int StepCount()
    {
        using var arena = new WorldLoadArena(c => c.Lean());
        string body = Moon(arena, "varied");
        arena.LoadInSteps(body);
        return arena.Loads.Find(body)!.StepCount;
    }

    private static SortedDictionary<string, string> SaveOf(SortedDictionary<string, string> look)
        => new(look.Where(part => !part.Key.StartsWith("world.", StringComparison.Ordinal)).ToDictionary(StringComparer.Ordinal), StringComparer.Ordinal);

    // ------------------------------------------------------------------ visited is who was there

    [Fact]
    public void ABody_IsVisitedOnlyOnArrival()
    {
        using var arena = new WorldLoadArena(c => c.Lean());
        var ada = arena.Server.AddLocalPlayer("Ada");
        Assert.Equal(GenerationStatus.Visited, arena.Server.Galaxy.FindBody(arena.Home)!.Status); // the join counts
        string body = Moon(arena, "varied");
        arena.LoadInSteps(body);
        Assert.NotEqual(GenerationStatus.Visited, arena.Server.Galaxy.FindBody(body)!.Status);

        arena.Server.MarkArrivedOnBodyForTest(ada, body);
        Assert.Equal(GenerationStatus.Visited, arena.Server.Galaxy.FindBody(body)!.Status);
    }

    [Fact]
    public void EveryOtherWayToABody_StillMarksItAsVisited()
    {
        using var arena = new WorldLoadArena(c => c.Lean());
        var ada = arena.Server.AddLocalPlayer("Ada");
        arena.Server.SetInstantTravelForTest(true);
        string body = Moon(arena, "varied", 0, arena.HomeSystem);
        Assert.True(arena.Server.QuickTravelForTest("Ada", body));
        Assert.Equal(body, ada.CurrentLocationId);
        Assert.Equal(GenerationStatus.Visited, arena.Server.Galaxy.FindBody(body)!.Status);
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>Everything is placed; in this seed people live on the first temperate moon, with circuits of their own.</summary>
    private static void Villages(ServerConfig config)
    {
        config.Seed = 5;
        config.World.SettlementTemplateUse = Frequency.Frequent;
    }

    private static LoadedWorld CompareBothWays(WorldLoadArena atOnce, string body, string planetType)
    {
        Assert.True(atOnce.Server.VisitBodyForTest(body));
        var expected = atOnce.Look(body);

        using var inSteps = new WorldLoadArena(Villages);
        var walker = inSteps.Server.AddLocalPlayer("Ada");
        inSteps.Server.Galaxy.FindBody(body)!.PlanetType = planetType;
        int ticks = inSteps.LoadInSteps(body, walker);
        Assert.True(ticks > 20, $"only {ticks} ticks"); // the premise: it was sliced
        WorldLoadArena.AssertSame(expected, inSteps.Look(body));
        return atOnce.Server.ResidentWorldForTest(body)!;
    }

    /// <summary>Loads the body cut wherever it can be; returns the steps that stopped on their way.</summary>
    private static HashSet<string> CompareInPieces(SortedDictionary<string, string> expected, string body, string planetType)
    {
        using var inPieces = new WorldLoadArena(Villages);
        inPieces.CutEverywhere(tickMs: 5);
        inPieces.Server.Galaxy.FindBody(body)!.PlanetType = planetType;
        var cut = new HashSet<string>(StringComparer.Ordinal);
        inPieces.LoadInSteps(body, inPieces.Server.AddLocalPlayer("Ada"), _ =>
        {
            var run = inPieces.Loads.Find(body)!;
            if (run.LastCut.Length > 0)
            {
                cut.Add(run.StepName);
            }

            Assert.Null(inPieces.Server.WorldAt(body));
            Assert.Equal(inPieces.Home, inPieces.Server.World.LocationId);
        });

        Assert.NotEmpty(cut);
        WorldLoadArena.AssertSame(expected, inPieces.Look(body));
        return cut;
    }

    /// <summary>Ticks until the load has stopped in the middle of a step.</summary>
    private static void TickInto(WorldLoadArena arena, WorldLoadRun run, string step)
    {
        arena.CutEverywhere(tickMs: 5);
        while (run.StepName != step || run.LastCut.Length == 0)
        {
            Assert.False(run.Ready || run.Failed, $"'{step}' never stopped on its way");
            arena.Tick();
        }
    }

    /// <summary>What a save counts across all its bodies, so it depends on which were loaded before and not on how: the loot marks
    /// (they carry no body), and the net fragments of the story (each load counts how many bodies there were since the last one).</summary>
    private static void WithoutSharedCounts(params SortedDictionary<string, string>[] looks)
    {
        foreach (var look in looks)
        {
            look.Remove("metadata.GeneratedLoot");
            look.Remove("world.NetFragments");
            look.Remove("world.NextNetFragmentId");
        }
    }

    private static string Moon(WorldLoadArena arena, string planetType, int index = 0, string? systemId = null)
        => arena.Calculated(arena.Body(CelestialKind.Moon, planetType, index, systemId));
}
