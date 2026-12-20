// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>
/// #4507 (server → client): the Guardian train's phase changed, or it turns at a stop or its line's end while chased. A
/// <see cref="BlackoutSeconds"/> above 0 darkens the screen of everyone who gets it for that long — the moment the train
/// turns round, so the jump of the wagons (the head leads again) is never seen.
/// </summary>
public sealed class GuardianTrainStatus
{
    /// <summary>The train (<c>NetTrain.Id</c>).</summary>
    public string TrainId { get; set; } = string.Empty;

    /// <summary>0 waiting at its station, 1 running, 2 chased, 3 broken (<c>GuardianTrainRules.Phase*</c>).</summary>
    public byte Phase { get; set; }

    /// <summary>How long the screen goes dark (0: no blackout).</summary>
    public float BlackoutSeconds { get; set; }

    /// <summary>The roof cannons still standing.</summary>
    public int CannonsLeft { get; set; }
}
