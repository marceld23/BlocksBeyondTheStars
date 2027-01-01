// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// What the story asks for when every lead of the chapter that can be followed from here is done (#4723): the stand-ins
/// (<see cref="StoryLeadTypes.Fallbacks"/>) again — a fragment on this world, a settlement job — because both go on adding
/// points, and a bare "explore" only without them. A returned stand-in is guidance only: its key, the chapter bonus and the
/// memory were given the first time.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Whether another destroyed machine still adds to the story: the world fields machines and the kills have not
    /// reached the pack's cap. The texts read it; the rules keep reading <see cref="StoryMachinesActive"/>.</summary>
    private bool StoryKillsCount
        => StoryMachinesActive && _story is not null && _storyState.MachineKills < _story.KillContributionCap;

    /// <summary>The first stand-in that can be followed from here although it is done — called when no lead is open.</summary>
    private static ResolvedStoryLead? ReturnedStandIn(PlayerSession s, StoryLeadCache cache)
    {
        foreach (string kind in StoryLeadTypes.Fallbacks)
        {
            if (cache.Leads.Find(l => l.Kind == kind && l.Feasible) is { } lead)
            {
                lead.Repeated = true;
                if (lead.Settlement is not null && lead.ObjKey == NextGoalRules.SettlementKey)
                {
                    lead.ObjKey = NextGoalRules.Known(s, NextGoalRules.SettlementAgainKey, lead.ObjKey); // #4910: "another job?"
                }

                return lead;
            }
        }

        return null;
    }

    /// <summary>Which of the resolved leads only a jump can reach (#4727), by their place in the list.</summary>
    private static int NeedsJumpMask(StoryLeadCache cache)
    {
        int mask = 0;
        for (int i = 0; i < cache.Leads.Count; i++)
        {
            mask |= cache.Leads[i].NeedsJump ? 1 << i : 0;
        }

        return mask;
    }

    /// <summary>The Journal's lead rows of the VEGA page (#2475): the current chapter's own leads (done or open — #4727: one only a
    /// jump can reach names the jump generator) and the stand-in or "explore" while it is on the chip. Empty before the track
    /// starts and without leads.</summary>
    private NetStoryLead[] JournalLeads(PlayerSession s)
    {
        if (!LeadsActive || _story is null || !StoryTrackStarted(s))
        {
            return Array.Empty<NetStoryLead>();
        }

        var cache = LeadsFor(s);
        var rows = new List<NetStoryLead>();
        var wait = StoryWaitingFor();
        if (wait is not null)
        {
            rows.Add(new NetStoryLead // #4832: why the chapter does not move on, and what helps — before its leads
            {
                ChapterId = ChapterAt(cache.ChapterIndex)?.Id ?? string.Empty,
                Type = "wait",
                Key = wait.TextKey,
                Current = true,
            });
        }

        foreach (var lead in cache.Leads)
        {
            if (lead.StandIn && lead != cache.Current)
            {
                continue;
            }

            rows.Add(new NetStoryLead
            {
                ChapterId = lead.ChapterId,
                Index = lead.Number,
                Type = lead.Lead.Type ?? string.Empty,
                Key = lead.ObjKey,
                Arg = lead.ChipArg,
                Done = lead != cache.Current && LeadDone(s, lead), // a returned stand-in is a task again
                Current = wait is null && lead == cache.Current,
                StandIn = lead.StandIn,
                NeedsKey = lead.NeedsJump && !LeadDone(s, lead) ? _content.GetShipModule("jump_generator")?.NameKey ?? string.Empty : string.Empty,
            });
        }

        if (cache.Current is null && cache.ExploreKey.Length > 0 && ChapterAt(cache.ChapterIndex) is { } chapter)
        {
            rows.Add(new NetStoryLead
            {
                ChapterId = chapter.Id,
                Index = 0,
                Type = StoryLeadTypes.Explore,
                Key = cache.ExploreKey,
                Current = wait is null,
                StandIn = true,
            });
        }

        return rows.ToArray();
    }

    /// <summary>Test seam: records that a unique site's world skipped the site (a world stamped before the sites existed,
    /// #1129) — what the first load of such a world writes.</summary>
    internal void RecordUniqueSiteSkipForTest(string bodyId, string siteKind)
    {
        _meta.Placements.Add(new Shared.State.StructurePlacementRecord
        {
            LocationId = bodyId,
            Kind = "unique:" + UniqueSiteKey(siteKind),
            Index = 0,
            Placed = false,
        });
        foreach (var s in _sessions.Values)
        {
            s.Story.StoryLeads.Valid = false;
        }
    }
}
