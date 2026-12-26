// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using ServerNpc = BlocksBeyondTheStars.GameServer.GameServer.ServerNpc;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The sick days (docs/developer/NPC_ROUTINES.md): about one in twelve plain residents and children of a place has a harmless
/// cold for a day — each drawn alone, never the whole place — and spends it at home on a chair in its own room or in bed; it
/// answers with friendly lines, asks for nothing new, joins nothing outside, and is well the next morning. A real city's
/// homes are in <see cref="TownLifePeopleTests"/>.
/// </summary>
public sealed class SickDayTests
{
    private static readonly Lazy<GameContent> Content = new(() => TestContent.Shared);

    private const string Village = "Coldham";
    private const double Day = 0.45;
    private const double Evening = 0.70;
    private const double Night = 0.90;

    private const int HutX = NpcLifeWorld.Cx + 10, HutZ = NpcLifeWorld.Cz + 10;

    private static NpcLifeWorld World(string name, Action<Shared.Configuration.ServerConfig>? configure = null)
    {
        var w = new NpcLifeWorld(Content.Value, name, configure: configure);
        w.Server.RegisterTestSettlementForTest(Village,
            new Vector3i(NpcLifeWorld.Cx - 20, w.PadY, NpcLifeWorld.Cz - 20), new Vector3i(NpcLifeWorld.Cx + 20, w.PadY + 10, NpcLifeWorld.Cz + 20));
        w.Server.SetWeatherForTest("clear");
        w.Server.SetLocalDayFractionForTest(Day, NpcLifeWorld.Cx);
        return w;
    }

    /// <summary>A closed hut of seven by seven cells with a bed in its corner and somebody living there.</summary>
    private static (int Id, Vector3i Bed) Patient(NpcLifeWorld w, bool child = false)
    {
        w.Hut(HutX, HutZ, 4, doorway: false);
        var bed = w.Bed(HutX - 3, HutZ - 3);
        int id = w.Server.SpawnVillagerForTest(Village, new Vector3f(HutX + 0.5f, w.Feet, HutZ + 0.5f));
        w.Server.GiveBedForTest(id, bed);
        if (child)
        {
            w.Server.MakeChildForTest(id);
        }

        return (id, bed);
    }

    private static (int Pose, string Activity) Shown(NpcLifeWorld w, int id) => (w.Server.NpcRoutineForTest(id).Pose, w.Server.NpcRoutineForTest(id).Activity);

    private static readonly (int, string) IllInBed = (2, "npc.activity.sick"), IllOnAChair = (1, "npc.activity.sick");

    private static bool SitsOn(NpcLifeWorld w, int id, Vector3i chair)
        => w.Server.NpcRoutineForTest(id) is { Pose: 1 } r && Math.Abs(r.Pos.X - chair.X - 0.5f) < 0.01f && Math.Abs(r.Pos.Z - chair.Z - 0.5f) < 0.01f;

    private static string En(string key) => TestLocales.Load("en")[key];

    private static List<string> Said(NpcLifeWorld w, int id)
        => w.Transport.Sent.Where(s => s.Conn == w.Player.ConnectionId).Select(s => s.Msg).OfType<NpcGreeting>().Where(g => g.NpcId == id).Select(g => g.Text).ToList();

    private static void StandBeside(NpcLifeWorld w, int id)
    {
        var at = w.Server.NpcRoutineForTest(id).Pos;
        w.Player.State.Position = new Vector3f(at.X + 1f, w.Feet, at.Z + 0.5f);
    }

