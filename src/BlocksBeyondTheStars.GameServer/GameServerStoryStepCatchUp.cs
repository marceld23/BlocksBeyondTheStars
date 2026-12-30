// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// A step that an update made shorter (#4827: "craft 2 iron ingots" is one craft since the workshop makes two at once).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>At the join: an open pack step whose saved count already reaches what the step asks for today is done, without
    /// a word. It would otherwise wait for one more of what the player did before the update.</summary>
    private void CompleteStepsAlreadyCounted(PlayerSession s)
    {
        foreach (var (key, count) in s.State.StepProgress.ToList())
        {
            if (count > 0 && _stepByProgressKey.TryGetValue(key, out var step) && step.Event.Length > 0 && count >= step.Required
                && TryGetPlayerPack(step.Pack.Id, out _) && PackRunsFor(s, step.Pack))
            {
                CompleteStep(s, step, silent: true);
            }
        }
    }
}
