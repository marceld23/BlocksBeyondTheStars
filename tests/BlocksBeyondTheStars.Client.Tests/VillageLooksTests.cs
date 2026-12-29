// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BlocksBeyondTheStars.Client.People;
using BlocksBeyondTheStars.GameServer;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4780 in a whole village: thirty people, ten of them in five chats, and a player who walks through, stops for a while and walks on.
/// The same village by the rule before (everybody within six metres looks as long as the player is there, and the body turns at once).
/// </summary>
public sealed class VillageLooksTests
{
    private const int People = 30, Chatting = 10;
    private const float Range = 6f, LineSeconds = 3.6f, Degrees = 180f / MathF.PI;

    private readonly ITestOutputHelper _out;

    public VillageLooksTests(ITestOutputHelper output) => _out = output;

    private sealed class Villager
    {
        public float X, Z, Facing;
        public int Id, Partner;
        public PersonLife Life = null!;
        public readonly NpcBodyTurn Turn = new();
        public float Look;
        public double SpunWithoutSteps, Stepped;
    }

    private sealed record Result(int MostAtOnce, double LongestLook, double AverageLooking, double PartnerShare, double Spun, double Stepped, int EverLooked);

    private static List<Villager> Village(int seed)
    {
        var rng = new Random(seed);
        var all = new List<Villager>();
        for (int i = 0; i < People; i++)
        {
            var v = new Villager { Id = i + 1, X = (float)(rng.NextDouble() * 24) - 12f, Z = (float)(rng.NextDouble() * 24) - 12f, Facing = (float)(rng.NextDouble() * Math.PI * 2) };
            if (i < Chatting && i % 2 == 1)
            {
                var other = all[i - 1];
                (v.X, v.Z) = (other.X + 1.4f, other.Z);
                (v.Partner, other.Partner) = (other.Id, v.Id);
                (other.Facing, v.Facing) = (MathF.PI / 2f, -MathF.PI / 2f);
            }

            v.Life = new PersonLife((seed * 1000) + i);
            all.Add(v);
        }

        return all;
    }

    /// <summary>Along the middle of the village, a stop of 20 s in it, and out again.</summary>
    private static (float X, float Z) Player(double t) => t < 6 ? (-14f + (float)(t * 2.33), 0.5f) : t < 26 ? (0f, 0.5f) : ((float)((t - 26) * 2.33), 0.5f);

    private static Result Run(int seed, float dt, bool before)
    {
        var village = Village(seed);
        var places = new PersonGazeBudget();
        var starts = new PersonReactionBudget();
        int frame = 0, most = 0, chatFrames = 0, atPartner = 0;
        double longest = 0, looking = 0;
        var ever = new HashSet<int>();
        for (double t = 0; t < 32; t += dt, frame++)
        {
            var (px, pz) = Player(t);
            int now = 0;
            foreach (var v in village)
            {
                float dx = px - v.X, dz = pz - v.Z, turned = v.Facing;
                bool near = (dx * dx) + (dz * dz) <= Range * Range, at;
                float yaw = AvatarGestures.DeltaAngle(v.Facing * Degrees, MathF.Atan2(dx, dz) * Degrees);
                if (before)
                {
                    at = near && Math.Abs(yaw) <= AvatarGestures.LookFieldDegrees;
                    if (near && v.Partner == 0)
                    {
                        Turn(v, v.Facing + (yaw / Degrees), 6f * dt);
                    }

                    v.SpunWithoutSteps += Math.Abs(v.Facing - turned) * Degrees > TurnSteps.From * dt ? dt : 0;
                    if (v.Partner != 0)
                    {
                        atPartner += at ? 0 : 1; // the head was free then: straight ahead, at the partner
                    }
                }
                else
                {
                    at = StepNow(v, village, places, starts, frame, t, dt, near ? PersonSight.Toward(v.Facing * Degrees, dx, 0f, dz) : default, ref atPartner);
                    if (near && v.Partner == 0 && v.Turn.Follow(t, v.Facing, MathF.Atan2(dx, dz)) is { } goal)
                    {
                        Turn(v, goal, NpcBodyTurn.FollowRate * dt);
                    }

                    v.Stepped += TurnSteps.Speed((v.Facing - turned) * Degrees / dt) > 0f ? dt : 0;
                }

                chatFrames += v.Partner != 0 ? 1 : 0;
                v.Look = at ? v.Look + dt : 0f;
                longest = Math.Max(longest, v.Look);
                now += at ? 1 : 0;
                if (at)
                {
                    ever.Add(v.Id);
                }
            }

            looking += now;
            most = Math.Max(most, now);
        }

        return new Result(most, longest, looking / frame, atPartner / (double)chatFrames, village.Sum(v => v.SpunWithoutSteps), village.Sum(v => v.Stepped), ever.Count);
    }

