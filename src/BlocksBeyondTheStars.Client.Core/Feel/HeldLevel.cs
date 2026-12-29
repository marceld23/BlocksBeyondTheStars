// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Feel;

/// <summary>
/// A level that somebody holds frame by frame (#4804). An effect that lasts says every frame how strong it is; whoever reads it
/// gets the strongest word of this frame or the last one, so the order of the two within a frame does not matter. Nobody has to
/// end it: a holder that stops asking is forgotten after one frame.
/// </summary>
public sealed class HeldLevel
{
    private int _frame = int.MinValue;
    private float _now;
    private float _before;

    /// <summary>Holds <paramref name="level"/> (0..1) in frame <paramref name="frame"/>. A number that is none is ignored.</summary>
    public void Hold(float level, int frame)
    {
        if (float.IsNaN(level) || float.IsInfinity(level))
        {
            return;
        }

        Turn(frame);
        _now = System.Math.Max(_now, System.Math.Min(1f, level));
    }

    /// <summary>The level held in this frame, or in the last one while nobody has spoken yet.</summary>
    public float At(int frame)
    {
        Turn(frame);
        return System.Math.Max(_now, _before);
    }

    /// <summary>Lets go at once.</summary>
    public void Clear() => _now = _before = 0f;

    private void Turn(int frame)
    {
        if (frame == _frame)
        {
            return;
        }

        _before = _frame != int.MinValue && frame == _frame + 1 ? _now : 0f;
        _now = 0f;
        _frame = frame;
    }
}
