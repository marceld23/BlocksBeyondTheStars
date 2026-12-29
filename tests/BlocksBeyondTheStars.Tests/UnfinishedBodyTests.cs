// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO.Compression;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json.Nodes;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>A first load that is cut off leaves nothing behind, and nothing anybody has built is ever taken for such a leftover
/// (#4789).</summary>
public sealed class UnfinishedBodyTests
{
    private static readonly Vector3i Built = new(33, 140, -21);

    public enum Place
    {
        /// <summary>Somebody was there and built.</summary>
        VisitedAndBuilt,

        /// <summary>A block of a player, and nothing says that anybody was ever there.</summary>
        OnlyBuilt,

        /// <summary>Somebody was there and left a crate: no block of the body was ever changed.</summary>
        OnlyVisited,

        /// <summary>A base, and neither a block nor a visit in the save.</summary>
        OnlyABase,
    }

    // ------------------------------------------------------------------ what belongs to players

    /// <summary>The one rule everything here hangs on: a load that breaks off on a body players know deletes nothing, whichever step
    /// it was, whichever way the world is loaded, and also when the server dies in that moment.</summary>
    [Theory]
    [InlineData(Place.VisitedAndBuilt)]
    [InlineData(Place.OnlyBuilt)]
    [InlineData(Place.OnlyVisited)]
    [InlineData(Place.OnlyABase)]
    public void StepThrows_OnABuiltBody_DeletesNothing(Place place)
    {
        using var arena = new WorldLoadArena(c => c.Lean());
        string body = Settle(arena, place);
        var before = Lines(Copy(arena));
        Assert.Contains(before, line => line.Contains(body, StringComparison.Ordinal));

        int cutOff = 0;
        foreach (int step in new[] { 3, 5, 9, 14, 22, 34 })
        {
            arena.Loads.FailWorldLoadAtStepForTest = step;
            Assert.Throws<InvalidOperationException>(() => arena.Server.VisitBodyForTest(body));
            AssertStillThere(before, arena);

            arena.Loads.FailWorldLoadAtStepForTest = -1;
            Assert.True(arena.Loads.Begin(body));
            while (arena.Loads.Find(body)!.StepIndex < step)
            {
                arena.Tick();
            }

            var died = Copy(arena);
            arena.Loads.FailWorldLoadAtStepForTest = step;
            arena.Tick();
            Assert.True(arena.Loads.Find(body)!.Failed);
            AssertStillThere(before, arena);

            using var next = new WorldLoadArena(c => c.Lean(), died);
            AssertStillThere(before, next);
            cutOff++;
        }

        Assert.Equal(6, cutOff);
    }

    /// <summary>The second look, right before the deleting: even an open record — left by a bug, or by a player who came while the
    /// server was running — takes nothing from a body that belongs to somebody.</summary>
    [Theory]
    [InlineData(Place.VisitedAndBuilt)]
    [InlineData(Place.OnlyBuilt)]
    [InlineData(Place.OnlyVisited)]
    [InlineData(Place.OnlyABase)]
    public void AnOpenRecord_OnABuiltBody_DeletesNothing(Place place)
    {
        using var arena = new WorldLoadArena(c => c.Lean());
        string body = Settle(arena, place);
        var meta = arena.Server.Metadata;
        meta.UnfinishedBodies = new List<UnfinishedBodyRecord> { new() { LocationId = body, LootKeys = { "crate:1" }, TowerGuaranteeSpent = true } };
        meta.GeneratedLoot.Add("crate:1");
        arena.Repo.SaveMetadata(meta);
        var before = Lines(Copy(arena)).Where(line => !line.StartsWith("metadata.UnfinishedBodies", StringComparison.Ordinal)).ToList();

        using var next = new WorldLoadArena(c => c.Lean(), Copy(arena));
        AssertStillThere(before, next);
        Assert.Empty(next.Server.Metadata.UnfinishedBodies!); // and it is not asked again at every start
    }

