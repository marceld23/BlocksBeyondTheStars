// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Tools;

/// <summary>
/// #4866: how long the story takes. Prints for the players of a save when each step of the training, the stories and VEGA's
/// projects was through, counted in time really played. Reads the save, changes nothing.
/// </summary>
public static class StepTimesTool
{
    /// <summary>Prints every player of the world, or the one named.</summary>
    public static int Run(IWorldRepository repo, string? onlyPlayer, TextWriter output)
    {
        repo.Initialize();
        bool worldDefault = repo.LoadMetadata()?.GuidedPathDefault ?? false;
        output.WriteLine($"Guided path by default: {(worldDefault ? "yes" : "no")}");
        int shown = 0;
        foreach (string id in repo.ListPlayerIds())
        {
            if ((onlyPlayer is null || string.Equals(id, onlyPlayer, StringComparison.OrdinalIgnoreCase)) && repo.LoadPlayer(id) is { } player)
            {
                shown++;
                foreach (string line in Lines(player))
                {
                    output.WriteLine(line);
                }
            }
        }

        if (shown == 0)
        {
            output.WriteLine("No such player.");
        }

        return shown > 0 ? 0 : 1;
    }

    /// <summary>One player: a head line, then a line per step in the order they were through, with the time since the one before.</summary>
    public static IEnumerable<string> Lines(PlayerState player)
    {
        string mode = player.PathMode.Length > 0 ? player.PathMode : "never chosen";
        yield return string.Empty;
        yield return $"{player.Name} ({player.PlayerId})  path: {mode}  played: {Clock(player.ActivePlaySeconds)}";
        int before = 0;
        foreach (var (step, noted) in player.StepTimes.OrderBy(t => Math.Abs(t.Value)).ThenBy(t => t.Key, StringComparer.Ordinal))
        {
            int at = Math.Abs(noted);
            yield return $"  {Clock(at)}  +{Clock(at - before)}  {step}{(noted < 0 ? "  (skipped)" : string.Empty)}";
            before = at;
        }
    }

    private static string Clock(int seconds)
        => string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", seconds / 3600, seconds / 60 % 60, seconds % 60);
}
