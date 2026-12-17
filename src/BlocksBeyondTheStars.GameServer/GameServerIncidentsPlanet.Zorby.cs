// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// <c>zorby_hide</c> (#4409): Zorby from Zorbon, the visitor an English class designed (#4406), whose three powers are
/// speed, flying and being invisible. VEGA marks the spot; Zorby stands there, waves and — talked to — asks in English
/// (always, <see cref="VisitorSpeech"/>) to play hide-and-seek. Three rounds, one power each: it dashes off as a green
/// streak, it flies an arc, it turns invisible and hides nearby (green sparkles and a giggle give the place away). Coming
/// close finds it. After the third find it gives a present and knowledge (knowledge also for everyone standing near), says
/// "Bye-bye!" and flies off into the sky.
/// <para>Zorby is taken out of the world while it moves or hides and put back at the new place: NPC routes are tuned for
/// walking, so the powers are client effects (<see cref="IncidentWire.VisitorDashFx"/>, <see cref="IncidentWire.VisitorFlyFx"/>,
/// <see cref="IncidentWire.VisitorPopFx"/>), not fast walking. Every place is a checked stand spot.</para>
/// </summary>
public sealed partial class GameServer
{
    internal const string ZorbyHideKey = "zorby_hide";
    internal const string ZorbyName = "Zorby";
    internal const string ZorbyRoleKey = "npc.role.alien_zorby";
    internal const string ZorbyStartLine = "incident.zorby_hide.start";
    internal const string ZorbySeenLine = "incident.zorby_hide.vega_seen";
    internal const string ZorbyFastLine = "incident.zorby_hide.vega_fast";
    internal const string ZorbyFlyLine = "incident.zorby_hide.vega_fly";
    internal const string ZorbyInvisibleLine = "incident.zorby_hide.vega_invisible";
    internal const string ZorbyWinLine = "incident.zorby_hide.vega_win";
    internal const string ZorbyGoneLine = "incident.zorby_hide.vega_gone";
    internal const string ZorbyMarker = "incident.zorby_hide.marker";
    internal const string ZorbyMarkerHidden = "incident.zorby_hide.marker_hidden";
    internal const string ZorbyChipMeet = "incident.zorby_hide.chip";
    internal const string ZorbyChipFind = "incident.zorby_hide.chip_find";
    internal const string ZorbyNoteAsk = "incident.zorby_hide.note_ask";
    internal const string ZorbyPlayLabel = "incident.zorby_hide.c_play";
    internal const string ZorbyLaterLabel = "incident.zorby_hide.c_later";
    internal const string ZorbySayHello = "incident.zorby_hide.say.hello";
    internal const string ZorbySayAskFirst = "incident.zorby_hide.say.ask_first";
    internal const string ZorbySayAskAgain = "incident.zorby_hide.say.ask_again";
    internal const string ZorbySayLater = "incident.zorby_hide.say.later";
    internal const string ZorbySayPlay = "incident.zorby_hide.say.play";
    internal const string ZorbySayGoFast = "incident.zorby_hide.say.go_fast";
    internal const string ZorbySayGoFly = "incident.zorby_hide.say.go_fly";
    internal const string ZorbySayGoInvisible = "incident.zorby_hide.say.go_invisible";
    internal const string ZorbySayFound = "incident.zorby_hide.say.found";
    internal const string ZorbySayWin = "incident.zorby_hide.say.win";
    internal const string ZorbySayBusy = "incident.zorby_hide.say.busy";
    internal const string ZorbySayAfter = "incident.zorby_hide.say.after";
    internal const string ZorbySayBye = "incident.zorby_hide.say.bye";
    internal const string ZorbyHelloSound = "zorby_hello";
    internal const string ZorbyGiggleSound = "zorby_giggle";
    internal const string ZorbyByeSound = "zorby_bye";

    /// <summary>Zorby's size (a human is 1) and its bright green — it wears nothing, so the green is its outfit too.</summary>
    internal const float ZorbySize = 0.6f;
    internal const uint ZorbySkinRgb = 0x7CDD3C;

    /// <summary>The game's rounds: fast, fly, invisible.</summary>
    internal const int ZorbyRounds = 3;

    /// <summary>Coming this close finds Zorby.</summary>
    internal const float ZorbyFindRange = 3.5f;

    internal const double ZorbyPlayDelay = 3.0;      // from "let's play" (or a find) to the next announcement
    internal const double ZorbyAnnounceDelay = 2.0;  // the bubble shows this long before Zorby goes
    internal const float ZorbyDashSeconds = 0.6f;
    internal const float ZorbyFlySeconds = 2.0f;
    internal const double ZorbyHintGap = 4.0;        // the sparkles of the invisible round; every second one giggles
    internal const double ZorbyByeDelay = 6.0;
    internal const double ZorbyLeaveDelay = 9.0;