    private static bool StepNow(Villager v, List<Villager> village, PersonGazeBudget places, PersonReactionBudget starts, int frame, double t, float dt,
        PersonSight player, ref int atPartner)
    {
        var input = new PersonGazeInput { Awake = true, Player = player };
        if (v.Partner != 0)
        {
            var other = village[v.Partner - 1];
            input.Partner = PersonSight.Toward(v.Facing * Degrees, other.X - v.X, 0f, other.Z - v.Z);
            int line = (int)(t / LineSeconds), last = (int)((t - dt) / LineSeconds);
            if (line != last || t == 0)
            {
                v.Life.Chats(v.Id, v.Partner, speaks: (line + v.Id) % 2 == 0, "It looks like rain today.", t);
            }
        }

        input.Granted = player.Valid && v.Life.Look.WantsPlayer && places.Ask(frame, v.Id, player.Distance, talks: false, greets: false);
        v.Life.Step(t, dt, input, default, starts);
        var look = v.Life.Look;
        atPartner += look.Target == PersonTarget.Partner && Math.Abs(look.HeadYaw + (look.EyeX * PersonAttention.MaxEyeYaw) - input.Partner.Yaw) < 10f ? 1 : 0;
        return look.AtPlayer;
    }

    private static void Turn(Villager v, float goal, float step)
    {
        float diff = (float)Math.IEEERemainder(goal - v.Facing, 2 * Math.PI);
        v.Facing = Math.Abs(diff) <= step ? goal : v.Facing + (Math.Sign(diff) * step);
    }

    [Theory]
    [InlineData(0.016f)]
    [InlineData(0.05f)]
    [InlineData(0.2f)]
    public void AVillage_LooksUpForAMoment_AndGoesOnWithItsDay(float dt)
    {
        var before = Enumerable.Range(1, 20).Select(s => Run(s, dt, before: true)).ToList();
        var after = Enumerable.Range(1, 20).Select(s => Run(s, dt, before: false)).ToList();
        foreach (var (name, r) in new[] { ("before", before), ("after", after) })
        {
            _out.WriteLine($"{name}, frames of {dt} s: at once most {r.Max(x => x.MostAtOnce)}, on average {r.Average(x => x.AverageLooking):0.00}; longest look {r.Max(x => x.LongestLook):0.0} s; "
                + $"looked at all {r.Average(x => x.EverLooked):0.0}; chatters on their partner {r.Average(x => x.PartnerShare):P0}; "
                + $"body turning without steps {r.Average(x => x.Spun):0.0} s, with steps {r.Average(x => x.Stepped):0.0} s");
        }

        Assert.True(before.Max(r => r.MostAtOnce) > 6 && before.Max(r => r.LongestLook) > 15, "the village before stares");
        Assert.All(after, r => Assert.True(r.MostAtOnce <= PersonGazeBudget.Places));
        Assert.All(after, r => Assert.True(r.LongestLook <= 3.5 + (3 * dt), $"a look of {r.LongestLook} s"));
        Assert.All(after, r => Assert.True(r.EverLooked >= 4, "the village does see the player"));
        Assert.InRange(after.Average(r => r.PartnerShare), 0.6, 0.95);
        Assert.Contains(after, r => r.Stepped > 0.2);
        Assert.All(after, r => Assert.Equal(0, r.Spun));
    }

