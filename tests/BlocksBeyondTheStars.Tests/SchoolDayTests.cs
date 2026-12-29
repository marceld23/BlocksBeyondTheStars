// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The school day (#4681, #4682, docs/developer/NPC_ROUTINES.md): with a school in the settlement its children sit in class
/// from about eight to noon, each on a chair of its own and rain or not, run out into the yard at noon and are home in the
/// evening; a child without a place, or without a way there, plays as before — and without a school nothing changes.
/// </summary>
public sealed class SchoolDayTests
{
    private static readonly Lazy<GameContent> Content = new(() => TestContent.Shared);

    private const string Village = "Learnham";
    private const double Morning = 0.40;
    private const double Afternoon = 0.55;
    private const double Evening = 0.72;

    private static NpcLifeWorld World(string name)
    {
        var w = new NpcLifeWorld(Content.Value, name);
        w.Server.RegisterTestSettlementForTest(Village,
            new Vector3i(NpcLifeWorld.Cx - 20, w.PadY, NpcLifeWorld.Cz - 20), new Vector3i(NpcLifeWorld.Cx + 20, w.PadY + 10, NpcLifeWorld.Cz + 20));
        w.Server.SetWeatherForTest("clear");
        w.Server.SetLocalDayFractionForTest(Morning, NpcLifeWorld.Cx);
        return w;
    }

    private static Vector3f At(NpcLifeWorld w, float dx, float dz) => new(NpcLifeWorld.Cx + dx + 0.5f, w.Feet, NpcLifeWorld.Cz + dz + 0.5f);

    private static int Child(NpcLifeWorld w, float dx, float dz)
    {
        int id = w.Server.SpawnVillagerForTest(Village, At(w, dx, dz));
        w.Server.MakeChildForTest(id);
        return id;
    }

    /// <summary>A classroom without walls: <paramref name="places"/> chairs in a row, a pupil's place behind each.</summary>
    private static List<Vector3i> Classroom(NpcLifeWorld w, int places)
    {
        var chairs = new List<Vector3i>();
        for (int i = 0; i < places; i++)
        {
            var chair = w.Chair(NpcLifeWorld.Cx + 6 + (i * 2), NpcLifeWorld.Cz + 8);
            chairs.Add(chair);
            w.Server.AddSettlementMarkerForTest(Village, SettlementPlanBaker.PupilMarker, new Vector3f(chair.X + 0.5f, w.Feet, chair.Z + 1.5f));
        }

        return chairs;
    }