    /// <summary>A game that was started may run this long past the incident's lifetime.</summary>
    private const double ZorbyGameSeconds = 600.0;

    internal const int ZorbyStageMeeting = 0;
    internal const int ZorbyStageBetween = 1;    // accepted or found: the next round is announced at next_at
    internal const int ZorbyStageAnnounced = 2;  // the bubble shows: Zorby goes at next_at
    internal const int ZorbyStageMoving = 3;     // gone (a dash or a flight): it stands at the new spot at next_at
    internal const int ZorbyStageStanding = 4;   // visible at the new spot, waiting to be found
    internal const int ZorbyStageHidden = 5;     // invisible at the new spot
    internal const int ZorbyStageLeaving = 6;

    internal const string ZorbySpotVar = "spot";
    private const string ZorbyRoundVar = "round";
    private const string ZorbyNextVar = "next_at";
    private const string ZorbyHintVar = "hint_at";
    private const string ZorbyHintsVar = "hints";
    private const string ZorbyGiftVar = "gift";
    private const string ZorbyByeVar = "bye_at";

    private bool ZorbyHideStart(PlayerSession lead, Incident inc)
    {
        if (!TryIncidentStandSpot(lead.State.Position, 60, 150, inc.Rng, out var feet) || ZorbyAppear(inc, feet) is null)
        {
            return false;
        }

        inc.Vars[ZorbyGiftVar] = inc.Def.Gifts.Count > 0 ? inc.Rng.Next(inc.Def.Gifts.Count).ToString(CultureInfo.InvariantCulture) : "-1";
        SetIncidentSite(inc, feet, ZorbyMarker);
        SetIncidentObjective(inc, ZorbyChipMeet);
        IncidentSayAll(inc, ZorbyStartLine);
        return true;
    }

    /// <summary>Stands Zorby at <paramref name="feet"/> and remembers the spot.</summary>
    private ServerNpc? ZorbyAppear(Incident inc, Vector3f feet)
    {
        SetVisitorSpot(inc, ZorbySpotVar, feet);
        return SpawnVisitor(inc, feet, ZorbyName, IncidentWire.ZorbyLook, ZorbyRoleKey, ZorbySize, ZorbySkinRgb, ZorbySkinRgb);
    }

    private static ServerNpc? ZorbyNpc(Incident inc) => inc.Npcs.Count > 0 ? inc.Npcs[0] : null;

    private static int ZorbyRound(Incident inc)
        => inc.Vars.TryGetValue(ZorbyRoundVar, out string? r) ? int.Parse(r, CultureInfo.InvariantCulture) : 0;

    private List<ItemAmount> ZorbyGift(Incident inc)
    {
        int gift = inc.Vars.TryGetValue(ZorbyGiftVar, out string? g) ? int.Parse(g, CultureInfo.InvariantCulture) : -1;
        return gift >= 0 && gift < inc.Def.Gifts.Count ? inc.Def.Gifts[gift] : inc.Def.Reward;
    }

    /// <summary>1 Hz: the welcome while Zorby waits to be asked; then the game's steps by stage.</summary>
    private void ZorbyHideTick(Incident inc)
    {
        var npc = ZorbyNpc(inc);
        bool due = _uptime >= PlanetTime(inc, ZorbyNextVar);
        switch (inc.Stage)
        {
            case ZorbyStageMeeting when npc is not null:
                VisitorWelcome(inc, npc, ZorbySeenLine, ZorbySayHello, ZorbyHelloSound);
                break;
            case ZorbyStageBetween when due:
                ZorbyAnnounce(inc, npc);
                break;
            case ZorbyStageAnnounced when due:
                ZorbyGo(inc, npc);
                break;
            case ZorbyStageMoving when due:
                ZorbyAppear(inc, VisitorSpot(inc, ZorbySpotVar));
                inc.Stage = ZorbyStageStanding;
                break;
            case ZorbyStageStanding:
                if (PlanetPlayersNear(inc, VisitorSpot(inc, ZorbySpotVar), ZorbyFindRange).FirstOrDefault() is { } finder)
                {
                    ZorbyFound(inc, finder);
                }

                break;
            case ZorbyStageHidden:
                ZorbyHiddenTick(inc);
                break;
            case ZorbyStageLeaving:
                ZorbyLeavingTick(inc, npc);
                break;
        }
    }

