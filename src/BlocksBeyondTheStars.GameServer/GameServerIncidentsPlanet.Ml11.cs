// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// <c>ml11_visit</c> (#4408): ML11, the visitor from Banana Planet an English class designed (#4406). VEGA marks the spot;
/// ML11 stands there, waves and says "Hello!" to whoever comes close. Talked to, it says — in English, always
/// (<see cref="VisitorSpeech"/>) — that it is hungry, and asks for one need set this world's plants can give: bananas where
/// bananas grow, any fruit or berries elsewhere. Handed over all at once, it thanks the giver with a present (banana
/// saplings and a small extra) and knowledge (knowledge also for everyone standing near), says "Bye-bye!" a few seconds
/// later and is gone with a sparkle. Nothing is stamped into the terrain and nothing is saved.
/// </summary>
public sealed partial class GameServer
{
    internal const string Ml11VisitKey = "ml11_visit";
    internal const string Ml11Name = "ML11";
    internal const string Ml11RoleKey = "npc.role.alien_ml11";
    internal const string Ml11StartLine = "incident.ml11_visit.start";
    internal const string Ml11SeenLine = "incident.ml11_visit.vega_seen";
    internal const string Ml11GoneLine = "incident.ml11_visit.vega_gone";
    internal const string Ml11Marker = "incident.ml11_visit.marker";
    internal const string Ml11Chip = "incident.ml11_visit.chip";
    internal const string Ml11NoteAsk = "incident.ml11_visit.note_ask";
    internal const string Ml11NoteThanks = "incident.ml11_visit.note_thanks";
    internal const string Ml11NoteMissing = "incident.ml11_visit.note_missing";
    internal const string Ml11GiveLabel = "incident.ml11_visit.c_give";
    internal const string Ml11LaterLabel = "incident.ml11_visit.c_later";
    internal const string Ml11SayHello = "incident.ml11_visit.say.hello";
    internal const string Ml11SayAskFirst = "incident.ml11_visit.say.ask_first";
    internal const string Ml11SayAskAgain = "incident.ml11_visit.say.ask_again";
    internal const string Ml11SayThanks = "incident.ml11_visit.say.thanks";
    internal const string Ml11SayThanksBanana = "incident.ml11_visit.say.thanks_banana";
    internal const string Ml11SayMissing = "incident.ml11_visit.say.missing";
    internal const string Ml11SayLater = "incident.ml11_visit.say.later";
    internal const string Ml11SayAfter = "incident.ml11_visit.say.after";
    internal const string Ml11SayBye = "incident.ml11_visit.say.bye";
    internal const string Ml11HelloSound = "ml11_hello";
    internal const string Ml11ThanksSound = "ml11_thanks";
    internal const string Ml11ByeSound = "ml11_bye";

    /// <summary>What ML11 likes best: where it grows, ML11 asks for nothing else.</summary>
    internal const string Ml11BananaItem = "fruit_banana";

    /// <summary>ML11's size (a human is 1), its green skin and its grey suit.</summary>
    internal const float Ml11Size = 0.8f;
    internal const uint Ml11SkinRgb = 0x58B84E;
    internal const uint Ml11SuitRgb = 0x9A9CA6;

    /// <summary>ML11 says goodbye this long after the hand-over, and is gone this long after it.</summary>
    internal const double Ml11ByeDelay = 6.0;
    internal const double Ml11LeaveDelay = 9.0;

    private const int Ml11StageWaiting = 0;
    private const int Ml11StageLeaving = 1;

    private const string Ml11NeedVar = "need";
    private const string Ml11GiftVar = "gift";
    private const string Ml11ByeVar = "bye_at";
    private const string Ml11LeaveVar = "leave_at";

    private bool Ml11VisitStart(PlayerSession lead, Incident inc)
    {
        var grantable = Enumerable.Range(0, inc.Def.Needs.Count).Where(i => PlanetNeedGrantable(inc.Def.Needs[i])).ToList();
        if (grantable.Count == 0 || !TryIncidentStandSpot(lead.State.Position, 60, 150, inc.Rng, out var feet))
        {
            return false; // a world whose plants give no food, or no dry place to stand
        }

        if (SpawnVisitor(inc, feet, Ml11Name, IncidentWire.Ml11Look, Ml11RoleKey, Ml11Size, Ml11SkinRgb, Ml11SuitRgb) is null)
        {
            return false;
        }

        var bananas = grantable.Where(i => inc.Def.Needs[i].Items[0].Item == Ml11BananaItem).ToList();
        var pick = bananas.Count > 0 ? bananas : grantable;
        inc.Vars[Ml11NeedVar] = pick[inc.Rng.Next(pick.Count)].ToString(CultureInfo.InvariantCulture);
        inc.Vars[Ml11GiftVar] = inc.Def.Gifts.Count > 0 ? inc.Rng.Next(inc.Def.Gifts.Count).ToString(CultureInfo.InvariantCulture) : "-1";
        SetIncidentSite(inc, feet, Ml11Marker);
        SetIncidentObjective(inc, Ml11Chip);
        IncidentSayAll(inc, Ml11StartLine);
        return true;
    }

