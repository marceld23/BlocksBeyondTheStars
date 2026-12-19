// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4464 — settlers vary their opening line and show that they remember you. A dialogue's node 0 may carry
/// <see cref="DialogNode.PromptVariants"/> (more first-meeting lines) and <see cref="DialogNode.AgainPromptKeys"/> (lines for a
/// player this NPC has talked with before); the pick is deterministic per NPC memory key and in-game day. A <c>{player}</c>
/// becomes the name from the "known" stage on and is never shown raw. The settlers here are role-keyed (one per test
/// settlement), so two settlements are two NPC keys.
/// </summary>
public sealed class SettlerOpeningVariantTests
{
    private const string Dialog = "settler_neighbours";
    private const string Token = "{player}";

    private static readonly Lazy<GameContent> Content = new(() => TestContent.Shared);

    private static DialogNode Node0 => Content.Value.Dialogs.Single(d => d.Key == Dialog).Nodes[0];

    private static Localizer En => Content.Value.CreateLocalizer(GameLocale.English);

    private static HashSet<string> FirstMeetingTexts()
        => new[] { Node0.PromptKey }.Concat(Node0.PromptVariants).Select(k => En.Get(k)).ToHashSet(StringComparer.Ordinal);

    private static string Pid(NpcLifeWorld w) => w.Player.State.PlayerId;

    /// <summary>A plain settler two blocks east of the player, living in <paramref name="settlement"/> (its memory key).</summary>
    private static int Settler(NpcLifeWorld w, string settlement)
    {
        var p = w.Player.State.Position;
        return w.Server.AddNpcForTest(new Vector3f(p.X + 2f, w.Feet, p.Z), settlement);
    }

    /// <summary>Talks to the NPC and returns the dialogue's opening line; leaves again without a reply (nothing recorded).</summary>
    private static string Opening(NpcLifeWorld w, int npcId)
    {
        w.Server.TalkToNpcForTest(Pid(w), npcId);
        Assert.Equal((Dialog, 0), w.Server.ActiveDialogForTest(Pid(w)));
        var opened = w.Transport.Sent.Where(s => s.Conn == w.Player.ConnectionId).Select(s => s.Msg)
            .OfType<NpcDialogState>().Last(d => d.NpcId == npcId);
        w.Server.LeaveDialogForTest(Pid(w), npcId);
        return opened.Text;
    }

    // ---------------- First meeting ----------------

    [Fact]
    public void Neighbours_OpenWithDifferentLines_AllFromTheFirstMeetingSet()
    {
        using var w = new NpcLifeWorld(Content.Value, "open_neighbours");
        var first = FirstMeetingTexts();
        var said = new List<string>();
        for (int i = 0; i < 8; i++)
        {
            said.Add(Opening(w, Settler(w, "Village" + i)));
        }

        Assert.All(said, line => Assert.Contains(line, first));
        Assert.True(said.Distinct(StringComparer.Ordinal).Count() >= 2, "eight neighbours all opened with the same line");
    }

    [Fact]
    public void TheSameSettler_KeepsItsLineForTheDay_AndSaysAnotherOnSomeLaterDay()
    {
        using var w = new NpcLifeWorld(Content.Value, "open_days");
        int npc = Settler(w, "Dayville");
        string today = Opening(w, npc);
        Assert.Equal(today, Opening(w, npc));

        var later = new List<string>();
        for (int day = 1; day <= 12; day++)
        {
            w.Server.AdvanceSystemDaysForTest(1.0);
            string line = Opening(w, npc);
            Assert.Equal(line, Opening(w, npc)); // stable within each day
            later.Add(line);
        }

        Assert.Contains(later, line => line != today);
        Assert.All(later, line => Assert.Contains(line, FirstMeetingTexts())); // only left, never answered: still a stranger
    }

    // ---------------- They remember you ----------------

