// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the ships over this planet look like (#4794). A design comes with a flight in space or with an arrival in a world where
    /// somebody flies already; a ship that lifts off from this ground brings none. So the last parked hull of every owner is
    /// remembered, and whichever word came last counts.
    /// </summary>
    internal sealed class FlyingShipDesigns
    {
        /// <summary>The hull colour of somebody who never chose one.</summary>
        internal const int PlainHull = 0xD1D6E0;

        private readonly GameBootstrap _game;
        private readonly Dictionary<string, Parked> _parked = new Dictionary<string, Parked>(StringComparer.Ordinal);
        private int _epoch;

        internal FlyingShipDesigns(GameBootstrap game)
        {
            _game = game;
            game.LandedShipsChanged += Note;
            Note();
        }

        private sealed class Parked
        {
            public LandedShipModel Ship;
            public SpaceShipDesign Sent; // what was known from space when this hull was noted
            public SpaceShipDesign Made;
        }

        internal void Release() => _game.LandedShipsChanged -= Note;

        /// <summary>The blocks of a player's ship, or null while nobody told us.</summary>
        internal SpaceShipDesign Of(string playerId, out int hullRgb)
        {
            bool own = playerId == _game.LocalPlayerId;
            var sent = Sent(playerId);
            _parked.TryGetValue(playerId ?? string.Empty, out var parked);
            hullRgb = own ? _game.HullRgb : parked != null && parked.Ship.Hull != 0 ? parked.Ship.Hull : PlainHull;
            if (parked == null || (ShipMeshBuilder.HasDesign(sent) && !ReferenceEquals(sent, parked.Sent)))
            {
                return sent;
            }

            return parked.Made ??= Made(parked.Ship);
        }

        private SpaceShipDesign Sent(string playerId)
            => (playerId == _game.LocalPlayerId ? _game.ShipDesign : null) ?? _game.RemoteShipDesignFor(playerId);

        private void Note()
        {
            if (_epoch != _game.WorldEpoch)
            {
                // Another world: who flies there is sent with it. The own ship is the one that brought us.
                _epoch = _game.WorldEpoch;
                _parked.TryGetValue(_game.LocalPlayerId ?? string.Empty, out var own);
                _parked.Clear();
                if (own != null)
                {
                    _parked[_game.LocalPlayerId] = own;
                }
            }

            foreach (var ship in _game.LandedShips.Values)
            {
                if (string.IsNullOrEmpty(ship.OwnerId) || ship.Cells.Count == 0)
                {
                    continue;
                }

                // A hull that stands here is newer than anything heard from space.
                bool same = _parked.TryGetValue(ship.OwnerId, out var known) && ReferenceEquals(known.Ship, ship) && ship.DirtyCells.Count == 0;
                _parked[ship.OwnerId] = new Parked { Ship = ship, Sent = Sent(ship.OwnerId), Made = same ? known.Made : null };
            }
        }

        private static SpaceShipDesign Made(LandedShipModel ship)
        {
            int count = ship.Cells.Count;
            var design = new SpaceShipDesign
            {
                Id = "ship:" + ship.OwnerId, Width = ship.Width, Height = ship.Height, Length = ship.Length, OwnerId = ship.OwnerId,
                X = new int[count], Y = new int[count], Z = new int[count], Block = new ushort[count],
                Tint = new int[count], Glow = new int[count], Shape = new int[count],
            };

            int i = 0;
            foreach (var cell in ship.Cells)
            {
                (design.X[i], design.Y[i], design.Z[i]) = (cell.Key.X, cell.Key.Y, cell.Key.Z);
                design.Block[i] = cell.Value.Value;
                (design.Tint[i], design.Glow[i]) = ship.Mods.TryGetValue(cell.Key, out var mod) ? mod : (0, 0);
                design.Shape[i] = ship.Shapes.TryGetValue(cell.Key, out int shape) ? shape : 0;
                i++;
            }

            return design;
        }
    }
}
