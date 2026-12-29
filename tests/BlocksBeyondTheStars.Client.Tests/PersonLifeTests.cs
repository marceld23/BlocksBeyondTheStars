// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Client.People;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4781: the right face at the right moment.</summary>
public sealed class PersonLifeTests
{
    private static readonly PersonGazeInput Awake = new() { Awake = true };

    [Theory]
    [InlineData("How are you?", LineTone.Question)]
    [InlineData("¿Cómo estás?", LineTone.Question)]
    [InlineData("元気ですか？", LineTone.Question)]
    [InlineData("„Wie geht es dir?“", LineTone.Question)]
    [InlineData("Comment ça va ?", LineTone.Question)]
    [InlineData("What?!", LineTone.Question)]
    [InlineData("Well...", LineTone.Dots)]
    [InlineData("Nun ja…", LineTone.Dots)]
    [InlineData("那个。。。", LineTone.Dots)]
    [InlineData("Hello! The shop is open.", LineTone.Lively)]
    [InlineData("你好！", LineTone.Lively)]
    [InlineData("The shop is open.", LineTone.Plain)]
    [InlineData("Why? Because.", LineTone.Plain)]
    [InlineData("", LineTone.Plain)]
    [InlineData(null, LineTone.Plain)]
    public void The_end_of_a_line_says_how_it_is_meant_in_every_language(string? line, LineTone tone)
        => Assert.Equal(tone, NpcReactionRules.ToneOf(line));

    [Fact]
    public void The_numbers_of_the_marks_are_the_faces()
    {
        foreach (var name in LineFaces.All.Where(n => n is not ("no" or "sorry")))
        {
            Assert.Equal(name, ((FaceMood)LineFaces.Of(name)).ToString().ToLowerInvariant());
        }

        Assert.False(Enum.IsDefined((FaceMood)LineFaces.No));
        Assert.False(Enum.IsDefined((FaceMood)LineFaces.Sorry));
    }

    [Fact]
    public void A_greeting_smiles_and_a_welcome_beams()
    {
        var hello = NpcReactionRules.Greeting(NpcGreetingKinds.Passing, NpcGestures.Wave, "Hello.", 0, child: false);
        Assert.Equal((FaceMood.Smile, FaceMood.Surprised), (hello.First.Face.Mood, hello.First.Face.Brows));
        Assert.False(hello.AtOnce);
        Assert.True(NpcReactionRules.Greeting(NpcGreetingKinds.Addressed, 0, "Hello.", 0, false).AtOnce);

        var back = NpcReactionRules.Greeting(NpcGreetingKinds.Welcome, 0, "There you are.", 0, false);
        Assert.Equal((FaceMood.Joy, FaceMood.Smile), (back.First.Face.Mood, back.Then.Face.Mood));
        Assert.Equal(FaceMood.Joy, NpcReactionRules.Greeting(NpcGreetingKinds.Cheer, 0, "Hooray!", 0, false).First.Face.Mood);
    }

