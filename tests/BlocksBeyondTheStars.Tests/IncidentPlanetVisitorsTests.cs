// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4406 — the two alien visitors an English class designed, as rare planet incidents. <c>ml11_visit</c> (#4408): ML11
/// stands 60–150 blocks away, asks for food this world's plants give (bananas first where they grow), takes it all at
/// once or nothing, pays the present and the knowledge once (the knowledge also to a helper nearby) and leaves with a
/// pop. <c>zorby_hide</c> (#4409): hide-and-seek in three rounds — a dash, a flight, invisible — in which Zorby is out of
/// the world while it moves or hides, and the reward comes once after the third find. Both speak English to a player of
/// any language (#4410), with VEGA's note in that player's language, and the spoken lines are the same English text in
/// every locale file.
/// </summary>
public sealed class IncidentPlanetVisitorsTests
{
    // ------------------------------------------------------------------------------------------ ML11

    [Fact]
    public void Ml11_StandsAlone_AndIsMarked_AndAsksForFoodThisWorldGrows()
    {
        using var w = new IncidentTestWorld("inc_ml11_start");
        var a = w.OnFoot("Ada");

        string id = w.Server.StartIncidentForTest(a, SvGameServer.Ml11VisitKey)!;

        Assert.NotNull(id);
        var inc = w.Server.OpenIncidentsForTest.Single();
        var npc = Assert.Single(inc.Npcs);
        Assert.Equal((SvGameServer.Ml11Name, IncidentWire.Ml11Look, SvGameServer.Ml11RoleKey), (npc.Name, npc.Look, npc.NameKey));
        Assert.Equal((SvGameServer.Ml11Size, SvGameServer.Ml11SkinRgb, SvGameServer.Ml11SuitRgb), (npc.Size, npc.SkinRgb, npc.OutfitRgb));
        Assert.False(npc.IsRobot);
        Assert.InRange(IncidentPlanetTumbliTests.FlatDistance(w, a.State.Position, inc.Site), 55.0, 155.0);
        Assert.Contains(w.Server.VisibleMarkersForTest("Ada"), m => m.Id == "incident:" + id);
        Assert.Equal(SvGameServer.Ml11Chip, w.Server.ObjectiveKeyForTest("Ada"));
        Assert.Single(w.Transport.Lines(a, SvGameServer.Ml11StartLine));
        Assert.Equal("flora_drop", Need(inc).Requires);
    }

    [Fact]
    public void Ml11_DoesNotCome_WhereNothingEdibleGrows()
    {
        using var w = new IncidentTestWorld("inc_ml11_barren");
        var a = w.OnFoot("Ada");
        w.Server.SetWishFloraForTest(noPlants: true, toxicPlants: false);

        Assert.Null(w.Server.StartIncidentForTest(a, SvGameServer.Ml11VisitKey));
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.DoesNotContain(w.Server.NpcRosterForTest(), n => n.Name == SvGameServer.Ml11Name);
    }

    [Fact]
    public void Ml11_AsksForBananas_WhereBananasGrow()
    {
        using var w = new IncidentTestWorld("inc_ml11_banana", c => c.StartPlanet = "jungle");
        var a = w.OnFoot("Ada");

        for (int run = 0; run < 4; run++)
        {
            string id = w.Server.StartIncidentForTest(a, SvGameServer.Ml11VisitKey)!;
            Assert.NotNull(id);
            Assert.Equal(SvGameServer.Ml11BananaItem, Need(w.Server.OpenIncidentsForTest.Single()).Items[0].Item);
            w.Server.EndIncidentForTest(id, completed: false);
        }
    }

    [Fact]
    public void Ml11_APartialHandOver_TakesNothing()
    {
        using var w = new IncidentTestWorld("inc_ml11_partial");
        var a = w.OnFoot("Ada");
        var inc = StartMl11(w, a);
        var need = Need(inc).Items;
        Empty(a, need);
        Give(a, new[] { new ItemAmount(need[0].Item, need[0].Count - 1) });
        int before = a.State.Inventory.CountOf(need[0].Item);

        TalkAndAnswer(w, a, inc.Npcs[0], 0);

        Assert.Equal(before, a.State.Inventory.CountOf(need[0].Item));
        Assert.Equal(0, inc.Stage);
        Assert.False(a.State.StepProgress.ContainsKey("incident:" + SvGameServer.Ml11VisitKey));
        var closing = w.Transport.To<NpcDialogState>(a).Last();
        Assert.True(closing.End);
        Assert.StartsWith(English(SvGameServer.Ml11SayMissing), closing.Text);
    }

