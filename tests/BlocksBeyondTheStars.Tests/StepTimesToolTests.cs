// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Tools;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4866: the `steps` command of the tools CLI, read back from a real save file.</summary>
public sealed class StepTimesToolTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_steps_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    private static PlayerState Player(string id, params (string Step, int At)[] steps)
    {
        var player = new PlayerState { PlayerId = id, Name = id, PathMode = PathModes.Guided, ActivePlaySeconds = 4000 };
        foreach (var (step, at) in steps)
        {
            player.StepTimes[step] = at;
        }

        return player;
    }

    [Fact]
    public void Steps_StandInPlayingOrder_WithTheTimeSinceTheOneBefore()
    {
        var lines = StepTimesTool.Lines(Player("kim", ("tutorial:b1.2", 95), ("tutorial:b1.1", 30), ("quests:bio.1", -3725))).ToList();
        Assert.Equal(new[]
        {
            string.Empty,
            "kim (kim)  path: guided  played: 01:06:40",
            "  00:00:30  +00:00:30  tutorial:b1.1",
            "  00:01:35  +00:01:05  tutorial:b1.2",
            "  01:02:05  +01:00:30  quests:bio.1  (skipped)",
        }, lines);
    }

    [Fact]
    public void ASave_ReportsEveryPlayer_OrTheNamedOne()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "World"));
        repo.Initialize();
        repo.SavePlayer(Player("kim", ("tutorial:b1.1", 30)));
        repo.SavePlayer(Player("alex", ("tutorial:b1.1", 40)));

        string all = Run(repo, null, expected: 0);
        Assert.Contains("Guided path by default: no", all);
        Assert.Contains("00:00:30", all);
        Assert.Contains("00:00:40", all);

        string one = Run(repo, "KIM", expected: 0);
        Assert.Contains("00:00:30", one);
        Assert.DoesNotContain("alex", one);

        Assert.Contains("No such player.", Run(repo, "nobody", expected: 1));
    }

    private static string Run(IWorldRepository repo, string? player, int expected)
    {
        using var text = new StringWriter();
        Assert.Equal(expected, StepTimesTool.Run(repo, player, text));
        return text.ToString();
    }
}