    [Fact]
    public void A_shot_surprises_and_then_annoys_and_nobody_is_ever_afraid_or_sad()
    {
        var adult = NpcReactionRules.Greeting(NpcGreetingKinds.Alert, NpcGestures.HandsUp, "Hey!", 0, child: false);
        Assert.Equal((FaceMood.Surprised, FaceMood.Annoyed), (adult.First.Face.Mood, adult.Then.Face.Mood));
        Assert.True(adult.Then.Seconds <= 1f);
        Assert.Equal(FaceMood.Smile, NpcReactionRules.Startled(child: true).Then.Face.Mood);
        Assert.Equal(adult.First.Face.Mood, NpcReactionRules.Gesture(NpcGestures.HandsUp, false).First.Face.Mood);

        // Without a mark in the data no line, gesture or trade makes a sad face, and only a refusal looks worried.
        for (byte kind = 0; kind < 9; kind++)
        {
            for (byte gesture = 0; gesture < 13; gesture++)
            {
                foreach (string text in new[] { "", "Yes.", "Yes!", "Yes?", "Yes..." })
                {
                    foreach (var r in new[] { NpcReactionRules.Greeting(kind, gesture, text, 0, gesture % 2 == 0), NpcReactionRules.Gesture(gesture, false), NpcReactionRules.Dialogue(text, 0, kind == 0) })
                    {
                        Assert.DoesNotContain(r.First.Face.Mood, new[] { FaceMood.Sad, FaceMood.Worried });
                        Assert.DoesNotContain(r.Then.Face.Mood, new[] { FaceMood.Sad, FaceMood.Worried });
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData("Yes, of course.", 0, false, HeadMove.Nod, FaceMood.Neutral, false)]
    [InlineData("With pleasure!", 0, false, HeadMove.Nod, FaceMood.Smile, false)]
    [InlineData("And you?", 0, false, HeadMove.None, FaceMood.Curious, true)]
    [InlineData("Hm...", 0, false, HeadMove.None, FaceMood.Thinking, false)]
    [InlineData("Come back tomorrow!", LineFaces.No, false, HeadMove.SlowShake, FaceMood.Neutral, false)]
    [InlineData("Your bag is full.", LineFaces.Sorry, false, HeadMove.SlowShake, FaceMood.Worried, false)]
    [InlineData("Hello there.", 0, true, HeadMove.None, FaceMood.Smile, false)]
    public void The_head_goes_with_the_words_in_the_dialogue_window(string text, byte mark, bool opening, HeadMove move, FaceMood mood, bool tilts)
    {
        var r = NpcReactionRules.Dialogue(text, mark, opening);
        Assert.True(r.AtOnce);
        Assert.Equal((move, mood, tilts), (r.First.Move, r.First.Face.Mood, r.First.Tilts));
        Assert.Equal(0f, r.Then.Seconds);
    }

    [Fact]
    public void An_answer_and_the_question_after_it_are_two_things()
    {
        var r = NpcReactionRules.Dialogue("I will tell him!\n\nAnything else?", 0, opening: false);
        Assert.Equal((HeadMove.Nod, FaceMood.Smile), (r.First.Move, r.First.Face.Mood));
        Assert.Equal((HeadMove.None, FaceMood.Curious, true), (r.Then.Move, r.Then.Face.Mood, r.Then.Tilts));
    }

    [Fact]
    public void What_somebody_does_gives_the_face_that_lasts()
    {
        Assert.Equal(FaceMood.Smile, NpcMoodRules.Lasting("npc.activity.playing", false).Mood);
        Assert.Equal(FaceMood.Focused, NpcMoodRules.Lasting("npc.activity.in_class", false).Mood);
        Assert.Equal((FaceMood.Tired, FaceMood.Worried), (NpcMoodRules.Lasting("npc.activity.sick", false).Mood, NpcMoodRules.Lasting("npc.activity.sick", false).Brows));
        Assert.Equal(FaceMood.Neutral, NpcMoodRules.Lasting("npc.activity.strolling", false).Mood);
        Assert.Equal(FaceMood.Tired, NpcMoodRules.Lasting("npc.activity.strolling", true).Mood);
        Assert.Equal(FaceMood.Neutral, NpcMoodRules.Lasting("npc.activity.night_watch", true).Mood);
        Assert.Equal(FaceMood.Neutral, NpcMoodRules.Lasting("", false).Mood);

        Assert.False(NpcMoodRules.Late(0.5f, 0f));
        Assert.True(NpcMoodRules.Late(0.95f, 1f));
        Assert.True(NpcMoodRules.Late(0.1f, 1f));
        Assert.NotEqual(NpcMoodRules.Late(0.84f, 0f), NpcMoodRules.Late(0.84f, 1f)); // not the whole village at once
    }

    /// <summary>Every activity the server can name is thought of: a new one fails here until somebody has said what face it has.</summary>
    [Fact]
    public void No_activity_is_forgotten()
    {
        string[] customers = { "trading", "selling" }, viewers = { "streaming" };
        string[] ownTime =
        {
            "sleeping", "resting", "visiting", "train_trip", "wandering", "exploring", "shopping", "watching_animals", "warming", "looking_out",
            "strolling", "sheltering", "to_school", "posing",
        };
        string[] onDuty = { "patrolling", "night_watch", "rounds" };
        var work = NpcProfessions.All.Select(p => p.ActivityKey).Concat(CityPosts.All.Select(p => p.ActivityKey))
            .Concat(TestContent.Shared.Lodges.Select(l => l.ActivityKey)).Select(k => k["npc.activity.".Length..]).ToHashSet();
        Assert.True(work.Count > 12);
        Assert.All(work.Except(customers).Except(viewers), a => Assert.True(NpcMoodRules.Lasting("npc.activity." + a, true).Mood == FaceMood.Focused, a));
        Assert.All(customers.Concat(onDuty), a => Assert.Equal(FaceMood.Neutral, NpcMoodRules.Lasting("npc.activity." + a, true).Mood));
        Assert.All(viewers, a => Assert.Equal(FaceMood.Smile, NpcMoodRules.Lasting("npc.activity." + a, true).Mood));

        // All the others the texts know have a face of their own, or are free time: rested by day, tired at night.
        const string prefix = "npc.activity.";
        var texts = BlocksBeyondTheStars.Shared.Content.ContentLoader.ParseLocaleTable(System.IO.File.ReadAllText(System.IO.Path.Combine(ClientTestPaths.DataDir(), "locales", "en.json")));
        var all = texts.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k[prefix.Length..]).ToList();
        Assert.True(all.Count > 40);
        foreach (string a in all.Except(customers).Except(onDuty).Except(ownTime))
        {
            Assert.True(NpcMoodRules.Lasting(prefix + a, false).Mood != FaceMood.Neutral, $"no face for {a}");
        }
    }

    [Theory]
    [InlineData(0.016f)]
    [InlineData(0.25f)]
    public void The_resting_face_comes_back_and_changes_rarely(float dt)
    {
        var p = new PersonLife(5);
        var starts = new PersonReactionBudget();
        double now = 0;
        void Run(double seconds, FaceMood resting)
        {
            for (double end = now + seconds; now < end; now += dt)
            {
                p.Step(now, dt, Awake, new PersonFace(resting), starts);
            }
        }

        Run(1, FaceMood.Focused);
        Assert.Equal(FaceMood.Focused, p.Face.Mood);
        Run(3, FaceMood.Smile);
        Assert.Equal(FaceMood.Focused, p.Face.Mood);
        p.React(NpcReactionRules.Startled(false), now);
        Run(1, FaceMood.Smile);
        Assert.Equal(FaceMood.Surprised, p.Face.Mood);
        p.React(NpcReactionRules.PassingNod, now); // less important: dropped
        Run(1.2, FaceMood.Smile);
        Assert.Equal(FaceMood.Annoyed, p.Face.Mood);
        Run(2, FaceMood.Smile);
        Assert.Equal((ReactionRank.None, FaceMood.Focused), (p.Reacts, p.Face.Mood));
        Run(5, FaceMood.Smile);
        Assert.Equal(FaceMood.Smile, p.Face.Mood);
    }

    [Theory]
    [InlineData(0.005f)]
    [InlineData(0.016f)]
    [InlineData(0.25f)]
    public void At_most_three_faces_change_in_a_second_in_a_crowd(float dt)
    {
        var people = Enumerable.Range(1, 30).Select(i => new PersonLife(i * 7919)).ToList();
        var starts = new PersonReactionBudget();
        var began = new List<double>();
        double now = 10;
        foreach (var p in people)
        {
            p.React(NpcReactionRules.Startled(false), now);
        }

        for (; now < 14; now += dt)
        {
            foreach (var p in people)
            {
                var before = p.Reacts;
                p.Step(now, dt, Awake, default, starts);
                if (before == ReactionRank.None && p.Reacts != ReactionRank.None)
                {
                    began.Add(now);
                }
            }
        }

        Assert.InRange(began.Count, 3, 6); // who had to wait for more than a second lets it go
        Assert.All(began, t => Assert.True(began.Count(o => o >= t && o < t + 0.999) <= PersonReactionBudget.PerSecond));

        // The one who talks to the player never waits.
        people[0].React(NpcReactionRules.TradeRefused, now);
        for (int i = 0; i < 4; i++)
        {
            starts.Start(now);
        }

        people[0].Step(now, dt, Awake, default, starts);
        Assert.Equal(FaceMood.Worried, people[0].Face.Mood);
    }

    [Fact]
    public void Two_who_chat_nod_think_and_part()
    {
        for (int seed = 1; seed < 30; seed++)
        {
            var listener = new PersonLife(seed);
            var starts = new PersonReactionBudget();
            var input = Awake with { Partner = new PersonSight(10f, 0f, 1.5f) };
            listener.Chats(4, 9, speaks: false, "Did the trader land?", 0);
            bool thought = false;
            int nods = 0;
            float before = 0f;
            for (double now = 0; now < 6; now += 0.02)
            {
                listener.Step(now, 0.02f, input, default, starts);
                thought |= listener.Face.Mood == FaceMood.Thinking;
                float nod = listener.LookPitch - listener.Look.LookPitch;
                nods += nod > 0f && before <= 0f ? 1 : 0;
                before = nod;
                Assert.Equal(now < 4.4 ? 9 : listener.Partner, listener.Partner);
            }

            Assert.Equal(0, listener.Partner);
            Assert.True(thought, "a question makes one think");
            Assert.Equal(2, nods); // once at the line, once at the end
            Assert.False(listener.TakeNod()); // the figure's own nod comes with a sound
        }
    }

    [Fact]
    public void A_no_shakes_the_head_slowly_and_a_question_tilts_it()
    {
        var p = new PersonLife(3);
        var starts = new PersonReactionBudget();
        p.React(NpcReactionRules.TradeRefused, 0);
        float left = 0f, right = 0f;
        for (double now = 0; now < 1.3; now += 0.02)
        {
            p.Step(now, 0.02f, Awake with { Walking = true }, default, starts);
            left = float.IsNaN(p.LookYaw) ? left : Math.Min(left, p.LookYaw);
            right = float.IsNaN(p.LookYaw) ? right : Math.Max(right, p.LookYaw);
        }

        Assert.True(left < -10f && right > 10f);
        Assert.True(float.IsNaN(p.LookYaw), "then the head is free again");

        p.React(NpcReactionRules.Dialogue("And you?", 0, false), 5);
        p.Step(5, 0.02f, Awake, default, starts);
        Assert.Equal(PersonLife.TiltDegrees, Math.Abs(p.Tilt));
    }

    [Fact]
    public void Somebody_asleep_shows_nothing()
    {
        var p = new PersonLife(3);
        p.React(NpcReactionRules.TradeDone, 0);
        p.Step(0, 0.02f, default, default, new PersonReactionBudget());
        Assert.True(float.IsNaN(p.LookYaw));
        Assert.Equal((ReactionRank.None, 0f, 0f, 0f), (p.Reacts, p.Tilt, p.Look.EyeX, p.LookPitch));
    }

    [Fact]
    public void The_feet_step_when_the_body_turns_fast_enough()
    {
        Assert.Equal(0f, TurnSteps.Speed(0f));
        Assert.Equal(0f, TurnSteps.Speed(-30f));
        Assert.Equal(0f, TurnSteps.Speed(float.NaN));
        Assert.True(TurnSteps.Speed(-143f) > TurnSteps.Speed(50f));
        Assert.InRange(TurnSteps.Speed(1000f), 0.5f, 0.8f);
    }

    [Fact]
    public void A_player_smiles_with_a_wave_and_beams_with_a_dance()
    {
        Assert.Equal(FaceMood.Smile, EmoteMoods.For(PlayerEmotes.Wave).Mood);
        Assert.Equal(FaceMood.Joy, EmoteMoods.For(PlayerEmotes.Dance).Mood);
        Assert.Equal(FaceMood.Joy, EmoteMoods.For(PlayerEmotes.Cheer).Mood);
        Assert.Equal(0f, EmoteMoods.For(PlayerEmotes.Point).Seconds);
    }
}
