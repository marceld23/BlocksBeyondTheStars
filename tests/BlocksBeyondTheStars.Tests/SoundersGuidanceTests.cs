// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Sounders;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// How the Sounders' Song guides its players. #4840: every occupied world has its own beat. #4841: a step marks the nearest place
/// that still counts for it, and looks again after a partial success and on another world. #4842: every singing shrine gives each
/// player their next missing disc, once. #4844: VEGA says why no Echo comes where the player waits.
/// </summary>
public sealed class SoundersGuidanceTests
{
    private const string Pack = SoundersIds.PackId;

    /// <summary>The shrine's echo game, round by round.</summary>
    private static readonly int[] Tune = { 0, 2, 4, 2, 7 };

    /// <summary>A world before the rune shrines, without the basic training and with only the monuments a test adds.</summary>
    private static NpcLifeWorld World(string name)
    {
        var w = new NpcLifeWorld(TestContent.Shared, name, padHalf: 20, configure: c =>
        {
            c.World.TerrainGeneration = WorldDescription.RuneShrineGeneration - 1;
            c.Rules.TutorialPolicy = TutorialPolicy.Off;
        });
        Monuments(w.Server).Clear();
        return w;
    }

    private static List<MonumentInstance> Monuments(SvGameServer server) => (List<MonumentInstance>)server.MonumentInstancesForTest;

    private static void AddMonument(NpcLifeWorld w, int dx, string archetype = "circle", bool gate = false)
    {
        var min = new Vector3i(NpcLifeWorld.Cx + dx, w.Feet, NpcLifeWorld.Cz);
        w.Server.AddMonumentForTest(min, new Vector3i(min.X + 4, min.Y + 3, min.Z + 4), archetype,
            gate ? new Vector3f(min.X + 2.5f, min.Y, min.Z + 2.5f) : null);
    }

    private static float CentreX(int dx) => NpcLifeWorld.Cx + dx + 2f;

    private static void StandAt(NpcLifeWorld w, float dx)
        => w.Player.State.Position = new Vector3f(NpcLifeWorld.Cx + dx, w.Feet, NpcLifeWorld.Cz + 2f);