    [Fact]
    public void Ml11_TheFullHandOver_PaysOnce_HelpsTheNeighbour_AndItLeavesWithAPop()
    {
        using var w = new IncidentTestWorld("inc_ml11_full");
        var a = w.OnFoot("Ada");
        var b = w.OnFoot("Bo");
        var c = w.OnFoot("Cy");
        var inc = StartMl11(w, a);
        var ml11 = inc.Npcs[0];
        var need = Need(inc).Items;
        Empty(a, need);
        Give(a, need);
        b.State.Position = new Vector3f(ml11.Pos.X + 4f, ml11.Pos.Y, ml11.Pos.Z);
        var gift = inc.Def.Gifts[int.Parse(inc.Vars["gift"], CultureInfo.InvariantCulture)];
        int saplings = a.State.Inventory.CountOf("sapling_fruit_banana");
        int ka = a.State.KnowledgePoints, kb = b.State.KnowledgePoints, kc = c.State.KnowledgePoints;

        TalkAndAnswer(w, a, ml11, 0);

        Assert.Equal(0, a.State.Inventory.CountOf(need[0].Item));
        Assert.Equal("sapling_fruit_banana", gift[0].Item);
        Assert.Equal(saplings + gift[0].Count, a.State.Inventory.CountOf("sapling_fruit_banana"));
        Assert.Equal(ka + inc.Def.Knowledge, a.State.KnowledgePoints);
        Assert.Equal(kb + inc.Def.Knowledge, b.State.KnowledgePoints);
        Assert.Equal(kc, c.State.KnowledgePoints);
        Assert.Contains(w.Transport.To<SoundFx>(a), fx => fx.SoundId == SvGameServer.Ml11ThanksSound);

        Give(a, need);
        TalkAndAnswer(w, a, ml11, 0); // a second hand-over takes and pays nothing
        Assert.Equal(ka + inc.Def.Knowledge, a.State.KnowledgePoints);
        Assert.Equal(need[0].Count, a.State.Inventory.CountOf(need[0].Item));

        w.Server.AdvanceUptimeForTest(SvGameServer.Ml11ByeDelay + 0.5);
        w.Server.TickIncidentsForTest();
        Assert.Contains(w.Transport.To<NpcGreeting>(a), g => g.Text == English(SvGameServer.Ml11SayBye));
        Assert.Single(w.Server.OpenIncidentsForTest);

        w.Server.AdvanceUptimeForTest(SvGameServer.Ml11LeaveDelay);
        w.Server.TickIncidentsForTest();
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.DoesNotContain(w.Server.NpcRosterForTest(), n => n.Name == SvGameServer.Ml11Name);
        Assert.Contains(w.Transport.To<WorldFx>(a), fx => fx.Kind == IncidentWire.VisitorPopFx);
        Assert.Single(w.Transport.Lines(a, SvGameServer.Ml11GoneLine));
    }

    [Fact]
    public void Ml11_SaysHelloOnce_ToAPlayerWhoComesClose_AndVegaKnowsItsLanguage()
    {
        using var w = new IncidentTestWorld("inc_ml11_hello");
        var a = w.OnFoot("Ada");
        var inc = StartMl11(w, a);
        var ml11 = inc.Npcs[0];

        w.Server.TickIncidentsForTest();
        Assert.Empty(w.Transport.Lines(a, SvGameServer.Ml11SeenLine)); // still far away

        a.State.Position = new Vector3f(ml11.Pos.X + 5f, ml11.Pos.Y, ml11.Pos.Z);
        w.Server.TickIncidentsForTest();
        w.Server.TickIncidentsForTest();

        Assert.Single(w.Transport.Lines(a, SvGameServer.Ml11SeenLine));
        var hello = Assert.Single(w.Transport.To<NpcGreeting>(a), g => g.NpcId == ml11.Id);
        Assert.Equal((English(SvGameServer.Ml11SayHello), NpcGestures.Wave), (hello.Text, hello.Gesture));
        Assert.Single(w.Transport.To<SoundFx>(a), fx => fx.SoundId == SvGameServer.Ml11HelloSound);
    }

