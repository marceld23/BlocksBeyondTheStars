// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The rivalry of the two restaurant landmarks (#4219): the keeper of the Blocks Restaurant (market theme <c>fries</c>) talks
/// down Blocks King's burgers, the keeper of Blocks King (<c>burgers</c>) the Blocks Restaurant's fries — five written lines a
/// side (<c>npc.banter.&lt;side&gt;.1</c> … <c>.5</c>), said in turn, only about the food, never an AI line. Pure: the theme →
/// side mapping, the line count and the key builder; the server keeps the turn per keeper.
/// </summary>
internal static class KeeperBanter
{
    /// <summary>How many lines each side has.</summary>
    public const int LineCount = 5;

    /// <summary>The Blocks Restaurant's side: its keeper's market theme.</summary>
    public const string Fries = "fries";

    /// <summary>Blocks King's side: its keeper's market theme.</summary>
    public const string Burgers = "burgers";

    /// <summary>The sides there are (each one a vendor theme).</summary>
    public static readonly IReadOnlyList<string> Sides = new[] { Fries, Burgers };

    /// <summary>The side a keeper of vendor theme <paramref name="theme"/> banters for, or null for every other theme.</summary>
    public static string? SideOf(string? theme)
    {
        foreach (string side in Sides)
        {
            if (string.Equals(side, theme, StringComparison.OrdinalIgnoreCase))
            {
                return side;
            }
        }

        return null;
    }