    [Fact]
    public void ASecondTalk_AfterARecordedFirstTalk_OpensWithAnAgainLine_WithoutTheNameForAStranger()
    {
        using var w = new NpcLifeWorld(Content.Value, "open_again");
        int npc = Settler(w, "Againville");
        Assert.Contains(Opening(w, npc), FirstMeetingTexts());

        w.Server.TalkToNpcForTest(Pid(w), npc);
        w.Server.ChooseDialogForTest(Pid(w), 0, npc); // "How is life here?" — the talk is on record now
        Assert.Contains(w.Player.State.NpcMemory.Values, r => r.Log.Count > 0);

        var nameless = Node0.AgainPromptKeys.Select(k => En.Get(k)).Where(t => !t.Contains(Token, StringComparison.Ordinal)).ToHashSet();
        for (int day = 0; day < 10; day++)
        {
            string line = Opening(w, npc);
            Assert.Contains(line, nameless); // still a stranger (standing below 10): no line that needs the name
            Assert.DoesNotContain(Token, line, StringComparison.Ordinal);
            Assert.DoesNotContain(w.Player.State.Name, line, StringComparison.Ordinal);
            w.Server.AdvanceSystemDaysForTest(1.0);
        }
    }

    [Fact]
    public void AKnownPlayer_SeesTheirNameFilledIn_NeverTheRawToken()
    {
        using var w = new NpcLifeWorld(Content.Value, "open_known");
        int npc = Settler(w, "Knownville");
        w.Server.TalkToNpcForTest(Pid(w), npc);
        w.Server.ChooseDialogForTest(Pid(w), 0, npc);
        var rel = Assert.Single(w.Player.State.NpcMemory.Values, r => r.Log.Count > 0);
        rel.Value = 20; // "known"
        w.Player.State.Milestones.Add("dialog:settler_crystal_gift:done"); // the once-only "known" talk ahead of the smalltalk

        string name = w.Player.State.Name;
        var again = Node0.AgainPromptKeys.Select(k => En.Get(k).Replace(Token, name, StringComparison.Ordinal)).ToHashSet();
        var said = new List<string>();
        for (int day = 0; day < 16; day++)
        {
            said.Add(Opening(w, npc));
            w.Server.AdvanceSystemDaysForTest(1.0);
        }

        Assert.All(said, line => Assert.Contains(line, again));
        Assert.All(said, line => Assert.DoesNotContain(Token, line, StringComparison.Ordinal));
        Assert.Contains(said, line => line.Contains(name, StringComparison.Ordinal));
    }

    [Fact]
    public void MeetingNeedsAnOwnLoggedInteraction_TheSharedFloorAndAnEmptyEntryDoNotCount()
    {
        const string person = "settle_1#bed@1.2.3:settler";
        var p = new PlayerState();
        p.NpcMemory["settle_1:settler"] = new NpcRelationship { Value = 30, Log = { new NpcInteraction() } };
        Assert.False(SvGameServer.HasMetNpcForTest(p, person)); // the old shared role entry is a floor, not a meeting

        p.NpcMemory[person] = new NpcRelationship { Value = 3 }; // a hello or a festival made an entry, no word exchanged
        Assert.False(SvGameServer.HasMetNpcForTest(p, person));

        p.NpcMemory[person].Log.Add(new NpcInteraction { Kind = NpcInteractionKind.Dialog });
        Assert.True(SvGameServer.HasMetNpcForTest(p, person));
        Assert.False(SvGameServer.HasMetNpcForTest(p, string.Empty));
    }

    // ---------------- Helpers ----------------

    [Theory]
    [InlineData("{player}! Good to see you again.", "Good to see you again.")]
    [InlineData("Hello again, {player}! What brings you back?", "Hello again! What brings you back?")]
    [InlineData("Look who's here — {player}! All good?", "Look who's here! All good?")]
    [InlineData("Oh, {player}, nice to see you.", "Oh, nice to see you.")]
    [InlineData("Hi {player} how are you?", "Hi how are you?")]
    [InlineData("No token here.", "No token here.")]
    public void TheNameToken_IsStrippedCleanly(string line, string expected)
        => Assert.Equal(expected, SvGameServer.StripPlayerTokenForTest(line));