    /// <summary>Zorby names the power of the round that comes next, in a bubble; it goes a moment later.</summary>
    private void ZorbyAnnounce(Incident inc, ServerNpc? npc)
    {
        if (npc is not null)
        {
            string line = (ZorbyRound(inc) + 1) switch
            {
                1 => ZorbySayGoFast,
                2 => ZorbySayGoFly,
                _ => ZorbySayGoInvisible,
            };
            VisitorBubble(npc, line);
        }

        SetPlanetTime(inc, ZorbyNextVar, _uptime + ZorbyAnnounceDelay);
        inc.Stage = ZorbyStageAnnounced;
    }

    /// <summary>The round starts: Zorby leaves its place with the round's power and a new place is set. With nowhere to go
    /// it calls the game won instead of leaving it stuck.</summary>
    private void ZorbyGo(Incident inc, ServerNpc? npc)
    {
        var from = npc?.Pos ?? VisitorSpot(inc, ZorbySpotVar);
        if (!TryIncidentStandSpot(from, 14, 24, inc.Rng, out var to) && !TryIncidentStandSpot(from, 8, 32, inc.Rng, out to))
        {
            ZorbyWin(inc, null);
            return;
        }

        int round = ZorbyRound(inc) + 1;
        inc.Vars[ZorbyRoundVar] = round.ToString(CultureInfo.InvariantCulture);
        SetVisitorSpot(inc, ZorbySpotVar, to);
        if (npc is not null)
        {
            RemoveIncidentNpc(inc, npc);
        }

        SetIncidentObjective(inc, ZorbyChipFind, round.ToString(CultureInfo.InvariantCulture));
        if (round >= ZorbyRounds)
        {
            // Invisible: a pop where it stood, and it hides at the new place — the marker stays where it vanished.
            VisitorPop(from);
            VisitorSound(VisitorPopSound, from);
            SetIncidentSite(inc, from, ZorbyMarkerHidden);
            IncidentSayAll(inc, ZorbyInvisibleLine);
            SetPlanetTime(inc, ZorbyHintVar, _uptime + ZorbyHintGap);
            inc.Stage = ZorbyStageHidden;
            return;
        }

        bool fly = round == 2;
        float seconds = fly ? ZorbyFlySeconds : ZorbyDashSeconds;
        VisitorTravel(fly ? IncidentWire.VisitorFlyFx : IncidentWire.VisitorDashFx, from, to, seconds);
        VisitorSound(VisitorWhooshSound, from);
        SetIncidentSite(inc, to, ZorbyMarker);
        IncidentSayAll(inc, fly ? ZorbyFlyLine : ZorbyFastLine);
        SetPlanetTime(inc, ZorbyNextVar, _uptime + seconds);
        inc.Stage = ZorbyStageMoving;
    }

    /// <summary>The invisible round: a player close enough finds it (it pops back into view); otherwise green sparkles at
    /// its place every few seconds, every second time with a giggle.</summary>
    private void ZorbyHiddenTick(Incident inc)
    {
        var spot = VisitorSpot(inc, ZorbySpotVar);
        if (PlanetPlayersNear(inc, spot, ZorbyFindRange).FirstOrDefault() is { } finder)
        {
            ZorbyAppear(inc, spot);
            VisitorPop(spot);
            VisitorSound(VisitorPopSound, spot);
            ZorbyFound(inc, finder);
            return;
        }

        if (_uptime < PlanetTime(inc, ZorbyHintVar))
        {
            return;
        }

        SetPlanetTime(inc, ZorbyHintVar, _uptime + ZorbyHintGap);
        int hints = inc.Vars.TryGetValue(ZorbyHintsVar, out string? h) ? int.Parse(h, CultureInfo.InvariantCulture) : 0;
        inc.Vars[ZorbyHintsVar] = (hints + 1).ToString(CultureInfo.InvariantCulture);
        VisitorPop(spot, 0.35f);
        if (hints % 2 == 0)
        {
            VisitorSound(ZorbyGiggleSound, spot);
        }
    }

    /// <summary>A player found Zorby: "You found me!" and the next round a moment later — or, after the last round, the win.</summary>
    private void ZorbyFound(Incident inc, PlayerSession who)
    {
        if (ZorbyRound(inc) >= ZorbyRounds)
        {
            ZorbyWin(inc, who);
            return;
        }

        if (ZorbyNpc(inc) is { } npc)
        {
            VisitorBubble(npc, ZorbySayFound);
            VisitorSound(ZorbyHelloSound, npc.Pos);
        }

        SetPlanetTime(inc, ZorbyNextVar, _uptime + ZorbyPlayDelay);
        inc.Stage = ZorbyStageBetween;
    }