    [Theory]
    [InlineData(Place.VisitedAndBuilt)]
    [InlineData(Place.OnlyBuilt)]
    [InlineData(Place.OnlyVisited)]
    [InlineData(Place.OnlyABase)]
    public void ABodyOfPlayers_GetsNoRecord(Place place)
    {
        using var arena = new WorldLoadArena(c => c.Lean());
        string body = Settle(arena, place);
        arena.LoadInSteps(body, beforeTick: _ => Assert.Empty(Open(arena)));
    }

    /// <summary>A body that was loaded once and that nobody has been to: its second load finds the buildings standing.</summary>
    [Fact]
    public void FinishedBody_IsNeverForgotten()
    {
        using var arena = new WorldLoadArena(Villages);
        string body = Moon(arena);
        bool open = false;
        arena.LoadInSteps(body, beforeTick: _ => open |= Open(arena).Contains(body));
        Assert.True(open); // the premise: the first load had one
        Assert.Empty(Open(arena));
        var before = Lines(Copy(arena));

        using var next = new WorldLoadArena(Villages, Copy(arena));
        AssertStillThere(before, next);
        Assert.Equal(body, Moon(next));
        next.LoadInSteps(body, beforeTick: _ => Assert.Empty(Open(next)));
        next.Server.UnloadWorldForTest(body);
        next.Loads.FailWorldLoadAtStepForTest = 30;
        Assert.Throws<InvalidOperationException>(() => next.Server.VisitBodyForTest(body));
        AssertStillThere(before, next);
    }

    // ------------------------------------------------------------------ what a cut off load leaves

    /// <summary>The server dies after every single step of a first load. The next start finds the save as if the load had never
    /// begun, and the body then becomes the same world as on a server where nothing happened.</summary>
    [Fact]
    [Trait("Category", "Slow")]
    public void CrashAfterEveryStep_NextStartIsClean() => CrashAfter(saves => saves, step => step % 24 == 23);

    /// <summary>The same with an early, a middle and a late step.</summary>
    [Fact]
    public void CrashEarlyInTheMiddleAndLate_NextStartIsClean()
        => CrashAfter(saves => new[] { saves[2], saves[saves.Count / 2], saves[^1] }, step => false);

    private static void CrashAfter(Func<List<(int Step, MemoryWorldRepository Save)>, IEnumerable<(int Step, MemoryWorldRepository Save)>> which, Func<int, bool> loadsAgain)
    {
        using var arena = new WorldLoadArena(Villages);
        string body = Moon(arena);
        var saves = new List<(int Step, MemoryWorldRepository Save)>();
        var untouched = Copy(arena);
        arena.LoadInSteps(body, beforeTick: _ =>
        {
            if (arena.Loads.Find(body) is { World: not null } run)
            {
                saves.Add((run.StepIndex, Copy(arena)));
            }
        });
        Assert.True(saves.Count > 30, $"only {saves.Count} steps");
        Assert.True(saves[^1].Save.HasAnyBlockEdits(body)); // the premise: there was something to take back

        using var clean = new WorldLoadArena(Villages, untouched);
        var expected = Lines(untouched);
        foreach (var (step, save) in which(saves))
        {
            using var next = new WorldLoadArena(Villages, save);
            Assert.False(save.HasAnyBlockEdits(body), $"blocks left after step {step}");
            Assert.Empty(Open(next));
            AssertSameLines(expected.Select(Named).ToList(), Lines(save).Select(Named).ToList(), body, step);

            // On the home life goes on: lamps, the boxes of the animal pens. What stands there is compared by its place alone.
            string Named(string line) => !line.Contains(next.Home, StringComparison.Ordinal) ? line
                : new[] { ",\"Block\":", ",\"Items\":" }.Aggregate(line, (rest, part) => rest.Split(part)[0]);
            if (loadsAgain(step))
            {
                Assert.Equal(body, Moon(next));
                Assert.True(next.Server.VisitBodyForTest(body));
                Assert.Equal(body, Moon(clean));
                Assert.True(clean.Server.VisitBodyForTest(body));
                AssertSameWorld(clean, next, body);
            }
        }
    }