    private static double Dist(Vector3f a, Vector3f b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Z - b.Z) * (a.Z - b.Z)));

    private static bool InClass(NpcLifeWorld w, params int[] children) => children.All(c => w.Server.SchoolChildForTest(c).InClass);

    [Fact]
    public void InTheMorning_TheChildrenSitInClass_EachOnItsOwnChair()
    {
        using var w = World("school_morning");
        var chairs = Classroom(w, 3);
        var children = new[] { Child(w, -8, 0), Child(w, -6, -4), Child(w, 0, -6) };

        var onTheWay = new HashSet<string>();
        w.TickAt(Morning, 120, until: () => InClass(w, children) && children.All(c => w.Server.NpcRoutineForTest(c).Pose == 1),
            every: () => onTheWay.Add(w.Server.NpcRoutineForTest(children[0]).Activity));

        Assert.Contains("npc.activity.to_school", onTheWay);
        var seats = children.Select(c => w.Server.SchoolChildForTest(c).Seat).ToList();
        Assert.All(seats, s => Assert.Contains(s!.Value, chairs));
        Assert.Equal(3, seats.Distinct().Count());
        foreach (int c in children)
        {
            var r = w.Server.NpcRoutineForTest(c);
            Assert.Equal((1, "npc.activity.in_class"), (r.Pose, r.Activity));
            Assert.False(w.Server.ChildPlayingForTest(c));
        }

        // They stay there for as long as there is class.
        bool stoodUp = false;
        w.TickAt(0.49, 40, every: () => stoodUp |= children.Any(c => w.Server.NpcRoutineForTest(c).Pose != 1));
        Assert.False(stoodUp, "a child left its chair during class");
    }

    /// <summary>A settlement west of x = 0 keeps negative coordinates while a player's are wrapped into the world: the visitor is a
    /// whole circumference away in numbers and one step away in truth.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AChildInClass_StaysSquareToItsChair_WhoeverComesOrTalks(bool acrossTheSeam)
    {
        using var w = World("school_square_" + acrossTheSeam);
        var chairs = Classroom(w, 2);
        int child = Child(w, 0, 0), other = Child(w, -3, 0);
        w.TickAt(Morning, 120, until: () => InClass(w, child, other) && w.Server.NpcRoutineForTest(child).Pose == 1 && w.Server.NpcRoutineForTest(other).Pose == 1);
        Assert.True(InClass(w, child, other));
        float Facing(int id) => w.Server.NpcTalkStateForTest(id)!.Value.Facing;
        float square = Facing(child);
        Assert.Equal(square, Facing(other), 3);

        var seat = w.Server.NpcRoutineForTest(child).Pos;
        foreach (var (dx, dz) in new[] { (0f, 2f), (1.9f, 0f), (0f, -2f), (-1.9f, 0.4f) })
        {
            w.Player.State.Position = new Vector3f(seat.X + dx + (acrossTheSeam ? w.Server.World.Circumference : 0), w.Feet, seat.Z + dz);
            w.TickAt(Morning, 3);
            Assert.Equal(square, Facing(child), 3);
        }

        w.Server.SetChatterTopicForTest("crates");
        w.Server.TickVillageLifeForTest();
        w.TickAt(Morning, 2);
        Assert.All(new[] { child, other }, c => Assert.Equal((1, square), (w.Server.NpcRoutineForTest(c).Pose, Facing(c))));
        Assert.Equal(2, chairs.Count);
    }

    [Fact]
    public void SomebodyStanding_LooksAtTheVisitor_AcrossTheSeamToo()
    {
        using var w = World("look_seam");
        int id = w.Server.SpawnVillagerForTest(Village, At(w, 4, 4));
        foreach (int laps in new[] { 0, 1, -1 })
        {
            // #4780: who strolls looks where it walks, and who stands turns late and not all the way: the head does the rest.
            double off = double.MaxValue;
            int stood = 0;
            for (int i = 0; i < 400 && stood < 8; i++)
            {
                var at = w.Server.NpcRoutineForTest(id).Pos;
                w.Player.State.Position = new Vector3f(at.X - 2f + (laps * w.Server.World.Circumference), w.Feet, at.Z - 1f);
                w.TickAt(Morning, 0.2);
                stood = w.Server.NpcRoutineForTest(id).Pos.Equals(at) ? stood + 1 : 0;
            }

            Assert.Equal(8, stood);
            off = Math.Abs(Math.IEEERemainder(w.Server.NpcTalkStateForTest(id)!.Value.Facing - Math.Atan2(-2, -1), 2 * Math.PI));
            Assert.True(off < NpcBodyTurn.FollowFrom + 0.01, $"{off:F2} rad past the visitor, {laps} laps away");
        }
    }

    [Fact]
    public void AtNoon_TheyRunOutIntoTheYard_AndInTheEveningSchoolHasNobody()
    {
        using var w = World("school_noon");
        Classroom(w, 2);
        var yard = At(w, 12, -12);
        w.Server.AddSettlementMarkerForTest(Village, SettlementPlanBaker.SchoolyardMarker, yard);
        int child = Child(w, 0, 0), other = Child(w, -3, 0);
        w.TickAt(Morning, 120, until: () => InClass(w, child, other));
        Assert.True(InClass(w, child, other));

        double nearest = double.MaxValue;
        bool played = false;
        w.TickAt(Afternoon, 90, until: () => nearest < 1.5 && played, every: () =>
        {
            nearest = Math.Min(nearest, Math.Min(Dist(w.Server.NpcRoutineForTest(child).Pos, yard), Dist(w.Server.NpcRoutineForTest(other).Pos, yard)));
            played |= w.Server.ChildPlayingForTest(child);
        });
        Assert.True(nearest < 1.5, $"nobody came to the yard (nearest {nearest:F1})");
        Assert.True(played, "the afternoon is no play time");
        Assert.All(new[] { child, other }, c => Assert.False(w.Server.SchoolChildForTest(c).HasPlace));

        w.TickAt(Evening, 90);
        Assert.All(new[] { child, other }, c =>
        {
            Assert.False(w.Server.SchoolChildForTest(c).HasPlace);
            Assert.False(w.Server.ChildPlayingForTest(c));
            Assert.DoesNotContain(w.Server.NpcRoutineForTest(c).Activity, new[] { "npc.activity.in_class", "npc.activity.to_school" });
        });
    }

    [Fact]
    public void ADayPhaseThatEndsDuringClass_LetsTheChildGo()
    {
        using var w = World("school_cut");
        Classroom(w, 1);
        int child = Child(w, 0, 0);
        w.TickAt(Morning, 120, until: () => w.Server.NpcRoutineForTest(child).Pose == 1);
        Assert.Equal(1, w.Server.NpcRoutineForTest(child).Pose);

        w.TickAt(Evening, 5); // an admin's clock: from class straight into the evening
        Assert.False(w.Server.SchoolChildForTest(child).HasPlace);
        Assert.NotEqual("npc.activity.in_class", w.Server.NpcRoutineForTest(child).Activity);
    }

    [Fact]
    public void InTheRain_TheyStayInClass_AndWalkThereToo()
    {
        using var w = World("school_rain");
        Classroom(w, 2);
        int early = Child(w, 0, 0);
        w.TickAt(Morning, 120, until: () => InClass(w, early));
        w.Server.SetWeatherForTest("storm");
        int late = Child(w, -6, 0);
        w.TickAt(Morning, 120, until: () => InClass(w, late));
        Assert.True(InClass(w, early, late), "the rain kept a child from school");

        bool left = false;
        w.TickAt(Morning, 40, every: () => left |= !InClass(w, early, late));
        Assert.False(left, "the rain sent a child home from school");
    }

    [Fact]
    public void MoreChildrenThanPlaces_TheOthersPlay()
    {
        using var w = World("school_full");
        Classroom(w, 1);
        int a = Child(w, 0, 0), b = Child(w, -4, 0);
        bool ran = false;
        w.TickAt(Morning, 150, every: () => ran |= new[] { a, b }.Any(c => !w.Server.SchoolChildForTest(c).HasPlace && w.Server.ChildPlayingForTest(c)));
        Assert.Single(new[] { a, b }, c => w.Server.SchoolChildForTest(c).InClass);
        Assert.True(ran, "the child without a place stood about");
    }

    [Fact]
    public void AChairSomebodyElseSitsOn_IsLeftToThem_TheChildStandsBehindIt()
    {
        using var w = World("school_taken");
        var chair = Classroom(w, 1)[0];
        w.Player.State.Position = new Vector3f(chair.X + 0.5f, w.Feet, chair.Z - 0.6f);
        w.Server.HandlePayloadForTest(w.Player.ConnectionId, NetCodec.Encode(new SetSeatedIntent { Active = true, HasCell = true, X = chair.X, Y = chair.Y, Z = chair.Z }));
        Assert.True(w.Player.State.Seated, "the player does not sit");
        int child = Child(w, 0, 0);
        w.TickAt(Morning, 60, until: () => InClass(w, child));
        w.TickAt(Morning, 10);
        Assert.True(InClass(w, child));
        Assert.Null(w.Server.SchoolChildForTest(child).Seat);
        Assert.Equal((0, "npc.activity.in_class"), (w.Server.NpcRoutineForTest(child).Pose, w.Server.NpcRoutineForTest(child).Activity));
    }

    [Fact]
    public void ASchoolNobodyCanGetInto_IsGivenUp_AndTheChildPlays_WithoutBeingSetDownThere()
    {
        using var w = World("school_shut");
        // A closed hut around the only place: no door, so there is no way in.
        w.Hut(NpcLifeWorld.Cx + 14, NpcLifeWorld.Cz + 14, 3, doorway: false);
        w.Chair(NpcLifeWorld.Cx + 14, NpcLifeWorld.Cz + 14);
        var place = new Vector3f(NpcLifeWorld.Cx + 14.5f, w.Feet, NpcLifeWorld.Cz + 15.5f);
        w.Server.AddSettlementMarkerForTest(Village, SettlementPlanBaker.PupilMarker, place);
        int child = Child(w, 0, 0), friend = Child(w, -6, 0);
        bool wasInside = false, ran = false;
        int failed = 0;
        w.TickAt(Morning, 240, until: () => failed >= 3 && ran, every: () =>
        {
            failed = Math.Max(failed, w.Server.SchoolChildForTest(child).Failed);
            wasInside |= Dist(w.Server.NpcRoutineForTest(child).Pos, place) < 2.5;
            ran |= failed > 0 && w.Server.ChildPlayingForTest(child);
        });
        Assert.Equal(3, failed); // three tries a morning, then it is left alone
        Assert.False(wasInside, "the child was set down inside the closed school");
        Assert.True(ran, "the child stopped playing");
        Assert.False(InClass(w, friend));

        w.TickAt(Morning, 30);
        Assert.False(w.Server.SchoolChildForTest(child).HasPlace);
        w.TickAt(Afternoon, 5);
        Assert.Equal(0, w.Server.SchoolChildForTest(child).Failed); // a new morning, new tries
    }

    [Fact]
    public void WithoutASchool_NothingChanges_AndTheCapIsTheTiers()
    {
        using var w = World("school_none");
        int a = Child(w, -4, 0), b = Child(w, 4, 0);
        Assert.Equal(SvGameServer.ChildCap("village"), w.Server.ChildCapForTest(Village));
        bool ran = false;
        w.TickAt(Morning, 120, until: () => ran, every: () => ran |= w.Server.ChildPlayingForTest(a) || w.Server.ChildPlayingForTest(b));
        Assert.True(ran);
        Assert.False(w.Server.SchoolChildForTest(a).HasPlace);

        // Ten talks, ten ordinary lines — none about a school that is not there.
        w.Player.State.Position = w.Server.NpcRoutineForTest(a).Pos;
        Assert.Equal(Enumerable.Range(1, SvGameServer.ChildTalkLines).Select(i => En($"npc.child.talk.{i}")), Talks(w, a, Morning, SvGameServer.ChildTalkLines));

        Classroom(w, 1); // a school stands: room for six
        Assert.Equal(6, w.Server.ChildCapForTest(Village));
    }

    [Fact]
    public void WithASchool_EveryThirdAnswerIsAboutIt_ByTheTimeOfDay_AndTheOthersKeepTheirTurn()
    {
        using var w = World("school_lines");
        Classroom(w, 1);
        int child = Child(w, 0, 0);
        w.TickAt(Morning, 60, until: () => InClass(w, child));
        w.Player.State.Position = w.Server.NpcRoutineForTest(child).Pos;

        // It answers in class as well as anywhere.
        Assert.Equal(new[] { "npc.child.talk.1", "npc.child.talk.2", "npc.child.school.morning.1", "npc.child.talk.3", "npc.child.talk.4", "npc.child.school.morning.2" }.Select(En),
            Talks(w, child, Morning, 6));
        Assert.Equal(1, w.Server.NpcRoutineForTest(child).Pose); // and stays seated

        w.TickAt(Afternoon, 5);
        w.Player.State.Position = w.Server.NpcRoutineForTest(child).Pos;
        Assert.Equal(new[] { "npc.child.talk.5", "npc.child.talk.6", "npc.child.school.afternoon.1" }.Select(En), Talks(w, child, Afternoon, 3));
        w.TickAt(Evening, 5);
        w.Player.State.Position = w.Server.NpcRoutineForTest(child).Pos;
        Assert.Equal("npc.child.school.evening.2", Key(Talks(w, child, Evening, 3).Last()));

        var de = TestLocales.Load("de");
        var en = TestLocales.Load("en");
        foreach (string time in SchoolDaySystem.LineTimes)
        {
            for (int i = 1; i <= SchoolDaySystem.LinesPerTime; i++)
            {
                string key = $"npc.child.school.{time}.{i}";
                Assert.True(en.ContainsKey(key) && de.ContainsKey(key), $"{key} is missing");
                Assert.True(en[key].Length <= 140 && de[key].Length <= 140, $"{key} is long for a speech bubble");
            }

            Assert.False(en.ContainsKey($"npc.child.school.{time}.{SchoolDaySystem.LinesPerTime + 1}"), "a further line would never be said");
        }

        foreach (string key in new[] { SchoolDaySystem.ToSchoolActivityKey, SchoolDaySystem.InClassActivityKey })
        {
            Assert.True(en.ContainsKey(key) && de.ContainsKey(key), $"{key} is missing");
        }
    }

    [Fact]
    public void AChildThatPlaysInTheMorning_DoesNotSayThatItIsAtSchool()
    {
        using var w = World("school_lines_play");
        Classroom(w, 1);
        int a = Child(w, 0, 0), b = Child(w, -4, 0);
        w.TickAt(Morning, 60, until: () => InClass(w, a) || InClass(w, b));
        int outside = InClass(w, a) ? b : a;
        Assert.False(w.Server.SchoolChildForTest(outside).HasPlace);
        w.Player.State.Position = w.Server.NpcRoutineForTest(outside).Pos;
        Assert.Equal(new[] { "npc.child.talk.1", "npc.child.talk.2", "npc.child.talk.3", "npc.child.talk.4" }.Select(En), Talks(w, outside, Morning, 4));

        w.TickAt(Afternoon, 5);
        w.Player.State.Position = w.Server.NpcRoutineForTest(outside).Pos;
        Assert.Equal(new[] { "npc.child.school.afternoon.1", "npc.child.talk.5" }.Select(En), Talks(w, outside, Afternoon, 2));
    }

    [Fact]
    public void NoonOnTheWayToAClosedSchool_TurnsTheChildRound_AndNeverSetsItDownInside()
    {
        using var w = World("school_shut_noon");
        w.Hut(NpcLifeWorld.Cx + 14, NpcLifeWorld.Cz + 14, 3, doorway: false);
        var place = new Vector3f(NpcLifeWorld.Cx + 14.5f, w.Feet, NpcLifeWorld.Cz + 15.5f);
        w.Server.AddSettlementMarkerForTest(Village, SettlementPlanBaker.PupilMarker, place);
        w.Player.State.Position = At(w, -19, -19); // too far away to watch: the unseen fallback may act
        int child = Child(w, 3, 3);
        w.TickAt(Morning, 60, until: () => w.Server.SchoolChildForTest(child).HasPlace);
        Assert.True(w.Server.SchoolChildForTest(child).HasPlace);
        w.TickAt(Morning, 1);

        bool wasInside = false;
        w.TickAt(Afternoon, 60, every: () => wasInside |= Dist(w.Server.NpcRoutineForTest(child).Pos, place) < 2.5);
        Assert.False(wasInside, "the child was set down inside the closed school");
        Assert.Equal(0, w.Server.NpcUnseenMovesForTest);
    }

    [Fact]
    public void AFarChildSetsOutEarlier_SoThatTheySitThereAtAboutEight()
    {
        using var w = World("school_early");
        Classroom(w, 2);
        int far = Child(w, -20, -14), near = Child(w, 5, 6);
        // Just before eight the near one has not left yet; long before eight nobody has.
        w.TickAt(0.26, 5);
        Assert.False(w.Server.SchoolChildForTest(far).HasPlace);
        w.TickAt((1.0 / 3.0) - 0.02, 5);
        Assert.True(w.Server.SchoolChildForTest(far).HasPlace, "the far child waits for the bell");
        Assert.False(w.Server.SchoolChildForTest(near).HasPlace, "the near child is far too early");
        w.TickAt((1.0 / 3.0) + 0.001, 5);
        Assert.True(w.Server.SchoolChildForTest(near).HasPlace);
    }

    private static readonly Lazy<Dictionary<string, string>> English = new(() => new(TestLocales.Load("en")));

    private static string En(string key) => English.Value[key];

    private static string Key(string text) => English.Value.First(p => p.Value == text && p.Key.StartsWith("npc.child.", StringComparison.Ordinal)).Key;

    private static List<string> Talks(NpcLifeWorld w, int child, double time, int count)
    {
        w.Server.SetLocalDayFractionForTest(time, NpcLifeWorld.Cx);
        var said = new List<string>();
        for (int i = 0; i < count; i++)
        {
            w.Server.TalkToNpcForTest(w.Player.State.PlayerId, child);
            said.Add(w.Transport.Sent.Where(s => s.Conn == w.Player.ConnectionId).Select(s => s.Msg).OfType<NpcGreeting>().Last(g => g.NpcId == child).Text);
        }

        return said;
    }
}
