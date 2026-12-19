// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// #4464 — which authored line a dialogue OPENS with (node 0). Before, every settler of every village said the same first
/// sentence. A node may now carry <see cref="DialogNode.PromptVariants"/> (more first-meeting lines) and
/// <see cref="DialogNode.AgainPromptKeys"/> (lines for a player this very NPC has talked or traded with before). The pick is
/// deterministic per NPC memory key and in-game day (<c>MarketDay</c>): neighbours say different things, the same NPC keeps
/// its line for the day and may say another tomorrow. A <c>{player}</c> in a line becomes the player's name only from the
/// "known" stage on — a stranger is offered only lines without it (a last resort strips it cleanly), so nobody ever reads a
/// raw token. Stateless: everything is read from the player's memory and the clock.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The name token an opening line may carry (the AI lines' <c>{player}</c>).</summary>
    private const string OpeningPlayerToken = AiLineTokens.Player;

    /// <summary>
    /// The locale key the dialogue opens with for this player (#4464), and whether the player's name may be shown
    /// (<paramref name="named"/>: the stage with this NPC is known or trusted). Again-lines when the player has met this
    /// NPC before (<see cref="HasMetNpc"/> — read before this talk records anything), else the first-meeting lines.
    /// </summary>
    private string DialogOpeningKey(PlayerSession session, string npcKey, DialogNode node, out bool named)
    {
        var p = session.State;
        named = RelationshipTier(RelationshipValue(p, npcKey)) is "known" or "trusted";
        string? key = null;
        if (node.AgainPromptKeys.Count > 0 && HasMetNpc(p, npcKey))
        {
            key = PickOpeningKey(session.Locale, npcKey, node.AgainPromptKeys, named);
        }

        if (key is null && node.PromptVariants.Count > 0)
        {
            var first = new List<string>(node.PromptVariants.Count + 1) { node.PromptKey };
            first.AddRange(node.PromptVariants);
            key = PickOpeningKey(session.Locale, npcKey, first, named);
        }

        return key ?? node.PromptKey;
    }

    /// <summary>
    /// #4464: whether the player already has an interaction on record with this NPC — an own memory entry for the key with
    /// a logged talk, trade or mission (<see cref="NpcRelationship.Log"/>). The legacy shared floor (<c>RelationshipValue</c>
    /// of a villager without an own entry) does not count, and neither does an entry a hello, a festival or a cleared camp
    /// created without a word exchanged.
    /// </summary>
    internal static bool HasMetNpc(PlayerState p, string npcKey)
        => !string.IsNullOrEmpty(npcKey) && p.NpcMemory.TryGetValue(npcKey, out var rel) && rel.Log.Count > 0;

    /// <summary>One of <paramref name="keys"/> for this NPC today, or null when none may be shown (empty, or each line needs
    /// the name and the player is not <paramref name="named"/>). Judged on the text in the player's own language.</summary>
    private string? PickOpeningKey(string locale, string npcKey, IReadOnlyList<string> keys, bool named)
    {
        List<string>? usable = null;
        foreach (string k in keys)
        {
            if (!string.IsNullOrEmpty(k)
                && (named || !Localize(locale, k).Contains(OpeningPlayerToken, StringComparison.Ordinal)))
            {
                (usable ??= new List<string>()).Add(k);
            }
        }

        return usable is null ? null : usable[DialogOpeningIndex(npcKey, MarketDay, usable.Count)];
    }

    /// <summary>#4464: the deterministic pick — stable across runs and platforms (never <c>string.GetHashCode</c>).</summary>
    internal static int DialogOpeningIndex(string npcKey, long day, int count)
        => StableHashing.Index("dialog_open:" + npcKey, day, count);

    /// <summary>#4464: the opening's <c>{player}</c> filled with the player's name when <paramref name="named"/> (and a name
    /// exists), else stripped.</summary>
    private static string FillOpeningPlayer(string text, PlayerSession session, bool named)
    {
        if (!text.Contains(OpeningPlayerToken, StringComparison.Ordinal))
        {
            return text;
        }

        string name = session.State.Name ?? string.Empty;
        return named && name.Length > 0 ? text.Replace(OpeningPlayerToken, name, StringComparison.Ordinal) : StripPlayerToken(text);
    }

    /// <summary>#4464: a line without its <c>{player}</c> — "{player}! Good to see you." → "Good to see you.", "Hi,
    /// {player}!" → "Hi!".</summary>
    internal static string StripPlayerToken(string text)
    {
        int at;
        while ((at = text.IndexOf(OpeningPlayerToken, StringComparison.Ordinal)) >= 0)
        {
            int start = SkipSpacesBack(text, at);
            if (start > 0 && text[start - 1] is ',' or '—' or '–')
            {
                start = SkipSpacesBack(text, start - 1); // "Hi, {player}!" / "Look who's here — {player}!": the lead-in goes too
            }

            int end = at + OpeningPlayerToken.Length;
            while (end < text.Length && text[end] == ' ')
            {
                end++;
            }

            string head = text.Substring(0, start);
            string tail = text.Substring(end);
            bool punctuation = tail.Length > 0 && tail[0] is '!' or ',' or '.' or '?';
            text = head.Length == 0 ? tail.TrimStart(' ', ',', '!', '.', '?')
                : punctuation || tail.Length == 0 ? head + tail
                : head + " " + tail;
        }

        return text.Length > 0 ? char.ToUpperInvariant(text[0]) + text.Substring(1) : text;
    }

    private static int SkipSpacesBack(string text, int index)
    {
        while (index > 0 && text[index - 1] == ' ')
        {
            index--;
        }

        return index;
    }

    /// <summary>#4464: the subject of a dialogue opening's AI cache key — the dialogue key, plus the chosen line when the
    /// node has more than one, so each authored line has its own re-wordings.</summary>
    private static string DialogOpeningAiSubject(DialogDefinition dialog, string promptKey)
        => dialog.Nodes.Count > 0 && (dialog.Nodes[0].PromptVariants.Count > 0 || dialog.Nodes[0].AgainPromptKeys.Count > 0)
            ? dialog.Key + "/" + promptKey
            : dialog.Key;

    /// <summary>Test seam (#4464): <see cref="HasMetNpc"/>.</summary>
    public static bool HasMetNpcForTest(PlayerState p, string npcKey) => HasMetNpc(p, npcKey);

    /// <summary>Test seam (#4464): <see cref="StripPlayerToken"/>.</summary>
    public static string StripPlayerTokenForTest(string text) => StripPlayerToken(text);

    /// <summary>Test seam (#4464): <see cref="DialogOpeningIndex"/>.</summary>
    public static int DialogOpeningIndexForTest(string npcKey, long day, int count) => DialogOpeningIndex(npcKey, day, count);
}
