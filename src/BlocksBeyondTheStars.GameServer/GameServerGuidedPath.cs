// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Whether a player is really playing (#4866): where they were at the last look, and when they moved or looked around
/// last. RAM only.</summary>
internal sealed class ActivePlayClock
{
    public Vector3f Position { get; set; }

    public float Yaw { get; set; }

    public float Pitch { get; set; }

    public double MovedAt { get; set; } = double.NegativeInfinity;
}

/// <summary>
/// The guided path on the server (#4860): the facade of <see cref="GuidedPathSystem"/> (ADR 0019) and the clock behind it —
/// how long a player really played and when each story step was through (#4866).
/// </summary>
public sealed partial class GameServer : IGuidedPathHost
{
    /// <summary>1 Hz per player: one more second of play, unless they have neither moved nor looked around for
    /// <see cref="StoryHelpAwaySeconds"/>. The only place that counts it.</summary>
    private void CountActivePlay(PlayerSession s)
    {
        var clock = s.Story.Path.Clock;
        var (at, yaw, _) = PoseForHelp(s);
        if (!at.Equals(clock.Position) || yaw != clock.Yaw || s.State.Pitch != clock.Pitch)
        {
            clock.Position = at;
            clock.Yaw = yaw;
            clock.Pitch = s.State.Pitch;
            clock.MovedAt = _uptime;
        }

        if (_uptime - clock.MovedAt < StoryHelpAwaySeconds)
        {
            s.State.ActivePlaySeconds++;
        }
    }

    /// <summary>Notes when the player was through with a step for the first time — also one that closed silently: a gift closes
    /// a research step, and that moment counts.</summary>
    private static void NoteStepTime(PlayerSession s, CompiledStep step, bool skipped)
    {
        int at = Math.Max(1, s.State.ActivePlaySeconds);
        s.State.StepTimes.TryAdd(step.ProgressKey, skipped ? -at : at);
    }

    // IGuidedPathHost: each member delegates to the server's own member.
    WorldMetadata IGuidedPathHost.Metadata => _meta;

    bool IGuidedPathHost.StoryActive => StoryActive;

    bool IGuidedPathHost.BlueprintsAreFree(PlayerSession s) => CreativeGrantsActive || Rules.ModeFor(s.State.ModeOverride) == GameMode.Creative;

    void IGuidedPathHost.SavePlayer(PlayerState state) => _repo.SavePlayer(state);

    IReadOnlyList<GuidedTarget> IGuidedPathHost.RunningTargetsOf(PlayerSession s) => RunningTargetsOf(s);

    /// <summary>Test seam: the guided path itself.</summary>
    internal GuidedPathSystem GuidedPathForTest => _guidedPathSystem;
}