    // ------------------------------------------------------------------------------------------ Zorby

    [Fact]
    public void Zorby_StandsAlone_AndIsMarked_AndOffersToPlay()
    {
        using var w = new IncidentTestWorld("inc_zorby_start");
        var a = w.OnFoot("Ada");

        string id = w.Server.StartIncidentForTest(a, SvGameServer.ZorbyHideKey)!;

        Assert.NotNull(id);
        var inc = w.Server.OpenIncidentsForTest.Single();
        var npc = Assert.Single(inc.Npcs);
        Assert.Equal((SvGameServer.ZorbyName, IncidentWire.ZorbyLook, SvGameServer.ZorbyRoleKey), (npc.Name, npc.Look, npc.NameKey));
        Assert.Equal((SvGameServer.ZorbySize, SvGameServer.ZorbySkinRgb), (npc.Size, npc.SkinRgb));
        Assert.InRange(IncidentPlanetTumbliTests.FlatDistance(w, a.State.Position, inc.Site), 55.0, 155.0);
        Assert.Equal(SvGameServer.ZorbyChipMeet, w.Server.ObjectiveKeyForTest("Ada"));
        Assert.Single(w.Transport.Lines(a, SvGameServer.ZorbyStartLine));

        a.State.Position = npc.Pos;
        w.Deliver(a, new TalkToNpcIntent { NpcId = npc.Id });
        var panel = w.Transport.To<NpcDialogState>(a).Last();
        Assert.Equal(2, panel.Choices.Length);
        Assert.False(panel.End);

        w.Deliver(a, new NpcDialogChoiceIntent { ChoiceIndex = 1, NpcId = npc.Id }); // not now
        Assert.Equal(SvGameServer.ZorbyStageMeeting, inc.Stage);
        Assert.Single(inc.Npcs);
    }

