// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>GameBootstrap's part of <see cref="GiantTreeEdgeView"/>: the distance and the renderer of one chunk.</summary>
    public sealed partial class GameBootstrap
    {
        internal float ChunkDistSqToPlayer(ChunkCoord coord) => ChunkDistSqToPlayer(coord, PlayerPosition);

        /// <summary>Draws or leaves out one chunk against the plain distance rule; null gives it back to that rule. The chunk keeps the
        /// answer, so the chunk pass and the far terrain's mask never see it undone in between.</summary>
        internal void ShowChunkAtEdge(ChunkCoord coord, bool? shown)
        {
            if (!_chunkObjects.TryGetValue(coord, out var view) || view == null)
            {
                return;
            }

            view.AtEdge = shown;
            float distSq = ChunkDistSqToPlayer(coord);
            bool visible = shown ?? distSq <= ChunkDrawDistanceNow * ChunkDrawDistanceNow;
            if (view.Renderer == null || view.DistanceVisible == visible)
            {
                return;
            }

            view.DistanceVisible = visible;
            float shadow = CurrentShadowDistance();
            ApplyRendererState(coord, view, distSq, shadow * shadow);
        }
    }
}
