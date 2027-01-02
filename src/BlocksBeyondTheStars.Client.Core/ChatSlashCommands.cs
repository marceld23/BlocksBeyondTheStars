// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The chat's slash commands as a table (#4322): one row per command word, aliases as rows pointing at the word they
    /// stand for. <see cref="Parse"/> turns a typed line into a <see cref="ChatCommandResult"/> — the admin command to send
    /// (verb and arguments), the local lines to print, or "not a command". The chat (<c>ChatUi</c>) only carries the
    /// result out. Unity-free, so the headless suite tests every word, and the completeness guard reads this table
    /// instead of the chat's source text.
    ///
    /// <para>The server decides what actually runs: most of these words need the admin role (or the world's "admin
    /// cheats" option), and the server answers anything it does not accept with its own usage line or refusal. The chat
    /// only checks what it needs to build the arguments. A player name is the whole rest of the line
    /// (<see cref="AdminChatCommand.PlayerArgument"/>, #980).</para>
    /// </summary>
    public static partial class ChatSlashCommands
    {
        // The table comes first: the members below are built from it, and static initializers run in text order only
        // within one file (the rows live in ChatSlashCommands.Table.cs).
        private static readonly Row[] Table = CreateTable();

        /// <summary>Every command word of the table, aliases included, in table order.</summary>
        public static IReadOnlyList<string> Words { get; } = Array.AsReadOnly(Table.Select(r => r.Word).ToArray());

        /// <summary>Second spellings: alias → the word it stands for (same branch, same verbs).</summary>
        public static IReadOnlyDictionary<string, string> Aliases { get; } =
            Table.Where(r => r.AliasOf != null).ToDictionary(r => r.Word, r => r.AliasOf!, StringComparer.Ordinal);

        /// <summary>Every server verb a typed line can send, once each.</summary>
        public static IReadOnlyCollection<string> SentVerbs { get; } =
            Array.AsReadOnly(Table.SelectMany(r => r.Verbs).Distinct(StringComparer.Ordinal).ToArray());

        /// <summary>Every usage line a command prints when its arguments are missing or bad, once each.</summary>
        public static IReadOnlyCollection<string> UsageKeys { get; } =
            Array.AsReadOnly(Table.Where(r => r.UsageKey != null).Select(r => r.UsageKey!).Distinct(StringComparer.Ordinal).ToArray());

        private static readonly Dictionary<string, Row> Rows = BuildRows();

        /// <summary>The verbs the row of <paramref name="word"/> can send (an alias: those of its word); empty for an
        /// unknown word and for the words that print or call only.</summary>
        public static IReadOnlyList<string> VerbsOf(string word)
            => Rows.TryGetValue(word ?? string.Empty, out Row? row) ? row.Verbs : Array.Empty<string>();

        /// <summary>
        /// Parses a chat line. The line comes as the chat submits it: trimmed. Only a line that starts with <c>/</c> and
        /// whose first word (case-insensitive) is in the table is a command; everything else is
        /// <see cref="ChatCommandResult.NotACommand"/> and goes out as chat.
        /// </summary>
        /// <param name="line">The typed line, verb included.</param>
        /// <param name="adminCallSupported">The server files "call an admin" (<c>NetworkClient.AdminCallSupported</c>):
        /// the help blocks then name <c>/admin Text</c> and <c>/r Text</c>.</param>
        /// <param name="hasAdminView">This player has the admin view (<c>NetworkClient.HasAdminView</c>): the admin help
        /// then names it.</param>
        public static ChatCommandResult Parse(string? line, bool adminCallSupported = false, bool hasAdminView = false)
        {
            string t = line ?? string.Empty;
            if (t.Length == 0 || t[0] != '/')
            {
                return ChatCommandResult.NotACommand;
            }

            string[] parts = t.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            string word = parts[0].ToLowerInvariant();
            if (!Rows.TryGetValue(word, out Row? row))
            {
                return ChatCommandResult.NotACommand; // not a chat command (e.g. /bump): sent as normal chat
            }

            return row.Parse(new CommandLine(t, parts, word, adminCallSupported, hasAdminView), row);
        }

        /// <summary>The plain <c>/help</c> block: two short lines and the report helpers, the admin contact when this player
        /// can call the admins (<see cref="OffersCallAdmin"/>), and the hint at <c>/help admin</c>.</summary>
        public static IReadOnlyList<string> PlayerHelpKeys(bool adminCallSupported, bool hasAdminView = false)
        {
            var keys = new List<string>
            {
                "ui.chat.help_player",
                "ui.chat.help_player_more", // #3390: mute and the report helpers
                "ui.chat.help_posters", // #4144: /reportposter (the line above is full)
                "ui.chat.help_signs", // #4249: /reportsign
            };
            if (OffersCallAdmin(adminCallSupported, hasAdminView))
            {
                keys.Add("ui.admin.help_contact"); // #3507/#3508: /admin Text calls an admin, /r answers one
            }

            keys.Add("ui.chat.help_admin_hint");
            return keys.AsReadOnly();
        }

        /// <summary>The admin command reference of <c>/help admin</c> and <c>/admin</c>, one short line per group; the
        /// admin view line only for a player who has it, the contact line only for a player who can call the admins
        /// (<see cref="OffersCallAdmin"/>; #3638: neither in singleplayer).</summary>
        public static IReadOnlyList<string> AdminHelpKeys(bool hasAdminView, bool adminCallSupported)
        {
            var keys = new List<string>(AdminHelpBlock);
            if (hasAdminView)
            {
                keys.Add("ui.admin.help_adminview"); // #3509: F8 / the pause menu's Admin button
            }

            if (OffersCallAdmin(adminCallSupported, hasAdminView))
            {
                keys.Add("ui.admin.help_contact"); // #3507/#3508: /admin Text and /r Text
            }

            return keys.AsReadOnly();
        }

        /// <summary>The contact line's rule, the same as <c>NetworkClient.OffersCallAdmin</c>: the server takes calls and this
        /// player has no admin view — an admin's "/admin Text" prints the admin help instead of calling (#4325).</summary>
        private static bool OffersCallAdmin(bool adminCallSupported, bool hasAdminView) => adminCallSupported && !hasAdminView;

        /// <summary>The lines of the admin reference every admin sees, in print order.</summary>
        private static readonly string[] AdminHelpBlock =
        {
            "ui.admin.help_cheats",
            "ui.admin.help_credits", // #4227: /credits Player Amount, /credits Player =Amount
            "ui.admin.help_world", // #3390: time and weather (one chat line stays under 160 characters)
            "ui.admin.help_mode",
            "ui.admin.help_gamemode",
            "ui.admin.help_teleport",
            "ui.admin.help_ressaw", // #3421: /ressaw into a buried G.D.S. ruin on any planet
            "ui.admin.help_landmark", // #3496: /landmark list, /landmark key, /tp landmark
            "ui.admin.help_giantwreck", // #3611: /giantwreck list, /giantwreck key, /tp giantwreck
            "ui.admin.help_spstower", // #3893: /spstower list, /spstower key, /tp tower
            "ui.admin.help_technician", // #4924: /technician where, here, move, speak, reset, refill
            "ui.admin.help_sol", // #3970: /sol, /system key
            "ui.admin.help_guardian_giant", // #3676: /giant guardian, /tp giant
            "ui.admin.help_cruiser", // #3900: /cruiser, /cruiser echo
            "ui.admin.help_wilderness", // #2646: /wanderer and /tp lodge
            "ui.admin.help_rail", // #3447: /railtrip and /guest
            "ui.admin.help_creatures", // #3390: /arachnid, /biped, /hound, /creatures
            "ui.admin.help_inspect",
            "ui.admin.help_fleet",
            "ui.admin.help_story",
            "ui.admin.help_sounders", // #3368: the Sounders story's QA verb
            "ui.admin.help_otherside", // #3904: /otherside, /otherside on, /otherside off
            "ui.admin.help_incident", // #4152: /incident list, /incident start key, /incident stop
            "ui.admin.help_tutorial",
            "ui.admin.help_cutscene",
            "ui.admin.help_festival", // #3389/#3390: festivals and the Advent calendar
            "ui.admin.help_maintenance",
            "ui.admin.help_content", // #3390: the wipe commands for published paint, textures and shapes
            "ui.admin.help_posters", // #4144: /posterwipe
            "ui.admin.help_signs", // #4249: /signwipe
            "ui.admin.help_moderation",
        };

        private static Dictionary<string, Row> BuildRows()
        {
            var rows = new Dictionary<string, Row>(StringComparer.Ordinal);
            foreach (Row row in Table.Where(r => r.AliasOf == null))
            {
                rows.Add(row.Word, row);
            }

            // An alias runs the branch of the word it stands for; the result still carries the alias as typed.
            foreach (Row alias in Table.Where(r => r.AliasOf != null))
            {
                rows.Add(alias.Word, rows[alias.AliasOf!]);
            }

            return rows;
        }

        /// <summary>One typed line, split the way the chat always split it: on any whitespace, empty parts dropped.</summary>
        private sealed class CommandLine
        {
            public CommandLine(string text, string[] parts, string word, bool adminCallSupported, bool hasAdminView)
            {
                Text = text;
                Parts = parts;
                Word = word;
                AdminCallSupported = adminCallSupported;
                HasAdminView = hasAdminView;
            }

            /// <summary>The whole line, verb included.</summary>
            public string Text { get; }

            /// <summary>The whitespace-separated tokens; <c>Parts[0]</c> is the command word as typed.</summary>
            public string[] Parts { get; }

            /// <summary>The command word, lower case.</summary>
            public string Word { get; }

            public bool AdminCallSupported { get; }

            public bool HasAdminView { get; }

            /// <summary>Everything after the command word, trimmed — passed on verbatim where the server owns the words.</summary>
            public string Rest => Text.Substring(Parts[0].Length).Trim();

            /// <summary>The rest of the line as one player name (<see cref="AdminChatCommand.PlayerArgument"/>).</summary>
            public string Player => AdminChatCommand.PlayerArgument(Text);
        }

        private delegate ChatCommandResult RowParser(CommandLine line, Row row);

        /// <summary>One command word: the verbs its branch can send (a branch names a verb only through
        /// <see cref="Send"/>, so this list is exactly what the word can reach), its usage line, and the branch.</summary>
        private sealed class Row
        {
            public Row(string word, string[] verbs, string? usageKey, RowParser parse, string? aliasOf = null)
            {
                Word = word;
                Verbs = Array.AsReadOnly(verbs);
                UsageKey = usageKey;
                Parse = parse;
                AliasOf = aliasOf;
            }

            public string Word { get; }

            public IReadOnlyList<string> Verbs { get; }

            public string? UsageKey { get; }

            public RowParser Parse { get; }

            public string? AliasOf { get; }
        }

        /// <summary>A send of the row's verb number <paramref name="verb"/>.</summary>
        private static ChatCommandResult Send(CommandLine line, Row row, int verb = 0, string? stringArg = null, int intArg = 0,
            string? targetPlayer = null, float x = 0f, float y = 0f, float z = 0f)
            => ChatCommandResult.Send(line.Word, row.Verbs[verb], stringArg, intArg, targetPlayer, x, y, z);

        /// <summary>The row's usage line.</summary>
        private static ChatCommandResult Usage(CommandLine line, Row row)
            => ChatCommandResult.Lines(line.Word, new[] { row.UsageKey! });

        /// <summary>An integer as <c>int.TryParse(s, out v)</c> reads it (the player's culture) — the counts and minutes
        /// were always read that way.</summary>
        private static bool TryInt(string s, out int value)
            => int.TryParse(s, NumberStyles.Integer, CultureInfo.CurrentCulture, out value);

        /// <summary>A coordinate of <c>/tp X Y Z</c>, culture-free.</summary>
        private static bool TryFloat(string s, out float value)
            => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