    [Fact]
    public void ThePick_IsStableAndInRange()
    {
        for (long day = 0; day < 20; day++)
        {
            int i = SvGameServer.DialogOpeningIndexForTest("settle_9:settler", day, 8);
            Assert.InRange(i, 0, 7);
            Assert.Equal(i, SvGameServer.DialogOpeningIndexForTest("settle_9:settler", day, 8));
        }

        Assert.Equal(0, SvGameServer.DialogOpeningIndexForTest("settle_9:settler", 3, 1));
    }

    // ---------------- Content ----------------

    [Fact]
    public void TheSettlerTalk_HasEightOpeners_AndSixAgainLines_ShortAndKidFriendly_InBothLanguages()
    {
        Assert.Equal(7, Node0.PromptVariants.Count);
        Assert.Equal(6, Node0.AgainPromptKeys.Count);
        foreach (var locale in new[] { GameLocale.English, GameLocale.German })
        {
            var loc = Content.Value.CreateLocalizer(locale);
            foreach (string key in new[] { Node0.PromptKey }.Concat(Node0.PromptVariants).Concat(Node0.AgainPromptKeys))
            {
                Assert.True(loc.Has(key), $"{locale}: missing '{key}'");
                string text = loc.Get(key);
                Assert.True(text.Length <= 110, $"{locale}: '{key}' is {text.Length} characters long");
                Assert.True(text.Replace(Token, string.Empty, StringComparison.Ordinal).IndexOf('{') < 0, $"{locale}: '{key}' has another token");
                Assert.True(locale == GameLocale.English || text != En.Get(key), $"{locale}: '{key}' reads the English text");
            }

            Assert.All(new[] { Node0.PromptKey }.Concat(Node0.PromptVariants),
                k => Assert.DoesNotContain(Token, loc.Get(k), StringComparison.Ordinal)); // a first meeting knows no name
            Assert.True(Node0.AgainPromptKeys.Count(k => !loc.Get(k).Contains(Token, StringComparison.Ordinal)) >= 3,
                $"{locale}: a stranger needs at least three again-lines without the name");
        }
    }

    [Fact]
    public void EveryDialogueWithAgainLines_KeepsOneWithoutTheName_ForStrangers()
    {
        foreach (var d in Content.Value.Dialogs.Where(d => d.Nodes.Count > 0 && d.Nodes[0].AgainPromptKeys.Count > 0))
        {
            foreach (var locale in new[] { GameLocale.English, GameLocale.German })
            {
                var loc = Content.Value.CreateLocalizer(locale);
                Assert.Contains(d.Nodes[0].AgainPromptKeys, k => !loc.Get(k).Contains(Token, StringComparison.Ordinal));
            }
        }
    }

    [Fact]
    public void Validation_FlagsVariantsOnALaterNode_EmptyAndDoubledOpenings()
    {
        var d = new DialogDefinition
        {
            Key = "t",
            Nodes =
            {
                new DialogNode { PromptKey = "a", PromptVariants = { "b", "a", "" }, AgainPromptKeys = { "b" } },
                new DialogNode { PromptKey = "c", AgainPromptKeys = { "d" } },
            },
        };
        var problems = d.OpeningProblems().ToList();
        Assert.Contains(problems, x => x.Contains("node 1", StringComparison.Ordinal));
        Assert.Contains(problems, x => x.Contains("empty", StringComparison.Ordinal));
        Assert.Equal(2, problems.Count(x => x.Contains("twice", StringComparison.Ordinal)));
        Assert.Empty(Content.Value.Dialogs.SelectMany(x => x.OpeningProblems()));
    }
}
