// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Feel
{
    /// <summary>What a figure's face shows (#4778). Only the blocky stock face can show one; a drawn face stays as it was drawn.</summary>
    public enum FaceMood : byte
    {
        /// <summary>The face at rest.</summary>
        Neutral,
        Smile,
        Joy,
        Surprised,
        Curious,
        Thinking,
        Worried,
        Sad,
        Annoyed,
        Tired,
        Focused,

        /// <summary>The eyes shut.</summary>
        Asleep,
    }
}
