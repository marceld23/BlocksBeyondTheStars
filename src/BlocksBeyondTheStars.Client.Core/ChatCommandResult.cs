// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the chat does with a typed line, as <see cref="ChatSlashCommands.Parse"/> decided it (#4322).</summary>
    public enum ChatCommandKind
    {
        /// <summary>No word of the command table: the chat sends the line as an ordinary chat message (the server still
        /// intercepts a few words of its own there, such as <c>/bump</c> or <c>/reportpaint</c>).</summary>
        NotACommand,

        /// <summary>Send <c>NetworkClient.SendAdminCommand</c> with <see cref="ChatCommandResult.Verb"/> and its arguments.</summary>
        SendAdminCommand,

        /// <summary>Print <see cref="ChatCommandResult.LineKeys"/> as local lines: a usage line or a help block.</summary>
        PrintLines,

        /// <summary>Print the player's own position line; the chat builds it from the game state.</summary>
        PrintPosition,

        /// <summary>Call the world's admins with <see cref="ChatCommandResult.CallText"/> (<c>NetworkClient.TrySendCallAdmin</c>).
        /// When the client does not offer that call, print <see cref="ChatCommandResult.LineKeys"/> (the admin help) instead.</summary>
        CallAdmin,
    }

    /// <summary>
    /// The parsed form of one chat line: a send of an admin command with its arguments (the parameters of
    /// <c>NetworkClient.SendAdminCommand</c>), local lines to print (locale keys), the position line, a call to the admins,
    /// or "not a command". Immutable; built only by <see cref="ChatSlashCommands"/>.
    /// </summary>
    public sealed class ChatCommandResult
    {
        /// <summary>The line is no command of the table.</summary>
        public static readonly ChatCommandResult NotACommand = new(ChatCommandKind.NotACommand, string.Empty);

        private static readonly IReadOnlyList<string> NoLines = Array.Empty<string>();

        private ChatCommandResult(ChatCommandKind kind, string word)
        {
            Kind = kind;
            Word = word;
            Verb = string.Empty;
            CallText = string.Empty;
            LineKeys = NoLines;
        }

        /// <summary>What the chat does with the line.</summary>
        public ChatCommandKind Kind { get; }

        /// <summary>The command word as matched, lower case (an alias stays the alias); empty for "not a command".</summary>
        public string Word { get; }

        /// <summary>The server verb (<see cref="ChatCommandKind.SendAdminCommand"/> only).</summary>
        public string Verb { get; private set; }

        /// <summary>The <c>stringArg</c> of the send; null where the command sends none.</summary>
        public string? StringArg { get; private set; }

        /// <summary>The <c>intArg</c> of the send.</summary>
        public int IntArg { get; private set; }

        /// <summary>The <c>targetPlayer</c> of the send; null where the command names none.</summary>
        public string? TargetPlayer { get; private set; }

        /// <summary>The coordinates of <c>/tp X Y Z</c>; zero for every other send.</summary>
        public float X { get; private set; }

        /// <summary>See <see cref="X"/>.</summary>
        public float Y { get; private set; }

        /// <summary>See <see cref="X"/>.</summary>
        public float Z { get; private set; }

        /// <summary>The locale keys to print, in order (<see cref="ChatCommandKind.PrintLines"/>, and the fallback of
        /// <see cref="ChatCommandKind.CallAdmin"/>).</summary>
        public IReadOnlyList<string> LineKeys { get; private set; }

        /// <summary>The text after <c>/admin</c>, untrimmed, for <c>NetworkClient.TrySendCallAdmin</c>.</summary>
        public string CallText { get; private set; }

        internal static ChatCommandResult Send(string word, string verb, string? stringArg = null, int intArg = 0,
            string? targetPlayer = null, float x = 0f, float y = 0f, float z = 0f)
            => new(ChatCommandKind.SendAdminCommand, word)
            {
                Verb = verb,
                StringArg = stringArg,
                IntArg = intArg,
                TargetPlayer = targetPlayer,
                X = x,
                Y = y,
                Z = z,
            };

        internal static ChatCommandResult Lines(string word, IReadOnlyList<string> keys)
            => new(ChatCommandKind.PrintLines, word) { LineKeys = keys };

        internal static ChatCommandResult Position(string word) => new(ChatCommandKind.PrintPosition, word);

        internal static ChatCommandResult CallAdmin(string word, string text, IReadOnlyList<string> fallbackKeys)
            => new(ChatCommandKind.CallAdmin, word) { CallText = text, LineKeys = fallbackKeys };
    }
}