    [Fact]
    public void StopInTheMiddle_IsForgottenToo()
    {
        using var arena = new WorldLoadArena(Villages);
        arena.Server.AddLocalPlayer("Ada");
        string body = Moon(arena);
        Assert.True(arena.Loads.Begin(body));
        while (arena.Loads.Find(body)!.StepIndex < 30)
        {
            arena.Tick();
        }

        arena.Server.Stop(); // saves everything, the half body with it
        var save = Copy(arena);
        Assert.True(save.HasAnyBlockEdits(body));
        using var next = new WorldLoadArena(Villages, save);
        Assert.False(save.HasAnyBlockEdits(body));
        Assert.DoesNotContain(next.Server.Metadata.Placements, p => p.LocationId == body);
        Assert.Empty(Open(next));
    }

    /// <summary>A step throws and the server runs on: the next visit builds the body from the start, as if it were the first.</summary>
    [Fact]
    public void StepThrows_BodyCanBeLoadedAgain()
    {
        using var clean = new WorldLoadArena(Villages);
        string body = Moon(clean);
        Assert.True(clean.Server.VisitBodyForTest(body));

        using var arena = new WorldLoadArena(Villages);
        arena.Server.AddLocalPlayer("Ada");
        Assert.Equal(body, Moon(arena));
        arena.Loads.FailWorldLoadAtStepForTest = 33;
        Assert.Throws<InvalidOperationException>(() => arena.Server.VisitBodyForTest(body));
        Assert.False(arena.Repo.HasAnyBlockEdits(body));
        Assert.Empty(Open(arena));

        arena.Loads.FailWorldLoadAtStepForTest = -1;
        Assert.True(arena.Server.VisitBodyForTest(body));
        AssertSameWorld(clean, arena, body);
    }

    /// <summary>The save takes nothing more — a full disk, a lost database — so the step throws and the half body cannot be taken back
    /// either. It stays marked, and the next visit clears it away before it builds.</summary>
    [Theory]
    [InlineData(nameof(IWorldRepository.DeleteBody))]
    [InlineData(nameof(IWorldRepository.SaveMetadata))]
    public void WhenTheSaveRefusesToForget_TheBodyStaysMarked_AndTheNextVisitBuildsItAnew(string refused)
    {
        using var clean = new WorldLoadArena(Villages);
        string body = Moon(clean);
        Assert.True(clean.Server.VisitBodyForTest(body));

        IWorldRepository? through = null;
        using var arena = new WorldLoadArena(Villages, through: inner => through = RefusingSave.Around(inner));
        var save = (RefusingSave)(object)through!;
        arena.Server.AddLocalPlayer("Ada");
        Assert.Equal(body, Moon(arena));
        arena.Loads.FailWorldLoadAtStepForTest = 33;
        save.RefusesFrom = refused;
        var error = Assert.Throws<InvalidOperationException>(() => arena.Server.VisitBodyForTest(body));
        Assert.DoesNotContain(RefusingSave.Said, error.ToString(), StringComparison.Ordinal);
        Assert.Contains(arena.Log.Errors, line => line.Contains(error.Message, StringComparison.Ordinal)); // the first error is not lost behind the second
        Assert.Contains(arena.Log.Errors, line => line.Contains(RefusingSave.Said, StringComparison.Ordinal));
        Assert.Equal(new[] { body }, Open(arena));

        save.RefusesFrom = null;
        arena.Loads.FailWorldLoadAtStepForTest = -1;
        Assert.True(arena.Server.VisitBodyForTest(body));
        Assert.Empty(Open(arena));
        AssertSameWorld(clean, arena, body);
    }

