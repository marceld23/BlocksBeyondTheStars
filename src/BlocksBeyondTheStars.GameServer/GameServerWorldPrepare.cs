// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>Loading a world in steps (#4789): the facade of <see cref="WorldLoadSystem"/> (ADR 0019).</summary>
public sealed partial class GameServer : IWorldLoadHost
{
    private void HandleAtmosphereApproach(PlayerSession session, AtmosphereApproachIntent intent) => _worldLoadSystem.Approach(session, intent.BodyId);

    private void TickWorldLoad(double dt) => _worldLoadSystem.Tick(dt);

    private bool BeginWorldLoad(string bodyId) => _worldLoadSystem.Begin(bodyId);

    private WorldLoadRun? FindWorldLoad(string bodyId) => _worldLoadSystem.Find(bodyId);

    private void CancelWorldLoad(string bodyId) => _worldLoadSystem.Cancel(bodyId);

    /// <summary>The uptime of the last progress of any open load: a pilot who waits behind another body's load is not stuck.</summary>
    private double LastWorldLoadProgressAt() => _worldLoadSystem.LastProgressAt;

    private void SendWorldLoadProgress(PlayerSession session, string bodyId) => _worldLoadSystem.SendProgress(session, bodyId);

    BodyPreparation? IWorldLoadHost.PrepareForLoad(string bodyId) => _bodyPrewarmSystem.Ensure(bodyId, waiting: true);

    bool IWorldLoadHost.CanLoadInSteps(string bodyId) => false;

    void IWorldLoadHost.OpenWorldLoad(WorldLoadRun run)
    {
    }

    void IWorldLoadHost.AdoptWorld(WorldLoadRun run)
    {
    }

    void IWorldLoadHost.FailWorldLoad(WorldLoadRun run, Exception error)
    {
    }

    bool IWorldLoadHost.MayDropWorld(string locationId) => false;

    void IWorldLoadHost.SaveBeforeUnload()
    {
    }

    void IWorldLoadHost.SendLandInfo(PlayerSession session, string bodyId)
    {
    }
}
