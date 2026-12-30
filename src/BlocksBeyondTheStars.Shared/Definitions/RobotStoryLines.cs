// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The order in which the friendly robot tells its own lines (<see cref="RobotChatter.LineKey"/>), #4854:
/// <list type="bullet">
/// <item><b>Its own story comes first</b> (<see cref="Opening"/>): the old job, the apology, and whose guardian it was — in
/// this order, once per player, whether the robot is asked ("Tell me something!") or speaks by itself. A player who had
/// heard other lines before hears the three as well.</item>
/// <item><b>The last of them tells what the player is</b> (<see cref="ImprintLine"/>). The caller says whether the player
/// knows that already; until then the line is left out everywhere, and it is the next one as soon as they do.</item>
/// <item><b>Then a shuffle per player</b>: every line of the pool once before any comes again, and never the same line twice
/// in a row. Asking and speaking by itself are two pools with a round each; a line of the opening counts for both.</item>
/// </list>
/// The memory is a few entries of <c>PlayerState.AchievementCounters</c> (persisted); a set of lines is one bit per line.
/// </summary>
public static class RobotStoryLines
{
    /// <summary>The line that names the player's original (<c>robot.talk.18</c>).</summary>
    public const int ImprintLine = 18;

    /// <summary>What the robot tells first, in this order.</summary>
    public static readonly IReadOnlyList<int> Opening = new[] { 15, 17, ImprintLine };

    /// <summary>Counter: the lines of <see cref="Opening"/> this player has heard (bits).</summary>
    public const string OpeningCounter = "robot_talk_opening";

    /// <summary>Counter: the lines told in the current round by itself (bits).</summary>
    public const string OwnRoundCounter = "robot_talk_round";

    /// <summary>Counter: the lines told in the current round of "Tell me something!" (bits).</summary>
    public const string TellRoundCounter = "robot_dialog_round";

    /// <summary>Counter: the number of the last line told.</summary>
    public const string LastCounter = "robot_talk_last";

    private static readonly IReadOnlyList<int> OwnLines = Enumerable.Range(1, RobotChatter.LineCount).ToArray();

    private static int Bit(int line) => 1 << line;

    private static int Get(IDictionary<string, int> counters, string key) => counters.TryGetValue(key, out int v) ? v : 0;

    /// <summary>The line of the opening that is due (1-based), or 0. <paramref name="knowsImprint"/>: the player knows what
    /// they are.</summary>
    public static int NextOpening(IDictionary<string, int> counters, bool knowsImprint)
    {
        int heard = Get(counters, OpeningCounter);
        return Opening.FirstOrDefault(n => (heard & Bit(n)) == 0 && (knowsImprint || n != ImprintLine));
    }

    /// <summary>Picks the next line (1-based) and remembers it. <paramref name="asked"/>: for "Tell me something!", which has no
    /// questions in it (<see cref="RobotDialogs.TellLines"/>); otherwise for the robot speaking by itself.</summary>
    public static int Take(string playerId, IDictionary<string, int> counters, bool asked, bool knowsImprint)
    {
        int line = NextOpening(counters, knowsImprint);
        if (line > 0)
        {
            counters[OpeningCounter] = Get(counters, OpeningCounter) | Bit(line);
            Remember(counters, OwnRoundCounter, line);
            Remember(counters, TellRoundCounter, line);
        }
        else
        {
            line = Shuffled(playerId, counters, asked, knowsImprint);
            Remember(counters, asked ? TellRoundCounter : OwnRoundCounter, line);
        }

        counters[LastCounter] = line;
        return line;
    }

    private static void Remember(IDictionary<string, int> counters, string round, int line)
        => counters[round] = Get(counters, round) | Bit(line);

    /// <summary>One of the lines the round still holds; a finished round starts again. A round whose only line left was told a
    /// moment ago the other way counts as finished.</summary>
    private static int Shuffled(string playerId, IDictionary<string, int> counters, bool asked, bool knowsImprint)
    {
        string round = asked ? TellRoundCounter : OwnRoundCounter;
        var pool = (asked ? RobotDialogs.TellLines : OwnLines).Where(n => knowsImprint || n != ImprintLine).ToList();
        int told = Get(counters, round), last = Get(counters, LastCounter);
        var open = pool.Where(n => (told & Bit(n)) == 0 && n != last).ToList();
        if (open.Count == 0)
        {
            counters[round] = 0;
            open = pool.Where(n => n != last).ToList();
        }

        int heard = Get(counters, asked ? RobotDialogs.TellsCounter : RobotChatter.LinesHeardCounter);
        string salt = "robot:" + (asked ? "tell" : "line") + ":" + (playerId ?? string.Empty) + ":" + heard.ToString(CultureInfo.InvariantCulture);
        return open[StableHashing.Index(salt, open.Count)];
    }
}