    [Fact]
    public void Zorby_PlaysThreeRounds_IsGoneWhileItMovesOrHides_AndPaysOnceAfterTheThirdFind()
    {
        using var w = new IncidentTestWorld("inc_zorby_game");
        var a = w.OnFoot("Ada");
        var b = w.OnFoot("Bo");
        var inc = StartZorby(w, a);
        int ka = a.State.KnowledgePoints, kb = b.State.KnowledgePoints;
        TalkAndAnswer(w, a, inc.Npcs[0], 0); // let's play
        Assert.Equal(SvGameServer.ZorbyStageBetween, inc.Stage);

        // Round 1: the dash.
        var from = inc.Npcs[0].Pos;
        Step(w, SvGameServer.ZorbyPlayDelay); // the announcement
        Assert.Contains(w.Transport.To<NpcGreeting>(a), g => g.Text == English(SvGameServer.ZorbySayGoFast));
        Step(w, SvGameServer.ZorbyAnnounceDelay); // it goes
        Assert.Empty(inc.Npcs);
        Assert.DoesNotContain(w.Server.NpcRosterForTest(), n => n.Name == SvGameServer.ZorbyName);
        var dash = w.Transport.To<WorldFx>(a).Single(fx => fx.Kind == IncidentWire.VisitorDashFx);
        Assert.InRange(IncidentPlanetTumbliTests.FlatDistance(w, from, new Vector3f(dash.ToX, dash.ToY, dash.ToZ)), 7.0, 33.0);
        Assert.Equal(SvGameServer.ZorbyChipFind, w.Server.ObjectiveKeyForTest("Ada"));
        Step(w, SvGameServer.ZorbyDashSeconds); // it stands at the new place
        Assert.Equal(new Vector3f(dash.ToX, dash.ToY, dash.ToZ), Assert.Single(inc.Npcs).Pos);
        FindIt(w, a, inc);
        Assert.Contains(w.Transport.To<NpcGreeting>(a), g => g.Text == English(SvGameServer.ZorbySayFound));
        Assert.Equal(ka, a.State.KnowledgePoints);

        // Round 2: the flight.
        Step(w, SvGameServer.ZorbyPlayDelay);
        Step(w, SvGameServer.ZorbyAnnounceDelay);
        Assert.Empty(inc.Npcs);
        Assert.Single(w.Transport.To<WorldFx>(a), fx => fx.Kind == IncidentWire.VisitorFlyFx);
        Step(w, SvGameServer.ZorbyFlySeconds);
        Assert.Single(inc.Npcs);
        FindIt(w, a, inc);

        // Round 3: invisible — nobody stands there; sparkles and a giggle give the place away; coming close finds it.
        Step(w, SvGameServer.ZorbyPlayDelay);
        Step(w, SvGameServer.ZorbyAnnounceDelay);
        Assert.Equal(SvGameServer.ZorbyStageHidden, inc.Stage);
        Assert.Empty(inc.Npcs);
        int pops = w.Transport.To<WorldFx>(a).Count(fx => fx.Kind == IncidentWire.VisitorPopFx);
        Step(w, SvGameServer.ZorbyHintGap);
        Assert.True(w.Transport.To<WorldFx>(a).Count(fx => fx.Kind == IncidentWire.VisitorPopFx) > pops, "a sparkle hint");
        Assert.Contains(w.Transport.To<SoundFx>(a), fx => fx.SoundId == SvGameServer.ZorbyGiggleSound);
        Assert.Empty(inc.Npcs);

        b.State.Position = Spot(inc); // the helper stands right there
        a.State.Position = Spot(inc);
        w.Server.TickIncidentsForTest();

        Assert.Single(inc.Npcs); // it popped back into view
        Assert.Equal(SvGameServer.ZorbyStageLeaving, inc.Stage);
        Assert.Contains(w.Transport.To<NpcGreeting>(a), g => g.Text == English(SvGameServer.ZorbySayWin));
        Assert.Equal(1, a.State.StepProgress["incident:" + SvGameServer.ZorbyHideKey]);
        Assert.Equal(ka + inc.Def.Knowledge, a.State.KnowledgePoints);
        Assert.Equal(kb + inc.Def.Knowledge, b.State.KnowledgePoints);

        // It says goodbye and flies off into the sky.
        Step(w, SvGameServer.ZorbyByeDelay);
        Assert.Contains(w.Transport.To<NpcGreeting>(a), g => g.Text == English(SvGameServer.ZorbySayBye));
        Step(w, SvGameServer.ZorbyLeaveDelay);
        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.DoesNotContain(w.Server.NpcRosterForTest(), n => n.Name == SvGameServer.ZorbyName);
        var away = w.Transport.To<WorldFx>(a).Last(fx => fx.Kind == IncidentWire.VisitorFlyFx);
        Assert.True(away.ToY - away.Y > 20f, "the last flight goes up into the sky");
        Assert.Equal(ka + inc.Def.Knowledge, a.State.KnowledgePoints); // paid once
    }

    [Fact]
    public void Zorby_TalkingToItWhileItWaitsToBeFound_FindsIt()
    {
        using var w = new IncidentTestWorld("inc_zorby_talk_finds");
        var a = w.OnFoot("Ada");
        var inc = StartZorby(w, a);
        TalkAndAnswer(w, a, inc.Npcs[0], 0);
        Step(w, SvGameServer.ZorbyPlayDelay);
        Step(w, SvGameServer.ZorbyAnnounceDelay);
        Step(w, SvGameServer.ZorbyDashSeconds);
        Assert.Equal(SvGameServer.ZorbyStageStanding, inc.Stage);
        var zorby = Assert.Single(inc.Npcs);

        a.State.Position = new Vector3f(zorby.Pos.X + 2f, zorby.Pos.Y, zorby.Pos.Z + 4f); // in talking reach, outside the find range
        w.Deliver(a, new TalkToNpcIntent { NpcId = zorby.Id });

        Assert.Equal(SvGameServer.ZorbyStageBetween, inc.Stage);
    }