    /// <summary>The unique sites come last in a load, long after the first blocks of the body are in the save: until then they are still
    /// to come, and no step of a story may be skipped for want of them.</summary>
    [Theory]
    [InlineData("alien_shrine", "world:shrine_reachable")]
    [InlineData("observatory", "world:observatory_reachable")]
    public void WhileTheFirstLoadRuns_ItsUniqueSiteIsStillToCome(string site, string condition)
    {
        using var arena = new WorldLoadArena(Villages);
        var ada = arena.Server.AddLocalPlayer("Ada");
        string body = Assert.IsType<string>(arena.Server.UniqueSiteBodyForTest(site));
        ada.State.LandedBodies.Add(body); // somebody the way there is open to
        Assert.True(arena.Server.EvaluateStoryConditionForTest(condition, ada));
        int between = 0;
        arena.LoadInSteps(arena.Calculated(body), beforeTick: _ =>
        {
            bool pinned = arena.Server.Metadata.Placements.Any(p => p.LocationId == body && p.Kind == "unique:" + site);
            between += arena.Repo.HasAnyBlockEdits(body) && !pinned ? 1 : 0;
            Assert.True(pinned || arena.Server.EvaluateStoryConditionForTest(condition, ada));
        });
        Assert.True(between > 0, "the premise: there were blocks before the site");
    }

    /// <summary>The loot marks carry no body, so the load notes its own; the promise of a guide tower is given back with them.</summary>
    [Fact]
    public void LootOfOtherBodies_Stays()
    {
        using var arena = new WorldLoadArena(Villages);
        string body = arena.Calculated(Moon(arena));
        var meta = arena.Server.Metadata;
        meta.SpsTowerGuaranteeSpent = false;
        meta.GeneratedLoot.Add("somewhere:else");
        var before = meta.GeneratedLoot.ToList();
        arena.Loads.FailWorldLoadAtStepForTest = 40;
        List<string> noted = new();
        Assert.True(arena.Loads.Begin(body));
        for (int i = 0; i < 400 && !arena.Loads.Find(body)!.Failed; i++)
        {
            noted = meta.UnfinishedBodies?.SingleOrDefault()?.LootKeys.ToList() ?? noted;
            arena.Tick();
        }

        Assert.True(arena.Loads.Find(body)!.Failed);
        Assert.NotEmpty(noted); // the premise: the load has filled something
        Assert.Equal(before, meta.GeneratedLoot);
        Assert.False(meta.SpsTowerGuaranteeSpent);
    }

    [Fact]
    public void ThePromiseOfATower_ComesBackWithTheBody()
    {
        using var arena = new WorldLoadArena(c => c.Lean());
        const string body = "nobody-was-here";
        var meta = arena.Server.Metadata;
        meta.SpsTowerGuaranteeSpent = true;
        meta.SpsTowers.Add(new SpsTowerRecord { LocationId = body });
        meta.UnfinishedBodies = new List<UnfinishedBodyRecord> { new() { LocationId = body, TowerGuaranteeSpent = true } };
        arena.Repo.SaveMetadata(meta);
        using var next = new WorldLoadArena(c => c.Lean(), Copy(arena));
        Assert.False(next.Server.Metadata.SpsTowerGuaranteeSpent);
        Assert.DoesNotContain(next.Server.Metadata.SpsTowers, t => t.LocationId == body);
    }

    /// <summary>A first load that has just put up the save's promised tower is cut off, by the end of the server or by an error: the
    /// promise stands again, so the players still get their tower.</summary>
    [Fact]
    public void AStampedTower_OfACutOffLoad_GivesThePromiseBack()
    {
        using var arena = new WorldLoadArena(OneTower);
        string body = arena.Calculated(Moon(arena));
        var meta = arena.Server.Metadata;
        meta.SpsTowerGuaranteeSpent = false; // the home may have taken it
        Assert.True(arena.Loads.Begin(body));
        var run = arena.Loads.Find(body)!;
        while (!meta.SpsTowers.Any(t => t.LocationId == body))
        {
            Assert.False(run.Ready || run.Failed, "no tower was put up");
            arena.Tick();
        }

        Assert.True(meta.SpsTowerGuaranteeSpent);
        using var next = new WorldLoadArena(OneTower, Copy(arena));
        Assert.False(next.Server.Metadata.SpsTowerGuaranteeSpent);
        Assert.DoesNotContain(next.Server.Metadata.SpsTowers, t => t.LocationId == body);

        arena.Loads.FailWorldLoadAtStepForTest = run.StepIndex;
        arena.Tick();
        Assert.True(run.Failed);
        Assert.False(meta.SpsTowerGuaranteeSpent);
    }

