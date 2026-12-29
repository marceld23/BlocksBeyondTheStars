// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.GameServer;

/// <summary>Calculating a body ahead of time (#4789): the facade of <see cref="BodyPrewarmSystem"/> (ADR 0019).</summary>
public sealed partial class GameServer : IBodyPrewarmHost
{
    /// <summary>The highest terrain assumed for a world as long as its own is not known.</summary>
    private const int UnknownHighestTerrain = 96;

    private void TickBodyPrewarm(double dt) => _bodyPrewarmSystem.Tick(dt);

    /// <summary>The highest generated ground of a world; the sky's height follows from it.</summary>
    private int HighestTerrainOf(LoadedWorld world) => UnknownHighestTerrain;

    BodyPreparation? IBodyPrewarmHost.CreatePreparation(string bodyId) => null;

    void IBodyPrewarmHost.KeepSearchedPads(BodyPreparation job)
    {
    }

    void IBodyPrewarmHost.AnswerLandingPads(PlayerSession session, string requestedId, string bodyId)
    {
    }
}
