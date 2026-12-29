// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The parked speeder / boat hull as a box, and the one question the client asks it (#1669): is the local
    /// player <i>enclosed</i> by the hull — dismounted before the server stepped them off, or walked in while the
    /// collider was off — so the collider must stay off until they walk out? The old test was a hand-typed box
    /// centred on the vehicle root (|x| &lt; 1.9, |z| &lt; 3.1, −1.2 &lt; y &lt; 2.4); the hull is meshed from a
    /// 3×2×5 cell grid at an offset from the root, then (−1, −0.2, −2) for the speeder, so it spanned x −1…2, z −2…3 —
    /// the box hung a full block past the hull on two sides (the collider switched off before the capsule ever
    /// touched the hull: walk-through) and short of it on the other two (blocked), and standing on the hull
    /// (feet at y 1.8) counted as "inside" (fall-through). Lives here, Unity-free, so the numbers are tested.
    /// <para>
    /// That offset put the hull half a block to the right and ahead of its driver. Since #4771 it is (−1.5, −0.2, −2.5) for the
    /// speeder and (−1.5, −0.8, −2.5) for the boat, the box's middle over the root, for the designs of the vehicle workshop too:
    /// the driver stands in the middle of the seat's cell.
    /// </para>
    /// </summary>
    public static class VehicleHull
    {
        /// <summary>The hull grid, in blocks: 3 wide (x), 2 high (y), 5 long (z) — the cells of <see cref="VehicleVoxels"/> keep
        /// to this box (only the Guardian speeder's barrel reaches ahead of it).</summary>
        public const float Width = 3f, Height = 2f, Length = 5f;

        /// <summary>The height of a design built at a vehicle workshop (#4260): one layer more than the standard hulls.</summary>
        public const float DesignHeight = 3f;

        /// <summary>The player capsule's radius (<c>WorldRig</c>). The enclosed box shrinks by it on every side,
        /// so the capsule's centre is inside only when the capsule itself is — a capsule touching the hull from
        /// outside sits exactly one radius past the face and must still be blocked.</summary>
        public const float PlayerRadius = 0.35f;

        /// <summary>Feet this close to the hull top (or above) read as standing ON it, not in it.</summary>
        private const float TopMargin = 0.25f;

        /// <summary>Slack under the hull bottom: a player whose feet dropped a hair under the floor while the
        /// collider was off is still "inside" and keeps walking out.</summary>
        private const float BottomSlack = 0.1f;

        /// <summary>The box's low left stern corner from the vehicle's root, across and along: its middle is over the root.</summary>
        public const float OffsetX = -Width / 2f, OffsetZ = -Length / 2f;

        /// <summary>The same corner's height: the speeder's driver stands on its floor, the boat hangs lower so that it sits in the
        /// water (its driver floats 0.35 above the waterline).</summary>
        public const float SpeederOffsetY = -0.2f, BoatOffsetY = -0.8f;

        /// <summary>
        /// Whether feet at the point (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) of the hull box stand on a
        /// standard vehicle: at its surface there or above it. Its decks are lower than the box (#4771), so <see cref="Encloses"/>
        /// alone would take somebody on the nose or on a side deck for somebody inside. The driver's own place never counts:
        /// whoever is left standing down there has to be able to walk out.
        /// </summary>
        public static bool StandsOn(VehicleCells vehicle, float x, float y, float z)
        {
            if (x > 1f && x < 2f && z > 1.5f && z < 3.5f)
            {
                return false;
            }

            float top = VehicleSolids.TopAt(vehicle, x, z);
            return top > 0f && y >= top - TopMargin;
        }

        /// <summary>
        /// Whether a parked vehicle is solid for the local player, whose feet are at the root-local point. A hull that is solid stays so
        /// until the player is inside it (<see cref="Encloses"/>). One that is not yet solid (just unfolded, or its driver just got off)
        /// becomes so only when the player's whole capsule is clear of the box or stands on a deck. So a hull never appears around a
        /// body it would have to throw out: the server unfolds a speeder with its middle 2.5 blocks ahead of the player, which puts the
        /// stern through the player's own place (#4771). <paramref name="cells"/> is null for a design built at a workshop.
        /// </summary>
        public static bool IsSolidFor(bool solidNow, VehicleCells? cells, float lx, float ly, float lz, float offX, float offY, float offZ,
            float height = Height)
            => (cells != null && StandsOn(cells, lx - offX, ly - offY, lz - offZ))
                || !Encloses(lx, ly, lz, offX, offY, offZ, solidNow ? PlayerRadius : -PlayerRadius, height);

        /// <summary>
        /// Whether feet at the root-local point (<paramref name="lx"/>, <paramref name="ly"/>, <paramref name="lz"/>)
        /// are enclosed by a hull whose min corner sits at (<paramref name="offX"/>, <paramref name="offY"/>,
        /// <paramref name="offZ"/>) from the root: strictly inside the footprint shrunk by
        /// <paramref name="radius"/>, and lower than the hull top by <see cref="TopMargin"/>. <paramref name="height"/>
        /// is the hull's own: <see cref="Height"/> for the standard designs, <see cref="DesignHeight"/> for a built one.
        /// </summary>
        public static bool Encloses(float lx, float ly, float lz, float offX, float offY, float offZ, float radius = PlayerRadius,
            float height = Height)
        {
            return lx > offX + radius && lx < offX + Width - radius
                && lz > offZ + radius && lz < offZ + Length - radius
                && ly > offY - BottomSlack && ly < offY + height - TopMargin;
        }
    }
}