    /// <summary>The game is won: Zorby cheers, the finder gets the present and the knowledge (VEGA names the present),
    /// everyone near gets the knowledge, and Zorby leaves a few seconds later.</summary>
    private void ZorbyWin(Incident inc, PlayerSession? who)
    {
        var spot = VisitorSpot(inc, ZorbySpotVar);
        if (ZorbyNpc(inc) is { } npc)
        {
            VisitorBubble(npc, ZorbySayWin, NpcGestures.Cheer);
            VisitorSound(ZorbyHelloSound, npc.Pos);
        }

        if (who is not null)
        {
            var gift = ZorbyGift(inc);
            IncidentSay(who, inc, ZorbyWinLine, new[] { PlanetItemList(who, gift) });
            IncidentReward(inc, who, inc.Def.Knowledge, gift);
        }

        IncidentRewardNearby(inc, who?.State.Position ?? spot, VisitorHelperRange, inc.Def.Knowledge);
        inc.Stage = ZorbyStageLeaving;
        SetPlanetTime(inc, ZorbyByeVar, _uptime + ZorbyByeDelay);
        SetPlanetTime(inc, ZorbyNextVar, _uptime + ZorbyLeaveDelay);
        KeepPlanetIncidentOpen(inc, _uptime + ZorbyLeaveDelay);
        SetIncidentObjective(inc, string.Empty);
    }

    /// <summary>After the win: "Bye-bye!", then Zorby flies off into the sky and the incident completes.</summary>
    private void ZorbyLeavingTick(Incident inc, ServerNpc? npc)
    {
        if (npc is not null && _uptime >= PlanetTime(inc, ZorbyByeVar) && !inc.Vars.ContainsKey("bye"))
        {
            inc.Vars["bye"] = "1";
            VisitorBubble(npc, ZorbySayBye);
            VisitorSound(ZorbyByeSound, npc.Pos);
        }

        if (_uptime < PlanetTime(inc, ZorbyNextVar))
        {
            return;
        }

        var from = npc?.Pos ?? VisitorSpot(inc, ZorbySpotVar);
        if (npc is not null)
        {
            RemoveIncidentNpc(inc, npc);
        }

        VisitorTravel(IncidentWire.VisitorFlyFx, from, new Vector3f(from.X + 12f, from.Y + 48f, from.Z + 12f), 2.6f);
        VisitorSound(VisitorWhooshSound, from);
        IncidentSayAll(inc, ZorbyGoneLine);
        CompleteIncident(inc);
    }

    /// <summary>E on Zorby: before the game its "Hello!" and the ask in English with VEGA's note and the answers play /
    /// not now; while it stands waiting to be found, talking to it finds it; otherwise a short line.</summary>
    private bool ZorbyHideTalk(Incident inc, PlayerSession who, ServerNpc npc)
    {
        switch (inc.Stage)
        {
            case ZorbyStageMeeting:
                VisitorSound(ZorbyHelloSound, npc.Pos);
                bool playedBefore = who.State.StepProgress.TryGetValue(IncidentCounterPrefix + inc.Key, out int played) && played > 0;
                IncidentDialog(who, npc, inc, VisitorSpeechWithNote(who, playedBefore ? ZorbySayAskAgain : ZorbySayAskFirst, ZorbyNoteAsk),
                    (ZorbyPlayLabel, "play"), (ZorbyLaterLabel, "later"));
                break;
            case ZorbyStageStanding:
                ZorbyFound(inc, who);
                break;
            case ZorbyStageLeaving:
                IncidentDialog(who, npc, inc, VisitorSpeech(ZorbySayAfter));
                break;
            default:
                IncidentDialog(who, npc, inc, VisitorSpeech(ZorbySayBusy));
                break;
        }

        return true;
    }

    /// <summary>The answer: <c>play</c> starts the game (the first round is announced a moment later), <c>later</c> just
    /// closes with a friendly line.</summary>
    private void ZorbyHideChoice(Incident inc, PlayerSession who, string choice)
    {
        if (inc.Stage != ZorbyStageMeeting)
        {
            return;
        }

        if (choice == "later")
        {
            IncidentDialogReply(VisitorSpeech(ZorbySayLater));
            return;
        }

        if (choice != "play")
        {
            return;
        }

        IncidentDialogReply(VisitorSpeech(ZorbySayPlay));
        inc.Vars[ZorbyRoundVar] = "0";
        SetPlanetTime(inc, ZorbyNextVar, _uptime + ZorbyPlayDelay);
        KeepPlanetIncidentOpen(inc, _uptime + ZorbyGameSeconds);
        inc.Stage = ZorbyStageBetween;
    }
}
