// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Story;

/// <summary>
/// One narrator beat in a story pack's ordered arc. Beats reveal strictly in <see cref="Index"/> order, each
/// gated by a <see cref="Threshold"/> on the story-progress score (see <see cref="StoryEngine"/>). The
/// <see cref="TextKey"/> is a locale key the narrator (e.g. VEGA) speaks — bilingual DE+EN like all in-game
/// text. The pack is story-agnostic data: nothing here is VEGA-specific.
/// </summary>
public sealed class StoryBeat
{
    /// <summary>Position in the arc (0-based). Beats are revealed in ascending index order.</summary>
    public int Index { get; set; }

    /// <summary>Short dev-facing working title (not shown to players).</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Locale key spoken by the narrator when this beat reveals (must exist in DE+EN once wired to UI).</summary>
    public string TextKey { get; set; } = string.Empty;

    /// <summary>Progress score at/above which this beat reveals (monotonic across the arc).</summary>
    public int Threshold { get; set; }

    /// <summary>#4831: the threshold in a world created with the new pace (<c>WorldMetadata.PacingVersion</c> ≥ 1); unset =
    /// <see cref="Threshold"/> there too. The server resolves it once (<see cref="StoryDefinition.ForPace"/>), so every
    /// reader keeps reading <see cref="Threshold"/>.</summary>
    public int? NewThreshold { get; set; }

    /// <summary>#4831: what the arc waits for before this beat in a world created with the new pace; null = only the
    /// score.</summary>
    public StoryBeatGate? WaitsFor { get; set; }

    /// <summary>Optional knowledge points granted to the revealing player when this beat first fires.</summary>
    public int KnowledgeReward { get; set; }

    /// <summary>Cutscene played when this beat reveals to a player (#2466 binding; the server API exists since #2467, the
    /// beat reveal wires it in step 11); empty = the beat speaks as a line only (today's behaviour).</summary>
    public string Cutscene { get; set; } = string.Empty;

    /// <summary>This beat with the new pace's threshold as its <see cref="Threshold"/>.</summary>
    internal StoryBeat WithNewThreshold()
    {
        var copy = (StoryBeat)MemberwiseClone();
        copy.Threshold = NewThreshold ?? Threshold;
        return copy;
    }
}

/// <summary>
/// What the arc waits for before a beat (#4831), in a world created with the new pace. The beat's threshold still has to be
/// reached. It then comes once any player has ever owned a drill of <see cref="DrillTier"/> or better, or once the story
/// score reaches <see cref="OrScore"/>. A world that hands everything out, or tells its story densely, never waits (the
/// server's rule).
/// </summary>
public sealed class StoryBeatGate
{
    /// <summary>The tool tier of the drill somebody must have owned (2 = the titanium drill).</summary>
    public int DrillTier { get; set; }

    /// <summary>The score (scaled like the thresholds) at which the beat comes without the drill, so the arc always ends.</summary>
    public int OrScore { get; set; }

    /// <summary>Locale key of the sentence the Journal shows while the arc waits.</summary>
    public string TextKey { get; set; } = string.Empty;

    /// <summary>Locale key of the same in a few words, for the objective line.</summary>
    public string ChipKey { get; set; } = string.Empty;

    /// <summary><see cref="TextKey"/> for a world created without settlements, so nobody is sent to look for one; empty = the
    /// same text there.</summary>
    public string NoSettlementsTextKey { get; set; } = string.Empty;

    /// <summary><see cref="ChipKey"/> for a world created without settlements; empty = the same text there.</summary>
    public string NoSettlementsChipKey { get; set; } = string.Empty;
}

/// <summary>
/// One findable net fragment of a story pack — a text-only story find (distinct from the knowledge
/// mini-game dataqubes). Placed in the world (structures + scattered on planet surfaces); picking one up
/// reveals its archive <see cref="TextKey"/> and advances the shared story. Deduped by <see cref="Key"/>.
/// </summary>
public sealed class StoryFragment
{
    /// <summary>Unique fragment id (the dedupe key tracked in <c>StoryState.FoundFragmentKeys</c>).</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Lore category: vega | sps | guardian | network | settler | netnode (for the reader/icon).</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Locale key of the archive text shown on pickup (bilingual DE+EN).</summary>
    public string TextKey { get; set; } = string.Empty;

    /// <summary>Relative draw weight (rarity) when picking which fragment a spot holds.</summary>
    public int Weight { get; set; } = 1;
}