    [Fact]
    public void EveryoneLeavingThePlanet_TakesTheVisitorsAway()
    {
        using var w = new IncidentTestWorld("inc_visitors_leave");
        var a = w.OnFoot("Ada");
        string body = a.CurrentLocationId;
        StartZorby(w, a);

        w.Fly(a);
        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.True(w.Server.ActivateWorldForTest(body));
        Assert.DoesNotContain(w.Server.NpcRosterForTest(), n => n.Name == SvGameServer.ZorbyName);
    }

    // ------------------------------------------------------------------------------------------ English only (#4410)

    [Fact]
    public void BothVisitors_SpeakEnglish_ToAGermanPlayer_WithVegasNoteInGerman()
    {
        using var w = new IncidentTestWorld("inc_visitors_english");
        var a = w.OnFoot("Ada");
        a.Locale = "de";
        var en = TestLocales.Load("en");
        var de = TestLocales.Load("de");

        var ml11 = StartMl11(w, a);
        a.State.Position = ml11.Npcs[0].Pos;
        w.Deliver(a, new TalkToNpcIntent { NpcId = ml11.Npcs[0].Id });
        var ask = w.Transport.To<NpcDialogState>(a).Last();
        Assert.StartsWith(en[SvGameServer.Ml11SayAskFirst] + "\n\n", ask.Text);
        Assert.Contains(de[SvGameServer.Ml11NoteAsk].Split("{0}")[0], ask.Text);
        Assert.Equal(new[] { de[SvGameServer.Ml11GiveLabel], de[SvGameServer.Ml11LaterLabel] }, ask.Choices);
        w.Deliver(a, new NpcDialogChoiceIntent { ChoiceIndex = 1, NpcId = ml11.Npcs[0].Id });
        Assert.Equal(en[SvGameServer.Ml11SayLater], w.Transport.To<NpcDialogState>(a).Last().Text);
        w.Server.EndIncidentForTest(ml11.Id, completed: false);

        var zorby = StartZorby(w, a);
        a.State.Position = zorby.Npcs[0].Pos;
        w.Server.TickIncidentsForTest(); // the hello bubble for the player standing close
        Assert.Contains(w.Transport.To<NpcGreeting>(a), g => g.NpcId == zorby.Npcs[0].Id && g.Text == en[SvGameServer.ZorbySayHello]);
        w.Deliver(a, new TalkToNpcIntent { NpcId = zorby.Npcs[0].Id });
        var offer = w.Transport.To<NpcDialogState>(a).Last();
        Assert.Equal(en[SvGameServer.ZorbySayAskFirst] + "\n\n" + de[SvGameServer.ZorbyNoteAsk], offer.Text);
        Assert.Equal(new[] { de[SvGameServer.ZorbyPlayLabel], de[SvGameServer.ZorbyLaterLabel] }, offer.Choices);
    }

    [Fact]
    public void TheVisitors_AreNeverGreetedForOrStartled_InThePlayersLanguage()
    {
        using var w = new IncidentTestWorld("inc_visitors_quiet");
        var a = w.OnFoot("Ada");
        a.Locale = "de";
        var inc = StartMl11(w, a);
        var ml11 = inc.Npcs[0];
        a.State.Position = new Vector3f(ml11.Pos.X + 2f, ml11.Pos.Y, ml11.Pos.Z);

        w.Deliver(a, new PlayerEmoteIntent { Emote = PlayerEmotes.Wave }); // a wave: a villager would wave back and say hello
        Assert.Equal(0, w.Server.StartleNpcsNear(a, ml11.Pos));

        var english = new HashSet<string>(TestLocales.Load("en").Where(p => p.Key.Contains(SvGameServer.VisitorSpeechSegment, StringComparison.Ordinal)).Select(p => p.Value));
        Assert.All(w.Transport.To<NpcGreeting>(a).Where(g => g.NpcId == ml11.Id), g => Assert.Contains(g.Text, english));
    }

