// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>What <see cref="GuidedPathSystem"/> asks of the server beyond <see cref="IServerHost"/> (ADR 0019).</summary>
internal partial interface IGuidedPathHost : IServerHost
{
    /// <summary>The world's metadata (the server's <c>_meta</c>): the world's default for the path.</summary>
    WorldMetadata Metadata { get; }

    bool StoryActive { get; }

    /// <summary>Blueprints cost this player nothing (Sandbox, a world that gives them all, a creative player): then there is
    /// nothing to lead them to.</summary>
    bool BlueprintsAreFree(PlayerSession s);

    void SavePlayer(PlayerState state);

    /// <summary>What the player's running steps ask to be built, the objective line's step first.</summary>
    IReadOnlyList<GuidedTarget> RunningTargetsOf(PlayerSession s);
}

/// <summary>What the rest of the server asks the guided path. Everything except <see cref="SettingGuided"/> is about what
/// counts right now; for a free player the answers are "no" and null, and the caller does what it always did.</summary>
internal interface IGuidedPath
{
    /// <summary>The world and the player's client have the path to offer.</summary>
    bool Available(PlayerSession s);

    /// <summary>The player's setting alone — their own choice, or the world's default — whether or not it is in force now.</summary>
    bool SettingGuided(PlayerSession s);

    /// <summary>The path is on for this player now. The one question nearly everybody asks.</summary>
    bool GuidedFor(PlayerSession s);

    /// <summary>The player's section of <c>data/guided_path.json</c>; empty for a free player.</summary>
    string SectionOf(PlayerSession s);

    /// <summary>What leads to the player's targets; null for a free player.</summary>
    GuidedView? ViewOf(PlayerSession s);

    /// <summary>A once-only hint of VEGA's waits until the player's path has come that far.</summary>
    bool HoldsHint(PlayerSession s, string hintId);

    /// <summary>The offer of a training course waits until the player's path has come that far.</summary>
    bool HoldsCourse(PlayerSession s, string courseId);
}

/// <summary>One player's guided path. RAM only. Each part of the system keeps its own fields in its own file.</summary>
internal sealed partial class GuidedPathMemory
{
    /// <summary>Something the client shows of it may have changed since the last send.</summary>
    public bool Dirty { get; set; }

    public double PushedAt { get; set; } = double.NegativeInfinity;

    /// <summary>The encoded message last sent.</summary>
    public byte[]? Sent { get; set; }

    /// <summary>Who counts <c>PlayerState.ActivePlaySeconds</c>: where the player was at the last look, and when they moved or
    /// looked around last.</summary>
    public ActivePlayClock Clock { get; } = new();
}

/// <summary>
/// The guided path (#4860): one thing to build at a time, along the training and the story, for the players who want it. It
/// sorts, gives and recommends — it never forbids. This class holds the setting (#4868) and what the client is told (#4869);
/// what VEGA holds back and what leads to the targets is in the other parts of the class. The story's side — gifts, orders,
/// projects — lives in <c>GameServerGuidedPath*.cs</c>.
/// </summary>
internal sealed partial class GuidedPathSystem : IGuidedPath
{
    /// <summary>Shortest gap between two pushes to one player (seconds of server uptime).</summary>
    internal const double PushGapSeconds = 1.0;

    private readonly IGuidedPathHost _host;
    private readonly GameContent _content;

    /// <summary>Stores the references only; built once in <c>GameServer.ConstructSystems</c> (ADR 0019).</summary>
    internal GuidedPathSystem(IGuidedPathHost host, GameContent content)
    {
        _host = host;
        _content = content;
    }

    private GuidedPathDefinition Path => _content.GuidedPath;

    // ---------------------------------------------------------------------------------------------
    // The setting (#4868).
    // ---------------------------------------------------------------------------------------------

    public bool Available(PlayerSession s)
        => s.SupportsPath && s.SupportsPacks && _host.StoryActive && !_host.BlueprintsAreFree(s) && Path.Sections.Count > 0;

    public bool SettingGuided(PlayerSession s)
        => s.State.PathMode == PathModes.Guided || (s.State.PathMode.Length == 0 && _host.Metadata.GuidedPathDefault);

    public bool GuidedFor(PlayerSession s) => SettingGuided(s) && Available(s);

    /// <summary>The player chose, at VEGA's question or in the Journal. The same choice twice changes nothing.</summary>
    internal void Choose(PlayerSession s, bool guided)
    {
        string mode = guided ? PathModes.Guided : PathModes.Free;
        if (!Available(s) || s.State.PathMode == mode)
        {
            return;
        }

        s.State.PathMode = mode;
        _host.SavePlayer(s.State);
        if (GuidedFor(s))
        {
            _host.OnPathChosen(s);
        }

        Push(s, force: true);
        JournalSystem.MarkJournalDirty(s);
    }

    /// <summary>"I know the game": whoever says so and never chose is free, also where the world's default is the path. Asked
    /// before the training is skipped, because the skip may start the story at once — with its first gifts.</summary>
    internal void KnowsTheGame(PlayerSession s)
    {
        if (s.State.PathMode.Length == 0)
        {
            s.State.PathMode = PathModes.Free;
            _host.SavePlayer(s.State);
        }
    }

    // ---------------------------------------------------------------------------------------------
    // What the client is told (#4869).
    // ---------------------------------------------------------------------------------------------

    /// <summary>Per server tick, with the Journal's: pushes the path of every dirty session, at most once per
    /// <see cref="PushGapSeconds"/>.</summary>
    internal void Tick()
    {
        foreach (var s in _host.Sessions.Values)
        {
            if (s.Story.Path.Dirty && _host.Uptime - s.Story.Path.PushedAt >= PushGapSeconds)
            {
                Push(s, force: false);
            }
        }
    }

    /// <summary>Sends the path to a <c>path1</c> client where it differs from what it has; <paramref name="force"/> sends it in
    /// any case (the join, a choice). It goes out when nothing is available too: the client then hides the switch.</summary>
    internal void Push(PlayerSession s, bool force)
    {
        var path = s.Story.Path;
        path.Dirty = false;
        if (!s.Joined || s.Spectating || !s.SupportsPath)
        {
            return;
        }

        path.PushedAt = _host.Uptime;
        var state = StateOf(s);
        byte[] bytes = NetCodec.Encode(state);
        if (force || path.Sent is null || !bytes.AsSpan().SequenceEqual(path.Sent))
        {
            path.Sent = bytes;
            _host.Send(s, state);
        }
    }

    /// <summary>The path as the client shows it now.</summary>
    internal GuidedPathState StateOf(PlayerSession s)
    {
        var state = new GuidedPathState
        {
            Available = Available(s),
            Guided = GuidedFor(s),
            Chosen = s.State.PathMode.Length > 0,
        };
        if (!state.Guided)
        {
            return state;
        }

        int section = _host.PathSectionOf(s);
        state.Section = Path.Sections[section].Id;
        state.Helpful = Path.Sections[section].Gear.Select(PathTargets.Research).ToArray();
        state.Earlier = Path.Sections.Take(section).SelectMany(x => x.Gear).Select(PathTargets.Research).ToArray();
        _host.FillPath(s, state);
        return state;
    }

    public string SectionOf(PlayerSession s) => GuidedFor(s) ? Path.Sections[_host.PathSectionOf(s)].Id : string.Empty;
}
