// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The chat's slash commands (#4322): every word and alias of <see cref="ChatSlashCommands"/> with the verb and the arguments
/// it sends, the usage line it prints when arguments are missing, the help blocks, and the lines that are no command at all.
/// The expected values are what <c>ChatUi.TryAdminCommand</c> sent before the table existed — a few of them look odd and are
/// pinned on purpose (marked "pinned").
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class ChatSlashCommandsTests
{
    private static ChatCommandResult Sent(string line, string verb)
    {
        var r = ChatSlashCommands.Parse(line);
        Assert.Equal(ChatCommandKind.SendAdminCommand, r.Kind);
        Assert.Equal(verb, r.Verb);
        Assert.Empty(r.LineKeys);
        return r;
    }

    private static void AssertSend(string line, string verb, string? stringArg, int intArg, string? target)
    {
        var r = Sent(line, verb);
        Assert.Equal(stringArg, r.StringArg);
        Assert.Equal(intArg, r.IntArg);
        Assert.Equal(target, r.TargetPlayer);
        Assert.Equal(0f, r.X);
        Assert.Equal(0f, r.Y);
        Assert.Equal(0f, r.Z);
    }

    // ---- Words without arguments (anything after the word is ignored) ----

    [Theory]
    [InlineData("/arachnid", "summon_arachnid")]
    [InlineData("/biped", "summon_biped")]
    [InlineData("/hound", "summon_hound")]
    [InlineData("/wanderer", "summon_wanderer")]
    [InlineData("/guest", "summon_guest")]
    [InlineData("/fly", "fly")]
    [InlineData("/fly now please", "fly")]
    [InlineData("/god", "godmode")]
    [InlineData("/instant", "instant_build")]
    [InlineData("/players", "players")]
    [InlineData("/basewalls", "basewalls")]
    [InlineData("/creatures", "creatures")]
    [InlineData("/revealfinale", "reveal_finale")]
    [InlineData("/lore", "reveal_lore")]
    [InlineData("/gotocore", "goto_core")]
    [InlineData("/cancelrestart", "cancel_restart")]
    [InlineData("/cancel_restart", "cancel_restart")]
    public void PlainWords_SendTheirVerbAlone(string line, string verb)
        => AssertSend(line, verb, null, 0, null);

    [Theory]
    [InlineData("/jumpdrive", "grant_module", "jump_generator")]
    [InlineData("/sol", "reveal_system", "sol")]
    [InlineData("/sol vega", "reveal_system", "sol")]
    public void FixedArgumentWords_SendTheirArgument(string line, string verb, string arg)
        => AssertSend(line, verb, arg, 0, null);

    // ---- The rest of the line goes to the server verbatim (trimmed; empty when nothing follows) ----

    [Theory]
    [InlineData("/railtrip", "rail_trip", "")]
    [InlineData("/railtrip  New Haven ", "rail_trip", "New Haven")]
    [InlineData("/ressaw 2", "goto_ancient", "2")]
    [InlineData("/ressaw", "goto_ancient", "")]
    [InlineData("/landmark list", "landmark", "list")]
    [InlineData("/giantwreck hauler_a", "giantwreck", "hauler_a")]
    [InlineData("/spstower tower_b post", "spstower", "tower_b post")]
    [InlineData("/technician refill", "technician", "refill")]
    [InlineData("/system vega", "reveal_system", "vega")]
    [InlineData("/sounders chapter 3", "sounders", "chapter 3")]
    [InlineData("/otherside on", "otherside", "on")]
    [InlineData("/cutscene vega_protocol fin.standdown", "cutscene", "vega_protocol fin.standdown")]
    [InlineData("/ai a mission about ice", "ai_mission", "a mission about ice")]
    [InlineData("/ai_mission a mission about ice", "ai_mission", "a mission about ice")]
    [InlineData("/festival christmas", "festival", "christmas")]
    [InlineData("/festival", "festival", "")]
    [InlineData("/incident start meteor_shower", "incident", "start meteor_shower")]
    [InlineData("/goto base Home Sweet", "goto", "base Home Sweet")]
    [InlineData("/announce Server restarts soon", "announce", "Server restarts soon")]
    [InlineData("/tp village2", "teleport_to_named", "village2")]
    [InlineData("/tp", "teleport_to_named", "")] // an empty /tp asks for the list
    [InlineData("/tp 1 2", "teleport_to_named", "1 2")] // not three numbers: a named target
    [InlineData("/tp 1 2 north", "teleport_to_named", "1 2 north")]
    public void RestWords_PassTheRestVerbatim(string line, string verb, string rest)
        => AssertSend(line, verb, rest, 0, null);

    // ---- One token after the word ----

    [Theory]
    [InlineData("/settime noon", "set_time", "noon")]
    [InlineData("/settime 06:30 tomorrow", "set_time", "06:30")]
    [InlineData("/setweather storm", "set_weather", "storm")]
    [InlineData("/giant guardian", "summon_giant", "guardian")]
    [InlineData("/cruiser echo", "summon_cruiser", "echo")]
    [InlineData("/cruiser", "summon_cruiser", "")] // pinned: an empty string, not null
    [InlineData("/gamemode creative", "set_world_mode", "creative")]
    [InlineData("/gamemode adventure", "set_world_mode", "adventure")]
    [InlineData("/gamemode hard", "set_world_mode", "hard")]
    [InlineData("/gamemode", "set_world_mode", null)]
    [InlineData("/modus sandbox", "set_world_mode", "sandbox")]
    [InlineData("/modus", "set_world_mode", null)]
    [InlineData("/spectate on", "spectate", "on")]
    [InlineData("/spectate", "spectate", null)]
    [InlineData("/observe off", "spectate", "off")]
    [InlineData("/observe", "spectate", null)]
    [InlineData("/mode sandbox", "set_world_mode", "sandbox")] // one word: the whole world's mode (#1927)
    public void TokenWords_SendTheFirstToken(string line, string verb, string? arg)
        => AssertSend(line, verb, arg, 0, null);

    // ---- A player name is the whole rest of the line (#980) ----

    [Theory]
    [InlineData("/where mincraft Fan", "where", "mincraft Fan")]
    [InlineData("/kick @mincraft Fan", "kick", "mincraft Fan")]
    [InlineData("/unsilence \"Player2\"", "unsilence", "Player2")]
    [InlineData("/paintwipe #42", "paintwipe", "#42")]
    [InlineData("/texturewipe all", "texturewipe", "all")]
    [InlineData("/posterwipe mincraft Fan", "posterwipe", "mincraft Fan")]
    [InlineData("/signwipe #7", "signwipe", "#7")]
    [InlineData("/shapewipe Justus", "shapewipe", "Justus")]
    [InlineData("/builds mincraft Fan", "builds", "mincraft Fan")]
    [InlineData("/builds", "builds", null)]
    public void PlayerWords_SendTheNameAsTheStringArgument(string line, string verb, string? name)
        => AssertSend(line, verb, name, 0, null);

    [Theory]
    [InlineData("/tpp mincraft Fan", "teleport_to_player", "mincraft Fan")]
    [InlineData("/tpp \"@mincraft Fan\"", "teleport_to_player", "mincraft Fan")]
    [InlineData("/story mincraft Fan", "story_status", "mincraft Fan")]
    [InlineData("/story", "story_status", "")] // pinned: the caller's own story goes as an empty name, not null
    public void PlayerWords_SendTheNameAsTheTarget(string line, string verb, string target)
        => AssertSend(line, verb, null, 0, target);

    // ---- Words with more than one rule ----

    [Theory]
    [InlineData("/give iron_plate", "iron_plate", 1, null)]
    [InlineData("/give iron_plate 5", "iron_plate", 5, null)]
    [InlineData("/give iron_plate 5 mincraft Fan", "iron_plate", 5, "mincraft Fan")]
    [InlineData("/give iron_plate Justus", "iron_plate", 1, "Justus")] // #4325: no count — the player starts at the third token
    [InlineData("/give iron_plate mincraft Fan", "iron_plate", 1, "mincraft Fan")] // #4325: a name with a space, no count
    [InlineData("/give iron_plate @Justus", "iron_plate", 1, "Justus")] // #4325: cleaned like every name
    [InlineData("/give iron_plate -3", "iron_plate", -3, null)] // the server judges the count
    [InlineData("/GIVE Iron_Plate 2", "Iron_Plate", 2, null)] // the word is case-insensitive, the arguments are kept
    public void Give_ReadsItemCountAndPlayer(string line, string item, int count, string? target)
        => AssertSend(line, "give_item", item, count, target);

    [Theory]
    [InlineData("/credits Justus 50", null, 50, "Justus")]
    [InlineData("/credits Justus -20", null, -20, "Justus")]
    [InlineData("/credits Justus =100", "set", 100, "Justus")]
    [InlineData("/credits mincraft Fan 5", null, 5, "mincraft Fan")]
    [InlineData("/credits \"@mincraft Fan\" 5", null, 5, "mincraft Fan")]
    public void Credits_ReadsTheAmountFromTheEnd(string line, string? set, int amount, string target)
        => AssertSend(line, "give_credits", set, amount, target);

    [Fact]
    public void Teleport_ThreeNumbers_AreCoordinates()
    {
        var r = Sent("/tp 10.5 -64 2e2", "teleport_to_location");
        Assert.Null(r.StringArg);
        Assert.Null(r.TargetPlayer);
        Assert.Equal(10.5f, r.X);
        Assert.Equal(-64f, r.Y);
        Assert.Equal(200f, r.Z);

        var extra = Sent("/tp 1 2 3 4", "teleport_to_location"); // a fourth token is ignored
        Assert.Equal((1f, 2f, 3f), (extra.X, extra.Y, extra.Z));
        Sent("/tp 1,5 2 3", "teleport_to_named"); // culture-free: a decimal comma is no number
    }

    [Theory]
    [InlineData("/mode Justus creative", "creative", "Justus")]
    [InlineData("/mode mincraft Fan survival", "survival", "mincraft Fan")]
    [InlineData("/mode \"@Bob\" world", "world", "Bob")] // #4325: quotes and @ go, like every other name
    [InlineData("/mode @mincraft Fan creative", "creative", "mincraft Fan")]
    public void Mode_LastTokenIsTheMode_TheRestThePlayer(string line, string mode, string target)
        => AssertSend(line, "set_mode", mode, 0, target);

    [Theory]
    [InlineData("/tutorial skip", "skip", null)]
    [InlineData("/tutorial restart mincraft Fan", "restart", "mincraft Fan")]
    [InlineData("/tutorial chapter 3 Justus", "chapter 3", "Justus")]
    [InlineData("/tutorial policy OFF", "policy off", null)]
    [InlineData("/tutorial", "", null)] // the server answers with its usage line
    public void Tutorial_SplitsVerbAndPlayer(string line, string verb, string? target)
        => AssertSend(line, "tutorial", verb, 0, target);

    [Theory]
    [InlineData("/advance", 1)]
    [InlineData("/advance 3", 3)]
    [InlineData("/advance many", 1)]
    [InlineData("/advance -2", -2)]
    public void Advance_ReadsTheSteps(string line, int steps)
        => AssertSend(line, "advance_story", null, steps, null);

    [Theory]
    [InlineData("/restart 10", "", 10)]
    [InlineData("/restart 10 Update time, back soon", "Update time, back soon", 10)]
    [InlineData("/schedule_restart 5 bye", "bye", 5)]
    public void Restart_ReadsMinutesThenTheMessage(string line, string message, int minutes)
        => AssertSend(line, "schedule_restart", message, minutes, null);

    [Theory]
    [InlineData("/silence Player2", "Player2", 0)]
    [InlineData("/silence mincraft Fan 30", "mincraft Fan", 30)]
    [InlineData("/silence Agent 0 5", "Agent 0", 5)] // a name ending in a number is reached with the minutes after it
    public void Silence_ReadsNameAndMinutes(string line, string name, int minutes)
        => AssertSend(line, "silence", name, minutes, null);

    [Theory]
    [InlineData("/silence Bob 0")]
    [InlineData("/silence Bob -5")]
    [InlineData("/silence mincraft Fan 0")]
    public void Silence_WithMinutesThatAreNoLength_GetsTheUsage(string line) // #4325: before, it looked for "Bob 0"
    {
        var r = ChatSlashCommands.Parse(line);
        Assert.Equal(ChatCommandKind.PrintLines, r.Kind);
        Assert.Equal(new[] { "ui.cmd.usage_silence" }, r.LineKeys);
    }

    // ---- Usage lines: missing or bad arguments print, never send ----

    [Theory]
    [InlineData("/give", "ui.cmd.usage_give")]
    [InlineData("/credits", "ui.cmd.usage_credits")]
    [InlineData("/credits Justus", "ui.cmd.usage_credits")]
    [InlineData("/credits 50", "ui.cmd.usage_credits")]
    [InlineData("/credits Justus lots", "ui.cmd.usage_credits")]
    [InlineData("/credits Justus =", "ui.cmd.usage_credits")]
    [InlineData("/tpp", "ui.cmd.usage_tpp")]
    [InlineData("/settime", "ui.cmd.usage_settime")]
    [InlineData("/setweather", "ui.cmd.usage_setweather")]
    [InlineData("/giant", "ui.cmd.usage_giant")]
    [InlineData("/mode", "ui.cmd.usage_mode")]
    [InlineData("/where", "ui.cmd.usage_where")]
    [InlineData("/goto", "ui.cmd.usage_goto")]
    [InlineData("/announce", "ui.cmd.usage_announce")]
    [InlineData("/restart", "ui.cmd.usage_restart")]
    [InlineData("/restart soon", "ui.cmd.usage_restart")]
    [InlineData("/schedule_restart", "ui.cmd.usage_restart")]
    [InlineData("/kick", "ui.cmd.usage_kick")]
    [InlineData("/silence", "ui.cmd.usage_silence")]
    [InlineData("/unsilence", "ui.cmd.usage_unsilence")]
    [InlineData("/paintwipe", "ui.cmd.usage_paintwipe")]
    [InlineData("/texturewipe", "ui.cmd.usage_texturewipe")]
    [InlineData("/posterwipe", "ui.cmd.usage_posterwipe")]
    [InlineData("/signwipe", "ui.cmd.usage_signwipe")]
    [InlineData("/shapewipe", "ui.cmd.usage_shapewipe")]
    public void MissingArguments_PrintTheUsageLine(string line, string key)
    {
        var r = ChatSlashCommands.Parse(line);
        Assert.Equal(ChatCommandKind.PrintLines, r.Kind);
        Assert.Equal(new[] { key }, r.LineKeys);
        Assert.Equal(string.Empty, r.Verb);
    }

    // ---- Local answers: help, position, the call to the admins ----

    [Fact]
    public void Help_PrintsThePlayerBlock_WithTheContactLineOnlyWhereCallsAreTaken()
    {
        string[] plain = { "ui.chat.help_player", "ui.chat.help_player_more", "ui.chat.help_posters", "ui.chat.help_signs", "ui.chat.help_admin_hint" };
        var r = ChatSlashCommands.Parse("/help");
        Assert.Equal(ChatCommandKind.PrintLines, r.Kind);
        Assert.Equal(plain, r.LineKeys);
        Assert.Equal(plain, ChatSlashCommands.Parse("/help me please").LineKeys); // any word but "admin"

        var withCall = ChatSlashCommands.Parse("/help", adminCallSupported: true).LineKeys;
        Assert.Equal(plain.Take(4).Append("ui.admin.help_contact").Append("ui.chat.help_admin_hint"), withCall);

        // #4325: an admin with the admin view cannot call the admins ("/admin Text" prints the admin help), so the line
        // that offers it is left out for them.
        Assert.Equal(plain, ChatSlashCommands.Parse("/help", adminCallSupported: true, hasAdminView: true).LineKeys);
    }

    [Theory]
    [InlineData("/help admin")]
    [InlineData("/HELP Admin")]
    [InlineData("/admin")]
    public void HelpAdmin_PrintsTheAdminReference(string line)
    {
        var r = ChatSlashCommands.Parse(line);
        Assert.Equal(ChatCommandKind.PrintLines, r.Kind);
        Assert.Equal(31, r.LineKeys.Count);
        Assert.Equal("ui.admin.help_cheats", r.LineKeys[0]);
        Assert.Equal("ui.admin.help_moderation", r.LineKeys[^1]);
        Assert.Contains("ui.admin.help_incident", r.LineKeys);

        var full = ChatSlashCommands.Parse(line, adminCallSupported: true, hasAdminView: true).LineKeys;
        Assert.Equal(r.LineKeys.Append("ui.admin.help_adminview"), full); // #4325: no contact line for an admin
        Assert.Equal("ui.admin.help_adminview", ChatSlashCommands.Parse(line, hasAdminView: true).LineKeys[^1]);
        Assert.Equal("ui.admin.help_contact", ChatSlashCommands.Parse(line, adminCallSupported: true).LineKeys[^1]);
    }

    [Fact]
    public void AdminWithText_CallsTheAdmins_WithTheAdminHelpAsTheFallback()
    {
        var r = ChatSlashCommands.Parse("/admin  I am stuck ", adminCallSupported: true);
        Assert.Equal(ChatCommandKind.CallAdmin, r.Kind);
        Assert.Equal("  I am stuck ", r.CallText); // untrimmed: NetworkClient.TrySendCallAdmin trims
        Assert.Equal(ChatSlashCommands.AdminHelpKeys(hasAdminView: false, adminCallSupported: true), r.LineKeys);
        Assert.Equal(string.Empty, r.Verb);
    }

    [Theory]
    [InlineData("/pos")]
    [InlineData("/POS here")]
    public void Pos_PrintsThePosition(string line)
    {
        var r = ChatSlashCommands.Parse(line);
        Assert.Equal(ChatCommandKind.PrintPosition, r.Kind);
        Assert.Equal("/pos", r.Word);
        Assert.Empty(r.LineKeys);
    }

    // ---- Lines that are no command ----

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hello there")]
    [InlineData("fly")]
    [InlineData(" /fly")] // the chat trims first; an untrimmed line is not read as a command
    [InlineData("/")]
    [InlineData("/flyer")]
    [InlineData("/unknown word")]
    [InlineData("/bump the door is stuck")] // the server intercepts these chat lines itself
    [InlineData("/reportpaint")]
    [InlineData("/reporttexture key")]
    [InlineData("/reportposter")]
    [InlineData("/reportsign")]
    [InlineData("/report Bob")] // ChatUi handles these before the table
    [InlineData("/mute Bob")]
    [InlineData("/unmute Bob")]
    [InlineData("/r thanks")]
    [InlineData("/say hi")]
    public void OtherLines_AreNoCommand(string? line)
    {
        var r = ChatSlashCommands.Parse(line);
        Assert.Equal(ChatCommandKind.NotACommand, r.Kind);
        Assert.Same(ChatCommandResult.NotACommand, r);
    }

    // ---- The table as a whole ----

    [Fact]
    public void TheTable_HoldsEveryWordOnce_AndTheFiveAliases()
    {
        Assert.Equal(65, ChatSlashCommands.Words.Count);
        Assert.Equal(ChatSlashCommands.Words.Count, ChatSlashCommands.Words.Distinct(StringComparer.Ordinal).Count());
        Assert.All(ChatSlashCommands.Words, w => Assert.Matches("^/[a-z_]+$", w));

        var expected = new Dictionary<string, string>
        {
            ["/modus"] = "/gamemode",
            ["/observe"] = "/spectate",
            ["/ai_mission"] = "/ai",
            ["/schedule_restart"] = "/restart",
            ["/cancel_restart"] = "/cancelrestart",
        };
        Assert.Equal(expected.OrderBy(kv => kv.Key, StringComparer.Ordinal), ChatSlashCommands.Aliases.OrderBy(kv => kv.Key, StringComparer.Ordinal));
        foreach (var (alias, word) in ChatSlashCommands.Aliases)
        {
            Assert.Equal(ChatSlashCommands.VerbsOf(word), ChatSlashCommands.VerbsOf(alias));
            Assert.Equal(alias, ChatSlashCommands.Parse(alias + " x").Word); // the result names the word as typed
        }
    }

    /// <summary>Every word is a command, and every verb a row declares is reached by some typed line — so
    /// <see cref="ChatSlashCommands.SentVerbs"/> is exactly what the chat can send.</summary>
    [Fact]
    public void EveryWord_IsACommand_AndEveryDeclaredVerbIsReachable()
    {
        string[] probes = { string.Empty, " x", " 1 2 3", " a b", " a 5" };
        var reached = new HashSet<string>(StringComparer.Ordinal);
        foreach (string word in ChatSlashCommands.Words)
        {
            var verbs = new HashSet<string>(StringComparer.Ordinal);
            foreach (string probe in probes)
            {
                var r = ChatSlashCommands.Parse(word + probe);
                Assert.NotEqual(ChatCommandKind.NotACommand, r.Kind);
                if (r.Kind == ChatCommandKind.SendAdminCommand)
                {
                    verbs.Add(r.Verb);
                }
            }

            Assert.Equal(ChatSlashCommands.VerbsOf(word).OrderBy(v => v, StringComparer.Ordinal), verbs.OrderBy(v => v, StringComparer.Ordinal));
            reached.UnionWith(verbs);
        }

        Assert.Equal(ChatSlashCommands.SentVerbs.OrderBy(v => v, StringComparer.Ordinal), reached.OrderBy(v => v, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public void EveryLineTheTableCanPrint_ExistsInEnglishAndGerman(string code)
    {
        var table = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", code + ".json")))!;
        var keys = ChatSlashCommands.UsageKeys
            .Concat(ChatSlashCommands.PlayerHelpKeys(adminCallSupported: true))
            .Concat(ChatSlashCommands.AdminHelpKeys(hasAdminView: true, adminCallSupported: true))
            .ToList();
        Assert.Equal(19, ChatSlashCommands.UsageKeys.Count);

        var missing = keys.Where(k => !table.TryGetValue(k, out string? text) || string.IsNullOrWhiteSpace(text)).ToList();
        Assert.True(missing.Count == 0, $"{code}.json lacks: " + string.Join(", ", missing));
    }
}
