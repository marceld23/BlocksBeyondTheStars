// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.AirFlight;

/// <summary>What the ship does with the player's frame after the server ended the flight.</summary>
public enum FlightRelease : byte
{
    /// <summary>The follow-up is not there yet: ship and camera stand as they are.</summary>
    Keep,

    /// <summary>The space view has taken over the picture.</summary>
    ToSpace,

    /// <summary>The player is back on his feet.</summary>
    ToGround,
}

/// <summary>
/// When a flight over a planet lets go (#4794). The word that it is over and what comes next arrive one after the other, and a
/// frame can fall between them: a player let go at once would drop out of the sky for that frame.
/// </summary>
public static class FlightReleaseRule
{
    /// <summary>The longest wait for a place on the ground.</summary>
    public const float LongestHold = 3f;

    /// <param name="spaceViewOpen">The space view draws.</param>
    /// <param name="awaitsGround">The body was put somewhere and waits for the ground there.</param>
    /// <param name="inSpace">The server says the player is in space: the view opens as soon as the clouds let it.</param>
    /// <param name="heldSeconds">How long the frame is held already.</param>
    public static FlightRelease Decide(bool spaceViewOpen, bool awaitsGround, bool inSpace, float heldSeconds)
        => spaceViewOpen ? FlightRelease.ToSpace
            : inSpace ? FlightRelease.Keep
            : awaitsGround || heldSeconds >= LongestHold ? FlightRelease.ToGround
            : FlightRelease.Keep;
}
