// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>GameBootstrap's part of the giant trees: the distance and the renderer of one chunk for <see cref="GiantTreeEdgeView"/>,
    /// and which chunks of a crown are meshed again when the tree changes.</summary>
    public sealed partial class GameBootstrap
    {
        /// <summary>The rule for the crowns that span several chunks, null where no preset draws them (<see cref="GiantCrownEdits"/>).</summary>
        private GiantCrownEdits GiantCrowns(out ushort leaves)
        {
            leaves = 0;
            if (!GameLook.RecordCrownCells || LookProbe.GiantBoughsOff
                || Content?.GetBlock(TreeWood.GiantLogKey) is not { } log || Content.GetBlock(TreeFoliage.GiantLeavesKey) is not { } leaf)
            {
                return null;
            }

            leaves = leaf.NumericId.Value;
            var cells = new ChunkCellReader(World);
            return new GiantCrownEdits(cells.Get, cells.Edited, log.NumericId.Value, leaves, Circumference);
        }

        /// <summary>A chunk with a part of a giant tree has arrived: the meshed chunks of a conifer that reads differently with it are meshed
        /// again. The six face neighbours are asked anyway (<see cref="MarkChunkAndNeighborsDirty"/>).</summary>
        private void DeferGiantNeighbours(ChunkCoord coord, ushort[] blocks)
        {
            if (GiantCrowns(out ushort leaves) is { } crowns
                && (System.Array.IndexOf(blocks, leaves) >= 0 || System.Array.IndexOf(blocks, Content.GetBlock(TreeWood.GiantLogKey).NumericId.Value) >= 0))
            {
                var touched = new HashSet<ChunkCoord>();
                crowns.Arrived(WorldConstants.ChunkOrigin(coord), touched);
                MarkGiantChunks(touched, leaves, atOnce: false);
            }
        }

        /// <summary>The conifers around a cell that is about to change, null where there is no giant tree.</summary>
        private GiantTrunk[] GiantsBeforeEdit(int x, int y, int z) => GiantCrowns(out _)?.Before(x, y, z);

        /// <summary>The cell has changed: every chunk whose picture of the crown that turns is meshed again together with the edited one, so
        /// that no gap stands open between two of them.</summary>
        private void MarkGiantCrownsDirty(GiantTrunk[] before, int x, int y, int z)
        {
            if (before != null && GiantCrowns(out ushort leaves) is { } crowns)
            {
                var touched = new HashSet<ChunkCoord>();
                crowns.After(before, x, y, z, touched);
                MarkGiantChunks(touched, leaves, atOnce: true);
            }
        }

        private void MarkGiantChunks(HashSet<ChunkCoord> touched, ushort leaves, bool atOnce)
        {
            foreach (var c in touched)
            {
                if (_dirty.Contains(c) || !_meshGen.ContainsKey(c) || !_chunkArrays.TryGetValue(c, out var cells) || System.Array.IndexOf(cells, leaves) < 0)
                {
                    continue;
                }

                if (atOnce)
                {
                    _dirty.Add(c);
                    _deferredDirty.Remove(c);
                }
                else if (!_deferredDirty.ContainsKey(c))
                {
                    _deferredDirty[c] = Time.time;
                }
            }
        }

        /// <summary>The distance that decides whether a chunk is drawn (<see cref="ChunkKeepDistSq"/>): in the air a crown far below is
        /// as near as its column.</summary>
        internal float ChunkDistSqToPlayer(ChunkCoord coord) => ChunkKeepDistSq(coord, PlayerPosition);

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
