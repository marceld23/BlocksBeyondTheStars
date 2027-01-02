// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The rows of the chat's command table and the branches that need more than one rule (#4322).</summary>
    public static partial class ChatSlashCommands
    {
        private static readonly char[] SpaceOrTab = { ' ', '\t' };

        /// <summary>The whole table, in the order the words were always checked (the order of <see cref="Words"/>).</summary>
        private static Row[] CreateTable()
            => PlayerRows().Concat(CheatRows()).Concat(InspectRows()).Concat(StoryRows())
                .Concat(MaintenanceRows()).Concat(ModerationRows()).ToArray();

        private static IEnumerable<Row> PlayerRows() => new[]
        {
            // Plain "/help" is the player help — a few short lines. The admin block is a wall of ~30 commands a normal
            // player may not even run, so it hides behind "/help admin" instead of flooding everyone's scrollback.
            Custom("/help", V(), null, Help),

            // #3508: "/admin Text" calls the admins of this world (stuck, lost, a question — no player named) when the
            // server files such calls and this player is no admin; a bare "/admin" (and every other case) is the admin help.
            Custom("/admin", V(), null, Admin),

            // #2993: where am I — the body and the canonical block coordinates, for everyone, without the server.
            Custom("/pos", V(), null, (line, row) => ChatCommandResult.Position(line.Word)),
        };

        private static IEnumerable<Row> CheatRows() => new[]
        {
            Custom("/give", V("give_item"), "ui.cmd.usage_give", Give),
            Custom("/credits", V("give_credits"), "ui.cmd.usage_credits", Credits), // #4227
            Custom("/tp", V("teleport_to_location", "teleport_to_named"), null, Teleport),
            PlayerTarget("/tpp", "teleport_to_player", "ui.cmd.usage_tpp"),
            FirstToken("/settime", "set_time", "ui.cmd.usage_settime"),
            FirstToken("/setweather", "set_weather", "ui.cmd.usage_setweather"),
            FirstToken("/giant", "summon_giant", "ui.cmd.usage_giant"), // #1998: this world's colossus or sandworm (testing)
            OptionalToken("/cruiser", "summon_cruiser", string.Empty), // #3900: "/cruiser echo" brings the story's cruiser
            NoArgs("/arachnid", "summon_arachnid"), // #2009
            NoArgs("/biped", "summon_biped"), // #2081
            NoArgs("/hound", "summon_hound"), // #3326
            NoArgs("/wanderer", "summon_wanderer"), // #2646
            NoArgs("/guest", "summon_guest"), // #3447: a visitor comes to your nearest base now
            Rest("/railtrip", "rail_trip"), // #3447: "/railtrip Town" picks the town
            NoArgs("/fly", "fly"),
            NoArgs("/god", "godmode"),
            NoArgs("/instant", "instant_build"),
            Custom("/mode", V("set_world_mode", "set_mode"), "ui.cmd.usage_mode", Mode), // #1121, #1927
            OptionalToken("/gamemode", "set_world_mode", null), // #1927: alone it names the current mode
            Alias("/modus", "/gamemode"),
        };

        // Fleet-admin observer and inspection (#487/#488): not gated by the "admin cheats" option server-side; the role is.
        private static IEnumerable<Row> InspectRows() => new[]
        {
            NoArgs("/players", "players"),
            NoArgs("/basewalls", "basewalls"), // enclosure-fill report (#1452)
            NoArgs("/creatures", "creatures"), // creature-footing report (#1489)
            Custom("/builds", V("builds"), null, Builds),
            PlayerString("/where", "where", "ui.cmd.usage_where"),
            OptionalToken("/spectate", "spectate", null), // on|off, never a player
            Alias("/observe", "/spectate"),
            RequiredRest("/goto", "goto", "ui.cmd.usage_goto"), // the server resolves names, build kinds and coordinates
        };

        // Story QA and the authors' play-test tools; the server owns every word after the verb and answers with its usage.
        private static IEnumerable<Row> StoryRows() => new[]
        {
            Custom("/story", V("story_status"), null, Story), // #2471
            Custom("/tutorial", V("tutorial"), null, Tutorial), // #2471
            Custom("/advance", V("advance_story"), null, Advance),
            NoArgs("/revealfinale", "reveal_finale"),
            NoArgs("/lore", "reveal_lore"),
            Fixed("/jumpdrive", "grant_module", "jump_generator"),
            NoArgs("/gotocore", "goto_core"),
            Rest("/ressaw", "goto_ancient"), // #3421
            Rest("/landmark", "landmark"), // #3486
            Rest("/giantwreck", "giantwreck"), // #3611
            Rest("/spstower", "spstower"), // #3893
            Rest("/technician", "technician"), // #4924
            Fixed("/sol", "reveal_system", "sol"), // #3970
            Rest("/system", "reveal_system"), // #3970
            Rest("/sounders", "sounders"), // #3368
            Rest("/otherside", "otherside"), // #3904
            Rest("/cutscene", "cutscene"), // #2468
            Rest("/ai", "ai_mission"),
            Alias("/ai_mission", "/ai"),
        };

        // Maintenance announcements (#249; allowed even when cheats are off).
        private static IEnumerable<Row> MaintenanceRows() => new[]
        {
            Custom("/announce", V("announce"), "ui.cmd.usage_announce", Announce),
            Custom("/restart", V("schedule_restart"), "ui.cmd.usage_restart", Restart),
            Alias("/schedule_restart", "/restart"),
            NoArgs("/cancelrestart", "cancel_restart"),
            Alias("/cancel_restart", "/cancelrestart"),
        };

        // Moderation (#497) is momentary — a lasting block is the owner's ban list on the portal. "/silence" (#1223) is not
        // "/mute", which is the player's own local list (#1209). The report words ("/reportpaint", "/reporttexture",
        // "/reportposter", "/reportsign") are no rows on purpose: like /bump they travel as chat and the server intercepts
        // them, so any player may flag something.
        private static IEnumerable<Row> ModerationRows() => new[]
        {
            PlayerString("/kick", "kick", "ui.cmd.usage_kick"),
            Custom("/silence", V("silence"), "ui.cmd.usage_silence", Silence),
            PlayerString("/unsilence", "unsilence", "ui.cmd.usage_unsilence"),
            PlayerString("/paintwipe", "paintwipe", "ui.cmd.usage_paintwipe"), // #821: "#42" (a design id) survives
            PlayerString("/texturewipe", "texturewipe", "ui.cmd.usage_texturewipe"), // #1959
            PlayerString("/posterwipe", "posterwipe", "ui.cmd.usage_posterwipe"), // #4144
            PlayerString("/signwipe", "signwipe", "ui.cmd.usage_signwipe"), // #4249
            PlayerString("/shapewipe", "shapewipe", "ui.cmd.usage_shapewipe"), // #3389
            Rest("/festival", "festival"), // #3012
            Rest("/incident", "incident"), // #4152
        };

        // ---- Row shapes ----

        private static string[] V(params string[] verbs) => verbs;

        private static Row Custom(string word, string[] verbs, string? usageKey, RowParser parse)
            => new(word, verbs, usageKey, parse);

        /// <summary>A second spelling: runs the branch of <paramref name="word"/>.</summary>
        private static Row Alias(string alias, string word)
            => new(alias, V(), null, (line, row) => ChatCommandResult.NotACommand, aliasOf: word);

        /// <summary>The verb alone; any words after it are ignored.</summary>
        private static Row NoArgs(string word, string verb) => new(word, V(verb), null, (line, row) => Send(line, row));

        /// <summary>The verb with a fixed argument.</summary>
        private static Row Fixed(string word, string verb, string stringArg)
            => new(word, V(verb), null, (line, row) => Send(line, row, stringArg: stringArg));

        /// <summary>The rest of the line, trimmed (possibly empty), goes to the server verbatim.</summary>
        private static Row Rest(string word, string verb)
            => new(word, V(verb), null, (line, row) => Send(line, row, stringArg: line.Rest));

        /// <summary>Like <see cref="Rest"/>, but a line with nothing after the word prints the usage.</summary>
        private static Row RequiredRest(string word, string verb, string usageKey)
            => new(word, V(verb), usageKey,
                (line, row) => line.Parts.Length < 2 ? Usage(line, row) : Send(line, row, stringArg: line.Rest));

        /// <summary>The first token after the word; without one the usage.</summary>
        private static Row FirstToken(string word, string verb, string usageKey)
            => new(word, V(verb), usageKey,
                (line, row) => line.Parts.Length < 2 ? Usage(line, row) : Send(line, row, stringArg: line.Parts[1]));

        /// <summary>The first token after the word, or <paramref name="missing"/> without one.</summary>
        private static Row OptionalToken(string word, string verb, string? missing)
            => new(word, V(verb), null,
                (line, row) => Send(line, row, stringArg: line.Parts.Length >= 2 ? line.Parts[1] : missing));

        /// <summary>A player name (the whole rest of the line) as the string argument; without one the usage.</summary>
        private static Row PlayerString(string word, string verb, string usageKey)
            => new(word, V(verb), usageKey,
                (line, row) => line.Parts.Length < 2 ? Usage(line, row) : Send(line, row, stringArg: line.Player));

        /// <summary>A player name (the whole rest of the line) as the target player; without one the usage.</summary>
        private static Row PlayerTarget(string word, string verb, string usageKey)
            => new(word, V(verb), usageKey,
                (line, row) => line.Parts.Length < 2 ? Usage(line, row) : Send(line, row, targetPlayer: line.Player));

        // ---- Branches with more than one rule ----

        private static ChatCommandResult Help(CommandLine line, Row row)
        {
            string[] p = line.Parts;
            return p.Length >= 2 && p[1].Equals("admin", StringComparison.OrdinalIgnoreCase)
                ? ChatCommandResult.Lines(line.Word, AdminHelpKeys(line.HasAdminView, line.AdminCallSupported))
                : ChatCommandResult.Lines(line.Word, PlayerHelpKeys(line.AdminCallSupported, line.HasAdminView));
        }

        private static ChatCommandResult Admin(CommandLine line, Row row)
        {
            var help = AdminHelpKeys(line.HasAdminView, line.AdminCallSupported);
            return line.Parts.Length >= 2
                ? ChatCommandResult.CallAdmin(line.Word, line.Text.Substring(line.Parts[0].Length), help)
                : ChatCommandResult.Lines(line.Word, help);
        }

        /// <summary>"/give Item [Count] [Player…]": the count is the third token; the player is the LAST argument, so it takes
        /// the rest of the line — a name may hold spaces (#980). Without a count the player starts at the third token (#4325:
        /// "/give Item Name" used to drop the name and give the item to the caller), and the count is 1.</summary>
        private static ChatCommandResult Give(CommandLine line, Row row)
        {
            string[] p = line.Parts;
            if (p.Length < 2)
            {
                return Usage(line, row);
            }

            if (p.Length >= 3 && !TryInt(p[2], out _))
            {
                return Send(line, row, stringArg: p[1], intArg: 1, targetPlayer: AdminChatCommand.PlayerArgument(line.Text, 2));
            }

            int count = p.Length >= 3 && TryInt(p[2], out int c) ? c : 1;
            string? who = p.Length >= 4 ? AdminChatCommand.PlayerArgument(line.Text, 3) : null;
            return Send(line, row, stringArg: p[1], intArg: count, targetPlayer: who);
        }

        /// <summary>#4227: "/credits Player Amount" adds credits (a minus takes them away), "/credits Player =Amount" sets the
        /// wallet. The amount is the LAST token; the name is everything between (names may hold spaces, #980).</summary>
        private static ChatCommandResult Credits(CommandLine line, Row row)
        {
            string rest = line.Player;
            int cut = rest.LastIndexOfAny(SpaceOrTab);
            string amountText = cut > 0 ? rest.Substring(cut + 1) : string.Empty;
            bool setWallet = amountText.StartsWith("=", StringComparison.Ordinal);
            if (!int.TryParse(setWallet ? amountText.Substring(1) : amountText, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out int amount))
            {
                return Usage(line, row);
            }

            return Send(line, row, stringArg: setWallet ? "set" : null, intArg: amount,
                targetPlayer: AdminChatCommand.CleanName(rest.Substring(0, cut)));
        }

        /// <summary>"/tp X Y Z" (three numbers, culture-free) is a coordinate; anything else is a named target
        /// ("/tp village2"), and an empty "/tp" asks for the list. Both go to the server verbatim — it owns the target
        /// registry, and the client has nothing to check the word against.</summary>
        private static ChatCommandResult Teleport(CommandLine line, Row row)
        {
            string[] p = line.Parts;
            if (p.Length >= 4 && TryFloat(p[1], out float x) && TryFloat(p[2], out float y) && TryFloat(p[3], out float z))
            {
                return Send(line, row, x: x, y: y, z: z);
            }

            return Send(line, row, verb: 1, stringArg: line.Rest);
        }

        /// <summary>Per-player mode override (#1121): "/mode Player… survival|creative|world" — the LAST token is the mode,
        /// everything between is the player name, cleaned like every other name (#4325: quotes and a leading @ go). "/mode
        /// sandbox" (one word) is the whole world's mode (#1927); the server answers a word it does not know with both usages.</summary>
        private static ChatCommandResult Mode(CommandLine line, Row row)
        {
            string[] p = line.Parts;
            string t = line.Text;
            if (p.Length == 2)
            {
                return Send(line, row, stringArg: p[1]);
            }

            if (p.Length < 3)
            {
                return Usage(line, row);
            }

            string mode = p[p.Length - 1];
            return Send(line, row, verb: 1, stringArg: mode,
                targetPlayer: AdminChatCommand.CleanName(t.Substring(p[0].Length, t.Length - p[0].Length - mode.Length)));
        }

        /// <summary>"/builds [Player]": the optional player filter goes as the string argument.</summary>
        private static ChatCommandResult Builds(CommandLine line, Row row)
            => Send(line, row, stringArg: line.Parts.Length >= 2 ? line.Player : null);

        /// <summary>#2471: "/story [Player]" — the world story, the player's track and packs (the caller's, or the named
        /// player's: the whole rest of the line is the name; empty for the caller).</summary>
        private static ChatCommandResult Story(CommandLine line, Row row) => Send(line, row, targetPlayer: line.Player);

        /// <summary>#2471: "/tutorial skip|restart [Player]", "/tutorial chapter Id [Player]", "/tutorial policy …"
        /// (<see cref="AdminChatCommand.Tutorial"/>). The server owns the checks and answers with its usage line.</summary>
        private static ChatCommandResult Tutorial(CommandLine line, Row row)
        {
            var (verb, target) = AdminChatCommand.Tutorial(line.Text);
            return Send(line, row, stringArg: verb, targetPlayer: target.Length > 0 ? target : null);
        }

        /// <summary>"/advance [Steps]": 1 when missing or no number.</summary>
        private static ChatCommandResult Advance(CommandLine line, Row row)
            => Send(line, row, intArg: line.Parts.Length >= 2 && TryInt(line.Parts[1], out int steps) ? steps : 1);

        private static ChatCommandResult Announce(CommandLine line, Row row)
        {
            string message = line.Rest;
            return message.Length == 0 ? Usage(line, row) : Send(line, row, stringArg: message);
        }

        /// <summary>"/restart Minutes [Message]": the minutes token is dropped from the message, the rest is kept.</summary>
        private static ChatCommandResult Restart(CommandLine line, Row row)
        {
            string[] p = line.Parts;
            if (p.Length < 2 || !TryInt(p[1], out int minutes))
            {
                return Usage(line, row);
            }

            string message = line.Rest.Substring(p[1].Length).Trim();
            return Send(line, row, stringArg: message, intArg: minutes);
        }

        /// <summary>Pause a player's chat for a few minutes (#1223): "/silence Player… [Minutes]"
        /// (<see cref="AdminChatCommand.NameAndMinutes"/>; 0 minutes = the server's default). A last token that is a
        /// number but no length (0 or less) gets the usage line (#4325) instead of becoming part of a name nobody has —
        /// "/silence Agent 0 5" still reaches a player called "Agent 0".</summary>
        private static ChatCommandResult Silence(CommandLine line, Row row)
        {
            string[] p = line.Parts;
            if (p.Length < 2 || (p.Length >= 3 && TryInt(p[p.Length - 1], out int last) && last <= 0))
            {
                return Usage(line, row);
            }

            var (name, minutes) = AdminChatCommand.NameAndMinutes(line.Text);
            return Send(line, row, stringArg: name, intArg: minutes);
        }
    }
}