/// <summary>
/// One personal player memory — a fragment of the cloned SPS member's life, unlocked (in order) when the
/// player defeats the Guardian's machines. Per-player + non-contradictory in multiplayer (each player is a
/// different neural imprint). Tracked per-player in <c>PlayerState.Milestones</c> as <c>story:mem:&lt;key&gt;</c>.
/// </summary>
public sealed class StoryMemory
{
    /// <summary>Unique memory id (the per-player unlock key).</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Locale key of the memory text (bilingual DE+EN), shown in the reader on unlock.</summary>
    public string TextKey { get; set; } = string.Empty;
}

/// <summary>
/// One rebuttal the player can offer at a <see cref="CoreArgument"/> node of the finale dialogue duel. The
/// core is defeated <b>by contradiction, not by weapons</b>: exactly one choice per node is <see cref="Correct"/>
/// (it exposes a real flaw in the core's logic and advances the duel); the others are dismissed and the player
/// stays on the node to try again (you cannot lose the duel, only fail to progress). All text is a locale key
/// (bilingual DE+EN).
/// </summary>
public sealed class CoreArgumentChoice
{
    /// <summary>Locale key of the player's rebuttal option shown in the duel panel.</summary>
    public string TextKey { get; set; } = string.Empty;

    /// <summary>True if this rebuttal exposes a real contradiction — it advances the duel toward shutdown.</summary>
    public bool Correct { get; set; }

    /// <summary>Locale key of the core's reaction to this pick: a concession when <see cref="Correct"/>, a
    /// dismissal otherwise.</summary>
    public string ResponseKey { get; set; } = string.Empty;
}

/// <summary>
/// One node of the finale's argument duel (story P6, stage 4). The core states its logic
/// (<see cref="PromptKey"/>); the player answers with one of the <see cref="Choices"/>. The pack's nodes are
/// walked <b>in order</b>; clearing the last one shuts the core down (pacification). Story-agnostic data, like
/// the rest of the pack.
/// </summary>
public sealed class CoreArgument
{
    /// <summary>Stable node id (dev-facing; the duel walks the list in order).</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Locale key of the core's statement/challenge at this node (bilingual DE+EN).</summary>
    public string PromptKey { get; set; } = string.Empty;

    /// <summary>The player's rebuttal options; exactly one should be the contradiction that advances the duel.</summary>
    public List<CoreArgumentChoice> Choices { get; set; } = new();
}

/// <summary>
/// One tag-filtered ambient NPC line of a story pack (P7). Settlement/station NPCs may speak these as their
/// greeting/idle flavour, picked by the world's tags + how far the story has come (a "knowledge level"), so
/// villages and machine-logs react to progress. The LLM backend, when on, may rephrase non-canonically; with
/// AI off these are spoken verbatim.
/// </summary>
public sealed class FlavourLine
{
    /// <summary>Unique id (for dedupe/debug).</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Locale key of the spoken line (bilingual DE+EN).</summary>
    public string TextKey { get; set; } = string.Empty;

    /// <summary>World tags this line fits (e.g. biome / settlement theme); empty = any world.</summary>
    public List<string> WorldTags { get; set; } = new();

    /// <summary>Minimum world knowledge level (0 = none … 4 = the core is known) before this line is eligible.</summary>
    public int MinKnowledge { get; set; }

    /// <summary>Restrict to an NPC role (e.g. "vendor"); empty = any role.</summary>
    public string Role { get; set; } = string.Empty;

    /// <summary>Relative draw weight when several lines are eligible.</summary>
    public int Weight { get; set; } = 1;
}

/// <summary>
/// One mission thread of a story pack (P7): wraps the existing random missions so that turning in a matching
/// mission also yields a story <b>fragment</b> (and the usual milestone), threading the procedural mission flow
/// into the arc without bespoke quests.
/// </summary>
public sealed class MissionThread
{
    /// <summary>Case-insensitive substring matched against the completed mission's type key (<c>NameKey</c>) or
    /// id — e.g. "settlement" matches all settlement missions ("" = any mission).</summary>
    public string MissionIdContains { get; set; } = string.Empty;

    /// <summary>The net-fragment key awarded on turn-in (deduped like any fragment; "" = none).</summary>
    public string FragmentKey { get; set; } = string.Empty;
}

