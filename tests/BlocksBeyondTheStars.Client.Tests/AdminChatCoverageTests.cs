// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #3391: the admin commands stay reachable and documented. <c>/festival</c> and <c>/shapewipe</c> sat in the server's
/// command table for weeks without a chat command — typed in chat they went out as an ordinary chat line — and half of the
/// working commands were missing from <c>/help admin</c>. Three guards close that gap, reading the compiled chat table
/// (<see cref="ChatSlashCommands"/>, #4322) and the server's <c>AdminCommandTable</c>:
/// <list type="bullet">
/// <item>every verb of the server's table can be sent from the chat (<see cref="ChatSlashCommands.SentVerbs"/>);</item>
/// <item>every command word of the chat table appears in an English help line (<c>ui.admin.help_*</c>, <c>ui.chat.help_*</c>) —
/// except the aliases, which reach the same branch as a word the help already names;</item>
/// <item>every alias stands for a documented word of the table.</item>
/// </list>
/// The guard lives in the client suite because the server suite does not reference <c>Client.Core</c>; it reads the server's
/// table through the internal test seam <c>GameServer.AdminCommandTableForTest()</c>.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class AdminChatCoverageTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

    /// <summary>Every verb of the server's command table.</summary>
    private static List<string> ServerVerbs()
    {
        MethodInfo? seam = typeof(SvGameServer).GetMethod("AdminCommandTableForTest", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.True(seam != null, "GameServer.AdminCommandTableForTest() not found — the server's test seam moved; point this guard at it.");

        var verbs = new List<string>();
        foreach (object? entry in (IEnumerable)seam!.Invoke(null, null)!)
        {
            verbs.Add((string)entry!.GetType().GetProperty("Key")!.GetValue(entry)!);
        }

        Assert.Contains("give_item", verbs); // the guard reads the table it means to read
        return verbs;
    }

    private static List<string> HelpLines()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", "en.json")),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        return doc.RootElement.EnumerateObject()
            .Where(p => p.Name.StartsWith("ui.admin.help_", StringComparison.Ordinal) || p.Name.StartsWith("ui.chat.help_", StringComparison.Ordinal))
            .Select(p => p.Value.GetString() ?? string.Empty)
            .ToList();
    }

    private static bool NamedInHelp(List<string> help, string word)
        => help.Any(line => Regex.IsMatch(line, "(?<![\\w/])" + Regex.Escape(word) + "(?![\\w])", RegexOptions.None, RegexTimeout));

    [Fact]
    public void EveryServerAdminVerb_IsSentByTheChat()
    {
        var sent = new HashSet<string>(ChatSlashCommands.SentVerbs, StringComparer.Ordinal);

        var missing = ServerVerbs().Where(v => !sent.Contains(v)).OrderBy(v => v, StringComparer.Ordinal).ToList();

        Assert.True(missing.Count == 0,
            "These server admin verbs cannot be typed in chat (no row of ChatSlashCommands sends them): "
            + string.Join(", ", missing) + ". Add a row for each, and a help line (ui.admin.help_*).");
    }

    [Fact]
    public void EveryChatCommand_IsInAHelpLine()
    {
        var words = ChatSlashCommands.Words;
        Assert.Contains("/festival", words); // the guard reads the table it means to read
        Assert.Contains("/credits", words); // #4227: give_credits is typed as /credits
        var help = HelpLines();

        var missing = words
            .Where(w => !ChatSlashCommands.Aliases.ContainsKey(w))
            .Where(w => !NamedInHelp(help, w))
            .ToList();

        Assert.True(missing.Count == 0,
            "These chat commands are in no help line (data/locales/en.json ui.admin.help_* / ui.chat.help_*): "
            + string.Join(", ", missing) + ". Name them in a help line (de + en, then the community languages) — or, for a "
            + "second spelling of a documented command, make it an Alias row of ChatSlashCommands.");
    }

    [Fact]
    public void TheAliases_PointAtDocumentedCommands_AndStillExist()
    {
        var help = HelpLines();
        Assert.NotEmpty(ChatSlashCommands.Aliases);
        foreach (var (alias, word) in ChatSlashCommands.Aliases)
        {
            Assert.Contains(alias, ChatSlashCommands.Words);
            Assert.True(ChatSlashCommands.Words.Contains(word) && !ChatSlashCommands.Aliases.ContainsKey(word),
                $"The alias {alias} stands for {word}, which is no command word of its own.");
            Assert.True(NamedInHelp(help, word), $"The alias {alias} stands for {word}, which no help line names.");
        }
    }
}
