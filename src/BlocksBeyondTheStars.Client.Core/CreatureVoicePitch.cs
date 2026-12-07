// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client;

/// <summary>
/// The playback pitch of a creature's voice, one rule for a newly drawn creature and for a shapeshifter that took another
/// shape (#4303 — the shape change computed its own pitch and pitched recorded voices like generated ones). A generated
/// voice follows the body (small high, big low) times a per-species offset; a recorded voice (#3359/#3973 — a species' own
/// calls or a Soaniri body voice) keeps its own pitch and only varies ±4 % per species.
/// </summary>
public static class CreatureVoicePitch
{
    /// <summary>The pitch for a body of <paramref name="size"/>, the species' <paramref name="pitchStep"/> (0..36) and
    /// whether the voice keeps its natural pitch.</summary>
    public static float For(float size, int pitchStep, bool keepsNaturalPitch)
    {
        float sizePitch = Clamp(1.5f - 0.35f * size, 0.7f, 1.6f);
        float speciesOffset = 0.82f + pitchStep / 37f * 0.45f; // 0.82..1.27 per species
        if (keepsNaturalPitch)
        {
            sizePitch = 1f;
            speciesOffset = 0.96f + pitchStep / 37f * 0.08f;
        }

        return Clamp(sizePitch * speciesOffset, 0.6f, 1.85f);
    }

    /// <summary>The pitch of <paramref name="voice"/> for a body of the given plan and size.</summary>
    public static float For(CreatureVoice voice, string bodyPlan, float size)
    {
        return For(size, voice.PitchStep, CreatureVoices.KeepsNaturalPitch(voice, bodyPlan));
    }

    /// <summary>The same clamp as Unity's <c>Mathf.Clamp</c>, so the pitch stays the one the view computed before.</summary>
    private static float Clamp(float value, float min, float max)
    {
        if (value < min)
        {
            return min;
        }

        return value > max ? max : value;
    }
}
