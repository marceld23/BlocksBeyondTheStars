// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client;

/// <summary>
/// #4302: F is both "leave the vehicle/train" and the fire key. A player standing in a wagon walks on with the on-foot
/// code, so the press that asked to leave the train (or jumped off a moving one) also swung or fired the held item. The
/// latch takes that press away from the fire key: set when the exit and the fire key go down in the same frame, held while
/// the fire key stays down — the bow shoots on the release and the beam fires while held, so freeing it a frame later would
/// still fire on the same press. Released keys clear it; a fresh press fires as always.
/// </summary>
public static class TrainExitFireLatch
{
    /// <summary>The latch after this frame.</summary>
    /// <param name="latched">The latch from the previous on-foot frame.</param>
    /// <param name="exitThisFrame">The train exit (or the jump off a moving train) was asked for this frame.</param>
    /// <param name="fireDown">The fire key went down this frame.</param>
    /// <param name="fireHeld">The fire key is down.</param>
    public static bool Hold(bool latched, bool exitThisFrame, bool fireDown, bool fireHeld)
    {
        return (exitThisFrame && fireDown) || (latched && fireHeld);
    }
}
