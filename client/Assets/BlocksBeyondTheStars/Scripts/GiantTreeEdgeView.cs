// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Keeps the giant trees whole at the edge of the drawn chunks (<see cref="GiantTreeEdge"/>): no ball of leaves hangs in
    /// the air without its trunk. On a desktop from Medium up; the low tiers, phones, tablets and the browser keep the plain
    /// distance rule, because following the trees is work they are spared.
    /// </summary>
    public sealed class GiantTreeEdgeView : MonoBehaviour
    {
        // A tree at the edge is over 100 blocks away: a few blocks of walking change nothing one could see.
        private const float MoveBlocks = 6f, SecondsBetween = 0.4f, StreamingSeconds = 1f;
        private const int ReadsPerFrame = 160;

        public GameBootstrap Game;

        private readonly List<ChunkCoord> _before = new List<ChunkCoord>();
        private System.Func<ChunkCoord, float> _distance;
        private GiantTreeEdge _edge;
        private int _epoch = -1;
        private Vector3 _from;
        private float _since;
        private bool _due;

        private static bool On => HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium && !LookProbe.TreeEdgeOff;

        /// <summary>Every frame: a chunk that streams in again starts without its answer.</summary>
        private void LateUpdate()
        {
            if (Game == null || Game.World == null || Game.SpaceViewActive || !Ready())
            {
                return;
            }

            if (_epoch != Game.WorldEpoch || !On)
            {
                Release();
                _epoch = Game.WorldEpoch;
                _due = true;
            }

            if (!On)
            {
                return;
            }

            _since += Time.deltaTime;
            _due |= Game.TimeSinceLastChunk < StreamingSeconds || (Game.PlayerPosition - _from).sqrMagnitude > MoveBlocks * MoveBlocks;
            if (_due && _since >= SecondsBetween)
            {
                Look();
            }

            foreach (var coord in _edge.Kept)
            {
                Game.ShowChunkAtEdge(coord, true);
            }

            foreach (var coord in _edge.Loose)
            {
                Game.ShowChunkAtEdge(coord, false);
            }
        }

        private bool Ready()
        {
            if (_edge == null && Game.Content != null)
            {
                ushort log = Game.Content.GetBlock(TreeWood.GiantLogKey)?.NumericId.Value ?? 0;
                ushort leaves = Game.Content.GetBlock(TreeFoliage.GiantLeavesKey)?.NumericId.Value ?? 0;
                _edge = new GiantTreeEdge(log, leaves);
                _distance = Game.ChunkDistSqToPlayer;
                enabled = log != 0 && leaves != 0; // content without giant trees has nothing to keep whole
            }

            return _edge != null && enabled;
        }

        private void Look()
        {
            _before.Clear();
            _before.AddRange(_edge.Loose);
            _before.AddRange(_edge.Kept);
            if (!_edge.Evaluate(Game.World.Chunks, _distance, Game.ChunkDrawDistanceNow, Game.Circumference, ReadsPerFrame))
            {
                return; // chunks are still to be read: go on in the next frame
            }

            _since = 0f;
            _due = false;
            _from = Game.PlayerPosition;
            foreach (var coord in _before)
            {
                if (!_edge.Kept.Contains(coord) && !_edge.Loose.Contains(coord))
                {
                    Game.ShowChunkAtEdge(coord, null); // its trunk has come in, or the tree has left the edge
                }
            }
        }

        private void Release()
        {
            foreach (var coord in _edge.Loose)
            {
                Game.ShowChunkAtEdge(coord, null);
            }

            foreach (var coord in _edge.Kept)
            {
                Game.ShowChunkAtEdge(coord, null);
            }

            _edge.Clear();
        }
    }
}