/// <summary>
/// One environmental lore text of a story pack (#1111): a rune inscription, wreck log, ruin note or vault
/// plaque, revealed when the player scans/loots the matching site kind. Data-driven per <see cref="Site"/>,
/// weighted, and gated by the world's knowledge level like the flavour lines — texts that would spoil a
/// beat stay locked until the story has come far enough. Found texts persist per player.
/// </summary>
public sealed class LoreSite
{
    /// <summary>Unique id — the per-player found/dedupe key (<c>PlayerState.Milestones</c> "lore:&lt;key&gt;").</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>The site kind this text belongs to: monument | wreck | vault | data_terminal | ruin |
    /// bandit_camp | chest | settlement | factory.</summary>
    public string Site { get; set; } = string.Empty;

    /// <summary>Locale key of the readable text (bilingual DE+EN in the pack's locale files).</summary>
    public string TextKey { get; set; } = string.Empty;

    /// <summary>Minimum world knowledge level (0…4) before this text can be found — the spoiler gate of the WORLD story's texts.</summary>
    public int MinKnowledge { get; set; }

    /// <summary>#3347: the spoiler gate of a SIDE pack's texts — the player must have reached the pack's chapter with this
    /// 1-based number (manifest order; a chapter is reached once it ran, was done or skipped). 0 = as soon as the pack is
    /// active for the player. A world story ignores it (its texts follow <see cref="MinKnowledge"/>).</summary>
    public int MinChapter { get; set; }

    /// <summary>Relative draw weight when several texts of a site are still unfound.</summary>
    public int Weight { get; set; } = 1;
}

/// <summary>
/// One NPC story thread of a story pack (#1112): a settlement/station NPC who KNOWS something — greeting
/// them (at the given relationship stage and knowledge level) hands over a story fragment or a spoken
/// rumour, once per player. The people of the world carry the story, not only VEGA. Works with
/// <c>AiLevel.Off</c>: the spoken line is deterministic localized text, never LLM output.
/// </summary>
public sealed class NpcThread
{
    /// <summary>Unique id — the per-player fired/dedupe key (<c>PlayerState.Milestones</c> "npcthread:&lt;key&gt;").</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>The NPC role that carries this thread ("vendor" | "quartermaster"); empty = any role.</summary>
    public string Role { get; set; } = string.Empty;

    /// <summary>Minimum relationship tier with THIS NPC: "" (any) | "known" | "trusted".</summary>
    public string MinStage { get; set; } = string.Empty;

    /// <summary>Minimum world knowledge level (0…4) before the NPC opens up.</summary>
    public int MinKnowledge { get; set; }

    /// <summary>Locale key of what the NPC says when the thread fires (bilingual DE+EN).</summary>
    public string TextKey { get; set; } = string.Empty;

    /// <summary>Optional: the story fragment the NPC hands over (recorded + revealed like any fragment find;
    /// deduped per save). Empty = the thread is a rumour only.</summary>
    public string FragmentKey { get; set; } = string.Empty;
}

/// <summary>An authored recurring character of a story pack (#1128): a NAMED person who occupies one of the
/// procedural NPC slots at a deterministic subset of places, keeps the same face and outfit everywhere, and
/// remembers the player GLOBALLY (memory key "char:&lt;id&gt;", not per place). Their texts are hand-written
/// pack locale keys; they use the general identity/greeting/dialog machinery.</summary>
public sealed class StoryCharacter
{
    /// <summary>Stable character id — keys the global memory ("char:&lt;id&gt;"), face and dialogue.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>The character's proper name (a name, not a locale key — the same in every language).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>NPC roles this character can occupy (e.g. "settler", "vendor"). NEVER "quartermaster":
    /// a board's mission texts carry the coined giver name, which an authored name would contradict.</summary>
    public List<string> Roles { get; set; } = new();

    /// <summary>Where they appear: "settlement" | "station" | "" (both).</summary>
    public string Places { get; set; } = string.Empty;

    /// <summary>Occupation density: the character claims roughly one in this many eligible slots
    /// (deterministic per place from the world seed — the same save always meets them at the same spots).</summary>
    public int OneIn { get; set; } = 2;

    /// <summary>True for an android character (chassis look + unit-designation naming conventions).</summary>
    public bool Robot { get; set; }

    /// <summary>Key of the pack dialogue (in <see cref="StoryDefinition.Dialogs"/>) this character carries.</summary>
    public string DialogKey { get; set; } = string.Empty;

    /// <summary>#3347: the planet types (<c>data/planets.json</c>) whose settlements and stations the character may appear in;
    /// empty = everywhere. A side pack's people of one world (the Sounders on <c>sounder_world</c>) name it here.</summary>
    public List<string> PlanetTypes { get; set; } = new();
}

