// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Sounders;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The Echoes (#3356): the Sounders who sang the Great Song, "on the other side". While chapter 5 runs for a player who
/// wears the hearing disc in the obsidian chest's socket, the next Echo (Elora, then Kamo and Feya, then Tini) appears at a
/// group of three or more rune stones near them — a monument, the shrine, a ruin, or stones the player placed — as a
/// translucent Sounder NPC (look <c>sounder_echo</c>) carrying the Echo's character id, so the pack's dialog
/// <c>snd_echo_&lt;id&gt;</c> answers. A new Echo needs a site 120 blocks from where the others appeared, and Tini a world
/// none of them was met on (the star singer "sings on another world"). The end of an Echo's dialog raises
/// <c>echo:questioned</c>; the Echo fades a few seconds later. Echoes are runtime only — one per player, gone when the
/// player leaves.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>How far around the player the server looks for rune stones (blocks).</summary>
    internal const int EchoRuneScanRadius = 8;

    /// <summary>Rune stones that make a place where an Echo can come through.</summary>
    internal const int EchoRuneGroupSize = 3;

    /// <summary>A new Echo appears at least this far from the places the other Echoes appeared (blocks).</summary>
    internal const float EchoSiteSpacing = 120f;

    /// <summary>The Echo fades when its player is farther than this (blocks).</summary>
    private const float EchoLeaveDistance = 40f;

    /// <summary>Seconds the Echo stays after its dialog ended (the last answer is still being read).</summary>
    private const double EchoFadeSeconds = 8.0;

    /// <summary>Seconds between two rune-stone scans for one player.</summary>
    private const double EchoScanSeconds = 2.0;

    /// <summary>Seconds at the same rune stones before VEGA says why no Echo comes (#4844).</summary>
    private const double EchoWaitSeconds = 4.0;

    /// <summary>Spoken when the hearing disc is not in the worn chest piece.</summary>
    internal const string SoundersEchoNoDiscLine = "vega.sounders.echo_no_disc";

    /// <summary>Spoken at one or two rune stones: too few for an Echo.</summary>
    internal const string SoundersEchoFewStonesLine = "vega.sounders.echo_few_stones";

    /// <summary>Spoken at stones where, or near which, an Echo was heard already.</summary>
    internal const string SoundersEchoUsedLine = "vega.sounders.echo_used";

    /// <summary>Spoken when only Tini is left and one of the others was heard on this world.</summary>
    internal const string SoundersEchoTiniLine = "vega.sounders.echo_tini";

    /// <summary>Per-player milestone of the place an Echo appeared: <c>snd:echo_site:&lt;id&gt;:&lt;location&gt;:&lt;x&gt;:&lt;z&gt;</c>.</summary>
    private const string EchoSitePrefix = "snd:echo_site:";

    private sealed class SoundersEcho
    {
        public string EchoId = string.Empty;
        public int NpcId;
        public string LocationId = string.Empty;
        public Vector3f Pos;
        public double FadeAt;
    }

    private readonly Dictionary<string, SoundersEcho> _soundersEchoes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _echoScanAt = new(StringComparer.Ordinal);

    /// <summary>The Echoes for every player of the active world (from <see cref="TickSoundersStory"/>).</summary>
    private void TickSoundersEchoes(PlayerSession s)
    {
        string pid = s.State.PlayerId;
        if (_soundersEchoes.TryGetValue(pid, out var echo))
        {
            bool fade = (echo.FadeAt > 0 && _uptime >= echo.FadeAt)
                        || !string.Equals(echo.LocationId, _world.LocationId, StringComparison.Ordinal)
                        || WrapDistSq(s.State.Position, echo.Pos) > EchoLeaveDistance * EchoLeaveDistance
                        || (echo.FadeAt <= 0 && !SoundersEchoMayStay(s))
                        || !_npcs.Exists(n => n.Id == echo.NpcId && SounderRules.IsEcho(n.Look)); // its world was unloaded meanwhile
            if (fade)
            {
                ReleaseSoundersEcho(pid, echo);
            }

            return;
        }

        if (!InSoundersChapter(s, "s5") || NextSoundersEcho(s.State.Milestones) is not { } next)
        {
            return;
        }

        if (!SoundersEchoMayStay(s))
        {
            ExplainMissingHearingDisc(s);
            return;
        }

        if (_echoScanAt.TryGetValue(pid, out double at) && _uptime < at)
        {
            return;
        }

        _echoScanAt[pid] = _uptime + EchoScanSeconds;
        if (!TryFindRuneGroup(s.State.Position, out var centre))
        {
            ExplainTooFewStones(s);
        }
        else if (EchoSiteBlocking(s.State.Milestones, next, centre, 0f) is not { } blockedBy)
        {
            SpawnSoundersEcho(s, next, centre);
        }
        else if (string.Equals(next, "tini", StringComparison.Ordinal))
        {
            ExplainSilentStones(s, centre, SoundersEchoTiniLine, _world.LocationId);
        }
        else
        {
            ExplainSilentStones(s, centre, SoundersEchoUsedLine, blockedBy);
        }
    }

    /// <summary>#4844: no Echo is heard without the hearing disc in the worn chest piece. A look of its own, so putting the disc
    /// in brings the Echo at once.</summary>
    private void ExplainMissingHearingDisc(PlayerSession s)
    {
        string pid = s.State.PlayerId;
        if (!_soundersState.WaitLookDue(pid, _uptime, EchoScanSeconds))
        {
            return;
        }

        if (!TryFindRuneGroup(s.State.Position, out var centre))
        {
            ExplainTooFewStones(s);
            return;
        }

        ExplainSilentStones(s, centre, SoundersEchoNoDiscLine, EchoArea(centre));
    }

    /// <summary>#4844: one or two rune stones around the player bring no Echo, with or without the hearing disc. Silent at the
    /// edge of a larger group: that one only wants the player to come closer.</summary>
    private void ExplainTooFewStones(PlayerSession s)
    {
        if (CountRuneStones(s.State.Position, out var stones) == 0 || TryFindRuneGroup(stones, out _))
        {
            _soundersState.StopWaiting(s.State.PlayerId);
            return;
        }

        ExplainSilentStones(s, stones, SoundersEchoFewStonesLine, EchoArea(stones));
    }

    /// <summary>The part of the world a place belongs to: what VEGA explained there she does not explain again.</summary>
    private string EchoArea(Vector3f centre)
        => string.Format(CultureInfo.InvariantCulture, "{0}:{1:0}:{2:0}", _world.LocationId,
            MathF.Floor(centre.X / EchoSiteSpacing), MathF.Floor(centre.Z / EchoSiteSpacing));

    /// <summary>#4844: the player stands at rune stones where no Echo can come and waits: VEGA says why, once per
    /// <paramref name="about"/>. A player who only walks past hears nothing.</summary>
    private void ExplainSilentStones(PlayerSession s, Vector3f centre, string line, string about)
    {
        double waited = _soundersState.WaitedAt(s.State.PlayerId, _world.LocationId, centre, _world.Circumference, _uptime);
        if (waited >= EchoWaitSeconds && SoundersPack is { } pack)
        {
            TellSoundersOnce(s, pack, line, about);
        }
    }

    /// <summary>The Echo goes, out of ITS world: the player may have left it, while others keep it resident (#4840; NPC ids are
    /// counted per world).</summary>
    private void ReleaseSoundersEcho(string playerId, SoundersEcho echo)
    {
        _soundersEchoes.Remove(playerId);
        if (_worlds.Find(echo.LocationId) is { } world
            && world.Npcs.RemoveAll(n => n.Id == echo.NpcId && SounderRules.IsEcho(n.Look)) > 0)
        {
            world.NpcListDirty = true; // goes out with that world's next flush
        }
    }

    /// <summary>The player leaves the game: their Echo goes with them, and at the same stones it comes again after a rejoin.</summary>
    private void ReleaseSoundersEchoOnLeave(PlayerSession s)
    {
        string pid = s.State.PlayerId;
        _echoScanAt.Remove(pid);
        _soundersState.StopWaiting(pid);
        if (_soundersEchoes.TryGetValue(pid, out var echo))
        {
            ReleaseSoundersEcho(pid, echo);
        }
    }

    /// <summary>An Echo can be heard: chapter 5 runs and the hearing disc sits in the worn obsidian chest.</summary>
    private bool SoundersEchoMayStay(PlayerSession s)
        => InSoundersChapter(s, "s5") && HasActiveSocketDisc(s.State, SoundersIds.DiscHearing);

    /// <summary>The next Echo this player has not questioned yet, in the order of the Song of Return's parts.</summary>
    internal static string? NextSoundersEcho(HashSet<string> milestones)
    {
        foreach (string id in SoundersIds.Echoes)
        {
            if (!milestones.Contains(SoundersIds.EchoMilestone(id)))
            {
                return id;
            }
        }

        return null;
    }

    /// <summary>The middle of the rune stones within <see cref="EchoRuneScanRadius"/> of <paramref name="at"/>, when there are
    /// at least <see cref="EchoRuneGroupSize"/> of them.</summary>
    private bool TryFindRuneGroup(Vector3f at, out Vector3f centre) => CountRuneStones(at, out centre) >= EchoRuneGroupSize;

    /// <summary>The rune stones within <see cref="EchoRuneScanRadius"/> of <paramref name="at"/> and their middle
    /// (<paramref name="at"/> when there are none).</summary>
    private int CountRuneStones(Vector3f at, out Vector3f centre)
    {
        centre = at;
        if (_content.GetBlock("rune_stone") is not { } rune)
        {
            return 0;
        }

        int cx = (int)Math.Floor(at.X), cy = (int)Math.Floor(at.Y), cz = (int)Math.Floor(at.Z);
        int count = 0;
        double sx = 0, sy = 0, sz = 0;
        for (int dx = -EchoRuneScanRadius; dx <= EchoRuneScanRadius; dx++)
        {
            for (int dy = -EchoRuneScanRadius; dy <= EchoRuneScanRadius; dy++)
            {
                for (int dz = -EchoRuneScanRadius; dz <= EchoRuneScanRadius; dz++)
                {
                    if (_world.GetBlockIfLoaded(new Vector3i(cx + dx, cy + dy, cz + dz)).Value == rune.NumericId.Value)
                    {
                        count++;
                        sx += cx + dx + 0.5;
                        sy += cy + dy;
                        sz += cz + dz + 0.5;
                    }
                }
            }
        }

        if (count > 0)
        {
            centre = new Vector3f((float)(sx / count), (float)(sy / count), (float)(sz / count));
        }

        return count;
    }

    /// <summary>Whether <paramref name="echoId"/> may come through at <paramref name="centre"/>: far enough from the places the
    /// other Echoes appeared, and — for Tini — on a world none of them was met on. <paramref name="margin"/>: blocks added to the spacing.</summary>
    private bool EchoSiteAllowed(HashSet<string> milestones, string echoId, Vector3f centre, float margin = 0f)
        => EchoSiteBlocking(milestones, echoId, centre, margin) is null;

    /// <summary>The place of another Echo (its milestone) that keeps <paramref name="echoId"/> from coming through here, or
    /// null.</summary>
    private string? EchoSiteBlocking(HashSet<string> milestones, string echoId, Vector3f centre, float margin)
    {
        float spacing = EchoSiteSpacing + margin;
        foreach (string key in milestones)
        {
            if (!TryParseEchoSite(key, out string id, out string location, out float x, out float z)
                || string.Equals(id, echoId, StringComparison.Ordinal)
                || !string.Equals(location, _world.LocationId, StringComparison.Ordinal))
            {
                continue;
            }

            if (string.Equals(echoId, "tini", StringComparison.Ordinal)
                || WrapDistSq(centre, new Vector3f(x, centre.Y, z)) < spacing * spacing)
            {
                return key;
            }
        }

        return null;
    }

    private static bool TryParseEchoSite(string key, out string id, out string location, out float x, out float z)
    {
        id = location = string.Empty;
        x = z = 0f;
        if (!key.StartsWith(EchoSitePrefix, StringComparison.Ordinal))
        {
            return false;
        }

        // snd:echo_site:<id>:<location>:<x>:<z> — the location id may hold colons, so read x and z from the end.
        string rest = key.Substring(EchoSitePrefix.Length);
        int firstColon = rest.IndexOf(':');
        int zColon = rest.LastIndexOf(':');
        int xColon = zColon > 0 ? rest.LastIndexOf(':', zColon - 1) : -1;
        if (firstColon <= 0 || xColon <= firstColon)
        {
            return false;
        }

        id = rest.Substring(0, firstColon);
        location = rest.Substring(firstColon + 1, xColon - firstColon - 1);
        return float.TryParse(rest.Substring(xColon + 1, zColon - xColon - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out x)
               && float.TryParse(rest.Substring(zColon + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out z);
    }

    /// <summary>Puts the Echo between the player and the stones (2.5 blocks from the player, at the player's feet) and
    /// remembers where it appeared; the first one, Elora, gets her scene.</summary>
    private void SpawnSoundersEcho(PlayerSession s, string echoId, Vector3f centre)
    {
        var p = s.State.Position;
        float dx = centre.X - p.X, dz = centre.Z - p.Z;
        float len = MathF.Max(0.001f, MathF.Sqrt((dx * dx) + (dz * dz)));
        float step = MathF.Min(2.5f, len);
        var pos = new Vector3f(p.X + (dx / len * step), p.Y, p.Z + (dz / len * step));

        string name = char.ToUpperInvariant(echoId[0]) + echoId.Substring(1);
        int npc = SpawnSounderNpc(SoundersIds.Echo, pos, name, echoId, leash: 1.2f);
        _soundersEchoes[s.State.PlayerId] = new SoundersEcho { EchoId = echoId, NpcId = npc, LocationId = _world.LocationId, Pos = pos };

        s.State.Milestones.RemoveWhere(k => k.StartsWith(EchoSitePrefix + echoId + ":", StringComparison.Ordinal));
        s.State.Milestones.Add(string.Format(CultureInfo.InvariantCulture, "{0}{1}:{2}:{3:0}:{4:0}",
            EchoSitePrefix, echoId, _world.LocationId, centre.X, centre.Z));
        if (string.Equals(echoId, "elora", StringComparison.Ordinal))
        {
            PlayCutscene(s, SoundersIds.PackId, "snd.first_echo", anchor: pos);
        }
    }

    /// <summary>A Sounders dialog ended: an Echo's turns into <c>echo:questioned</c> (once — the dialog is once per player),
    /// and the Echo fades a moment later.</summary>
    private void OnSoundersDialogDone(PlayerSession s, string dialogKey)
    {
        const string EchoDialogPrefix = "snd_echo_";
        if (string.IsNullOrEmpty(dialogKey) || !dialogKey.StartsWith(EchoDialogPrefix, StringComparison.Ordinal))
        {
            OnSoundersOverDialogDone(s, dialogKey ?? string.Empty); // #3910: Elora and Kamo on the other side
            return;
        }

        string echoId = dialogKey.Substring(EchoDialogPrefix.Length);
        if (s.State.Milestones.Contains(SoundersIds.EchoMilestone(echoId)))
        {
            MarkJournalDirty(s);
            RaiseGameEvent(s, GameEventKeys.EchoQuestioned, echoId);
        }

        if (_soundersEchoes.TryGetValue(s.State.PlayerId, out var echo) && string.Equals(echo.EchoId, echoId, StringComparison.Ordinal))
        {
            echo.FadeAt = _uptime + EchoFadeSeconds;
        }
    }

    // --- Test seams --------------------------------------------------------------------------------------------------------

    /// <summary>Test seam: the NPC id of the Echo standing for <paramref name="playerId"/>, or -1.</summary>
    internal int SoundersEchoNpcForTest(string playerId)
        => _soundersEchoes.TryGetValue(playerId, out var e) ? e.NpcId : -1;

    /// <summary>Test seam: the id of the Echo standing for <paramref name="playerId"/>, or null.</summary>
    internal string? SoundersEchoIdForTest(string playerId)
        => _soundersEchoes.TryGetValue(playerId, out var e) ? e.EchoId : null;
}
