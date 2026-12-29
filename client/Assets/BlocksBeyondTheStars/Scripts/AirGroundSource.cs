// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.WorldGeneration;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The ground under a ship that flies over a planet (#4794), for <see cref="FlightHeights"/>: the natural land from the seed,
    /// what is built from the loaded chunks and the far tiles, great trees and parked ships. Main thread only. One of these
    /// serves one world; the flight makes a new one, with new heights, for every world.
    /// </summary>
    public sealed class AirGroundSource : IAirGround
    {
        private const int TreeSquare = 64;
        private const int TreeReach = 48; // a crown and half a square of ground

        private readonly GameBootstrap _game;
        private readonly FarFloat[] _floats = new FarFloat[FarTerrainSource.MaxFloats];
        private readonly Dictionary<(int, int), List<LoneGreatTree>> _trees = new Dictionary<(int, int), List<LoneGreatTree>>();

        // The three questions come one after the other for the same square.
        private (int X, int Z) _at = (int.MinValue, int.MinValue);
        private float _seedTop;
        private bool _loaded;
        private float _loadedTop;
        private int _frame = -1;

        public AirGroundSource(GameBootstrap game) => _game = game;

        public float SeedTop(int x, int z)
        {
            Read(x, z);
            return _seedTop;
        }

        public bool TryBuiltTop(int x, int z, out float top)
        {
            Read(x, z);
            top = _loaded ? _loadedTop : float.NegativeInfinity;
            const int half = FlightHeights.CellSize / 2;
            if (_game.FarView != null && _game.FarView.TryBuiltTop(x - half, z - half, FlightHeights.CellSize, out float built))
            {
                top = Mathf.Max(top, built);
            }

            foreach (var ship in _game.LandedShips.Values)
            {
                // The own ship is the one that flies: for a moment after the lift-off its parked hull may still be listed.
                if (ship.OwnerId != _game.LocalPlayerId
                    && GroundTops.Covers(ship.Origin.X, ship.Origin.Z, ship.Width, ship.Length, x, z, _game.Circumference))
                {
                    top = Mathf.Max(top, ship.Origin.Y + ship.Height);
                }
            }

            return !float.IsNegativeInfinity(top);
        }

        public bool Finished(int x, int z)
        {
            Read(x, z);
            return _loaded || (_game.FarView != null && _game.FarView.KnowsBuilds(x, z));
        }

        private void Read(int x, int z)
        {
            if (_at == (x, z) && Time.frameCount == _frame)
            {
                return;
            }

            _at = (x, z);
            _frame = Time.frameCount;
            float ceiling = _game.Air.Ceiling;
            var source = _game.FarView != null ? _game.FarView.MainThreadSource : null;
            bool known = source != null;

            // Without a map of the land nothing in this world is higher than this.
            _seedTop = known ? Natural(source, x, z) : ceiling - AtmosphereFlightRules.CeilingMargin;
            int from = Mathf.CeilToInt(Mathf.Max(ceiling, _seedTop + 64f));
            int down = Mathf.FloorToInt(known ? _seedTop - 48f : 0f);
            _loaded = _game.World != null && GroundTops.TryLoaded(_game.World, x, z, from, down, out _loadedTop);
            if (_loaded && !known)
            {
                _seedTop = _loadedTop;
            }
            else if (!_loaded && known)
            {
                _seedTop = Mathf.Max(_seedTop, GroundTops.Trees(TreesAround(source, x, z), x, z));
            }
        }

        private float Natural(FarTerrainSource source, int x, int z)
        {
            float top = source.Sample(x, z, detail: false, _floats, out int count).Top;
            for (int i = 0; i < count; i++)
            {
                if (_floats[i].Kind != FarFloatKind.Waterfall)
                {
                    top = Mathf.Max(top, _floats[i].Top);
                }
            }

            return top;
        }

        private List<LoneGreatTree> TreesAround(FarTerrainSource source, int x, int z)
        {
            var key = (x >> 6, z >> 6);
            if (!_trees.TryGetValue(key, out var trees))
            {
                if (_trees.Count >= 32)
                {
                    _trees.Clear();
                }

                trees = new List<LoneGreatTree>();
                source.LoneGreatTreesIn(key.Item1 * TreeSquare - TreeReach, key.Item2 * TreeSquare - TreeReach, TreeSquare + 2 * TreeReach, trees);
                _trees[key] = trees;
            }

            return trees;
        }
    }
}