    /// <summary>The locale key of the line a keeper of <paramref name="side"/> says on its <paramref name="turn"/>-th talk
    /// (0-based; the lines come round again after <see cref="LineCount"/>).</summary>
    public static string KeyFor(string side, int turn)
    {
        int line = (((turn % LineCount) + LineCount) % LineCount) + 1;
        return "npc.banter." + side + "." + line.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The locale key of the line the police officer (#4480) says on its <paramref name="turn"/>-th talk — five
    /// lines about who they are (a settler in the old SPS armour who wants to found the SPS again and watches over the city),
    /// <c>npc.police_officer.line.1</c> … <c>.5</c>, coming round again after <see cref="LineCount"/>.</summary>
    public static string OfficerKeyFor(int turn)
    {
        int line = (((turn % LineCount) + LineCount) % LineCount) + 1;
        return "npc.police_officer.line." + line.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The locale key of the line the waiter of a restaurant (#4593) says on its <paramref name="turn"/>-th talk —
    /// five lines about the food, <c>npc.waiter.line.1</c> … <c>.5</c>, coming round again after
    /// <see cref="LineCount"/>.</summary>
    public static string WaiterKeyFor(int turn)
    {
        int line = (((turn % LineCount) + LineCount) % LineCount) + 1;
        return "npc.waiter.line." + line.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The locale key of the line the cyborg trader of an implant shop (#4619) says on its <paramref name="turn"/>-th
    /// talk — five lines about the parts it wears and sells, <c>npc.cyborg_trader.line.1</c> … <c>.5</c>, coming round again
    /// after <see cref="LineCount"/>.</summary>
    public static string CyborgTraderKeyFor(int turn)
    {
        int line = (((turn % LineCount) + LineCount) % LineCount) + 1;
        return "npc.cyborg_trader.line." + line.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The locale key of the line a keeper of the town life (#4682-#4684: the teacher, the scrap dealer, the
    /// firefighter) says on its <paramref name="turn"/>-th talk — five lines about the work,
    /// <c>npc.&lt;job&gt;.line.1</c> … <c>.5</c>, coming round again after <see cref="LineCount"/>.</summary>
    public static string TownLifeKeyFor(string job, int turn)
    {
        int line = (((turn % LineCount) + LineCount) % LineCount) + 1;
        return "npc." + job + ".line." + line.ToString(CultureInfo.InvariantCulture);
    }
}

/// <summary>
/// The keepers' banter in the living world (#4219): a landmark keeper (<see cref="ServerNpc.LandmarkKey"/>, role
/// <c>vendor</c>) whose theme has a side (<see cref="KeeperBanter"/>) says its side's next line wherever it would say its
/// PLAIN greeting — when the trade window opens and at a Talk. The line stands in the place of the cached, stage or AI line
/// only (<c>EmitGreeting</c>): the greeting cooldown, a story thread and a treasure hint come first as for everybody, and the
/// vendor's own talk — its dialogues and the favour chain — stays; at a Talk that opens a dialogue the line is the bubble
/// beside the panel. The turn is kept per keeper, so every player hears the lines go round; it is not saved (a reload starts
/// at the first line again). The trade itself is untouched. A Blocks King keeper of an existing world banters too — on purpose.
/// The police officer (#4480) takes the same path with lines of its own: who they are, said with a nod.
/// So does the waiter of a restaurant (#4593): what is good today, said with a nod.
/// And the cyborg trader of an implant shop (#4619): the parts it wears and sells, said with a nod.
/// And the teacher, the scrap dealer and the firefighter (#4682-#4684): the class, the parts and the engine, with a nod too.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The next turn of each bantering keeper (keyed by its person key).</summary>
    private readonly Dictionary<string, int> _keeperBanterTurns = new(StringComparer.Ordinal);

    /// <summary>Whether the NPC is a landmark keeper whose theme banters (the Blocks Restaurant's or Blocks King's) — or the
    /// police officer (#4480), whose lines say who they are, a restaurant's waiter (#4593), who talks about the food, or an implant
    /// shop's cyborg trader (#4619), who talks about cyber parts, or a keeper of the town life (#4682-#4684).</summary>
    private static bool IsBanterKeeper(ServerNpc npc)
        => (npc.LandmarkKey.Length > 0 && npc.Role == "vendor" && KeeperBanter.SideOf(npc.Theme) is not null)
           || IsNoddingKeeper(npc);

    /// <summary>Whether the NPC is one of the city post keepers with lines of their own — they greet with a nod.</summary>
    private static bool IsNoddingKeeper(ServerNpc npc)
        => IsPoliceOfficer(npc) || IsWaiter(npc) || IsCyborgTrader(npc) || IsTownLifeKeeper(npc);

    /// <summary>Whether the NPC is the police officer of a police station (#4480).</summary>
    private static bool IsPoliceOfficer(ServerNpc npc) => npc.Job == CityPosts.PoliceOfficer;

    /// <summary>Whether the NPC is the waiter of a city's restaurant (#4593).</summary>
    private static bool IsWaiter(ServerNpc npc) => npc.Job == CityPosts.Waiter;

    /// <summary>Whether the NPC is the cyborg trader of a city's implant shop (#4619).</summary>
    private static bool IsCyborgTrader(ServerNpc npc) => npc.Job == CityPosts.CyborgTrader;

    /// <summary>Whether the NPC is the teacher of a school, a scrap dealer or a firefighter (#4682-#4684).</summary>
    private static bool IsTownLifeKeeper(ServerNpc npc)
        => npc.Job is CityPosts.Teacher or CityPosts.ScrapDealer or CityPosts.Firefighter;

    /// <summary>A bantering keeper says its next line (true); nothing for everybody else (false) — the caller then says the
    /// ordinary plain greeting.</summary>
    private bool TrySayKeeperBanter(PlayerSession session, ServerNpc npc)
    {
        if (!IsBanterKeeper(npc))
        {
            return false;
        }

        SayKeeperBanter(session, npc);
        return true;
    }

    /// <summary>A Talk (E) that opens the vendor's own dialogue: a bantering keeper says its next line as the bubble beside
    /// the panel (as the welcome-back bubble does, #2595). Nothing for everybody else. A Talk WITHOUT a dialogue greets
    /// instead (<c>EmitGreeting</c>), so a Talk never carries two lines.</summary>
    private void SayKeeperBanterBesideTalk(PlayerSession session, ServerNpc npc)
        => _ = TrySayKeeperBanter(session, npc);

    private void SayKeeperBanter(PlayerSession session, ServerNpc npc)
    {
        string keeper = BanterKeeperKey(npc);
        _keeperBanterTurns.TryGetValue(keeper, out int turn);
        _keeperBanterTurns[keeper] = turn == int.MaxValue ? 0 : turn + 1;
        Send(session, new NpcGreeting
        {
            NpcId = npc.Id,
            Name = npc.Name,
            Role = npc.Role,
            Text = Localize(session.Locale, BanterLineKey(session, npc, turn)),
            GreetingId = NextGreetingId(),
            Gesture = IsNoddingKeeper(npc) ? NpcGestures.Nod : NpcGestures.HeadShake, // a city post's keeper greets; a landmark's shakes its head at the rival's food
        });
        npc.AttendUntil = _uptime + PassingAttendSeconds;
        npc.AttendPos = session.State.Position;
    }

    /// <summary>The locale key of the keeper's <paramref name="turn"/>-th line: the officer's own (#4480, or the poster's,
    /// #4501), the waiter's own (#4593), the cyborg trader's own (#4619), those of the town life's keepers (#4682-#4684), else
    /// the line of the keeper's side.</summary>
    private string BanterLineKey(PlayerSession session, ServerNpc npc, int turn)
        => IsPoliceOfficer(npc) ? OfficerBanterKey(session, npc, turn)
            : IsWaiter(npc) ? KeeperBanter.WaiterKeyFor(turn)
            : IsCyborgTrader(npc) ? KeeperBanter.CyborgTraderKeyFor(turn)
            : IsTownLifeKeeper(npc) ? KeeperBanter.TownLifeKeyFor(npc.Job, turn)
            : KeeperBanter.KeyFor(KeeperBanter.SideOf(npc.Theme)!, turn);

    private static string BanterKeeperKey(ServerNpc npc)
        => npc.PersonKey.Length > 0 ? npc.PersonKey : "npc#" + npc.Id.ToString(CultureInfo.InvariantCulture);

    /// <summary>Test seam (#4219): adds a keeper of landmark <paramref name="landmarkKey"/> with vendor theme
    /// <paramref name="theme"/> at <paramref name="pos"/> (it sells to a customer anywhere in reach). Returns its id.</summary>
    internal int AddLandmarkKeeperForTest(Vector3f pos, string landmarkKey, string theme)
    {
        var npc = MakeNpc("vendor", theme, robotic: false, pos, new Random(_nextNpcId));
        npc.Theme = theme;
        npc.LandmarkKey = landmarkKey;
        npc.PersonKey = "landmark:test:" + landmarkKey + "#" + npc.Id.ToString(CultureInfo.InvariantCulture);
        npc.Leash = 0f;
        _npcs.Add(npc);
        return npc.Id;
    }
}