    private IncidentNeedSet Ml11Need(Incident inc)
        => inc.Def.Needs[int.Parse(inc.Vars[Ml11NeedVar], CultureInfo.InvariantCulture)];

    private List<ItemAmount> Ml11Gift(Incident inc)
    {
        int gift = inc.Vars.TryGetValue(Ml11GiftVar, out string? g) ? int.Parse(g, CultureInfo.InvariantCulture) : -1;
        return gift >= 0 && gift < inc.Def.Gifts.Count ? inc.Def.Gifts[gift] : inc.Def.Reward;
    }

    /// <summary>1 Hz: the welcome while ML11 waits; after the hand-over the goodbye, then the sparkle it leaves with.</summary>
    private void Ml11VisitTick(Incident inc)
    {
        if (inc.Npcs.Count == 0)
        {
            return;
        }

        var npc = inc.Npcs[0];
        if (inc.Stage == Ml11StageWaiting)
        {
            VisitorWelcome(inc, npc, Ml11SeenLine, Ml11SayHello, Ml11HelloSound);
            return;
        }

        if (_uptime >= PlanetTime(inc, Ml11ByeVar) && !inc.Vars.ContainsKey("bye"))
        {
            inc.Vars["bye"] = "1";
            VisitorBubble(npc, Ml11SayBye);
            VisitorSound(Ml11ByeSound, npc.Pos);
        }

        if (_uptime >= PlanetTime(inc, Ml11LeaveVar))
        {
            VisitorPop(npc.Pos);
            VisitorSound(VisitorPopSound, npc.Pos);
            IncidentSayAll(inc, Ml11GoneLine);
            CompleteIncident(inc);
        }
    }

    /// <summary>E on ML11: its "Hello!", then the ask in English (first meeting or "it is me again") with VEGA's note of
    /// what it asks for, and the answers give / later. After the hand-over only a thank-you.</summary>
    private bool Ml11VisitTalk(Incident inc, PlayerSession who, ServerNpc npc)
    {
        VisitorSound(Ml11HelloSound, npc.Pos);
        if (inc.Stage != Ml11StageWaiting)
        {
            IncidentDialog(who, npc, inc, VisitorSpeech(Ml11SayAfter));
            return true;
        }

        bool helpedBefore = who.State.StepProgress.TryGetValue(IncidentCounterPrefix + inc.Key, out int helped) && helped > 0;
        string text = VisitorSpeechWithNote(who, helpedBefore ? Ml11SayAskAgain : Ml11SayAskFirst, Ml11NoteAsk,
            PlanetItemList(who, Ml11Need(inc).Items));
        IncidentDialog(who, npc, inc, text, (Ml11GiveLabel, "give"), (Ml11LaterLabel, "later"));
        return true;
    }

    /// <summary>The answer: <c>give</c> hands everything over at once (or names what is still missing and takes nothing),
    /// <c>later</c> just closes with a friendly line.</summary>
    private void Ml11VisitChoice(Incident inc, PlayerSession who, string choice)
    {
        if (inc.Stage != Ml11StageWaiting)
        {
            return;
        }

        if (choice == "later")
        {
            IncidentDialogReply(VisitorSpeech(Ml11SayLater));
            return;
        }

        if (choice != "give")
        {
            return;
        }

        var need = Ml11Need(inc).Items;
        if (!TryTakePlanetNeed(who, need, out var missing))
        {
            IncidentDialogReply(VisitorSpeechWithNote(who, Ml11SayMissing, Ml11NoteMissing, PlanetItemList(who, missing)));
            return;
        }

        var gift = Ml11Gift(inc);
        bool bananas = need.Count > 0 && need[0].Item == Ml11BananaItem;
        IncidentDialogReply(VisitorSpeechWithNote(who, bananas ? Ml11SayThanksBanana : Ml11SayThanks, Ml11NoteThanks, PlanetItemList(who, gift)));
        IncidentReward(inc, who, inc.Def.Knowledge, gift);
        IncidentRewardNearby(inc, who.State.Position, VisitorHelperRange, inc.Def.Knowledge);
        VisitorSound(Ml11ThanksSound, inc.Site);
        inc.Stage = Ml11StageLeaving;
        SetPlanetTime(inc, Ml11ByeVar, _uptime + Ml11ByeDelay);
        SetPlanetTime(inc, Ml11LeaveVar, _uptime + Ml11LeaveDelay);
        KeepPlanetIncidentOpen(inc, _uptime + Ml11LeaveDelay);
        SetIncidentObjective(inc, string.Empty);
    }
}