    // ---- the day --------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SomebodyIll_StaysInBedUntilBedtime_SleepsAsAlways_AndIsWellTheNextMorning(bool child)
    {
        using var w = World("sick_bed_" + child);
        var (id, _) = Patient(w, child);
        w.Server.SetSickShareForTest(1, chairShare: 0);
        w.TickAt(Day, 30, until: () => Shown(w, id) == IllInBed);
        Assert.Equal(IllInBed, Shown(w, id));

        bool left = false;
        w.TickAt(Day, 30, every: () => left |= Shown(w, id) != IllInBed);
        w.TickAt(Evening, 30, every: () => left |= Shown(w, id) != IllInBed);
        Assert.False(left, "got up during the sick day");

        w.TickAt(Night, 10);
        Assert.Equal((2, "npc.activity.sleeping"), Shown(w, id));

        w.Server.SetSickShareForTest(0); // the next day's draw
        w.TickAt(Day, 10);
        Assert.Equal(0, Shown(w, id).Pose);
        Assert.NotEqual("npc.activity.sick", Shown(w, id).Activity);
    }

    [Fact]
    public void WithAChairInTheRoom_ItSitsThere_AndTheChairOfAnotherRoomOrAnotherPersonIsNone()
    {
        using var w = World("sick_chair");
        var (id, bed) = Patient(w);
        w.Server.SetSickShareForTest(1, chairShare: 1);
        w.Chair(bed.X - 3, bed.Z); // nearest, but behind the wall
        w.TickAt(Day, 30, until: () => Shown(w, id) == IllInBed);
        Assert.Equal(IllInBed, Shown(w, id)); // no chair in the room

        // A second person's evening chair in the same room is not free; the next one is — also when it is the own evening chair.
        w.Server.SetSickShareForTest(0);
        var taken = w.Chair(HutX, HutZ - 3);
        var free = w.Chair(HutX + 2, HutZ - 2);
        int other = w.Server.SpawnVillagerForTest(Village, new Vector3f(NpcLifeWorld.Cx - 8.5f, w.Feet, NpcLifeWorld.Cz + 0.5f));
        w.Server.GiveBenchSeatForTest(other, taken);
        w.Server.GiveBenchSeatForTest(id, free);
        w.TickAt(Day, 10);
        w.Server.SetSickShareForTest(1, chairShare: 1);
        w.TickAt(Day, 30, until: () => Shown(w, id) == IllOnAChair);
        Assert.Equal(IllOnAChair, Shown(w, id));
        Assert.True(SitsOn(w, id, free));
        Assert.Equal(free, w.Server.SickForTest(id).Chair);

        w.TickAt(Evening, 20);
        Assert.True(SitsOn(w, id, free)); // the evening is spent there too
        Assert.Equal("npc.activity.sick", Shown(w, id).Activity);
        w.TickAt(Night, 30, until: () => Shown(w, id).Pose == 2);
        Assert.Equal((2, "npc.activity.sleeping"), Shown(w, id));
        Assert.Null(w.Server.SickForTest(id).Chair);
    }

