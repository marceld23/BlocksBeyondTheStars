// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client;

/// <summary>What the shell does with a finished local-server launch (<see cref="LocalServerLaunchWatch.Decide"/>).</summary>
public enum LocalServerWatchStep
{
    /// <summary>Nothing connected yet and the server still runs: keep watching.</summary>
    Keep,

    /// <summary>The client is connected: a dying server is now the normal disconnect handling's business.</summary>
    StopWatching,

    /// <summary>The launch failed or the server exited before the first connect: back to the menu with a notice.</summary>
    Bail,
}

/// <summary>
/// The never-connected window of a local server (#409): a failed launch (Process.Start refused — AV/SmartScreen block,
/// broken bundle) or an early exit (port already bound, instant crash) must never strand the player in an empty void.
/// Once connected, a dying server fires Disconnected → DisconnectScreen instead. The caller asks the process whether it
/// still runs only when nothing is connected and the launch succeeded — the old check never asked otherwise.
/// </summary>
public static class LocalServerLaunchWatch
{
    /// <summary>The step for a finished launch task.</summary>
    public static LocalServerWatchStep Decide(bool connected, bool launched, bool running)
    {
        if (connected)
        {
            return LocalServerWatchStep.StopWatching;
        }

        return !launched || !running ? LocalServerWatchStep.Bail : LocalServerWatchStep.Keep;
    }
}
