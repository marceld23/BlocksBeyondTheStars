// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client;

/// <summary>What the pad chooser does while a body's landing-pad list has not arrived (<see cref="PadListWait.Next"/>).</summary>
public enum PadListWaitStep
{
    /// <summary>Keep waiting, with the spinner up.</summary>
    Wait,

    /// <summary>No reply yet: ask the server once more, silently, and start the second wait.</summary>
    Retry,

    /// <summary>No reply after the re-request either: say so and give control back.</summary>
    GiveUp,
}

/// <summary>
/// The pad chooser's patience with the server's landing-pad list (#956, #3151). A first approach makes the server search
/// the body's pads first — about 10 s on a slow laptop (#3068), which the old 5 s + 5 s gave up on. So the chooser waits
/// <see cref="FirstWaitSeconds"/>, asks once more silently, waits <see cref="RetryWaitSeconds"/> after that, and only then
/// gives up instead of freezing the flight on "Reading landing pads…" forever — about 30 s in all, with the panel saying
/// what happens.
/// </summary>
public static class PadListWait
{
    /// <summary>The wait after the first request.</summary>
    public const float FirstWaitSeconds = 8f;

    /// <summary>The wait after the silent re-request.</summary>
    public const float RetryWaitSeconds = 22f;

    /// <summary>The step for a list that has not arrived <paramref name="elapsed"/> seconds after the last request, with
    /// or without the re-request already sent (<paramref name="retried"/>).</summary>
    public static PadListWaitStep Next(float elapsed, bool retried)
    {
        if (!(elapsed > (retried ? RetryWaitSeconds : FirstWaitSeconds)))
        {
            return PadListWaitStep.Wait;
        }

        return retried ? PadListWaitStep.GiveUp : PadListWaitStep.Retry;
    }

    /// <summary>#4797: a word about the loading of a world. While the server works on the world of the body the list was asked for,
    /// every word starts the wait anew; a load that failed, or one of another body, does not.</summary>
    public static bool StartsAnew(string? loadingBody, bool failed, string? askedBody)
        => !failed && !string.IsNullOrEmpty(loadingBody) && loadingBody == askedBody;
}