/// <summary>
/// A story pack: identity + pacing config + the ordered beat arc. The story engine consumes this and is
/// completely story-agnostic, so further storylines are added as more packs (see the implementation plan
/// D2–D4). Packs load from <c>data/stories/&lt;id&gt;/story.json</c> (ContentLoader); the code-built pack in
/// <see cref="StoryRegistry"/> is only the fallback when no pack file is installed.
/// </summary>
public sealed class StoryDefinition
{
    /// <summary>Stable pack id (e.g. "vega_protocol"); keys the per-save story state + the selection UI.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Locale key for the pack's display name (shown in the story-selection world option).</summary>
    public string NameKey { get; set; } = string.Empty;

    /// <summary>What the pack is (#2465): <c>story</c> (a narrative arc, the default), <c>tutorial</c> (teaches the
    /// game — always player-scoped) or <c>side</c> (a small optional storyline). See <see cref="StoryRegistry.KindStory"/>.</summary>
    public string Kind { get; set; } = StoryRegistry.KindStory;

    /// <summary>Where the pack's progress lives (#2465): <c>world</c> (shared by everyone in the save — VEGA's arc) or
    /// <c>player</c> (per player — the tutorial). Empty = derived: <c>world</c> when the pack has beats, else
    /// <c>player</c> (<see cref="StoryRegistry.EffectiveScope"/>). Only a world-scoped pack with beats can be the
    /// save's story (<see cref="StoryRegistry.CanBeWorldStory"/>).</summary>
    public string Scope { get; set; } = string.Empty;

    // ---- Pack manifest (#2466, synthesis §5.4). Every field defaults to today's behaviour. ----

    /// <summary>Journal order and the tie-break between player packs on the objective chip (higher first). Default 0.</summary>
    public int Priority { get; set; }

    /// <summary>Locale key of the pack's short name (≤ 10 characters EN/DE) — it replaces "Objective:" on the chip when
    /// this pack's step is on it. Empty = no short name.</summary>
    public string ShortNameKey { get; set; } = string.Empty;

    /// <summary>Locale key of a one-line description (world creation, Journal). Empty = none.</summary>
    public string DescriptionKey { get; set; } = string.Empty;

    /// <summary>Who speaks the pack's lines (<c>vega</c> by default).</summary>
    public StoryNarrator Narrator { get; set; } = new();

    /// <summary>#2478: the pack's other voices — a cutscene caption's <c>speaker</c> (or the finale's duel dialogue) names one
    /// of them by id: name key, icon, colour and line-start cue like the <see cref="Narrator"/> (VEGA's pack: <c>core</c>,
    /// the Guardian core). Empty = the narrator only; an unknown speaker id reads as its own name.</summary>
    public List<StoryNarrator> Speakers { get; set; } = new();

    /// <summary>The speaker with this id — the <see cref="Narrator"/> or one of the <see cref="Speakers"/> — or null.</summary>
    public StoryNarrator? FindSpeaker(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return Narrator;
        }

        if (Narrator is not null && string.Equals(Narrator.Id, id, StringComparison.Ordinal))
        {
            return Narrator;
        }

        foreach (var speaker in Speakers ?? new List<StoryNarrator>())
        {
            if (speaker is not null && string.Equals(speaker.Id, id, StringComparison.Ordinal))
            {
                return speaker;
            }
        }

