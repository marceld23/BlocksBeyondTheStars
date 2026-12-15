// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The alien visitors an English class designed (#4406): ML11 from Banana Planet (<c>ml11_visit</c>) and Zorby from Zorbon
/// (<c>zorby_hide</c>). What the two incidents share lives here.
/// <para><b>They speak English only (#4410).</b> Every other incident text is resolved in the player's locale
/// (<see cref="IncidentText"/>); what these two <i>say</i> is always read from the English table
/// (<see cref="VisitorSpeech"/>), in a speech bubble and in the dialog panel alike. Their lines still live in the locale
/// files — under keys with the segment <see cref="VisitorSpeechSegment"/>, with the same English value in every file, which a
/// test guards — so no player-facing string is hardcoded. VEGA's note under a spoken line, the marker, the objective row
/// and the answer buttons stay localized. The generic NPC lines in the player's language never fire for them
/// (<see cref="IncidentWire.IsAlienVisitorLook"/> in <c>MayGreetInPassing</c> and <c>MayBeStartled</c>).</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The locale table the visitors' spoken lines are read from, whatever the player's language.</summary>
    internal const string VisitorSpeechLocale = "en";

    /// <summary>The key segment that marks a spoken line (<c>incident.ml11_visit.say.hello</c>).</summary>
    internal const string VisitorSpeechSegment = ".say.";

    internal const string VisitorPopSound = "visitor_pop";
    internal const string VisitorWhooshSound = "visitor_whoosh";

    /// <summary>A speech bubble of a visitor reaches this far.</summary>
    private const float VisitorBubbleRange = 24f;

    /// <summary>VEGA's "no record, but I know its language" line comes once per player who first comes this close.</summary>
    private const float VisitorSeenRange = 20f;

    /// <summary>The visitor waves and says hello once per player who first comes this close.</summary>
    private const float VisitorHelloRange = 9f;

    /// <summary>Knowledge also goes to every player this close to the one who earned it.</summary>
    private const float VisitorHelperRange = 24f;

    /// <summary>A visitor's spoken line: the English text of <paramref name="key"/> with <c>{0}</c>, <c>{1}</c> … filled in,
    /// for every player (#4410).</summary>
    internal string VisitorSpeech(string key, params string[] args)
    {
        string text = Localize(VisitorSpeechLocale, key);
        for (int i = 0; i < args.Length; i++)
        {
            text = text.Replace("{" + i.ToString(CultureInfo.InvariantCulture) + "}", args[i]);
        }

        return text;
    }

    /// <summary>A dialog text: the spoken line in English, then VEGA's note in the player's language.</summary>
    private string VisitorSpeechWithNote(PlayerSession who, string sayKey, string noteKey, params string[] noteArgs)
        => VisitorSpeech(sayKey) + "\n\n" + IncidentText(who, noteKey, noteArgs);

    /// <summary>Stands a visitor at <paramref name="feet"/>: an incident NPC with its look, its role label, its size and its
    /// colours (the skin tone doubles as the outfit for one who wears nothing).</summary>
    private ServerNpc? SpawnVisitor(Incident inc, Vector3f feet, string name, string look, string roleKey, float size, uint skin, uint outfit)
    {
        var npc = IncidentNpc(inc, "settler", "settlers", feet, name, look);
        if (npc is null)
        {
            return null;
        }

        npc.NameKey = roleKey;
        npc.ActivityKey = string.Empty;
        npc.Leash = 0.6f;
        npc.Size = size;
        npc.SkinRgb = skin;
        npc.OutfitRgb = outfit;
        npc.LegsRgb = outfit;
        npc.IsRobot = false;
        BroadcastNpcs(); // the look set after IncidentNpc goes out with this tick's NPC list
        return npc;
    }

    /// <summary>A speech bubble over the visitor for everyone near — the English line, with a gesture.</summary>
    private void VisitorBubble(ServerNpc npc, string sayKey, byte gesture = NpcGestures.Wave)
        => BroadcastNpcLine(npc, VisitorBubbleRange, _ => VisitorSpeech(sayKey), NpcGreetingKinds.Guest, gesture);

    private void VisitorSound(string soundId, Vector3f at)
        => BroadcastToWorld(new SoundFx { SoundId = soundId, X = at.X, Y = at.Y + 1f, Z = at.Z });

    /// <summary>A sparkle pop where a visitor appears or vanishes (<paramref name="strength"/> 1 = the full pop, less = a hint).</summary>
    private void VisitorPop(Vector3f at, float strength = 1f)
        => BroadcastToWorld(new WorldFx { Kind = IncidentWire.VisitorPopFx, X = at.X, Y = at.Y, Z = at.Z, Strength = strength });

    /// <summary>A travelling effect (<see cref="IncidentWire.VisitorDashFx"/> or <see cref="IncidentWire.VisitorFlyFx"/>) from
    /// one spot to another in <paramref name="seconds"/>.</summary>
    private void VisitorTravel(string kind, Vector3f from, Vector3f to, float seconds)
        => BroadcastToWorld(new WorldFx
        {
            Kind = kind,
            X = from.X,
            Y = from.Y,
            Z = from.Z,
            ToX = to.X,
            ToY = to.Y,
            ToZ = to.Z,
            Strength = seconds,
        });

    /// <summary>The 1 Hz welcome both visitors share while they wait: VEGA's line for each player who first comes near, and
    /// the visitor's own "Hello!" (bubble, wave and voice) for each who first comes close.</summary>
    private void VisitorWelcome(Incident inc, ServerNpc npc, string vegaSeenLine, string helloKey, string helloSound)
    {
        foreach (var s in PlanetPlayersNear(inc, npc.Pos, VisitorSeenRange))
        {
            if (PlanetOnce(inc, "seen", s))
            {
                IncidentSay(s, inc, vegaSeenLine);
            }

            if (PlanetDistSq(s.State.Position, npc.Pos) <= VisitorHelloRange * VisitorHelloRange && PlanetOnce(inc, "hello", s))
            {
                VisitorBubble(npc, helloKey);
                VisitorSound(helloSound, npc.Pos);
            }
        }
    }

    private static Vector3f VisitorSpot(Incident inc, string key)
    {
        if (!inc.Vars.TryGetValue(key, out string? v))
        {
            return inc.Site;
        }

        string[] p = v.Split(';');
        return p.Length == 3
            ? new Vector3f(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture))
            : inc.Site;
    }

    private static void SetVisitorSpot(Incident inc, string key, Vector3f at)
        => inc.Vars[key] = string.Join(";", at.X.ToString("R", CultureInfo.InvariantCulture), at.Y.ToString("R", CultureInfo.InvariantCulture),
            at.Z.ToString("R", CultureInfo.InvariantCulture));
}
