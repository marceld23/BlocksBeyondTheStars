// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>The film's second half: the way down and the ground, and the cloud that lies between the two scenes.</summary>
public static partial class IntroFilm
{
    /// <summary>The cloud over the change of the scene: how long it takes to close, how long it stays shut after the cut (the landscape
    /// needs a few frames to open), and how long it takes to clear.</summary>
    public const float CloudIn = 0.8f, CloudShut = 0.2f, CloudOut = 1.1f;

    /// <summary>Shots 5 to 9 (<see cref="GroundShots"/>), each with <see cref="FilmPlace.Surface"/>. The list is kept in a class of its
    /// own: the order in which the static fields of two files of one class are set is not defined.</summary>
    public static IReadOnlyList<FilmShot> Surface => GroundShots.All;

    /// <summary>When the film chooses its ending: before the first trace of the cloud, because the short film has none.</summary>
    public static float Decision => Fork - CloudIn;

    /// <summary>How thick the cloud before the camera is at a moment of the whole film, 0 to 1. It closes and clears once and softly: a
    /// quick white would be a flash.</summary>
    public static float Cloud(float time)
    {
        float since = time - Fork;
        return since < 0f ? Soft(1f + (since / CloudIn)) : 1f - Soft((since - CloudShut) / CloudOut);
    }

    /// <summary>How far the camera is through the cloud, 0 to 1: it moves on while the white is shut.</summary>
    public static float CloudShare(float time) => Math.Clamp((time - Decision) / (CloudIn + CloudShut + CloudOut), 0f, 1f);

    private static float Soft(float x)
    {
        float t = Math.Clamp(x, 0f, 1f);
        return t * t * (3f - (2f * t));
    }
}