    private static void Use(NpcLifeWorld w, PlayerSession who, Vector3i cell)
        => w.Server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(new UseBlockIntent { X = cell.X, Y = cell.Y, Z = cell.Z }));

    /// <summary>Eight rune stones around an ancient brick; the player stands inside. Returns the north stone (tone 0).</summary>
    private static Vector3i BuildRing(NpcLifeWorld w, int dx, int dz = 0)
    {
        int cx = NpcLifeWorld.Cx + dx, cz = NpcLifeWorld.Cz + dz, y = w.Feet;
        w.Set(cx, y, cz, "ancient_brick");
        foreach (var (ox, oz) in new[] { (0, 3), (2, 2), (3, 0), (2, -2), (0, -3), (-2, -2), (-3, 0), (-2, 2) })
        {
            w.Set(cx + ox, y, cz + oz, "rune_stone");
        }

        w.Player.State.Position = new Vector3f(cx + 1.5f, y, cz + 0.5f);
        return new Vector3i(cx, y, cz + 3);
    }

    private static void PlayEchoGame(NpcLifeWorld w, PlayerSession who)
    {
        foreach (int count in new[] { 2, 4, 5 })
        {
            w.Server.TickMelodyPuzzlesForTest(2.0);
            foreach (int tone in Tune.Take(count))
            {
                w.Server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(new MelodyNoteIntent { Tone = tone }));
            }
        }
    }

    private static void Wear(SvGameServer server, PlayerSession p, string item)
    {
        var inv = p.State.Inventory;
        if (inv.CountOf(item) == 0)
        {
            inv.Add(item, 1, 1);
        }

        int slot = Enumerable.Range(0, inv.SlotCount).First(i => inv.Slots[i] is { IsEmpty: false } s && s.Item == item);
        server.EquipItemForTest(p.State.PlayerId, slot);
    }

    private static void HearEchoes(SvGameServer server, PlayerSession p)
    {
        server.SoundersAdminForTest(p, "chapter 5");
        server.SoundersAdminForTest(p, "items");
        Wear(server, p, SoundersIds.ObsidianChest);
        Wear(server, p, SoundersIds.DiscHearing);
    }

    private static int Lines(NpcLifeWorld w, string key) => w.Transport.LineKeys(w.Player).Count(k => k == key);

    /// <summary>Chapter 3 with the first disc decoded, the search for two more on the chip.</summary>
    private static void SearchForDiscs(NpcLifeWorld w, PlayerSession p)
    {
        w.Server.SoundersAdminForTest(p, "chapter 3");
        p.State.Milestones.Add(SoundersIds.DiscMilestone(SoundersIds.DiscBeginning));
        p.State.Milestones.Add(StoryPackKeys.StepDone(Pack, "s3.1"));
        p.State.Milestones.Add(StoryPackKeys.StepDone(Pack, "s3.2"));
        p.State.StepProgress.Remove(StoryPackKeys.ProgressKey(Pack, "s3.1"));
        w.Server.TickStoryPacksForTest(p);
        Assert.Equal("s3.4", w.Server.ChipStepForTest(p, Pack));
    }

    // ---------------- #4840: one beat per world ----------------

    [Fact]
    public void TwoWorldsAtOnce_BothHearTheirEcho()
    {
        string root = Path.Combine(Path.GetTempPath(), "bbts_snd_two_" + Guid.NewGuid().ToString("N"));
        var config = new ServerConfig { WorldName = "two", Seed = 77, StartPlanet = "jungle", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.TutorialPolicy = TutorialPolicy.Off;
        using var repo = new SqliteWorldRepository(new SaveGamePaths(root, "two"));
        var server = new SvGameServer(config, TestContent.Shared, new RecordingTransport(), repo);
        server.Start();
        try
        {
            var here = AmongStones(server, "Here", null);
            string home = here.CurrentLocationId;
            string system = server.Galaxy.FindBody(home)!.SystemId;
            string other = server.Galaxy.AllBodies().First(b => b.Id != home && b.SystemId == system
                && b.Kind is CelestialKind.Planet or CelestialKind.Moon && !string.IsNullOrEmpty(b.PlanetType)).Id;
            var there = AmongStones(server, "There", other);
            Assert.True(server.ResidentWorldCount >= 2);

            for (int i = 0; i < 8; i++)
            {
                server.TickForTest(0.5);
            }

            Assert.Equal("elora", server.SoundersEchoIdForTest(here.State.PlayerId));
            Assert.Equal("elora", server.SoundersEchoIdForTest(there.State.PlayerId));
        }
        finally
        {
            server.Stop();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(root, recursive: true); } catch { /* best effort */ }
        }
    }

    /// <summary>A player high in the air beside three rune stones, who can hear the Echoes.</summary>
    private static PlayerSession AmongStones(SvGameServer server, string name, string? travelTo)
    {
        var p = server.AddLocalPlayer(name);
        if (travelTo is not null)
        {
            server.Travel(name, travelTo);
            Assert.Equal(travelTo, p.CurrentLocationId);
        }

        p.State.AboardShip = false;
        p.State.GodMode = true;
        p.State.Position = new Vector3f(0.5f, 200f, 0.5f);
        var stone = TestContent.Shared.GetBlock("rune_stone")!.NumericId;
        for (int i = 0; i < 3; i++)
        {
            server.World.SetBlock(new Vector3i(3, 200, i), stone);
        }

        HearEchoes(server, p);
        return p;
    }

    // ---------------- #4841: places that count ----------------

    [Fact]
    public void TheFirstStones_AreNeverBones_AndTheMarkerMovesOnWithThePlayer()
    {
        using var w = World("snd_places_runes");
        AddMonument(w, -3, "fossil_skull"); // right beside the player
        AddMonument(w, 30);
        AddMonument(w, 80);
        StandAt(w, 0);
        w.Server.SoundersAdminForTest(w.Player, "chapter 1");
        w.Server.TickStoryPacksForTest(w.Player, 7);
        Assert.Equal("s1.2", w.Server.ChipStepForTest(w.Player, Pack));
        Assert.Equal(CentreX(30), Assert.Single(w.Server.StoryMarkersForTest(NpcLifeWorld.Owner)).X);
        Assert.Equal(1, Lines(w, SvGameServer.StepMarkedLine));

        w.Server.RaiseGameEventForTest(w.Player, GameEventKeys.RunePlayed); // 1 of 3, at the same stones
        w.Server.TickStoryPacksForTest(w.Player, 7);
        Assert.Equal(1, Lines(w, SvGameServer.StepMarkedLine)); // still the nearest: nothing new to say

        StandAt(w, 78);
        w.Server.RaiseGameEventForTest(w.Player, GameEventKeys.RunePlayed); // 2 of 3, further on
        w.Server.TickStoryPacksForTest(w.Player, 7);
        Assert.Equal(CentreX(80), Assert.Single(w.Server.StoryMarkersForTest(NpcLifeWorld.Owner)).X);
        Assert.Equal(2, Lines(w, SvGameServer.StepMarkedLine));
    }

    [Fact]
    public void AWorldWithBonesOnly_HasNoMonuments()
    {
        using var w = World("snd_places_bones");
        AddMonument(w, 10, "fossil_serpent");
        Assert.False(w.Server.EvaluateStoryConditionForTest("world:monuments", w.Player));
        Assert.Null(w.Server.PackRevealTargetForTest(w.Player, StoryRevealProviders.NearestMonument));
        AddMonument(w, 60);
        Assert.True(w.Server.EvaluateStoryConditionForTest("world:monuments", w.Player));
        Assert.Equal(CentreX(60), w.Server.PackRevealTargetForTest(w.Player, StoryRevealProviders.NearestMonument)!.Value.X);
    }

    [Fact]
    public void TheSoundChamber_IsSoughtUnderMonumentsThatStillHaveOne_AndVegaSaysWhenThereAreNone()
    {
        using var w = World("snd_places_chamber");
        AddMonument(w, 8);
        AddMonument(w, 90);
        StandAt(w, 5);
        w.Server.SoundersAdminForTest(w.Player, "chapter 4");
        Assert.Equal(CentreX(8), w.Server.SoundersPlaceForTest(w.Player, "s4.4")!.Value.X);

        var rune = new Vector3i(NpcLifeWorld.Cx + 8, w.Feet, NpcLifeWorld.Cz);
        w.Set(rune.X, rune.Y, rune.Z, "rune_stone");
        Assert.NotEqual(ResonanceOutcome.NotARuneStone, w.Server.TryResonate(w.Player, rune)); // opened, or no room under it
        Assert.Equal(CentreX(90), w.Server.SoundersPlaceForTest(w.Player, "s4.4")!.Value.X);

        Monuments(w.Server).RemoveAt(1);
        Assert.Null(w.Server.SoundersPlaceForTest(w.Player, "s4.4"));
        foreach (string step in new[] { "s4.2", "s4.3" })
        {
            w.Player.State.Milestones.Add(StoryPackKeys.StepDone(Pack, step));
            w.Player.State.StepProgress.Remove(StoryPackKeys.ProgressKey(Pack, step));
        }

        w.Server.TickStoryPacksForTest(w.Player, 80); // past the marker's time and two more looks
        Assert.Equal("s4.4", w.Server.ChipStepForTest(w.Player, Pack));
        Assert.Equal(1, Lines(w, SvGameServer.SoundersNoChamberLine));
        Assert.Empty(w.Server.StoryMarkersForTest(NpcLifeWorld.Owner));
    }

    /// <summary>Somebody mined the stones of the nearest gate. The marker goes there while nobody knows, moves on once its chunks
    /// are loaded, and does not come back when they are unloaded again. With three stones it is a gate once more.</summary>
    [Fact]
    public void AGateWithoutItsStones_LosesItsMarkerOnceItsChunksAreLoaded_AndIsNotTrustedAgainFromAfar()
    {
        using var w = World("snd_places_gate_mined");
        AddMonument(w, 120, gate: true);
        AddMonument(w, 300, gate: true);
        StandAt(w, 0);
        w.Server.SoundersAdminForTest(w.Player, "chapter 5");
        string step = w.Server.ChipStepForTest(w.Player, Pack)!;
        Assert.StartsWith("s5.1", step, StringComparison.Ordinal);
        w.Server.TickStoryPacksForTest(w.Player, 7);
        float Marked() => Assert.Single(w.Server.StoryMarkersForTest(NpcLifeWorld.Owner)).X;
        Assert.Equal(CentreX(120) + 0.5f, Marked());

        void Around(Action<Vector3i> look)
        {
            foreach (int dx in new[] { -9, 0, 9 })
            {
                foreach (int dy in new[] { -9, 0, 9 })
                {
                    foreach (int dz in new[] { -9, 0, 9 })
                    {
                        look(new Vector3i((int)CentreX(120) + dx, w.Feet + dy, NpcLifeWorld.Cz + 2 + dz));
                    }
                }
            }
        }

        void WalkAway()
        {
            w.Server.World.UnloadFarChunks(new[] { WorldConstants.WorldToChunk(new Vector3i(NpcLifeWorld.Cx, w.Feet, NpcLifeWorld.Cz)) }, 2);
            Around(c => Assert.False(w.Server.World.IsChunkLoaded(WorldConstants.WorldToChunk(c))));
        }

        Around(c => w.Server.World.GetBlock(c)); // somebody comes near
        w.Server.TickStoryPacksForTest(w.Player, 2);
        Assert.Equal(CentreX(300) + 0.5f, Marked());
        Assert.Equal(2, Lines(w, SvGameServer.StepMarkedLine));

        WalkAway();
        w.Server.TickStoryPacksForTest(w.Player, 40);
        Assert.Equal(CentreX(300) + 0.5f, Marked());
        foreach (string gateStep in new[] { "s5.1", "s5.2", "s9.5", "s10.3" })
        {
            Assert.Equal(CentreX(300) + 0.5f, w.Server.SoundersPlaceForTest(w.Player, gateStep)!.Value.X);
        }

        for (int i = 0; i < 3; i++)
        {
            w.Set((int)CentreX(120), w.Feet, NpcLifeWorld.Cz + 1 + i, "rune_stone");
        }

        Around(c => w.Server.World.GetBlock(c));
        Assert.Equal(CentreX(120) + 0.5f, w.Server.SoundersPlaceForTest(w.Player, step)!.Value.X);
        WalkAway();
        Assert.Equal(CentreX(120) + 0.5f, w.Server.SoundersPlaceForTest(w.Player, step)!.Value.X);
    }

    /// <summary>Elora comes to any three rune stones, so the nearest such group is marked, not only a rune shrine.</summary>
    [Fact]
    public void TheFirstEcho_IsMarkedAtTheNearestThreeStones()
    {
        using var w = World("snd_places_elora");
        AddMonument(w, 90); // no three stones together
        AddMonument(w, 300, gate: true);
        foreach (string step in new[] { "s5.1", "s5.1a" })
        {
            Assert.Equal(CentreX(300) + 0.5f, w.Server.SoundersPlaceForTest(w.Player, step)!.Value.X);
            Assert.Null(w.Server.SoundersPlaceForTest(w.Player, step.Replace("s5", "s2", StringComparison.Ordinal))); // no shrine here
        }
    }

    [Fact]
    public void TheNextEcho_IsMarkedFarFromTheOthers_AndTiniNowhereOnTheirWorld()
    {
        using var w = World("snd_places_echo");
        BuildRing(w, 0);
        AddMonument(w, -2, gate: true);  // the stones just built
        AddMonument(w, 300, gate: true); // far away: known without its chunks
        AddMonument(w, 340); // no three stones together
        w.Server.SoundersAdminForTest(w.Player, "chapter 5");
        var m = w.Player.State.Milestones;
        Assert.InRange(w.Server.SoundersPlaceForTest(w.Player, "s5.2")!.Value.X, NpcLifeWorld.Cx - 5, NpcLifeWorld.Cx + 5);

        m.Add(SoundersIds.EchoMilestone("elora"));
        m.Add($"snd:echo_site:elora:{w.Player.CurrentLocationId}:{NpcLifeWorld.Cx}:{NpcLifeWorld.Cz}");
        Assert.Equal(CentreX(300) + 0.5f, w.Server.SoundersPlaceForTest(w.Player, "s5.2")!.Value.X);

        m.Add(SoundersIds.EchoMilestone("kamo"));
        m.Add(SoundersIds.EchoMilestone("feya"));
        Assert.Null(w.Server.SoundersPlaceForTest(w.Player, "s5.3")); // Tini sings on another world
    }

    [Theory]
    [InlineData("s1.2")]
    [InlineData("s5.1a")]
    public void AnotherWorld_GetsItsOwnMarker_WhileTheStepIsOpen(string step)
    {
        using var w = World("snd_places_travel_" + step);
        w.Server.RecordUniqueSiteSkipForTest(w.Server.UniqueSiteBodyForTest(SvGameServer.ShrineSiteKey)!, "shrine"); // s5.1a stands in
        AddMonument(w, 30, gate: true);
        StandAt(w, 0);
        w.Server.SoundersAdminForTest(w.Player, "chapter " + step[1]);
        w.Server.TickStoryPacksForTest(w.Player, 7);
        Assert.Equal(step, w.Server.ChipStepForTest(w.Player, Pack));
        Assert.Equal(1, Lines(w, SvGameServer.StepMarkedLine));
        string home = w.Player.CurrentLocationId;
        string system = w.Server.Galaxy.FindBody(home)!.SystemId;
        var next = w.Server.Galaxy.AllBodies().First(b => b.Id != home && b.SystemId == system
            && b.Kind is CelestialKind.Planet or CelestialKind.Moon && !string.IsNullOrEmpty(b.PlanetType));
        w.Server.Travel(w.Player.State.PlayerId, next.Id);
        Assert.Equal(next.Id, w.Player.CurrentLocationId);
        Monuments(w.Server).Clear();
        var at = w.Player.State.Position.ToBlock();
        w.Server.AddMonumentForTest(new Vector3i(at.X + 30, at.Y, at.Z), new Vector3i(at.X + 34, at.Y + 3, at.Z + 4), "circle",
            new Vector3f(at.X + 32f, at.Y, at.Z + 2f));

        w.Server.TickStoryPacksForTest(w.Player, 2);
        Assert.Equal(at.X + 32f, Assert.Single(w.Server.StoryMarkersForTest(NpcLifeWorld.Owner)).X);
        Assert.Equal(2, Lines(w, SvGameServer.StepMarkedLine));
    }

    // ---------------- #4842: the shrines' discs ----------------

    [Fact]
    public void EverySingingShrine_GivesEachPlayerTheirNextDisc_Once()
    {
        using var w = World("snd_shrine_disc");
        var p = w.Player;
        SearchForDiscs(w, p);
        var first = BuildRing(w, -10);
        Use(w, p, first);
        Assert.Equal(SoundersIds.PuzzleShrineEcho, w.Server.RunningMelodyPuzzle(p));
        PlayEchoGame(w, p);
        Assert.Equal(1, p.State.Inventory.CountOf(SoundersIds.DiscBuilders));
        Assert.Equal(0, p.State.Inventory.CountOf(SoundersIds.DiscHearing));
        Assert.Equal(1, Lines(w, SvGameServer.SoundersShrineDiscLine));

        Use(w, p, first); // it gave its disc: the stone sings its word again, and VEGA says so once
        Use(w, p, first);
        Assert.Null(w.Server.RunningMelodyPuzzle(p));
        Assert.Equal(1, Lines(w, SvGameServer.SoundersShrineUsedLine));

        var friend = w.Server.AddLocalPlayer("Friend");
        friend.State.AboardShip = false;
        friend.State.Position = p.State.Position;
        SearchForDiscs(w, friend);
        Use(w, friend, first); // what one player got takes nothing from another
        PlayEchoGame(w, friend);
        Assert.Equal(1, friend.State.Inventory.CountOf(SoundersIds.DiscBuilders));

        System.Threading.Thread.Sleep(1200); // the melody bar's note budget runs on the wall clock: 16 at once, 10 a second
        Use(w, p, BuildRing(w, 10));
        Assert.Equal(SoundersIds.PuzzleShrineEcho, w.Server.RunningMelodyPuzzle(p));
        PlayEchoGame(w, p);
        Assert.Equal(1, p.State.Inventory.CountOf(SoundersIds.DiscBuilders));
        Assert.Equal(1, p.State.Inventory.CountOf(SoundersIds.DiscHearing));

        // Both discs of the step are in the backpack: they want decoding, so nothing sends the player on to a third place.
        w.Server.AddRelicCacheForTest(new Vector3i(NpcLifeWorld.Cx + 14, w.Feet, NpcLifeWorld.Cz + 2));
        Assert.Null(w.Server.SoundersPlaceForTest(p, "s3.4"));
        Use(w, p, new Vector3i(NpcLifeWorld.Cx + 10, w.Feet, NpcLifeWorld.Cz + 3));
        Assert.Equal(1, Lines(w, SvGameServer.SoundersShrineUsedLine));
        p.State.Inventory.Remove(SoundersIds.DiscHearing, 1);
        Assert.NotNull(w.Server.SoundersPlaceForTest(p, "s3.4"));
    }

    [Fact]
    public void AShrineWithoutANeededDisc_JustSings()
    {
        using var w = World("snd_shrine_none");
        SearchForDiscs(w, w.Player);
        foreach (string disc in SongDiscs.LootOrder)
        {
            w.Player.State.Milestones.Add(SoundersIds.DiscMilestone(disc));
        }

        Use(w, w.Player, BuildRing(w, 0));
        Assert.Null(w.Server.RunningMelodyPuzzle(w.Player));
        Assert.Equal(0, Lines(w, SvGameServer.SoundersShrineUsedLine));
    }

    [Fact]
    public void ADiscThatIsNotAtHand_ComesAfterTheOneNeverHad_AndAHidingPlaceStillCounts()
    {
        using var w = World("snd_shrine_lost");
        var p = w.Player;
        SearchForDiscs(w, p);
        StandAt(w, 0);
        string cache = w.Server.AddRelicCacheForTest(new Vector3i(NpcLifeWorld.Cx + 1, w.Feet, NpcLifeWorld.Cz + 2));
        Assert.Equal(NpcLifeWorld.Cx + 1.5f, w.Server.SoundersPlaceForTest(p, "s3.4")!.Value.X); // the cache is a place that counts
        w.Server.LootContainer(p.State.PlayerId, cache);
        Assert.Equal(1, p.State.Inventory.CountOf(SoundersIds.DiscBuilders));

        p.State.Inventory.Remove(SoundersIds.DiscBuilders, 1); // into a crate, or lost: a shrine gives only once, so no second one yet
        Use(w, p, BuildRing(w, -10));
        PlayEchoGame(w, p);
        Assert.Equal(0, p.State.Inventory.CountOf(SoundersIds.DiscBuilders));
        Assert.Equal(1, p.State.Inventory.CountOf(SoundersIds.DiscHearing));

        System.Threading.Thread.Sleep(1200); // the note budget again
        Use(w, p, BuildRing(w, 10));
        PlayEchoGame(w, p);
        Assert.Equal(1, p.State.Inventory.CountOf(SoundersIds.DiscBuilders)); // before the hunger disc no step waits for
        Assert.Equal(0, p.State.Inventory.CountOf(SoundersIds.DiscHunger));
    }

    [Fact]
    public void ACacheSomebodyElseEmptied_LosesItsMarkerForEveryone()
    {
        using var w = World("snd_shrine_emptied");
        var p = w.Player;
        SearchForDiscs(w, p);
        StandAt(w, 0);
        string near = w.Server.AddRelicCacheForTest(new Vector3i(NpcLifeWorld.Cx + 2, w.Feet, NpcLifeWorld.Cz + 2));
        w.Server.AddRelicCacheForTest(new Vector3i(NpcLifeWorld.Cx + 8, w.Feet, NpcLifeWorld.Cz + 2));
        w.Server.TickStoryPacksForTest(p, 7);
        Assert.Equal(NpcLifeWorld.Cx + 2.5f, Assert.Single(w.Server.StoryMarkersForTest(NpcLifeWorld.Owner)).X);

        var friend = w.Server.AddLocalPlayer("Friend"); // without the Sounders' story
        friend.State.AboardShip = false;
        friend.State.Position = p.State.Position;
        w.Server.LootContainer(friend.State.PlayerId, near);
        w.Server.TickStoryPacksForTest(p, 2);
        Assert.Equal(NpcLifeWorld.Cx + 8.5f, Assert.Single(w.Server.StoryMarkersForTest(NpcLifeWorld.Owner)).X);
    }

    [Theory]
    [InlineData("s3.4")]
    [InlineData("s2.1a")] // the echo game needs all eight pillars, and so does the Song of Return
    public void AShrineWithoutAPillar_LosesItsMarkerOnceItsStonesAreLoaded_AndGetsItBackWhenMended(string step)
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "snd_shrine_broken_" + step, padHalf: 4, configure: c =>
        {
            c.StartPlanet = "meadowlands";
            c.Seed = 20261108; // RuneShrineServerTests' world: a whole shrine is near
            c.Rules.TutorialPolicy = TutorialPolicy.Off;
        });
        var p = w.Player;
        var altar = w.Server.NearestRuneShrine(new Vector3f(0.5f, 70f, 0.5f))!.Value;
        p.State.Position = new Vector3f(altar.X + 1.5f, altar.Y, altar.Z + 0.5f);
        if (step == "s3.4")
        {
            SearchForDiscs(w, p);
        }
        else
        {
            w.Server.RecordUniqueSiteSkipForTest(w.Server.UniqueSiteBodyForTest(SvGameServer.ShrineSiteKey)!, "shrine");
            w.Server.SoundersAdminForTest(p, "chapter 2");
            Assert.Equal(step, w.Server.ChipStepForTest(p, Pack));
        }

        var rune = w.Block("rune_stone");
        var cells = (from x in Enumerable.Range(-8, 17)
                     from y in Enumerable.Range(-8, 17)
                     from z in Enumerable.Range(-8, 17)
                     select new Vector3i(altar.X + x, altar.Y + y, altar.Z + z)).ToList();
        var stones = cells.Where(c => w.Server.World.GetBlock(c) == rune).ToList(); // loads the shrine's chunks
        w.Server.TickStoryPacksForTest(p, 7);
        Assert.Equal(altar.X + 0.5f, Assert.Single(w.Server.StoryMarkersForTest(NpcLifeWorld.Owner)).X);

        var pillar = stones.Where(c => c.X == stones[0].X && c.Z == stones[0].Z).ToList();
        pillar.ForEach(c => w.Server.World.SetBlock(c, BlocksBeyondTheStars.Shared.Primitives.BlockId.Air));
        w.Server.TickStoryPacksForTest(p, 2);
        Assert.DoesNotContain(w.Server.StoryMarkersForTest(NpcLifeWorld.Owner), m => m.X == altar.X + 0.5f && m.Z == altar.Z + 0.5f);

        foreach (string whole in new[] { "s2.1", "s2.1a", "s6.2", "s6.2a", "s3.4" }.Where(id => step != "s2.1a" || id != "s3.4"))
        {
            var other = w.Server.SoundersPlaceForTest(p, whole);
            Assert.False(other is { } o && o.X == altar.X + 0.5f && o.Z == altar.Z + 0.5f, whole);
        }

        pillar.ForEach(c => w.Server.World.SetBlock(c, rune));
        Assert.Equal(altar.X + 0.5f, w.Server.SoundersPlaceForTest(p, step)!.Value.X);
        Assert.Equal(altar.X + 0.5f, w.Server.SoundersPlaceForTest(p, "s6.2a")!.Value.X);
    }

    // ---------------- #4844: why no Echo comes ----------------

    [Fact]
    public void WaitingWithoutTheHearingDisc_IsExplainedOnce_AndPassingByIsNot()
    {
        using var w = World("snd_why_disc");
        w.Server.SoundersAdminForTest(w.Player, "chapter 5");
        BuildRing(w, 0);
        Seconds(w, 3);
        Assert.Equal(0, Lines(w, SvGameServer.SoundersEchoNoDiscLine));
        Seconds(w, 20);
        Assert.Equal(1, Lines(w, SvGameServer.SoundersEchoNoDiscLine));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WaitingAtOneOrTwoStones_IsExplainedOnce_AndAThirdBringsTheEcho(bool canHear)
    {
        using var w = World("snd_why_few_" + canHear);
        w.Server.SoundersAdminForTest(w.Player, "chapter 5");
        if (canHear)
        {
            HearEchoes(w.Server, w.Player);
        }

        void Stone(int dx) => w.Set(NpcLifeWorld.Cx + dx, w.Feet, NpcLifeWorld.Cz, "rune_stone");
        StandAt(w, -3);
        Seconds(w, 10);
        Assert.Equal(0, Lines(w, SvGameServer.SoundersEchoFewStonesLine)); // no stones, nothing to explain

        Stone(0);
        Stone(1);
        Seconds(w, 3);
        Assert.Equal(0, Lines(w, SvGameServer.SoundersEchoFewStonesLine));
        Seconds(w, 20);
        Assert.Equal(1, Lines(w, SvGameServer.SoundersEchoFewStonesLine));
        Assert.Equal(0, Lines(w, SvGameServer.SoundersEchoNoDiscLine));
        Assert.Null(w.Server.SoundersEchoIdForTest(NpcLifeWorld.Owner));

        Stone(2);
        Seconds(w, 8);
        Assert.Equal(canHear ? "elora" : null, w.Server.SoundersEchoIdForTest(NpcLifeWorld.Owner));
        Assert.Equal(canHear ? 0 : 1, Lines(w, SvGameServer.SoundersEchoNoDiscLine));
        Assert.Equal(1, Lines(w, SvGameServer.SoundersEchoFewStonesLine));
    }

    [Fact]
    public void AtTheEdgeOfALargerGroup_NobodySaysTheStonesAreTooFew()
    {
        using var w = World("snd_why_edge");
        HearEchoes(w.Server, w.Player);
        foreach (int dx in new[] { 0, 1, 8 })
        {
            w.Set(NpcLifeWorld.Cx + dx, w.Feet, NpcLifeWorld.Cz, "rune_stone");
        }

        StandAt(w, -3); // two of the three are in reach
        Seconds(w, 12);
        Assert.Null(w.Server.SoundersEchoIdForTest(NpcLifeWorld.Owner));
        Assert.Equal(0, Lines(w, SvGameServer.SoundersEchoFewStonesLine));
    }

    [Fact]
    public void WaitingAtStonesAlreadyHeard_IsExplained_AndSoIsTiniOnTheWrongWorld()
    {
        using var w = World("snd_why_used");
        BuildRing(w, 0);
        HearEchoes(w.Server, w.Player);
        var m = w.Player.State.Milestones;
        m.Add(SoundersIds.EchoMilestone("elora"));
        m.Add($"snd:echo_site:elora:{w.Player.CurrentLocationId}:{NpcLifeWorld.Cx}:{NpcLifeWorld.Cz}");
        Seconds(w, 20);
        Assert.Null(w.Server.SoundersEchoIdForTest(w.Player.State.PlayerId));
        Assert.Equal(1, Lines(w, SvGameServer.SoundersEchoUsedLine));

        m.Add(SoundersIds.EchoMilestone("kamo"));
        m.Add(SoundersIds.EchoMilestone("feya"));
        Seconds(w, 20);
        Assert.Equal(1, Lines(w, SvGameServer.SoundersEchoTiniLine));
        Assert.Equal(1, Lines(w, SvGameServer.SoundersEchoUsedLine));
    }

    [Fact]
    public void AnEcho_GoesWithThePlayerWhoLeaves_AndComesAgainAfterTheRejoin()
    {
        using var w = World("snd_echo_leave");
        BuildRing(w, 0);
        HearEchoes(w.Server, w.Player);
        Seconds(w, 4);
        Assert.Equal("elora", w.Server.SoundersEchoIdForTest(NpcLifeWorld.Owner));
        var at = w.Player.State.Position;

        w.Server.DisconnectLocalPlayerForTest(NpcLifeWorld.Owner);
        Assert.Null(w.Server.SoundersEchoIdForTest(NpcLifeWorld.Owner));

        var again = w.Server.AddLocalPlayer(NpcLifeWorld.Owner);
        again.State.AboardShip = false;
        for (int i = 0; i < 8; i++)
        {
            again.State.Position = at;
            w.Server.TickForTest(0.5);
        }

        Assert.Equal("elora", w.Server.SoundersEchoIdForTest(NpcLifeWorld.Owner));
    }

    private static void Seconds(NpcLifeWorld w, int seconds)
    {
        var at = w.Player.State.Position;
        for (int i = 0; i < seconds * 2; i++)
        {
            w.Player.State.Position = at;
            w.Server.TickForTest(0.5);
        }
    }
}
