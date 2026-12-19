// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// One NPC dialogue (#1127, the long-reserved "item 15" Dialog backend): a tiny node graph — each node is a
/// prompt with 2–3 choices, each choice carries a response, an optional jump to a follow-up node, and an
/// optional consequence. Engine dialogues load from <c>data/dialogs.json</c> (optional — no file, no
/// dialogues); a story pack may ship its own for its authored characters (#1128). All text is locale keys;
/// the server resolves them per player (dialogue is per-player content — never the shared greeting cache).
/// </summary>
public sealed class DialogDefinition
{
    /// <summary><see cref="Home"/>: offered to every NPC (the default).</summary>
    public const string HomeAny = "";

    /// <summary><see cref="Home"/>: only the residents of a base the talking player owns (#2594).</summary>
    public const string HomeOwnBase = "own_base";

    /// <summary><see cref="Home"/>: never the residents of a base the talking player owns — a visitor's talk (#2594).</summary>
    public const string HomeAway = "away";

    /// <summary><see cref="Home"/>: only the residents of a lodge, the wilderness folk's huts (#2641) — their talk is about
    /// their work out in the wild, never offered to a villager or a wanderer of the same job.</summary>
    public const string HomeLodge = "lodge";

    /// <summary><see cref="Home"/>: only the wanderers (#2646), the travellers met out in the open — their talk is about
    /// the road, never offered to a lodge resident or a villager of the same job.</summary>
    public const string HomeWander = "wander";

    public string Key { get; set; } = string.Empty;

    /// <summary>NPC role this dialogue attaches to ("vendor" / "quartermaster" / "settler"), or "" for any.
    /// Ignored when <see cref="Character"/> is set — an authored character owns their dialogue outright.</summary>
    public string Role { get; set; } = string.Empty;

    /// <summary>NPC job this dialogue belongs to (2026-09 professions, e.g. "doctor", "streamer"), or "" for a role dialogue.
    /// A job dialogue matches only NPCs of that job; a profession NPC never takes a plain role dialogue (the doctor does
    /// not hand out the vendor's favour chain).</summary>
    public string Job { get; set; } = string.Empty;

    /// <summary>Authored story-pack character id (#1128) this dialogue belongs to, or "" for a role dialogue.</summary>
    public string Character { get; set; } = string.Empty;

    /// <summary>Minimum relationship stage: "" (anyone), "known" or "trusted" — the npcThread convention.</summary>
    public string MinStage { get; set; } = string.Empty;

    /// <summary>True → each player can complete this dialogue once per save (persisted as a milestone).</summary>
    public bool OncePerPlayer { get; set; }

    /// <summary>Planet-type keys this dialogue is offered on (#1793) — empty = every world. The G.D.S. lines
    /// belong to the lava-desert city and nowhere else; an unknown key simply never matches.</summary>
    public List<string> PlanetTypes { get; set; } = new();

    /// <summary>Where the NPC must live relative to the talking player (#2594): <see cref="HomeAny"/> (""),
    /// <see cref="HomeOwnBase"/> ("own_base" — a resident of the player's own base: "welcome home" talk) or
    /// <see cref="HomeAway"/> ("away" — anyone else: "we don't get many visitors") or <see cref="HomeLodge"/> ("lodge" — a
    /// lodge resident) or <see cref="HomeWander"/> ("wander" — a wanderer). Authored order stays the priority.</summary>
    public string Home { get; set; } = HomeAny;

    /// <summary>True → with AI personalisation on, the OPENING prompt (node 0 only) may be re-worded in the NPC's voice
    /// when a re-wording is already cached (#2594, purpose <c>dialog_open</c>). Choices, responses, branches and
    /// consequences always stay authored.</summary>
    public bool AiPrompt { get; set; }

    /// <summary>#3910: conditions (the story grammar; a string or a list = all of them) under which the talking player is
    /// offered this dialogue at all — while one fails the dialogue is passed over and the next match is asked. For a
    /// character with one talk per part of a story (the Sounders' Eldest: the plea before the Bridge Song,
    /// <c>not:chapter:sounders:s8</c>, the thin stones after it, <c>chapter:sounders:s8</c>). Empty = always.</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(Story.StoryConditionListConverter))]
    public List<string> VisibleIf { get; set; } = new();

    /// <summary>Whether <paramref name="home"/> is one of the known <see cref="Home"/> values.</summary>
    public static bool IsValidHome(string? home)
        => string.IsNullOrEmpty(home) || home == HomeOwnBase || home == HomeAway || home == HomeLodge || home == HomeWander;

    /// <summary>The nodes, entered at index 0. 2–3 nodes cover every authored dialogue.</summary>
    public List<DialogNode> Nodes { get; set; } = new();

