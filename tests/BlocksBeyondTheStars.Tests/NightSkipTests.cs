// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvEntityKind = BlocksBeyondTheStars.GameServer.CombatEntityKind;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// "Sleep until morning" (#4848): a choice at the bed, counted by the world rule against the players on foot on that world, that
/// moves the clock of this world and nothing else.
/// </summary>
public sealed class NightSkipTests
{
    private const double Night = 0.9;

    /// <summary>A world with a bed for each of the players, everybody standing beside their own.</summary>
    private static (NpcLifeWorld World, List<(PlayerSession Who, Vector3i Bed)> People) Beds(string name, int players, NightSkipRule rule = NightSkipRule.All)
    {
        var w = new NpcLifeWorld(TestContent.Shared, name, configure: c => c.Rules.NightSkip = rule);
        var people = new List<(PlayerSession, Vector3i)>();
        for (int i = 0; i < players; i++)
        {
            var bed = w.Bed(NpcLifeWorld.Cx - 12 + (6 * i), NpcLifeWorld.Cz + 3);
            var who = i == 0 ? w.Player : w.Server.AddLocalPlayer("Guest" + i);
            StandBeside(who, bed);
            people.Add((who, bed));
        }

        w.Server.SetLocalDayFractionForTest(Night, NpcLifeWorld.Cx);
        return (w, people);
    }

    private static void StandBeside(PlayerSession who, Vector3i bed)
    {
        who.State.AboardShip = false;
        who.State.Position = new Vector3f(bed.X + 1.5f, bed.Y, bed.Z + 0.5f);
    }

    private static void Sleep(NpcLifeWorld w, (PlayerSession Who, Vector3i Bed) p) => w.Server.SleepUntilMorningForTest(p.Who.State.PlayerId, p.Bed);

    private static void Tick(NpcLifeWorld w, double seconds)
    {
        for (double t = 0; t < seconds - 0.001; t += 0.25)
        {
            foreach (var s in w.Server.Sessions.Values.Where(s => s.State.Health > 0f))
            {
                s.State.Health = s.State.Oxygen = s.State.Hunger = 100f;
            }

            w.Server.TickForTest(0.25);
        }
    }

    private static double Local(NpcLifeWorld w, Vector3i bed) => w.Server.LocalDayFractionForTest(bed.X + 0.5f);

    private static bool Morning(NpcLifeWorld w, Vector3i bed) => Local(w, bed) is > 0.25 and < 0.35;

    private static List<string> Lines(NpcLifeWorld w, PlayerSession who)
        => w.Transport.Sent.Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ServerMessage>().Select(m => m.Text).ToList();

    [Fact]
    public void Alone_OnePersonIsEnough_AndOnlyTheWorldClockMoves()
    {
        var (w, people) = Beds("night_alone", 1);
        using var _ = w;
        var me = people[0];
        double system = w.Server.SystemTimeDaysForTest, uptime = w.Server.UptimeForTest;

        Sleep(w, me);
        Tick(w, 3);
        Assert.True(Local(w, me.Bed) > 0.85, "still falling asleep");
        w.Transport.Sent.Clear();
        Tick(w, 2);

        Assert.True(Morning(w, me.Bed), $"local time {Local(w, me.Bed)}");
        Assert.Equal(5.0, w.Server.UptimeForTest - uptime, 3);
        Assert.InRange(w.Server.SystemTimeDaysForTest - system, 0.0, 0.02);
        Assert.Contains("Good morning! You slept until morning.", Lines(w, me.Who));
        Assert.Contains(w.Transport.Sent, s => s.Conn == me.Who.ConnectionId && s.Msg is WorldEnvironment e && Math.Abs(e.TimeOfDay - w.Server.TimeOfDay) < 0.01);
        Assert.NotNull(me.Who.State.RestPlace); // still in bed: getting up is the player's

        // One wish, one night.
        w.Server.SetLocalDayFractionForTest(Night, NpcLifeWorld.Cx);
        Tick(w, 6);
        Assert.False(Morning(w, me.Bed));
    }