    [Fact]
    public void TwoIllPeopleInOneRoom_DoNotShareAChair()
    {
        using var w = World("sick_two");
        var (a, _) = Patient(w);
        int b = w.Server.SpawnVillagerForTest(Village, new Vector3f(HutX - 0.5f, w.Feet, HutZ + 1.5f));
        w.Server.GiveBedForTest(b, w.Bed(HutX - 3, HutZ + 1));
        w.Chair(HutX, HutZ - 2);
        w.Server.SetSickShareForTest(1, chairShare: 1);
        w.TickAt(Day, 40, until: () => Shown(w, a).Pose != 0 && Shown(w, b).Pose != 0);
        Assert.Equal(new[] { IllOnAChair, IllInBed }, new[] { Shown(w, a), Shown(w, b) }.OrderBy(s => s.Pose));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AChairThatGoesAway_MeansBedForTheRestOfTheDay_WithoutStartingOverAndOver(bool whileItSits)
    {
        using var w = World("sick_broken_" + whileItSits);
        var (id, _) = Patient(w);
        var chair = w.Chair(HutX + 3, HutZ + 3);
        w.Server.SetSickShareForTest(1, chairShare: 1);
        w.TickAt(Day, 30, until: () => whileItSits ? Shown(w, id).Pose == 1 : w.Server.SickForTest(id).Chair is not null);
        Assert.Equal(whileItSits ? 1 : 0, Shown(w, id).Pose);
        Assert.Equal(chair, w.Server.SickForTest(id).Chair);

        w.Server.RemoveBlockForTest(chair.X, chair.Y, chair.Z);
        w.TickAt(Day, 30, until: () => Shown(w, id).Pose == 2);
        Assert.Equal(IllInBed, Shown(w, id));
        Assert.Null(w.Server.SickForTest(id).Chair);

        // Settled: only the regular lists (five a second) go out, and a new chair does not call it out of bed.
        w.Chair(chair.X, chair.Z);
        w.TickAt(Day, 3);
        int before = w.Transport.Sent.Count(s => s.Msg is NpcList), searches = w.Server.NpcPathSearchesForTest;
        bool left = false;
        w.TickAt(Day, 6, dt: 0.05, every: () => left |= Shown(w, id) != IllInBed);
        Assert.False(left);
        Assert.InRange(w.Transport.Sent.Count(s => s.Msg is NpcList) - before, 1, 45); // 120 ticks
        Assert.Equal(searches, w.Server.NpcPathSearchesForTest);
    }

    [Fact]
    public void WhoeverWalksIntoThePlaceByDay_StillFindsItOnItsChair()
    {
        using var w = World("sick_arrive");
        var (id, _) = Patient(w);
        var chair = w.Chair(HutX + 3, HutZ + 3);
        GoAway(w, chair);
        w.Server.SetSickShareForTest(1, chairShare: 1);

        bool waited = false;
        WalkIn(w, () => waited |= Shown(w, id) == (0, "npc.activity.sick") && w.Server.SickForTest(id).Chair is null);
        Assert.True(waited, "its sick day began before the room was loaded");
        w.TickAt(Day, 30, until: () => Shown(w, id).Pose != 0);
        Assert.Equal(IllOnAChair, Shown(w, id));
        Assert.True(SitsOn(w, id, chair));
    }

    [Fact]
    public void WhoeverComesBackTheSameDay_FindsItWhereItSat()
    {
        using var w = World("sick_return");
        var (id, _) = Patient(w);
        var chair = w.Chair(HutX + 3, HutZ + 3);
        w.Server.SetSickShareForTest(1, chairShare: 1);
        w.TickAt(Day, 30, until: () => SitsOn(w, id, chair));
        Assert.True(SitsOn(w, id, chair));

        GoAway(w, chair);
        bool left = false;
        WalkIn(w, () => left |= !SitsOn(w, id, chair));
        w.TickAt(Day, 10, every: () => left |= !SitsOn(w, id, chair));
        Assert.False(left, "got up although nobody took the chair away");
    }

    private static bool Loaded(NpcLifeWorld w, Vector3i cell) => w.Server.World.IsChunkLoaded(WorldConstants.WorldToChunk(cell));

    /// <summary>Puts the player far away until the hut's chunks are dropped.</summary>
    private static void GoAway(NpcLifeWorld w, Vector3i cell)
    {
        w.Player.State.Position = new Vector3f(NpcLifeWorld.Cx + 400.5f, w.Feet, NpcLifeWorld.Cz + 0.5f);
        w.TickAt(Day, 60, until: () => !Loaded(w, cell));
        Assert.False(Loaded(w, cell));
    }

    /// <summary>The player walks back to the pad, six blocks a second.</summary>
    private static void WalkIn(NpcLifeWorld w, Action every)
    {
        for (float d = 160; d > 0; d -= 1.5f)
        {
            w.Player.State.Position = new Vector3f(NpcLifeWorld.Cx + d, w.Feet, NpcLifeWorld.Cz + 0.5f);
            w.TickAt(Day, 0.25, every: every);
        }
    }

    [Fact]
    public void WithoutItsBed_ItIsWell()
    {
        using var w = World("sick_nobed");
        var (id, bed) = Patient(w);
        w.Server.SetSickShareForTest(1, chairShare: 0);
        w.TickAt(Day, 30, until: () => Shown(w, id) == IllInBed);
        Assert.Equal(IllInBed, Shown(w, id));
        w.Server.RemoveBlockForTest(bed.X, bed.Y, bed.Z);
        w.TickAt(Day, 6);
        Assert.False(w.Server.SickForTest(id).IllToday);
        Assert.Equal(0, Shown(w, id).Pose);
        Assert.NotEqual("npc.activity.sick", Shown(w, id).Activity);
    }

    [Fact]
    public void APlayerOnTheChair_IsLeftThere_AndItSitsDownAfterwards()
    {
        using var w = World("sick_taken");
        var (id, _) = Patient(w);
        var chair = w.Chair(HutX + 2, HutZ + 2);
        w.Player.State.Position = new Vector3f(chair.X + 0.5f, w.Feet, chair.Z + 0.5f);
        w.Server.SetSeatedForTest(w.Player.State.PlayerId, true, chair);
        Assert.True(w.Player.State.Seated);
        w.Server.SetSickShareForTest(1, chairShare: 1);
        w.TickAt(Day, 20);
        Assert.Equal((0, "npc.activity.sick"), Shown(w, id));
        w.Server.SetSeatedForTest(w.Player.State.PlayerId, false);
        w.TickAt(Day, 10, until: () => Shown(w, id).Pose == 1);
        Assert.True(SitsOn(w, id, chair));
    }

    [Fact]
    public void AnIllChild_IsMissingAtSchool_TheOthersGo()
    {
        using var w = World("sick_school");
        for (int i = 0; i < 2; i++)
        {
            var chair = w.Chair(NpcLifeWorld.Cx - 12 + (i * 2), NpcLifeWorld.Cz + 8);
            w.Server.AddSettlementMarkerForTest(Village, SettlementPlanBaker.PupilMarker, new Vector3f(chair.X + 0.5f, w.Feet, chair.Z + 1.5f));
        }

        var (ill, _) = Patient(w, child: true);
        int friend = w.Server.SpawnVillagerForTest(Village, new Vector3f(NpcLifeWorld.Cx - 6.5f, w.Feet, NpcLifeWorld.Cz + 2.5f)); // no bed of its own here: never ill
        w.Server.MakeChildForTest(friend);
        w.Server.SetSickShareForTest(1, chairShare: 0);
        bool went = false;
        w.TickAt(Day, 60, every: () => went |= w.Server.SchoolChildForTest(ill).HasPlace);
        Assert.False(went, "the ill child went to school");
        Assert.True(w.Server.SchoolChildForTest(friend).InClass);
        Assert.Equal(IllInBed, Shown(w, ill));
    }

    // ---- who, and how many ----------------------------------------------------------------------------------------------

    [Fact]
    public void OnlyChildrenAndPeopleWithoutAPost_WithABedOfTheirOwn_CanBeIll()
    {
        static ServerNpc Villager(Action<ServerNpc>? change = null)
        {
            var npc = new ServerNpc { Id = 5, Role = "settler", Settlement = Village, Bed = new Vector3i(1, 2, 3) };
            change?.Invoke(npc);
            return npc;
        }

        Assert.True(SickDaySystem.MayFallIll(Villager()));
        Assert.True(SickDaySystem.MayFallIll(Villager(n => (n.IsChild, n.Role) = (true, "child"))));

        Assert.False(SickDaySystem.MayFallIll(Villager(n => n.Bed = null)));
        Assert.False(SickDaySystem.MayFallIll(Villager(n => n.IsRobot = true))); // an android catches no cold
        Assert.False(SickDaySystem.MayFallIll(Villager(n => n.BaseId = 1))); // a base resident
        Assert.False(SickDaySystem.MayFallIll(Villager(n => n.Settlement = string.Empty))); // a station's crew
        Assert.False(SickDaySystem.MayFallIll(Villager(n => n.CharacterId = "elder"))); // a story figure
        Assert.False(SickDaySystem.MayFallIll(Villager(n => n.GuestKey = "guest:Tomas")));
        Assert.False(SickDaySystem.MayFallIll(Villager(n => n.LodgeKey = "1:2")));
        foreach (string role in new[] { "vendor", "quartermaster", "guardian" })
        {
            Assert.False(SickDaySystem.MayFallIll(Villager(n => n.Role = role)), role);
        }

        foreach (string job in new[] { "gardener", "craftsman", "innkeeper", "doctor", "watch", "guard", CityPosts.Teacher, CityPosts.Firefighter })
        {
            Assert.False(SickDaySystem.MayFallIll(Villager(n => n.Job = job)), job);
        }
    }

    /// <summary>A whole place falling ill together would be an epidemic: every person is drawn alone, whatever its number.</summary>
    [Fact]
    public void AboutOneInTwelve_IsIllOnADay_NeverTheWholePlace_AndNeighbouringNumbersDiffer()
    {
        using var w = World("sick_share");
        var ids = new List<int>();
        for (int i = 0; i < 80; i++)
        {
            int id = w.Server.SpawnVillagerForTest(Village, new Vector3f(NpcLifeWorld.Cx - 10 + (i % 20), w.Feet, NpcLifeWorld.Cz - 10 + (i / 20)));
            w.Server.GiveBedForTest(id, new Vector3i(NpcLifeWorld.Cx - 10 + (i % 20), w.Feet, NpcLifeWorld.Cz + 10 + (i / 20)));
            ids.Add(id);
        }

        w.Server.SetSickShareForTest(1.0 / 12.0);
        var perDay = new List<int>();
        int fourTogether = 0, chairsDiffer = 0;
        for (int day = 0; day < 200; day++)
        {
            var ill = ids.Select(id => w.Server.SickForTest(id).IllToday).ToList();
            perDay.Add(ill.Count(i => i));
            fourTogether += ill.Skip(60).Take(4).All(i => i) ? 1 : 0;
            chairsDiffer += ill.Skip(60).Take(4).Distinct().Count() > 1 ? 1 : 0;
            w.Server.AdvanceSystemDaysForTest(5); // at least one local day, whatever this world's is
        }

        Assert.InRange(perDay.Average(), 80 / 12.0 * 0.8, 80 / 12.0 * 1.2);
        Assert.InRange(perDay.Max(), 8, 20);
        Assert.InRange(perDay.Count(n => n == 0), 0, 5);
        Assert.Equal(0, fourTogether);
        Assert.InRange(chairsDiffer, 20, 110); // of four neighbours usually none is ill, else one or two — not all alike
    }

    [Fact]
    public void ItLastsFromMidnightToMidnight_AndEveryPlayerSeesTheSame()
    {
        // The real clocks run here (NpcLifeWorld.TickAt pins the sun while the other clock goes on).
        (List<string> Days, List<double> ChangedAt) Run()
        {
            using var w = World("sick_clock");
            var ids = new List<int>();
            for (int i = 0; i < 12; i++)
            {
                int id = w.Server.SpawnVillagerForTest(Village, new Vector3f(NpcLifeWorld.Cx - 6 + i, w.Feet, NpcLifeWorld.Cz - 8));
                w.Server.GiveBedForTest(id, new Vector3i(NpcLifeWorld.Cx, w.Feet, NpcLifeWorld.Cz + 8 + (i % 3)));
                ids.Add(id);
            }

            w.Server.SetSickShareForTest(0.5);
            w.Server.SetSystemTimeDaysForTest(7.93); // the shared clock turns its own day in the middle of this one
            var days = new List<string>();
            var changedAt = new List<double>();
            for (int i = 0; i < 2600; i++)
            {
                w.Player.State.Health = w.Player.State.Oxygen = w.Player.State.Hunger = 100f;
                w.Server.TickForTest(0.7);
                string now = string.Concat(ids.Select(id => w.Server.SickForTest(id).IllToday ? '1' : '0'));
                if (days.Count == 0 || days[^1] != now)
                {
                    days.Add(now);
                    changedAt.Add(w.Server.LocalDayFractionForTest(NpcLifeWorld.Cx + 0.5f));
                }
            }

            return (days, changedAt);
        }

        var first = Run();
        Assert.InRange(first.Days.Count, 3, 6);
        Assert.All(first.ChangedAt.Skip(1), t => Assert.True(t < 0.01, $"the illness turned at {t:F3} of the day"));
        Assert.Equal(first.Days, Run().Days);
    }

    // ---- talking and wishes ---------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    public void SpokenTo_ItSaysItsFriendlyLinesInTurn_NeverThatItIsNight(bool child, int chairShare)
    {
        using var w = World($"sick_talk_{child}_{chairShare}");
        var (id, _) = Patient(w, child);
        w.Chair(HutX + 1, HutZ - 1);
        w.Server.SetSickShareForTest(1, chairShare);
        w.TickAt(Day, 30, until: () => Shown(w, id).Pose != 0);
        Assert.Equal(chairShare == 1 ? IllOnAChair : IllInBed, Shown(w, id));
        StandBeside(w, id);
        for (int i = 0; i < 4; i++)
        {
            w.Server.TalkToNpcForTest(w.Player.State.PlayerId, id);
            Assert.Null(w.Server.ActiveDialogForTest(w.Player.State.PlayerId));
        }

        Assert.Equal(new[] { "npc.sick.1", "npc.sick.2", "npc.sick.3", "npc.sick.1" }.Select(En), Said(w, id).TakeLast(4));

        w.TickAt(Night, 30, until: () => Shown(w, id) == (2, "npc.activity.sleeping"));
        StandBeside(w, id);
        w.Server.TalkToNpcForTest(w.Player.State.PlayerId, id);
        Assert.Equal(En("npc.greet.sleepy"), Said(w, id).Last());
    }

    [Fact]
    public void AnIllVillager_AsksForNothingNew_ButAHeldWishIsHandedOverAtTheBed()
    {
        using var w = VillagerWishTests.World("sick_wish");
        VillagerWishTests.Settlers(w);
        w.Server.SetWishTemplateForTest("berries");
        string me = w.Player.State.PlayerId;
        var held = VillagerWishTests.Accept(w, w.Player);
        var open = VillagerWishTests.Offer(w, w.Player, lane: 1);
        w.Server.TickWishesForTest(me);
        Assert.Contains(open.GiverId, w.Server.WishMarksForTest(me).Offers);
        w.Server.GiveBedForTest(held.GiverId, w.Bed(NpcLifeWorld.Cx + 6, NpcLifeWorld.Cz + 6));
        w.Server.GiveBedForTest(open.GiverId, w.Bed(NpcLifeWorld.Cx + 9, NpcLifeWorld.Cz + 6));
        w.Server.SetSickShareForTest(1, chairShare: 0);
        w.TickAt(Day, 60, until: () => Shown(w, held.GiverId) == IllInBed && Shown(w, open.GiverId) == IllInBed);
        Assert.Equal((IllInBed, IllInBed), (Shown(w, held.GiverId), Shown(w, open.GiverId)));

        // No "!" over it — and the client is told so — and no offer in the talk.
        w.Server.TickWishesForTest(me);
        Assert.DoesNotContain(open.GiverId, w.Server.WishMarksForTest(me).Offers);
        Assert.DoesNotContain(open.GiverId, VillagerWishTests.Last<NpcStandingList>(w, w.Player)!.WishNpcIds);
        StandBeside(w, open.GiverId);
        w.Server.TalkToNpcForTest(me, open.GiverId);
        Assert.Null(w.Server.ActiveDialogForTest(me));
        Assert.Equal(En("npc.sick.1"), Said(w, open.GiverId).Last());

        // The held one: handed over in bed.
        VillagerWishTests.Give(w, w.Player, "berries", held.Count);
        StandBeside(w, held.GiverId);
        w.Server.TalkToNpcForTest(me, held.GiverId);
        Assert.Empty(w.Server.HeldWishesForTest(me));
        Assert.Equal(IllInBed, Shown(w, held.GiverId));

        // Well again: the "!" comes back by itself.
        w.Server.SetSickShareForTest(0);
        w.TickAt(Day, 5);
        w.Server.TickWishesForTest(me);
        Assert.Contains(open.GiverId, VillagerWishTests.Last<NpcStandingList>(w, w.Player)!.WishNpcIds);
    }

    // ---- what goes on without it ----------------------------------------------------------------------------------------

    [Fact]
    public void AFestival_GathersOnlyTheOnesWhoAreWell()
    {
        using var w = World("sick_festival", c => c.FestivalsOverride = Content.Value.Festivals.First().Key);
        var (ill, _) = Patient(w);
        var well = Enumerable.Range(0, 4).Select(i => w.Server.SpawnVillagerForTest(Village, new Vector3f(NpcLifeWorld.Cx - 9.5f + (4 * i), w.Feet, NpcLifeWorld.Cz - 8.5f))).ToList();
        w.Server.SetSickShareForTest(1, chairShare: 0);
        w.TickAt(0.63, 2);
        w.Server.TickPlaceEventsForTest();
        w.TickAt(0.63, 20);
        Assert.All(well, id => Assert.True(w.Server.NpcInFestivalPhaseForTest(id)));
        Assert.False(w.Server.NpcInFestivalPhaseForTest(ill));
        Assert.Equal(IllInBed, Shown(w, ill));
    }

    [Fact]
    public void NobodyIll_TakesTheTrain_OrVisitsABase()
    {
        using var a = new RailTravelArena(Content.Value, "sick_trip", foundBase: true);
        int id = a.Town("Westdorf", RailTravelArena.StopWestX)[0];
        a.Server.GiveBedForTest(id, new Vector3i(RailTravelArena.StopWestX, a.W.Feet, RailTravelArena.LineZ + 9));
        a.Server.SetLocalDayFractionForTest(0.4, NpcLifeWorld.Cx);
        a.Server.SetSickShareForTest(1);
        Assert.False(a.Server.MayTravelByRailForTest(id));
        a.Server.SpawnBaseGuestForTest(a.W.BaseId, "neighbour");
        Assert.False(a.Server.NpcVisitingAwayForTest(id));

        a.Server.SetSickShareForTest(0);
        Assert.True(a.Server.MayTravelByRailForTest(id));
        a.Server.SpawnBaseGuestForTest(a.W.BaseId, "neighbour");
        Assert.True(a.Server.NpcVisitingAwayForTest(id));
    }

    // ---- the texts ------------------------------------------------------------------------------------------------------

    [Fact]
    public void TheTexts_AreThereInEveryLanguage_AndShortEnoughForABubble()
    {
        foreach (GameLocale locale in Enum.GetValues<GameLocale>())
        {
            var table = TestLocales.Load(locale.Code());
            foreach (string key in Enumerable.Range(1, SickDaySystem.Lines).Select(i => $"npc.sick.{i}").Append(SickDaySystem.ActivityKey))
            {
                Assert.True(table.TryGetValue(key, out string? text) && text.Length is > 0 and <= 140, $"{locale}: {key} is missing or long");
            }

            Assert.False(table.ContainsKey($"npc.sick.{SickDaySystem.Lines + 1}"), "a further line would never be said");
        }
    }
}