        return null;
    }

    /// <summary>Player packs other than a tutorial: whether the pack runs for every player by default (a tutorial follows
    /// the world's <c>TutorialPolicy</c> instead). Default true.</summary>
    public bool DefaultEnabled { get; set; } = true;

    /// <summary>Cutscene played when the pack starts for a player (#2467: a player pack's start; the world story's start is
    /// wired in step 11) — not for a player the pack would complete for silently (a veteran); empty = none.</summary>
    public string IntroCutscene { get; set; } = string.Empty;

    /// <summary>Tutorial packs: when the global advisor systems open (<see cref="StoryGateNames"/> → condition). A gate the
    /// pack does not set keeps today's behaviour. #2549: <c>gates.holdHints</c> (<see cref="StoryGates.HoldHints"/>) holds
    /// one-time VEGA hints back until the basic training reaches their topic.</summary>
    public StoryGates Gates { get; set; } = new();

    /// <summary>The pack's help escalation defaults (unset = the built-in 180 / 360 / 600 s).</summary>
    public StoryEscalation Escalate { get; set; } = new();

    /// <summary>When the pack starts for a player (default: at the first join).</summary>
    public StoryStartRule Start { get; set; } = new();

    /// <summary>The pack's chapters (player packs: run per player; world packs: reached by the arc). Empty = none.</summary>
    public List<StoryChapter> Chapters { get; set; } = new();

    /// <summary>Data form of the pack's insights (read from step 16 on). Empty = none.</summary>
    public List<StoryInsight> Insights { get; set; } = new();

    /// <summary>World packs: the finale's type and cutscene bindings (presentation only in v1).</summary>
    public StoryFinaleBinding Finale { get; set; } = new();

    /// <summary>Player packs (#2469): what happens when a player finishes the pack's mandatory chapters by playing (not by
    /// skipping, not by migration evidence) — the closing line, the achievement counter and the suggested deep dives.
    /// Empty = nothing beyond the done key.</summary>
    public StoryGraduation Graduation { get; set; } = new();

    /// <summary>The pack's cutscenes (#2467), loaded from its <c>cutscenes.json</c> (or inline). Empty = none; every
    /// binding above must name one of them (the built-in <c>__recap</c> is never defined here). The built-in VEGA fallback
    /// carries none — the narrator lines still play.</summary>
    public List<CutsceneDefinition> Cutscenes { get; set; } = new();

    /// <summary>The cutscene with this id — an instance id (<c>tut.strip@b3</c>) finds its template — or null.</summary>
    public CutsceneDefinition? FindCutscene(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        string definition = StoryCutsceneIds.DefinitionOf(id!);
        foreach (var cutscene in Cutscenes)
        {
            if (string.Equals(cutscene.Id, definition, StringComparison.Ordinal))
            {
                return cutscene;
            }
        }

        return null;
    }

    // Pacing weights: progress = FragmentsFound*FragmentWeight
    //                          + min(MachineKills, KillContributionCap)*KillWeight
    //                          + Milestones*MilestoneWeight   (see StoryEngine).

    /// <summary>Score contribution per net fragment found (the primary story driver).</summary>
    public int FragmentWeight { get; set; } = 3;

    /// <summary>Score contribution per Guardian-machine kill, up to <see cref="KillContributionCap"/>.</summary>
    public int KillWeight { get; set; } = 1;

    /// <summary>Score contribution per milestone (system mapped / settlement helped / first base or station).</summary>
    public int MilestoneWeight { get; set; } = 2;

    /// <summary>Diminishing-returns cap: machine kills beyond this stop adding to progress (anti-grind).</summary>
    public int KillContributionCap { get; set; } = 40;

    /// <summary>World packs (#2475, synthesis §4.8): milestones the arc gains the first time anyone in the save follows a lead
    /// of a chapter — once per save and chapter, and only before the arc's last beat (VEGA: 3 = +6 points, at most six chapters
    /// = 36 points before B12). 0 = no bonus (the default — a pack without leads paces exactly as before).</summary>
    public int LeadBonusMilestones { get; set; }

    /// <summary>World packs (#2475, synthesis §4.9): on a world whose rules field no machines (peaceful, family,
    /// peaceful-creative) the kill share of the score can never be earned — scale the score so the arc needs the same work as
    /// on a world with combat (<see cref="StoryEngine.UnavailableKillNormalisation"/>; VEGA: 204/164 ≈ 1.244). False = the old
    /// pacing.</summary>
    public bool NormaliseUnavailableDrivers { get; set; }

    /// <summary>World packs (#2475): what else unlocks a player's next personal memory where no machine can drop one
    /// (<see cref="StoryMemoryTriggers"/>: <c>lead</c>, <c>monument</c>). Empty = only the kill drop (as before).</summary>
    public List<string> MemoryTriggers { get; set; } = new();

    /// <summary>The ordered beat arc (ascending <see cref="StoryBeat.Index"/> and <see cref="StoryBeat.Threshold"/>).
    /// A concrete list so it deserializes cleanly from a pack's <c>story.json</c>.</summary>
    public List<StoryBeat> Beats { get; set; } = new();

    /// <summary>#4831: the pack as a world of this pace reads it — with the second threshold list
    /// (<see cref="StoryBeat.NewThreshold"/>) in a world created with the new pace. The pack itself in an older world, and
    /// when it has no second list.</summary>
    public StoryDefinition ForPace(bool newPace)
    {
        if (!newPace || !Beats.Exists(b => b.NewThreshold is not null))
        {
            return this;
        }

        var paced = (StoryDefinition)MemberwiseClone(); // everything but the beats is shared, read-only content
        paced.Beats = Beats.ConvertAll(b => b.WithNewThreshold());
        return paced;
    }

    /// <summary>The pack's findable net fragments (text-only story finds placed in the world). Empty packs
    /// still work — combat then drives the story alone.</summary>
    public List<StoryFragment> Fragments { get; set; } = new();

    /// <summary>The pack's personal player memories, unlocked in order by defeating machines (per player).</summary>
    public List<StoryMemory> Memories { get; set; } = new();

    /// <summary>The finale dialogue-duel nodes (P6, stage 4), walked in order at the Guardian core. Each node
    /// is one of the core's claims with the player's rebuttals; clearing them all shuts the core down. Empty
    /// when a pack has no scripted finale duel (the finale then falls back to a single concede).</summary>
    public List<CoreArgument> CoreArguments { get; set; } = new();

    /// <summary>Tag-filtered ambient NPC flavour lines (P7), spoken by settlement/station NPCs by world tags +
    /// the story's knowledge level. Empty packs simply add no story flavour to NPCs.</summary>
    public List<FlavourLine> FlavourLines { get; set; } = new();

    /// <summary>Mission threads (P7): turning in a matching random mission also yields a story fragment.</summary>
    public List<MissionThread> MissionThreads { get; set; } = new();

    /// <summary>Environmental lore texts per site kind (#1111), loaded from the pack's <c>lore_sites.json</c>
    /// (or inline). Empty packs simply have mute ruins.</summary>
    public List<LoreSite> LoreSites { get; set; } = new();

    /// <summary>NPC story threads (#1112): people who hand over a fragment or rumour on greeting. Empty packs
    /// leave the story to the narrator.</summary>
    public List<NpcThread> NpcThreads { get; set; } = new();

    /// <summary>The pack's authored recurring characters (#1128). Empty packs have no faces — every NPC
    /// stays a procedurally coined person.</summary>
    public List<StoryCharacter> Characters { get; set; } = new();

    /// <summary>The pack's own dialogues (#1127/#1128) — carried by the authored characters (matched by
    /// <see cref="DialogDefinition.Character"/>). Active while this pack is the save's story — or (#3347) for a player for whom
    /// this side pack is active; the engine-wide role dialogues live in <c>data/dialogs.json</c> instead.</summary>
    public List<BlocksBeyondTheStars.Shared.Definitions.DialogDefinition> Dialogs { get; set; } = new();

    /// <summary>#3347: readable texts for the pack's Journal page (the Sounders' Song Archive), each unlocked per player by its
    /// condition. Empty = none.</summary>
    public List<StoryPackText> Texts { get; set; } = new();

    /// <summary>#3347: locale key of the Journal section that lists <see cref="Texts"/>; empty = the built-in "Texts found".</summary>
    public string TextsTitleKey { get; set; } = string.Empty;

    /// <summary>#3357: star systems the pack adds to the galaxy, each revealed per player (<see cref="StoryPackSystem"/>).</summary>
    public List<StoryPackSystem> Systems { get; set; } = new();

    /// <summary>#3347: the pack's own milestone namespace besides <c>&lt;id&gt;:</c> (without the colon; the Sounders: <c>snd</c>) — a
    /// dialog consequence <c>milestone:&lt;key&gt;</c> may only set keys under one of the two (<see cref="StoryPackMilestones"/>).</summary>
    public string MilestonePrefix { get; set; } = string.Empty;

    /// <summary>Epilogue title shown by the resolution cinematic (#1124) — a raw string like the beat
    /// titles. Deliberately NOT part of <see cref="Beats"/>: beats reveal by progress score and
    /// all-beats-revealed gates the finale, so a 14th beat there would deadlock the arc. The epilogue
    /// reveals on the finale win instead. Empty = the pack has no authored epilogue (the resolution
    /// cinematic then plays without one). Since #2461 only the fallback for <see cref="EpilogueTitleKey"/>: an older
    /// client shows this raw string, a current one the localized key.</summary>
    public string EpilogueTitle { get; set; } = string.Empty;

    /// <summary>Locale key of the epilogue title (#2461, B22) — the resolution cinematic's last card showed the raw
    /// English <see cref="EpilogueTitle"/> to every player. Empty = fall back to the raw title.</summary>
    public string EpilogueTitleKey { get; set; } = string.Empty;

    /// <summary>Locale key of the epilogue text (#1124), spoken into the story log and shown by the
    /// resolution cinematic after the finale win — the handover to whatever starts AFTER the story.</summary>
    public string EpilogueTextKey { get; set; } = string.Empty;
}
