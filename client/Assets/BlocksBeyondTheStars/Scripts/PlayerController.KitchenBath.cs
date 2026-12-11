// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The kitchen, bath and wardrobe blocks on foot (#4340), and furniture built into a ship's hull (#4343).
    /// <list type="bullet">
    /// <item><b>The wardrobe</b> under the crosshair: E opens the outfit screen (the appearance editor with its saved
    /// outfits) — the same screen as the Character tab's, nothing on the server.</item>
    /// <item><b>The toilet</b>: E flushes it — a sound on this client, nothing more.</item>
    /// <item><b>A seat in a hull.</b> A parked ship's hull is no part of the world grid, so a chair or a bench built into the
    /// own cabin was no seat: the aim fact, the seat's "still there" check and the turn away from the backrest read the world
    /// cell only. They read the hull's cell too now (<see cref="SeatDescriptorAt"/>), and the server accepts the hull's seat.</item>
    /// </list>
    /// Both blocks are found by the aim march that tests the world and the parked ships alike (<c>AimTarget</c>), so a
    /// wardrobe in the own cabin answers like one in a house.
    /// </summary>
    public sealed partial class PlayerController
    {
        /// <summary>#4340/#4343: the wardrobe, the toilet and a hull seat under the crosshair (world or hull cell).</summary>
        private void GatherAimedKitchenBathFacts()
        {
            if (!_targetAimed)
            {
                return;
            }

            string key = AimedTargetBlockKey();
            _facts.Wardrobe = key == KitchenBath.Wardrobe;
            _facts.Toilet = key == KitchenBath.Toilet;
            if (_targetShip != null && _seatCell is null && FurnitureShapes.IsSeat(ShapeCode.ShapeOf(HullShapeAt(_targetHit))))
            {
                _facts.Seat = true;
                _aim.HullSeat = _targetHit; // SitOnAimedSeat sits down on the hull's cell, not on the world cell behind it
            }
        }

        /// <summary>The block key of the cell the aim march stopped at: a parked ship's cell or the world's.</summary>
        private string AimedTargetBlockKey()
        {
            var hit = _targetHit;
            var id = _targetShip != null
                ? Game.LandedShipBlockAt(hit.x, hit.y, hit.z, out _, out _)
                : Game.World.GetBlock(hit.x, hit.y, hit.z);
            return Game.Content?.BlockById(id)?.Key;
        }

        /// <summary>E at the wardrobe or the toilet under the crosshair.</summary>
        private void UseAimedKitchenBath(InteractKind kind)
        {
            if (kind == InteractKind.Wardrobe)
            {
                Menu?.OpenWardrobe();
                return;
            }

            var hit = _targetHit;
            Vector3 at = Game != null ? Game.ScenePos(hit.x + 0.5f, hit.y + 0.5f, hit.z + 0.5f) : transform.position;
            ClientAudio.Instance?.At("toilet_flush", at, 1f, 1f); // the flush (Resources/audio)
        }

        /// <summary>The packed shape descriptor of a parked ship's cell at the world cell <paramref name="cell"/>, or 0.</summary>
        private int HullShapeAt(Vector3Int cell)
        {
            if (Game == null || Game.LandedShipBlockAt(cell.x, cell.y, cell.z, out var ship, out var local).IsAir || ship == null)
            {
                return 0;
            }

            return ship.Shapes.TryGetValue(local, out int shape) ? shape : 0;
        }

        /// <summary>#4343: the shape descriptor of the seat at <paramref name="cell"/> — the world's when the world cell is a
        /// seat, else a parked ship's cell there (a chair built into the cabin), else the world's.</summary>
        private int SeatDescriptorAt(Vector3Int cell)
        {
            int world = Game?.World != null ? Game.World.GetShape(cell.x, cell.y, cell.z) : 0;
            if (FurnitureShapes.IsSeat(ShapeCode.ShapeOf(world)))
            {
                return world;
            }

            int hull = HullShapeAt(cell);
            return FurnitureShapes.IsSeat(ShapeCode.ShapeOf(hull)) ? hull : world;
        }
    }
}