    /// <summary>What the player sees, not what the rules say: head and eyes of everybody in a crowd, measured against the player's
    /// head (a circle of 0.3 m). The look around used to land on the player again and again, and with twelve people more than three
    /// stared for two thirds of the time.</summary>
    [Theory]
    [InlineData(8, false)]
    [InlineData(12, false)]
    [InlineData(20, false)]
    [InlineData(12, true)]
    public void ACrowdRoundThePlayer_DoesNotStare_InWhatItReallyLooksAt(int people, bool machines)
    {
        const float dt = 0.033f;
        int frames = 0, crowded = 0, most = 0;
        double longest = 0, gazes = 0;
        for (int seed = 1; seed <= 20; seed++)
        {
            var rng = new Random(seed);
            var places = new PersonGazeBudget();
            var starts = new PersonReactionBudget();
            var crowd = new List<Villager>();
            for (int i = 0; i < people; i++)
            {
                double way = rng.NextDouble() * Math.PI * 2, far = 1.5 + (rng.NextDouble() * 4.3);
                crowd.Add(new Villager
                {
                    Id = i + 1,
                    X = (float)(Math.Cos(way) * far),
                    Z = (float)(Math.Sin(way) * far),
                    Facing = (float)(rng.NextDouble() * Math.PI * 2),
                    Life = new PersonLife((seed * 1000) + i, machines),
                });
            }

            int frame = 0;
            for (double t = 0; t < 60; t += dt, frame++)
            {
                int now = 0;
                foreach (var v in crowd)
                {
                    bool at = Gazes(v, places, starts, frame, t, dt);
                    v.Look = at ? v.Look + dt : 0f;
                    longest = Math.Max(longest, v.Look);
                    now += at ? 1 : 0;
                }

                if (t > 5) // they have begun to look at different times by then
                {
                    frames++;
                    gazes += now;
                    most = Math.Max(most, now);
                    crowded += now > PersonGazeBudget.Places ? 1 : 0;
                }
            }
        }

        double share = crowded / (double)frames;
        _out.WriteLine($"{people} people{(machines ? ", machines" : string.Empty)}: at once most {most}, on average {gazes / frames:0.00}, more than three {share:P1} of the time; longest gaze {longest:0.0} s");
        Assert.True(share < 0.03, $"more than three look at the player for {share:P1} of the time");
        Assert.True(longest < (machines ? 6.0 : 4.2), $"somebody stares for {longest:0.0} s");
        Assert.True(gazes / frames > 0.8, "somebody does look at the player");
    }

    /// <summary>One frame of somebody idle beside a player who stands in the middle; true while head and eyes are on the player.</summary>
    private static bool Gazes(Villager v, PersonGazeBudget places, PersonReactionBudget starts, int frame, double t, float dt)
    {
        var player = PersonSight.Toward(v.Facing * Degrees, -v.X, -0.1f, -v.Z);
        var input = new PersonGazeInput { Awake = true, Player = player, Granted = v.Life.Look.WantsPlayer && places.Ask(frame, v.Id, player.Distance, talks: false, greets: false) };
        v.Life.Step(t, dt, input, default, starts);
        if (v.Turn.Follow(t, v.Facing, MathF.Atan2(-v.X, -v.Z)) is { } goal)
        {
            Turn(v, goal, NpcBodyTurn.FollowRate * dt);
        }

        var look = v.Life.Look;
        float reach = MathF.Atan(0.3f / player.Distance) * Degrees;
        return Math.Abs(look.HeadYaw + (look.EyeX * PersonAttention.MaxEyeYaw) - player.Yaw) < reach
            && Math.Abs(look.HeadPitch - (look.EyeY * PersonAttention.MaxEyePitch) - player.Pitch) < reach * 1.3f;
    }

    [Fact]
    public void EightyPeople_CostNextToNothing()
    {
        var life = Enumerable.Range(1, 80).Select(i => new PersonLife(i)).ToList();
        var places = new PersonGazeBudget();
        var starts = new PersonReactionBudget();
        var input = new PersonGazeInput { Awake = true, Player = new PersonSight(30f, 0f, 4f), Partner = new PersonSight(-20f, 0f, 1.5f) };
        void Frames(int from, int count)
        {
            for (int f = from; f < from + count; f++)
            {
                for (int i = 0; i < life.Count; i++)
                {
                    var one = input;
                    one.Granted = life[i].Look.WantsPlayer && places.Ask(f, i, 4f, false, false);
                    life[i].Step(f / 60.0, 1f / 60f, one, NpcMoodRules.Lasting("npc.activity.strolling", false), starts);
                }
            }
        }

        Frames(0, 2000);
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        var clock = Stopwatch.StartNew();
        Frames(2000, 2000);
        double perFrame = clock.Elapsed.TotalMilliseconds / 2000;
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        _out.WriteLine($"80 people: {perFrame * 1000:0.0} microseconds a frame, {bytes / 2000.0:0} bytes a frame");
        Assert.True(perFrame < 2.0, $"{perFrame} ms a frame"); // a generous limit: the shared build machines are slow
    }
}