    // ------------------------------------------------------------------ the first boot, and older saves

    /// <summary>The start body counts as visited from the first boot on, and still a crash in that boot leaves nothing: nobody has
    /// joined yet.</summary>
    [Fact]
    public void FirstBoot_IsProtected()
    {
        using var clean = new WorldLoadArena(Villages);
        var repo = NewSave();
        var config = new ServerConfig { WorldName = "worldload", Seed = 6, AutoSaveIntervalMinutes = 9999, ViewDistanceChunks = 1 };
        Villages(config);
        var died = new SaveAtEveryLine(repo);
        using var transport = new RecordingTransport();
        var server = new SvGameServer(config, TestContent.Shared, transport, repo, died);
        server.WorldLoadsForTest.FailWorldLoadAtStepForTest = 36;
        Assert.Throws<InvalidOperationException>(server.Start);
        Assert.False(repo.HasAnyBlockEdits(clean.Home)); // the error itself

        var save = Assert.IsType<MemoryWorldRepository>(died.Last); // and a server that dies there
        Assert.True(save.HasAnyBlockEdits(clean.Home));
        using var next = new WorldLoadArena(Villages, save);
        Assert.Equal(clean.Home, next.Home);
        Assert.Empty(Open(next));
        AssertSameWorld(clean, next, clean.Home);
    }

