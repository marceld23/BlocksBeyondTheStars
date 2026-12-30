// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The VEGA texts a client of v2026.12.30 does not have (#4838). It joins an updated server and would show the raw
/// <c>[key]</c>. It is told apart by the missing <see cref="ClientFeatures.Goals1"/>. For such a client:
/// <list type="bullet">
/// <item>a spoken line keeps its key and carries the sentence too, in the player's language and with device-neutral key words;
/// the client shows a line's text before its key;</item>
/// <item>a line whose buttons it cannot label comes without buttons;</item>
/// <item>the objective line and the Journal have no field for a sentence, so a key the client knows stands in.</item>
/// </list>
/// A key added while <c>goals1</c> has not been released yet belongs in here as well. The goals themselves
/// (<c>vega.goal.*</c>) go only to clients that know them.
/// </summary>
internal static class OlderClientTexts
{
    /// <summary>The lines VEGA speaks.</summary>
    internal static readonly IReadOnlyCollection<string> Spoken = new HashSet<string>(StringComparer.Ordinal)
    {
        "vega.step.offer_skip_named",
        "vega.hint.hunger_harmless", "vega.hint.better_weapon", "vega.hint.better_weapon_build", "vega.hint.story_start_now",
        "vega.hint.guard_fighter",
        "vega.sounders.shrine_disc", "vega.sounders.shrine_used", "vega.sounders.no_chamber",
        "vega.sounders.echo_no_disc", "vega.sounders.echo_few_stones", "vega.sounders.echo_used", "vega.sounders.echo_tini",
        "story.sounders.s3.place.hint", "story.sounders.s4.blaster.hint", "story.sounders.s7.land.hint",
        "story.vega.m.tools.1.start", "story.vega.m.tools.1.hint",
        "story.vega.m.tools.2.start", "story.vega.m.tools.2.hint", "story.vega.m.tools.2.done",
        "story.tutorial.b1.jump.hint", "story.tutorial.b1.hotbar.hint", "story.tutorial.b1.menu.hint", "story.tutorial.b1.codex.hint",
        "story.tutorial.b2.bars.start_no_harm", "story.tutorial.b2.lamp.hint",
        "story.tutorial.b3.mine.hint", "story.tutorial.b3.job.start", "story.tutorial.b3.backpack.hint",
        "story.tutorial.b4.plate.hint", "story.tutorial.b4.place.hint", "story.tutorial.b4.rotate.hint",
        "story.tutorial.b5.scan.hint", "story.tutorial.b5.knowledge.hint",
        "story.tutorial.b6.launch.hint", "story.tutorial.b6.fly.hint", "story.tutorial.b6.shipscan.hint", "story.tutorial.b6.dock.hint",
        "story.tutorial.b6.trade.hint", "story.tutorial.b6.job.hint", "story.tutorial.b6.land.hint", "story.tutorial.b6.pad.hint",
        "story.tutorial.b6.home.hint",
        "story.tutorial.c1.forge.hint", "story.tutorial.c2.progress.hint", "story.tutorial.c3.inside.hint", "story.tutorial.c4.undock.hint",
        "story.tutorial.c5.travel.hint", "story.tutorial.c5.forge.hint", "story.tutorial.c5.wormhole.hint", "story.tutorial.c6.switch.hint",
        "robot.talk.18",
    };

    /// <summary>Button labels.</summary>
    internal static readonly IReadOnlyCollection<string> Labels = new HashSet<string>(StringComparer.Ordinal) { GameServer.ChoiceKeepTrying };

    /// <summary>Objectives and Journal rows, each with the key that stands in: the thing it is about.</summary>
    internal static readonly IReadOnlyDictionary<string, string> StandIns = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["story.vega.wait.tools"] = "item.titanium_drill.name",
        ["story.vega.wait.tools.obj"] = "item.titanium_drill.name",
        ["story.vega.wait.tools_alone"] = "item.titanium_drill.name",
        ["story.vega.wait.tools_alone.obj"] = "item.titanium_drill.name",
        ["story.vega.m.tools.title"] = "item.titanium_drill.name",
        ["story.vega.m.tools.1.obj"] = "item.titanium_plate.name",
        ["story.vega.m.tools.2.obj"] = "item.titanium_drill.name",
    };

    private static string Known(string key) => StandIns.TryGetValue(key, out string? other) ? other : key;

    /// <summary>Makes a line readable; <paramref name="compose"/> writes the sentence of a key and its argument.</summary>
    internal static void Fit(PlayerSession s, ShipAiLine line, Func<string, string, string> compose)
    {
        if (s.SupportsGoals)
        {
            return;
        }

        if (line.Text.Length == 0 && Spoken.Contains(line.LineKey))
        {
            line.Text = compose(line.LineKey, line.LineArg);
        }

        if (line.Choices.Any(c => ShipAiChoices.TryDecode(c, out string label, out _, out _, out _) && Labels.Contains(label)))
        {
            line.Choices = Array.Empty<string>();
        }

        line.ObjectiveKey = Known(line.ObjectiveKey);
    }

    internal static void Fit(PlayerSession s, ObjectiveList objectives)
    {
        if (s.SupportsGoals)
        {
            return;
        }

        foreach (var row in objectives.Items)
        {
            row.Key = Known(row.Key);
        }
    }

    internal static void Fit(PlayerSession s, StoryPackStates states)
    {
        if (s.SupportsGoals)
        {
            return;
        }

        foreach (var pack in states.Packs)
        {
            foreach (var lead in pack.Leads)
            {
                lead.Key = Known(lead.Key);
            }

            foreach (var mission in pack.Missions)
            {
                mission.TitleKey = Known(mission.TitleKey);
                foreach (var step in mission.Steps)
                {
                    step.Key = Known(step.Key);
                }
            }
        }
    }
}