    [Fact]
    public void LyingDownAlone_SkipsNothing()
    {
        var (w, people) = Beds("night_rest", 1);
        using var _ = w;
        w.Server.SetLyingForTest(people[0].Who.State.PlayerId, people[0].Bed);
        w.Transport.Sent.Clear();
        Tick(w, 8);
        Assert.False(Morning(w, people[0].Bed));
        Assert.DoesNotContain(Lines(w, people[0].Who), l => l.Contains("morning", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("up")]
    [InlineData("rest")]
    [InlineData("away")]
    [InlineData("dead")]
    public void WhoeverGetsUp_CancelsIt(string how)
    {
        var (w, people) = Beds("night_cancel_" + how, 1);
        using var _ = w;
        var (who, bed) = people[0];
        Sleep(w, people[0]);
        Tick(w, 3);
        switch (how)
        {
            case "up": w.Server.SetSeatedForTest(who.State.PlayerId, false); break;
            case "rest": w.Server.SetLyingForTest(who.State.PlayerId, bed); break;
            case "away": who.State.Position = new Vector3f(bed.X - 14f, bed.Y, bed.Z); break;
            default: who.State.Health = 0f; break;
        }

        Tick(w, 6);
        Assert.False(Morning(w, bed));

        StandBeside(who, bed); // back beside the bed: the old wish is gone
        who.State.Health = 100f;
        Tick(w, 6);
        Assert.False(Morning(w, bed));
    }

    [Theory]
    [InlineData(NightSkipRule.One, 3, 1)]
    [InlineData(NightSkipRule.Two, 3, 2)]
    [InlineData(NightSkipRule.Three, 4, 3)]
    [InlineData(NightSkipRule.Three, 2, 2)]
    [InlineData(NightSkipRule.All, 3, 3)]
    public void TheRule_SaysHowMany(NightSkipRule rule, int players, int needed)
    {
        Assert.Equal(needed, NightSkipRules.Needed(rule, players));
        var (w, people) = Beds("night_rule_" + rule + players, players, rule);
        using var _ = w;
        for (int i = 0; i < needed - 1; i++)
        {
            Sleep(w, people[i]);
        }

        Tick(w, 8);
        Assert.False(Morning(w, people[0].Bed));
        if (needed > 1)
        {
            // Everybody on the world reads who lies down and how many are missing.
            string names = string.Join(", ", people.Take(needed - 1).Select(p => p.Who.State.Name));
            Assert.All(people, p => Assert.Contains($"Want to sleep until morning: {names}. Still missing: 1.", Lines(w, p.Who)));
        }

        Sleep(w, people[needed - 1]);
        Tick(w, 8);
        Assert.True(Morning(w, people[0].Bed));
        for (int i = needed; i < players; i++)
        {
            Assert.Contains(Lines(w, people[i].Who), l => l.StartsWith("Time on this world has moved on.", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void SwitchedOff_NobodySleepsTheNightAway()
    {
        var (w, people) = Beds("night_off", 1, NightSkipRule.Off);
        using var _ = w;
        w.Transport.Sent.Clear();
        Sleep(w, people[0]);
        Tick(w, 8);
        Assert.False(Morning(w, people[0].Bed));
        Assert.NotNull(people[0].Who.State.RestPlace); // lying down still works
        Assert.DoesNotContain(Lines(w, people[0].Who), l => l.Contains("morning", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("awake", false)]
    [InlineData("flying", true)]
    [InlineData("eva", true)]
    [InlineData("watching", true)]
    [InlineData("otherside", true)]
    [InlineData("fallen", true)]
    [InlineData("train", true)]
    [InlineData("speeder", true)]
    public void OnlyPlayersOnFootOnThisWorld_Count(string state, bool skips)
    {
        var (w, people) = Beds("night_who_" + state, 2);
        using var _ = w;
        var guest = people[1].Who;
        switch (state)
        {
            case "flying": guest.Flight.Phase = AirFlightPhase.Airborne; break;
            case "eva": guest.State.InEva = true; break;
            case "watching": guest.Spectating = true; break;
            case "otherside": guest.OtherSide = true; break;
            case "fallen": guest.Respawn.Fallen = true; break;
            case "train": guest.State.InTrain = "train-1"; break;
            case "speeder": guest.State.InSpeeder = "speeder-1"; break;
        }

        // A few ticks of the count alone: the state is only set, not lived.
        Sleep(w, people[0]);
        for (int i = 0; i < 20; i++)
        {
            w.Server.NightSkipTickForTest(0.25);
        }

        Assert.Equal(skips, Morning(w, people[0].Bed));
    }

    [Fact]
    public void ByDay_TheWishWaitsForTheEvening()
    {
        var (w, people) = Beds("night_day", 1);
        using var _ = w;
        w.Server.SetLocalDayFractionForTest(0.5, NpcLifeWorld.Cx);
        Sleep(w, people[0]);
        Assert.Contains(Lines(w, people[0].Who), l => l.StartsWith("It is not dark yet.", StringComparison.Ordinal));
        Tick(w, 8);
        Assert.InRange(Local(w, people[0].Bed), 0.5, 0.55);

        w.Server.SetLocalDayFractionForTest(0.8, NpcLifeWorld.Cx);
        Tick(w, 5);
        Assert.True(Morning(w, people[0].Bed));
    }

    /// <summary>Morning is morning at the bed of whoever chose last, and never half a day away: the sky of a client takes the
    /// short way round.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Morning_IsWhereTheLastOneChose(bool farChoosesLast)
    {
        var (w, people) = Beds("night_far_" + farChoosesLast, 2);
        using var _ = w;
        int farX = NpcLifeWorld.Cx + (int)(w.Server.World.Circumference * 0.3);
        var far = w.Bed(farX, NpcLifeWorld.Cz, w.Feet + 60);
        StandBeside(people[1].Who, far);
        people[1] = (people[1].Who, far);
        w.Server.SetLocalDayFractionForTest(0.8, NpcLifeWorld.Cx);
        Assert.Equal(0.1, Local(w, far), 1); // night at both beds

        Sleep(w, people[farChoosesLast ? 0 : 1]);
        Sleep(w, people[farChoosesLast ? 1 : 0]);
        double before = w.Server.TimeOfDay;
        for (int i = 0; i < 20; i++)
        {
            w.Server.NightSkipTickForTest(0.25);
        }

        Assert.Equal(NightSkipSystem.MorningAt, Local(w, people[farChoosesLast ? 1 : 0].Bed), 2);
        double jump = (((w.Server.TimeOfDay - before) % 1.0) + 1.0) % 1.0;
        Assert.InRange(jump, 0.05, 0.499);
    }

    /// <summary>Whoever chose it by day on the other side helps, but does not wake up: they keep their wish for their own
    /// night.</summary>
    [Fact]
    public void WhoeverHasDayAtTheirOwnBed_DoesNotWakeUp_AndKeepsTheWish()
    {
        var (w, people) = Beds("night_dayside", 2);
        using var _ = w;
        var (here, there) = (people[0].Who, people[1].Who);
        var far = w.Bed(NpcLifeWorld.Cx + (int)(w.Server.World.Circumference * 0.7), NpcLifeWorld.Cz, w.Feet + 60);
        StandBeside(there, far);
        w.Server.SetLocalDayFractionForTest(0.8, NpcLifeWorld.Cx);
        Assert.Equal(0.5, Local(w, far), 1);

        void Count()
        {
            for (int i = 0; i < 20; i++)
            {
                w.Server.NightSkipTickForTest(0.25);
            }
        }

        Sleep(w, (there, far));
        Sleep(w, people[0]);
        w.Transport.Sent.Clear();
        Count();
        Assert.True(Morning(w, people[0].Bed));
        Assert.Contains("Good morning! You slept until morning.", Lines(w, here));
        Assert.DoesNotContain(Lines(w, there), l => l.StartsWith("Good morning", StringComparison.Ordinal));
        Assert.Contains($"Time on this world has moved on. Slept until morning: {here.State.Name}.", Lines(w, there));

        // Now it is night over there, and the wish still stands.
        Assert.Equal(0.96, Local(w, far), 1);
        w.Transport.Sent.Clear();
        Sleep(w, people[0]);
        Count();
        Assert.True(Morning(w, far));
        Assert.Contains("Good morning! You slept until morning.", Lines(w, there));
        Assert.DoesNotContain(Lines(w, here), l => l.StartsWith("Good morning", StringComparison.Ordinal));
    }

    /// <summary>What numbers the world's own days (sick days, the police's nights) goes on by one with every night, slept through
    /// or not, and by none when it was after midnight already.</summary>
    [Fact]
    public void ASkippedNight_IsOneDayInTheLocalCalendar()
    {
        var (w, people) = Beds("night_calendar", 1);
        using var _ = w;
        const string Village = "Calendar Village";
        w.Server.RegisterTestSettlementForTest(Village,
            new Vector3i(NpcLifeWorld.Cx - 20, w.PadY, NpcLifeWorld.Cz - 20), new Vector3i(NpcLifeWorld.Cx + 20, w.PadY + 10, NpcLifeWorld.Cz + 20));
        int id = w.Server.SpawnVillagerForTest(Village, new Vector3f(NpcLifeWorld.Cx + 0.5f, w.Feet, NpcLifeWorld.Cz - 8.5f));
        w.Server.GiveBedForTest(id, people[0].Bed); // one longitude for everybody

        void SleepThrough()
        {
            Sleep(w, people[0]);
            Tick(w, 5);
            Assert.True(Morning(w, people[0].Bed));
        }

        w.Server.SetLocalDayFractionForTest(0.8, people[0].Bed.X + 0.5f);
        var start = w.Server.LocalDayNumbersForTest(id);
        for (int night = 0; night < 2; night++)
        {
            Assert.Equal((start.SickDay + night, start.PoliceNight + night), w.Server.LocalDayNumbersForTest(id));
            SleepThrough();
            Assert.Equal((start.SickDay + night + 1, start.PoliceNight + night), w.Server.LocalDayNumbersForTest(id)); // still the same police night
            w.Server.SetSeatedForTest(people[0].Who.State.PlayerId, false);
            for (int i = 0; i < 4000 && Local(w, people[0].Bed) < 0.8; i++)
            {
                Tick(w, 0.5); // the day goes by on the real clocks
            }
        }

        Assert.Equal((start.SickDay + 2, start.PoliceNight + 2), w.Server.LocalDayNumbersForTest(id));

        w.Server.SetLocalDayFractionForTest(0.1, people[0].Bed.X + 0.5f);
        var afterMidnight = w.Server.LocalDayNumbersForTest(id);
        SleepThrough();
        Assert.Equal(afterMidnight, w.Server.LocalDayNumbersForTest(id));
    }

    [Fact]
    public void FromTheFirstMomentOfTheNight_TheJumpIsUnderHalfADay()
        => Assert.InRange(1.0 + NightSkipSystem.MorningAt - NightSkipSystem.NightFrom, 0.0, 0.495);

    [Fact]
    public void ATakenBed_SaysSo_AndDoesNotCount()
    {
        var (w, people) = Beds("night_taken", 2);
        using var _ = w;
        StandBeside(people[1].Who, people[0].Bed);
        Sleep(w, people[0]);
        Sleep(w, (people[1].Who, people[0].Bed));
        Assert.Contains("Someone is already sleeping here.", Lines(w, people[1].Who));
        Tick(w, 6);
        Assert.False(Morning(w, people[0].Bed));
    }

    [Fact]
    public void OnAStation_ThereIsNoNight()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "night_station", configure: c =>
        {
            c.World = new WorldDescription { SpaceStations = Frequency.Frequent };
            c.Rules.FreeSpaceFlight = true;
            (c.Seed, c.StartPlanet, c.PlaceWrecks) = (77, "jungle", false); // a system with a station
        });
        string id = w.Player.State.PlayerId;
        w.Player.State.AboardShip = true; // only from aboard
        w.Server.EnterSpace(id);
        w.Server.SleepUntilMorningForTest(id, new Vector3i(1, 1, 1)); // in space
        var station = w.Server.SpaceEntitiesFor(id).First(e => e.Kind == SvEntityKind.SpaceStation);
        w.Server.ShipMove(id, station.Position.X, station.Position.Y, station.Position.Z - 8f);
        w.Server.BoardStation(id, station.Id);
        Assert.True(w.Server.InStation(id));

        var at = w.Player.State.Position.ToBlock();
        w.Server.HandlePayloadForTest(w.Player.ConnectionId, NetCodec.Encode(new SetSeatedIntent
        {
            Lying = true,
            HasCell = true,
            X = at.X,
            Y = at.Y,
            Z = at.Z,
            UntilMorning = true,
        }));
        Assert.Equal(2, Lines(w, w.Player).Count(l => l == "There is no night here. You can only rest."));
        float clock = w.Server.TimeOfDay;
        Tick(w, 6);
        Assert.InRange(Math.Abs(w.Server.TimeOfDay - clock), 0f, 0.1f);
    }

    // ---- the rule ----

    [Fact]
    public void TheRule_IsEverybodyByDefault_InEveryPreset_AndForAnOldSave()
    {
        Assert.Equal(NightSkipRule.All, new GameRules().NightSkip);
        Assert.All(ServerPresets.Names, p => Assert.Equal(NightSkipRule.All, ServerPresets.Get(p)!.NightSkip));
        Assert.Equal(NightSkipRule.All, JsonSerializer.Deserialize<GameRules>("{\"BaseVisitors\":true}")!.NightSkip);
        Assert.Equal(string.Empty, new ServerRules().NightSkip); // an older server: no row, no choice
    }

    [Theory]
    [InlineData("off", NightSkipRule.Off)]
    [InlineData("1", NightSkipRule.One)]
    [InlineData("2", NightSkipRule.Two)]
    [InlineData("Three", NightSkipRule.Three)]
    [InlineData("ALL", NightSkipRule.All)]
    public void TheLaunchOption_SetsTheRule(string word, NightSkipRule rule)
    {
        var config = new ServerConfig().Lean();
        config.Rules.NightSkip = rule == NightSkipRule.Off ? NightSkipRule.All : NightSkipRule.Off;
        Assert.Equal(new[] { "night-skip" }, config.ApplyCommandLine(new[] { "--night-skip", word }));
        Assert.Equal(rule, config.Rules.NightSkip);
        Assert.False(NightSkipRules.TryParse("7", out var _));
        Assert.False(NightSkipRules.TryParse("some", out var _));
    }

    [Fact]
    public void TheWorldAdmin_ChangesItLive_AndItIsKept()
    {
        var (w, people) = Beds("night_live", 2);
        using var _ = w;
        people[0].Who.State.Role = PlayerRole.WorldAdmin;
        people[1].Who.State.Role = PlayerRole.Player;
        Sleep(w, people[0]);
        Tick(w, 6);
        Assert.False(Morning(w, people[0].Bed));

        void Set(PlayerSession who, string word)
            => w.Server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(new SetWorldRulesIntent { NightSkip = word }));
        Set(people[1].Who, "One"); // no admin
        Set(people[0].Who, "7");
        Tick(w, 6);
        Assert.False(Morning(w, people[0].Bed));

        Set(people[0].Who, "One");
        Assert.Equal("One", w.Transport.Sent.Where(s => s.Conn == people[1].Who.ConnectionId).Select(s => s.Msg).OfType<ServerRules>().Last().NightSkip);
        Tick(w, 6);
        Assert.True(Morning(w, people[0].Bed));

        w.Restart();
        Assert.Equal(NightSkipRule.One, w.Server.RulesForTest.NightSkip);
    }
}