    /// <summary>#4464: what is wrong with the dialogue's opening lines (<see cref="DialogNode.PromptVariants"/>,
    /// <see cref="DialogNode.AgainPromptKeys"/>) — set on a later node (only node 0 opens a talk), an empty entry, or a key
    /// named twice among node 0's openings. Empty = fine. Whether the keys resolve is the locale checks' job.</summary>
    public IEnumerable<string> OpeningProblems()
    {
        for (int i = 1; i < Nodes.Count; i++)
        {
            if (Nodes[i].PromptVariants.Count > 0 || Nodes[i].AgainPromptKeys.Count > 0)
            {
                yield return $"Dialogue '{Key}' node {i} has promptVariants/againPromptKeys — only node 0 opens a talk.";
            }
        }

        if (Nodes.Count == 0)
        {
            yield break;
        }

        var seen = new HashSet<string>(System.StringComparer.Ordinal) { Nodes[0].PromptKey };
        foreach (string key in Nodes[0].PromptVariants.Concat(Nodes[0].AgainPromptKeys))
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                yield return $"Dialogue '{Key}' has an empty entry in promptVariants/againPromptKeys.";
            }
            else if (!seen.Add(key))
            {
                yield return $"Dialogue '{Key}' names the opening '{key}' twice.";
            }
        }
    }
}

/// <summary>One prompt the NPC speaks, with the player's possible replies.</summary>
public sealed class DialogNode
{
    public string PromptKey { get; set; } = string.Empty;

    /// <summary>#4464, node 0 only: more opening lines besides <see cref="PromptKey"/>. The opening is picked from
    /// <see cref="PromptKey"/> plus these, deterministically per NPC memory key and in-game day — neighbours say different
    /// things, the same NPC keeps its line for the day and may say another the next. Every variant must fit the node's
    /// replies. Empty = <see cref="PromptKey"/> alone (every dialogue before #4464).</summary>
    public List<string> PromptVariants { get; set; } = new();

    /// <summary>#4464, node 0 only: opening lines used INSTEAD of <see cref="PromptKey"/>/<see cref="PromptVariants"/> once
    /// the talking player has an interaction on record with this very NPC ("Oh, you again!"); picked the same way. A
    /// <c>{player}</c> in a line becomes the player's name — such a line is offered only from the "known" stage on.
    /// Empty = no again-lines.</summary>
    public List<string> AgainPromptKeys { get; set; } = new();

    public List<DialogChoice> Choices { get; set; } = new();
}

/// <summary>One player reply: what they say, how the NPC answers, where the dialogue goes next, and what it
/// does. The server owns the walk and the consequence — an optional LLM may one day rephrase the prose, but
/// it never decides a branch.</summary>
public sealed class DialogChoice
{
    public string TextKey { get; set; } = string.Empty;

    public string ResponseKey { get; set; } = string.Empty;

    /// <summary>Index of the follow-up node, or -1 (default) to end the dialogue after the response.</summary>
    public int Next { get; set; } = -1;

    /// <summary>Optional consequence, colon-separated: "standing:&lt;n&gt;" (relationship bump),
    /// "fragment:&lt;key&gt;" (hand over a story fragment), "gift:&lt;item&gt;:&lt;n&gt;" (a small present),
    /// "radio:&lt;lineKey&gt;" (the NPC calls the player over the radio a little later), "milestone:&lt;key&gt;" (#3347, a story
    /// pack's dialog only: sets a per-player milestone in the pack's own namespace — <c>Story.StoryPackMilestones</c>). "" = none.</summary>
    public string Consequence { get; set; } = string.Empty;

    /// <summary>On a once-per-player dialogue: true keeps the dialogue OPEN when this choice ends it — a
    /// polite "another time" must never burn the player's only chance at the real conversation.</summary>
    public bool KeepOpen { get; set; }

    /// <summary>#3347: conditions (the story grammar; a string or a list = all of them) under which the talking player is
    /// offered this reply at all — a reply whose condition fails is left out (the Sounders: the strong answers to Roll appear
    /// once the player questioned the matching Echo, <c>milestone:snd:echo:kamo</c>). Empty = always offered.</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(Story.StoryConditionListConverter))]
    public List<string> VisibleIf { get; set; } = new();

    /// <summary>#3347: a melody the reply is sung as — letters A–Z (and spaces) of the Sounders' note alphabet
    /// (<c>Sounders.SounderAlphabet.Encode</c>). The client shows the reply as note symbols and plays it in the Sounder voice
    /// (instrument 4). Empty = a spoken reply.</summary>
    public string Melody { get; set; } = string.Empty;
}
