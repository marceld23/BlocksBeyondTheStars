// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The standard speeder and boat (#1215, #4771), built from the game's blocks and forms in their 3×2×5 hull box
    /// (<see cref="VehicleHull"/>, x from left to right, the bow at z = 4). One source for the parked or driven vehicle
    /// (<c>SpeederView</c>) and the miniature held in the hand (#2534, "in my hand it looked like a tool"), so the two
    /// can never drift apart. Unity-free so the headless suite pins the designs. Each material is a chain of block keys,
    /// first one the content has wins; a design whose main material is missing entirely comes back empty.
    /// <para>
    /// The driver stands in the middle of cell (1, _, 2) with the walk going on, so that column holds a floor and nothing
    /// else, the seat behind it keeps to the back of its cell and the bar ahead of it keeps clear of the fists.
    /// </para>
    /// </summary>
    public static partial class VehicleVoxels
    {
        /// <summary>The vehicle kind a <c>vehicle</c> item names for the boat (everything else is a speeder).</summary>
        public const string BoatKind = "boat";

        /// <summary>The dye of the speeder's stripe: the nose and the two fairings of its engines.</summary>
        public const int StripeTint = 0xE8781E;

        /// <summary>The dyes of the headlamps and of the tail light. They are hull blocks: only those take a dye as a coat of paint, any
        /// other block keeps the brightness of its own picture.</summary>
        public const int LampTint = 0xFFFFFF, TailTint = 0xFF2A1E;

        private static readonly string[] SpeederHull = { "iron_wall", "metal_panel", "stone" };
        private static readonly string[] SpeederInside = { "metal_panel", "iron_wall", "stone" };
        private static readonly string[] SpeederGlass = { "glass", "glass_clear" };
        private static readonly string[] SpeederSeat = { "cushion", "metal_panel" };
        private static readonly string[] SpeederEngine = { "engine_nozzle", "metal_panel" };
        private static readonly string[] BoatWood = { "wood_planks", "wood_log", "wood_crate", "iron_wall", "stone" };
        private static readonly string[] BoatHelmWood = { "wood_log", "wood_planks" };
        private static readonly string[] BoatMetal = { "iron_wall", "metal_panel" };

        private static readonly (int X, int Y, int Z) Up = (0, 1, 0), Down = (0, -1, 0), Left = (-1, 0, 0), Right = (1, 0, 0),
            Bow = (0, 0, 1), Stern = (0, 0, -1);

        /// <summary>The cells of the vehicle of <paramref name="kind"/> (<see cref="BoatKind"/>, <see cref="GuardianSpeederKind"/> or a speeder), with
        /// <paramref name="block"/> resolving a block key to its id (null = not in this content).</summary>
        public static VehicleCells Cells(string? kind, Func<string, BlockId?> block)
            => kind == BoatKind ? BoatCells(block) : kind == GuardianSpeederKind ? GuardianSpeederCells(block) : SpeederCells(block);

        /// <summary>The speeder: a low sled with a wedge for a nose, a lamp on each front corner and an engine on each rear one, a
        /// low windscreen, a steering bar and a seat.</summary>
        public static VehicleCells SpeederCells(Func<string, BlockId?> block) => Speeder(block, new SpeederDyes(0, StripeTint, 0, LampTint, TailTint), guardian: false);

        /// <summary>The dyes of a speeder's parts (0 = none: the hull then takes the owner's colour).</summary>
        private readonly struct SpeederDyes
        {
            public SpeederDyes(int hull, int stripe, int inside, int lamp, int tail)
                => (Hull, Stripe, Inside, Lamp, Tail) = (hull, stripe, inside, lamp, tail);

            public int Hull { get; }
            public int Stripe { get; }
            public int Inside { get; }
            public int Lamp { get; }
            public int Tail { get; }
        }

        private static VehicleCells Speeder(Func<string, BlockId?> block, SpeederDyes dyes, bool guardian)
        {
            var cells = new VehicleCells();
            if (First(SpeederHull, block) is not { } hull)
            {
                return cells;
            }

            var inside = guardian ? hull : First(SpeederInside, block) ?? hull; // painted black all over, or bare metal and a light seat
            var seat = guardian ? hull : First(SpeederSeat, block) ?? hull;
            var engine = First(SpeederEngine, block) ?? hull;

            // The lower row, from the bow to the stern: the wedge, the dashboard, the floor, the seat and the undercut stern.
            foreach (var (x, inward) in new[] { (0, Right), (2, Left) })
            {
                cells.Put(x, 0, 4, hull, VehicleCells.Corner(BlockShape.CornerRamp, Up, inward, Stern), dyes.Hull);
                cells.Put(x, 0, 3, hull, tint: dyes.Hull);
                cells.Put(x, 0, 2, hull, tint: dyes.Hull);
                cells.Put(x, 0, 1, hull, tint: dyes.Hull);
                cells.Put(x, 0, 0, hull, VehicleCells.Turned(BlockShape.Ramp, Down, Bow), dyes.Hull);
            }

            cells.Put(1, 0, 4, hull, VehicleCells.Turned(BlockShape.Ramp, Up, Stern), dyes.Stripe);
            cells.Put(1, 0, 3, inside, VehicleCells.Form(VehicleForms.Console), dyes.Inside);
            cells.Put(1, 0, 2, inside, VehicleCells.Form(VehicleForms.SpeederFloor), dyes.Inside);
            cells.Put(1, 0, 1, seat, VehicleCells.Form(VehicleForms.SeatCushion), dyes.Hull);
            cells.Put(1, 0, 0, hull, VehicleCells.Turned(BlockShape.Ramp, Down, Bow), dyes.Hull);

            // The upper row: lamps, vents and fairings that rise to the engines, round the driver's place.
            foreach (int x in new[] { 0, 2 })
            {
                cells.Put(x, 1, 3, hull, VehicleCells.Form(VehicleForms.Headlamp), dyes.Lamp);
                cells.Put(x, 1, 2, inside, VehicleCells.Form((int)BlockShape.HullVent), dyes.Inside);
                cells.Put(x, 1, 1, hull, VehicleCells.Turned(BlockShape.Ramp, Up, Stern), dyes.Stripe);
                cells.Put(x, 1, 0, engine);
            }

            cells.Put(1, 1, 3, inside, VehicleCells.Form(VehicleForms.SteeringBar), dyes.Inside);
            cells.Put(1, 1, 1, seat, VehicleCells.Form(VehicleForms.SeatBack), dyes.Hull);
            cells.Put(1, 1, 0, hull, VehicleCells.Turned(BlockShape.RunningLight, Stern, Up), dyes.Tail);
            if (guardian)
            {
                cells.Put(1, 1, 4, hull, VehicleCells.Form(VehicleForms.LaserMount), dyes.Inside);
                cells.Put(1, 0, 5, hull, VehicleCells.Form(VehicleForms.LaserLower), dyes.Lamp);
                cells.Put(1, 1, 5, hull, VehicleCells.Form(VehicleForms.LaserUpper), dyes.Lamp);
            }
            else if (First(SpeederGlass, block) is { } glass)
            {
                cells.Put(1, 1, 4, glass, VehicleCells.Form(VehicleForms.Windscreen));
            }

            return cells;
        }

        /// <summary>The boat: a wooden hull with slanted sides that runs together to a pointed bow, a floor above the water, a
        /// bench, a helm, a foredeck, a small lantern on each stern corner and an outboard motor. Same footprint and seat as the
        /// speeder.</summary>
        public static VehicleCells BoatCells(Func<string, BlockId?> block)
        {
            var cells = new VehicleCells();
            if (First(BoatWood, block) is not { } wood)
            {
                return cells;
            }

            var helm = First(BoatHelmWood, block) ?? wood;
            var metal = First(BoatMetal, block) ?? wood;
            foreach (var (x, inward, outward, sternRail, rail) in new[]
            {
                (0, Right, Left, VehicleForms.GunwaleSternLeft, VehicleForms.GunwaleLeft),
                (2, Left, Right, VehicleForms.GunwaleSternRight, VehicleForms.GunwaleRight),
            })
            {
                for (int z = 0; z <= 2; z++)
                {
                    cells.Put(x, 0, z, wood, VehicleCells.Turned(BlockShape.Ramp, Down, inward)); // narrow at the keel, wide at the deck
                    cells.Put(x, 1, z, wood, VehicleCells.Form(z == 0 ? sternRail : rail));
                }

                // Growing out of the middle, to the full width only at the deck and at the stern side: the slanted side runs into the
                // bow, and above the deck the same corner upside down closes the foredeck.
                cells.Put(x, 0, 3, wood, VehicleCells.Corner(BlockShape.CornerRamp, outward, Up, Stern));
                cells.Put(x, 1, 3, wood, VehicleCells.Corner(BlockShape.CornerRamp, outward, Down, Stern));
            }

            cells.Put(1, 0, 0, metal, VehicleCells.Form(VehicleForms.MotorShaft));
            cells.Put(1, 1, 0, metal, VehicleCells.Form(VehicleForms.MotorHood));
            cells.Put(1, 0, 1, wood, VehicleCells.Form(VehicleForms.BoatBenchBase));
            cells.Put(1, 1, 1, wood, VehicleCells.Form(VehicleForms.BoatBench));
            cells.Put(1, 0, 2, wood, VehicleCells.Form(VehicleForms.BoatFloor));
            cells.Put(1, 0, 3, wood, VehicleCells.Form(VehicleForms.BoatFootrest));
            cells.Put(1, 1, 3, helm, VehicleCells.Form(VehicleForms.BoatHelm));
            cells.Put(1, 0, 4, wood, VehicleCells.Form(VehicleForms.BowLower)); // the bow runs together to its tip and comes up out of the water
            cells.Put(1, 1, 4, wood, VehicleCells.Form(VehicleForms.BowUpper)); // the foredeck above it
            return cells;
        }

        /// <summary>
        /// The cells of a design built at a vehicle workshop (#4260, a <see cref="VehicleDesign"/> code) in the same axes
        /// as the standard designs, one layer higher, with each dyed cell's dye in <paramref name="dyes"/>. A block the
        /// content does not have is left out. False — the caller then draws the standard design — for an empty or
        /// malformed code, or when none of its blocks is known.
        /// </summary>
        public static bool TryDesignCells(string? code, Func<string, BlockId?> block, out Dictionary<Vector3i, BlockId> cells,
            out Dictionary<Vector3i, (int Tint, int Glow)> dyes)
        {
            cells = new Dictionary<Vector3i, BlockId>();
            dyes = new Dictionary<Vector3i, (int Tint, int Glow)>();
            if (!VehicleDesign.TryDecode(code, out var design))
            {
                return false;
            }

            for (int z = 0; z < VehicleDesign.Length; z++)
            {
                for (int y = 0; y < VehicleDesign.Height; y++)
                {
                    for (int x = 0; x < VehicleDesign.Width; x++)
                    {
                        var cell = design[VehicleDesign.Index(x, y, z)];
                        if (cell.IsEmpty || block(cell.Key!) is not { } id)
                        {
                            continue;
                        }

                        var at = new Vector3i(x, y, z);
                        cells[at] = id;
                        if (cell.Tint != 0 || cell.Glow != 0)
                        {
                            dyes[at] = (cell.Tint, cell.Glow);
                        }
                    }
                }
            }

            return cells.Count > 0;
        }

        private static BlockId? First(string[] keys, Func<string, BlockId?> block)
        {
            foreach (var key in keys)
            {
                var id = block(key);
                if (id != null)
                {
                    return id;
                }
            }

            return null;
        }
    }
}
