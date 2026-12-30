// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Sounders;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The singing shrines' discs (#4842). Two Song Discs used to come from hiding places alone, and only about every third
/// monument has one. Now every singing shrine — the one-of-a-kind Singing Shrine, a rune shrine, a ring somebody built — gives
/// each player the next disc they miss (<see cref="SongDiscs.LootOrder"/>), once, for its echo game. The hiding places keep
/// theirs. Which shrines gave something is the player's own milestone (<see cref="ShrineDiscPrefix"/>), so several players at
/// one shrine each get what they need. The file also holds the few words VEGA says about places that have nothing to give.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Per-player milestone of a shrine that gave a disc: <c>snd:shrine_disc:&lt;location&gt;:&lt;x&gt;:&lt;z&gt;</c>.</summary>
    internal const string ShrineDiscPrefix = "snd:shrine_disc:";

    /// <summary>Spoken when a shrine gave a disc.</summary>
    internal const string SoundersShrineDiscLine = "vega.sounders.shrine_disc";

    /// <summary>Spoken when a shrine that gave its disc is played again while the player still needs one.</summary>
    internal const string SoundersShrineUsedLine = "vega.sounders.shrine_used";

    /// <summary>Spoken when this world has no monument left a sound chamber could open under.</summary>
    internal const string SoundersNoChamberLine = "vega.sounders.no_chamber";

    /// <summary>A shrine this close to one that gave a disc is the same one (blocks): the middle of a rebuilt ring moves.</summary>
    private const float SameShrineRange = 12f;

    /// <summary>The two discs the search step (<see cref="SoundersMoreDiscsStep"/>) counts.</summary>
    private static readonly string[] SearchedDiscs = { SoundersIds.DiscBuilders, SoundersIds.DiscHearing };

    /// <summary>Whether the player still has to come by this disc: neither decoded nor at hand — carried, worn, in a relic cache
    /// locked to them, or handed to them and now in a Song Spindle of this world.</summary>
    private bool ShrineDiscMissing(PlayerState p, string disc)
        => !p.Milestones.Contains(SoundersIds.DiscMilestone(disc)) && !CarriesSounderItem(p, disc) && !WaitsInOwnRelicCache(p, disc)
           && !(p.Milestones.Contains(SongDiscs.GotMilestone(disc)) && SounderItemAtHand(p, disc));

    /// <summary>Whether one of the two discs the search step counts is missing. If not, they want decoding, not searching.</summary>
    private bool SearchedDiscMissing(PlayerState p) => SearchedDiscs.Any(d => ShrineDiscMissing(p, d));

    /// <summary>The next disc a shrine gives this player, or null when none is missing. A shrine gives only once, so a searched
    /// disc the player never had comes before one they were handed and do not carry (it may lie in a crate); the hunger disc,
    /// which no step waits for, comes last.</summary>
    private string? NextShrineDisc(PlayerState p)
        => SearchedDiscs.Where(d => ShrineDiscMissing(p, d)).OrderBy(d => p.Milestones.Contains(SongDiscs.GotMilestone(d))).FirstOrDefault()
           ?? SongDiscs.LootOrder.FirstOrDefault(d => ShrineDiscMissing(p, d));

    /// <summary>Whether the shrine at <paramref name="centre"/> on the active world gave the owner of these milestones a disc.</summary>
    private bool ShrineGaveDisc(HashSet<string> milestones, Vector3f centre)
    {
        string prefix = ShrineDiscPrefix + _world.LocationId + ":";
        foreach (string key in milestones)
        {
            if (!key.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            string[] at = key.Substring(prefix.Length).Split(':');
            if (at.Length == 2 && int.TryParse(at[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
                && int.TryParse(at[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int z)
                && WrapDistSq(centre, new Vector3f(x + 0.5f, centre.Y, z + 0.5f)) <= SameShrineRange * SameShrineRange)
            {
                return true;
            }
        }

        return false;
    }

    private void MarkShrineGaveDisc(PlayerSession s, Vector3f centre)
    {
        var cell = Canon((int)MathF.Floor(centre.X), (int)MathF.Floor(centre.Y), (int)MathF.Floor(centre.Z));
        s.State.Milestones.Add(string.Format(CultureInfo.InvariantCulture, "{0}{1}:{2}:{3}", ShrineDiscPrefix, _world.LocationId, cell.X, cell.Z));
    }

    /// <summary>Whether a strike on this shrine starts the echo game for a disc. Never while the stone's own word is wanted
    /// (<see cref="SoundersThinStandIn"/>) or the crossing disc is in the socket: then the stones have another job.</summary>
    private bool ShrineOffersDisc(PlayerSession s, MelodySite site)
    {
        if (!SoundersStoryLootDue(s) || NextShrineDisc(s.State) is null || SoundersStepRuns(s, SoundersThinStandIn)
            || HasActiveSocketDisc(s.State, SoundersIds.DiscCrossing))
        {
            return false;
        }

        if (!ShrineGaveDisc(s.State.Milestones, site.CentreF))
        {
            return true;
        }

        if (SoundersStepRuns(s, SoundersMoreDiscsStep) && SearchedDiscMissing(s.State) && SoundersPack is { } pack)
        {
            TellSoundersOnce(s, pack, SoundersShrineUsedLine, _world.LocationId + ":" + site.Id);
        }

        return false;
    }

    /// <summary>The echo game was won for a disc: the player's next missing one, and the shrine is done for them.</summary>
    private void GiveShrineDisc(PlayerSession s)
    {
        if (_soundersState.ShrineOf(s.State.PlayerId, _world.LocationId) is not { } shrine || !SoundersStoryLootDue(s)
            || ShrineGaveDisc(s.State.Milestones, shrine) || NextShrineDisc(s.State) is not { } disc || SoundersPack is not { } pack)
        {
            return;
        }

        MarkShrineGaveDisc(s, shrine);
        GiveSoundersItem(s, disc, 1); // the backpack, else the hold, else at the player's feet
        MarkJournalDirty(s);
        _repo.SavePlayer(s.State);
        SendPackLine(s, pack, SoundersShrineDiscLine);
        RenewSoundersMarkers(s);
    }

    /// <summary>One pack line per player and <paramref name="about"/>, until the server restarts.</summary>
    private void TellSoundersOnce(PlayerSession s, CompiledPack pack, string line, string about)
    {
        if (_soundersState.TellOnce(s.State.PlayerId, line + "|" + about))
        {
            SendPackLine(s, pack, line);
        }
    }
}