    /// <summary>The guard of #4410: a spoken line of the two visitors is the same English text in every locale file — a
    /// translation pass must leave these keys alone — and none is missing in English or German.</summary>
    [Fact]
    public void TheSpokenLines_AreTheSameEnglishText_InEveryLocaleFile()
    {
        var en = TestLocales.Load("en");
        var spoken = en.Keys.Where(IsSpokenLine).OrderBy(k => k, StringComparer.Ordinal).ToList();
        var used = typeof(SvGameServer).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .Where(IsSpokenLine)
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToList();
        Assert.Equal(used, spoken); // every line the handlers speak has its key, and no key is left over
        Assert.True(spoken.Count >= 20);

        var problems = new List<string>();
        foreach (string path in Directory.GetFiles(Path.Combine(TestPaths.DataDir(), "locales"), "*.json").OrderBy(p => p, StringComparer.Ordinal))
        {
            var table = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))!;
            string code = Path.GetFileNameWithoutExtension(path);
            foreach (string key in spoken)
            {
                if (!table.TryGetValue(key, out string? value))
                {
                    if (code is "en" or "de")
                    {
                        problems.Add($"{code}: {key} is missing");
                    }
                }
                else if (value != en[key])
                {
                    problems.Add($"{code}: {key} was translated — the alien visitors speak English only (#4410)");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    private static bool IsSpokenLine(string key)
        => key.Contains(SvGameServer.VisitorSpeechSegment, StringComparison.Ordinal)
           && (key.StartsWith("incident." + SvGameServer.Ml11VisitKey + ".", StringComparison.Ordinal)
               || key.StartsWith("incident." + SvGameServer.ZorbyHideKey + ".", StringComparison.Ordinal));

    // ------------------------------------------------------------------------------------------ helpers

    private static Incident StartMl11(IncidentTestWorld w, PlayerSession lead)
    {
        Assert.NotNull(w.Server.StartIncidentForTest(lead, SvGameServer.Ml11VisitKey));
        return w.Server.OpenIncidentsForTest.Single();
    }

    private static Incident StartZorby(IncidentTestWorld w, PlayerSession lead)
    {
        Assert.NotNull(w.Server.StartIncidentForTest(lead, SvGameServer.ZorbyHideKey));
        return w.Server.OpenIncidentsForTest.Single();
    }

    private static IncidentNeedSet Need(Incident inc) => inc.Def.Needs[int.Parse(inc.Vars["need"], CultureInfo.InvariantCulture)];

    private static string English(string key) => TestLocales.Load("en")[key];

    /// <summary>Where Zorby is (or hides) right now.</summary>
    private static Vector3f Spot(Incident inc)
    {
        string[] p = inc.Vars[SvGameServer.ZorbySpotVar].Split(';');
        return new Vector3f(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture));
    }

    /// <summary>Moves the clock on and runs the incidents' 1 Hz step.</summary>
    private static void Step(IncidentTestWorld w, double seconds)
    {
        w.Server.AdvanceUptimeForTest(seconds + 0.1);
        w.Server.TickIncidentsForTest();
    }

    /// <summary>The player walks up to the standing Zorby: found.</summary>
    private static void FindIt(IncidentTestWorld w, PlayerSession s, Incident inc)
    {
        Assert.Equal(SvGameServer.ZorbyStageStanding, inc.Stage);
        s.State.Position = Spot(inc);
        w.Server.TickIncidentsForTest();
        Assert.Equal(SvGameServer.ZorbyStageBetween, inc.Stage);
    }

    /// <summary>Takes what the player happens to carry of these items (the starter kit holds a few berries).</summary>
    private static void Empty(PlayerSession s, IEnumerable<ItemAmount> items)
    {
        foreach (var it in items)
        {
            int have = s.State.Inventory.CountOf(it.Item);
            if (have > 0)
            {
                Assert.True(s.State.Inventory.Remove(it.Item, have));
            }
        }
    }

    private static void Give(PlayerSession s, IEnumerable<ItemAmount> items)
    {
        foreach (var it in items)
        {
            if (it.Count > 0)
            {
                s.State.Inventory.Add(it.Item, it.Count, 999);
            }
        }
    }

    private static void TalkAndAnswer(IncidentTestWorld w, PlayerSession s, SvGameServer.ServerNpc npc, int answer)
    {
        s.State.Position = npc.Pos;
        w.Deliver(s, new TalkToNpcIntent { NpcId = npc.Id });
        w.Deliver(s, new NpcDialogChoiceIntent { ChoiceIndex = answer, NpcId = npc.Id });
    }
}
