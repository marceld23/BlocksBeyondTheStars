// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>A step's hint a second time (#4839): on the Journal's button, and by itself when the step still makes no progress.</summary>
public sealed partial class GameServer
{
    /// <summary>Play seconds without progress after which a hint is said again; every further time waits twice as long.</summary>
    internal const double HintRepeatSeconds = 600.0;

    private void SayStepHint(PlayerSession s, CompiledStep step, StepEscalationState esc)
    {
        esc.HintAgainAt = s.Story.StoryPackPlaySeconds + esc.HintGap;
        SendPackLine(s, step.Pack, StepHintKey(s, step));
    }

    /// <summary>"Show hint again": only for a step that runs now. Every other word is none of a story's.</summary>
    private void ShowStepHintOnRequest(PlayerSession s, CompiledPack pack, StoryPackIntent intent, string action)
    {
        if (action != StoryPackActions.ShowHint || !pack.StepsById.TryGetValue(intent.StepId ?? string.Empty, out var step)
            || !PackRunsFor(s, pack) || !StepActive(s, step) || StepComplete(s, step))
        {
            return;
        }

        if (s.Story.StepEscalation.TryGetValue(step.ProgressKey, out var esc))
        {
            SayStepHint(s, step, esc);
        }
        else
        {
            SendPackLine(s, pack, StepHintKey(s, step));
        }
    }
}