    [Fact]
    public void OlderSaveWithoutTheField_Loads()
    {
        using var arena = new WorldLoadArena(c => c.Lean());
        var meta = arena.Server.Metadata;
        meta.UnfinishedBodies = null;
        arena.Repo.SaveMetadata(meta);
        using var next = new WorldLoadArena(c => c.Lean(), Copy(arena));
        Assert.Empty(Open(next));
        next.LoadInSteps(next.Body(CelestialKind.Moon, "varied"));
        Assert.Empty(Open(next));
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>Everything is placed; in this seed people live on the first temperate moon.</summary>
    private static void Villages(ServerConfig config)
    {
        config.Seed = 5;
        config.World.SettlementTemplateUse = Frequency.Frequent;
    }

    /// <summary>The same villages and nothing else but a guide tower, and that one only by the promise: no body would roll one.</summary>
    private static void OneTower(ServerConfig config)
    {
        Villages(config);
        config.Lean(nameof(ServerConfig.PlaceSettlements), nameof(ServerConfig.PlaceSpsTowers));
        config.SpsTowerChance = 1e-9;
    }

    private static string Moon(WorldLoadArena arena) => arena.Body(CelestialKind.Moon, "varied");

    private static IEnumerable<string> Open(WorldLoadArena arena)
        => arena.Server.Metadata.UnfinishedBodies?.Select(r => r.LocationId) ?? Enumerable.Empty<string>();

    /// <summary>A moon that belongs to Ada in one way; its world is not loaded.</summary>
    private static string Settle(WorldLoadArena arena, Place place)
    {
        var ada = arena.Server.AddLocalPlayer("Ada");
        string body = Moon(arena);
        if (place is Place.VisitedAndBuilt)
        {
            Assert.True(arena.Server.VisitBodyForTest(body));
            arena.Server.World.SetBlock(Built, TestContent.Shared.GetBlock("stone")!.NumericId, owner: "Ada");
            Assert.True(arena.Server.VisitBodyForTest(arena.Home));
            Assert.True(arena.Server.UnloadWorldForTest(body));
        }
        else if (place is Place.OnlyBuilt)
        {
            arena.Repo.SetBlock(body, Built, TestContent.Shared.GetBlock("stone")!.NumericId.Value, owner: "Ada");
        }
        else if (place is Place.OnlyVisited)
        {
            arena.Server.MarkArrivedOnBodyForTest(ada, body);
            Assert.False(arena.Repo.HasAnyBlockEdits(body)); // the premise: the blocks do not say that it is a known body
        }
        else
        {
            arena.Repo.SaveBase(new StoredBase { Planet = body, X = Built.X, Y = Built.Y, Z = Built.Z, Name = "Home", OwnerId = "Ada" });
        }

        arena.Repo.SaveContainer(new StoredContainer { Id = "adas-crate", Planet = body, Kind = "crate", Position = Built, Owner = "Ada" });
        arena.Repo.SaveBeacon(new StoredBeacon { Planet = body, X = 1, Y = 90, Z = 1, Label = "Ada", OwnerId = "Ada" });
        arena.Server.SaveAllForTest();
        return body;
    }

    private static MemoryWorldRepository NewSave() => new(new SaveGamePaths(Path.GetTempPath(), "bbts_unfinished_" + Guid.NewGuid().ToString("N")));

    /// <summary>The save as it is in this moment — what is left when the server dies now.</summary>
    private static MemoryWorldRepository Copy(WorldLoadArena arena) => Copy((MemoryWorldRepository)arena.Repo);

    private static MemoryWorldRepository Copy(MemoryWorldRepository save)
    {
        var copy = NewSave();
        copy.ImportSnapshotBlob(save.ExportSnapshotBlob());
        return copy;
    }

    /// <summary>Every row of a save and every entry of its metadata, one line each.</summary>
    private static List<string> Lines(MemoryWorldRepository save)
    {
        using var packed = new GZipStream(new MemoryStream(save.ExportSnapshotBlob()), CompressionMode.Decompress);
        var lines = new List<string>();
        foreach (var (table, rows) in JsonNode.Parse(packed)!.AsObject())
        {
            Add(lines, "save." + table, rows);
        }

        foreach (var (name, value) in System.Text.Json.JsonSerializer.SerializeToNode(save.LoadMetadata())!.AsObject())
        {
            Add(lines, "metadata." + name, value);
        }

        lines.RemoveAll(line => line.StartsWith("save.Metadata", StringComparison.Ordinal)); // in the list entry by entry
        return lines;
    }

    private static void Add(List<string> lines, string name, JsonNode? value)
    {
        switch (value)
        {
            case JsonArray list:
                lines.AddRange(list.Select(entry => name + " " + WithoutPenProducts(entry?.ToJsonString())));
                break;
            case JsonObject map:
                lines.AddRange(map.Select(entry => name + " " + entry.Key + "=" + entry.Value?.ToJsonString()));
                break;
            default:
                lines.Add(name + " " + value?.ToJsonString());
                break;
        }
    }

    /// <summary>The animals of a village go on laying while its world is in memory, so how full a pen's crate is depends on how
    /// many ticks the load took. The crate itself has to be there.</summary>
    private static string? WithoutPenProducts(string? row)
    {
        int items = row?.IndexOf("\"Items\":", StringComparison.Ordinal) ?? -1;
        int filter = row?.IndexOf("\"Filter\":", StringComparison.Ordinal) ?? -1;
        return row is not null && row.Contains("\"Id\":\"penbox_", StringComparison.Ordinal) && items >= 0 && filter > items
            ? row.Remove(items, filter - items)
            : row;
    }

    /// <summary>Whatever the save held about bodies, blocks and things is still in it.</summary>
    private static void AssertStillThere(IEnumerable<string> before, WorldLoadArena arena)
    {
        var now = Lines((MemoryWorldRepository)arena.Repo).ToHashSet(StringComparer.Ordinal);
        var gone = before.Where(line => !now.Contains(line) && !Moves(line)).ToList();
        Assert.True(gone.Count == 0, $"{gone.Count} lines are gone, such as:\n{string.Join('\n', gone.Take(5))}");
    }

    private static void AssertSameLines(List<string> expected, List<string> actual, string body, int step)
    {
        var known = expected.ToHashSet(StringComparer.Ordinal);
        var now = actual.ToHashSet(StringComparer.Ordinal);
        var different = known.Except(now).Select(line => "- " + line).Concat(now.Except(known).Select(line => "+ " + line))
            .Where(line => !Moves(line[2..]) || line.Contains("metadata.CrystalLastTicked " + body, StringComparison.Ordinal)).ToList();
        Assert.True(different.Count == 0, $"after step {step} on '{body}': {different.Count} lines differ, such as:\n{string.Join('\n', different.Take(8))}");
    }

    /// <summary>The two worlds are the same to the last block and the last inhabitant. Only the finds of the story may differ: they
    /// become likelier with every world that comes into memory without one, so also with a load that was cut off.</summary>
    private static void AssertSameWorld(WorldLoadArena expected, WorldLoadArena actual, string body)
    {
        var (want, got) = (expected.Look(body), actual.Look(body));
        foreach (string section in new[] { nameof(LoadedWorld.NetFragments), nameof(LoadedWorld.NextNetFragmentId) })
        {
            Assert.True(want.Remove("world." + section) && got.Remove("world." + section));
        }

        WorldLoadArena.AssertSame(want, got);
    }

    /// <summary>What moves with or without the load of a body: the clock, the lamps of a town that go on and off with the hour, and the
    /// story, which counts every world that comes into memory.</summary>
    private static bool Moves(string line)
        => new[]
            {
                "save.Players", "save.Ships", "save.StoryStates", "metadata.SystemTimeDays", "metadata.WorldTime", "metadata.LastPlayed",
                "metadata.CrystalLastTicked", "metadata.BodyLandingPads",
            }.Any(name => line.StartsWith(name, StringComparison.Ordinal))
            || (line.StartsWith("save.BlockEdits", StringComparison.Ordinal) && Lamps.Any(lamp => line.Contains(lamp, StringComparison.Ordinal)));

    private static readonly List<string> Lamps = TestContent.Shared.Blocks.Values
        .Where(b => b.Key.StartsWith("light_", StringComparison.Ordinal)).Select(b => $"\"Block\":{b.NumericId.Value},").ToList();

    /// <summary>A save that from one of its calls on takes no more writes of the clean-up.</summary>
    private class RefusingSave : DispatchProxy
    {
        public const string Said = "the disk is full";

        private IWorldRepository _inner = null!;
        private bool _refusing;

        /// <summary>The name of the call that throws, once the clean-up has begun; null when all is well again.</summary>
        public string? RefusesFrom { get; set; }

        public static IWorldRepository Around(IWorldRepository inner)
        {
            var proxy = Create<IWorldRepository, RefusingSave>();
            ((RefusingSave)(object)proxy)._inner = inner;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            _refusing = RefusesFrom is not null && (_refusing || targetMethod!.Name == nameof(IWorldRepository.DeleteBody));
            if (_refusing && targetMethod!.Name == RefusesFrom)
            {
                throw new IOException(Said);
            }

            try
            {
                return targetMethod!.Invoke(_inner, args);
            }
            catch (TargetInvocationException e) when (e.InnerException is not null)
            {
                ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                throw;
            }
        }
    }

    /// <summary>Keeps the save of the last line that was logged while a load was open.</summary>
    private sealed class SaveAtEveryLine : IGameLogger
    {
        private readonly MemoryWorldRepository _save;

        public SaveAtEveryLine(MemoryWorldRepository save) => _save = save;

        public MemoryWorldRepository? Last { get; private set; }

        public void Info(string message) => Keep();

        public void Warn(string message) => Keep();

        public void Error(string message) => Keep();

        private void Keep()
        {
            if (_save.LoadMetadata()?.UnfinishedBodies is { Count: > 0 })
            {
                Last = Copy(_save);
            }
        }
    }
}
