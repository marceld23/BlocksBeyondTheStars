// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The few forms only the standard vehicles have (#4771): a steering bar, a low windscreen, a boat's side, an outboard motor.
    /// Everything else on a vehicle uses the game's own forms. Each is an 8x8x8 bitmap in the player forms' format
    /// (<see cref="CustomShape"/>, within the same box budget, colour slots as cell values), so a player could draw it in the
    /// form editor. They are drawn on the path of the player forms, but they are not built-in forms: nobody can craft or place
    /// them, they have no name and no icon, and no save and no message ever holds their numbers. The numbers only live inside a
    /// vehicle's own little grid in the client, from the low end of the range built-in forms are handed out from downward.
    /// <para>
    /// A bitmap is written like the ones in <see cref="BuiltInBitmapForms"/>: one line per depth row, the row toward the BOW
    /// (z7) first and the one toward the stern (z0) last; on each line the eight layers y0 (floor) to y7 (top), each eight
    /// chars x0..x7 from the left side of the vehicle to the right; <c>.</c> is empty. Slots: 1 the block, 2 lighter,
    /// 3 accent, 4 dark, 5 glowing.
    /// </para>
    /// </summary>
    public static class VehicleForms
    {
        /// <summary>The first number of a vehicle form: the low end of the built-in reserve.</summary>
        public const int First = ShapeCode.FirstReservedBuiltIn;

        public const int SpeederFloor = First;
        public const int SeatCushion = First + 1;
        public const int SeatBack = First + 2;
        public const int Console = First + 3;
        public const int SteeringBar = First + 4;
        public const int Windscreen = First + 5;
        public const int Headlamp = First + 6;
        public const int LaserMount = First + 7;
        public const int LaserLower = First + 8;
        public const int LaserUpper = First + 9;
        public const int BoatFloor = First + 10;
        public const int BoatBenchBase = First + 11;
        public const int BoatBench = First + 12;
        public const int BoatFootrest = First + 13;
        public const int BoatHelm = First + 14;
        public const int GunwaleLeft = First + 15;
        public const int GunwaleRight = First + 16;
        public const int GunwaleSternLeft = First + 17;
        public const int GunwaleSternRight = First + 18;
        public const int MotorShaft = First + 19;
        public const int MotorHood = First + 20;
        public const int BowLower = First + 21;
        public const int BowUpper = First + 22;

        private const int Grid = 8;

        // One micro cell thick: the driver's soles stand 0.2 above the bottom of the box.
        private static readonly string SpeederFloorVoxels = Layers(
            "11111111 ........ ........ ........ ........ ........ ........ ........",
            "11111111 ........ ........ ........ ........ ........ ........ ........",
            "11111111 ........ ........ ........ ........ ........ ........ ........",
            "11111111 ........ ........ ........ ........ ........ ........ ........",
            "11111111 ........ ........ ........ ........ ........ ........ ........",
            "11111111 ........ ........ ........ ........ ........ ........ ........",
            "11111111 ........ ........ ........ ........ ........ ........ ........",
            "11111111 ........ ........ ........ ........ ........ ........ ........");

        // The seat ends five micro cells from its back, so the driver's heels stay free.
        private static readonly string SeatCushionVoxels = Layers(
            "44444444 ........ ........ ........ ........ ........ ........ ........",
            "44444444 ........ ........ ........ ........ ........ ........ ........",
            "44444444 ........ ........ ........ ........ ........ ........ ........",
            "44444444 44444444 44444444 44444444 44444444 44444444 11111111 11111111",
            "44444444 44444444 44444444 44444444 44444444 44444444 11111111 11111111",
            "44444444 44444444 44444444 44444444 44444444 44444444 11111111 11111111",
            "44444444 44444444 44444444 44444444 44444444 44444444 11111111 11111111",
            "44444444 44444444 44444444 44444444 44444444 44444444 11111111 11111111");

        // A padded back in a dark shell, a little narrower at the head.
        private static readonly string SeatBackVoxels = Layers(
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            ".111111. .111111. .111111. .111111. .111111. ........ ..1111.. ..1111..",
            "44444444 44444444 44444444 44444444 44444444 .444444. .444444. .444444.",
            "44444444 44444444 44444444 44444444 44444444 .444444. .444444. .444444.");

        // Room for the shins under a full-width panel, with a glowing dial on its upper edge.
        private static readonly string ConsoleVoxels = Layers(
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111",
            "44444444 44444444 44444444 44444444 44444444 44444444 44444444 44555544",
            "44444444 ........ ........ ........ ........ ........ ........ ........",
            "44444444 ........ ........ ........ ........ ........ ........ ........",
            "44444444 ........ ........ ........ ........ ........ ........ ........");

        // The bar across the vehicle just ahead of the driver's fists, on a stem out of the dashboard.
        private static readonly string SteeringBarVoxels = Layers(
            "11111111 ........ ........ ........ ........ ........ ........ ........",
            "11111111 ........ ........ ........ ........ ........ ........ ........",
            "11111111 ...44... ...44... ........ ........ ........ ........ ........",
            "...44... ...44... 44444444 ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........");

        private static readonly string WindscreenVoxels = Layers(
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "11111111 11111111 11111111 11111111 .111111. ........ ........ ........");

        // A lamp with a square glowing lens in a dark housing, on a low plate that runs on into the deck behind it.
        private static readonly string HeadlampVoxels = Layers(
            ".444444. .455554. .455554. .455554. .444444. ........ ........ ........",
            ".444444. .444444. .444444. .444444. .444444. ........ ........ ........",
            ".444444. .444444. .444444. .444444. .444444. ........ ........ ........",
            ".444444. .444444. ........ ........ ........ ........ ........ ........",
            ".444444. .444444. ........ ........ ........ ........ ........ ........",
            ".444444. .444444. ........ ........ ........ ........ ........ ........",
            ".444444. .444444. ........ ........ ........ ........ ........ ........",
            ".444444. .444444. ........ ........ ........ ........ ........ ........");

        // The Guardian speeder's gun: a low shield where the other speeder has its windscreen, the breech along the bow, and
        // the barrel in two halves, because its middle lies on the border between the two rows of blocks.
        private static readonly string LaserMountVoxels = Layers(
            "..1111.. ..1111.. ........ ........ ........ ........ ........ ........",
            "..1111.. ..1111.. ........ ........ ........ ........ ........ ........",
            "..1111.. ..1111.. ........ ........ ........ ........ ........ ........",
            "..1111.. ..1111.. ........ ........ ........ ........ ........ ........",
            "..1111.. ..1111.. ........ ........ ........ ........ ........ ........",
            "..1111.. ..1111.. ........ ........ ........ ........ ........ ........",
            "..1111.. ..1111.. ........ ........ ........ ........ ........ ........",
            ".222222. .222222. .222222. .222222. ........ ........ ........ ........");

        private static readonly string LaserUpperVoxels = Layers(
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "..5555.. ..5555.. ........ ........ ........ ........ ........ ........",
            "..1111.. ..1111.. ........ ........ ........ ........ ........ ........",
            "...44... ........ ........ ........ ........ ........ ........ ........",
            "...44... ........ ........ ........ ........ ........ ........ ........",
            "...44... ........ ........ ........ ........ ........ ........ ........",
            "...44... ........ ........ ........ ........ ........ ........ ........");

        private static readonly string BoatFloorVoxels = Layers(
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........",
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........",
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........",
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........",
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........",
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........",
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........",
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........");

        private static readonly string BoatBenchBaseVoxels = Layers(
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........",
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........",
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111");

        // A board on two dark feet with a low rail behind it.
        private static readonly string BoatBenchVoxels = Layers(
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ 22222222 ........ ........ ........ ........ ........",
            ".4....4. .4....4. 22222222 ........ ........ ........ ........ ........",
            ".4....4. .4....4. 22222222 ........ ........ ........ ........ ........",
            ".4....4. .4....4. 22222222 ........ ........ ........ ........ ........",
            ".4....4. .4....4. 22222222 .4....4. 22222222 22222222 ........ ........");

        private static readonly string BoatFootrestVoxels = Layers(
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111",
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........",
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........",
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........",
            "11111111 11111111 11111111 11111111 11111111 11111111 ........ ........");

        // The helm: a post with a bar just ahead of the driver's fists.
        private static readonly string BoatHelmVoxels = Layers(
            "........ ........ ........ ........ ........ ........ ........ ........",
            "..1111.. ..1111.. ..1111.. ..1111.. ..1111.. ........ ........ ........",
            "..1111.. ..1111.. ..1111.. ..1111.. ..1111.. ........ ........ ........",
            "........ ........ ........ ........ ...44... ...44... ...44... 44222244",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........");

        // The boat's low side: a thin wall at the outer edge with a wider rail on it.
        private static readonly string GunwaleLeftVoxels = Layers(
            "11...... 11...... 11...... 222..... ........ ........ ........ ........",
            "11...... 11...... 11...... 222..... ........ ........ ........ ........",
            "11...... 11...... 11...... 222..... ........ ........ ........ ........",
            "11...... 11...... 11...... 222..... ........ ........ ........ ........",
            "11...... 11...... 11...... 222..... ........ ........ ........ ........",
            "11...... 11...... 11...... 222..... ........ ........ ........ ........",
            "11...... 11...... 11...... 222..... ........ ........ ........ ........",
            "11...... 11...... 11...... 222..... ........ ........ ........ ........");

        // The same side at the stern, with the wall going round the corner to the motor and a small lantern on that corner.
        private static readonly string GunwaleSternLeftVoxels = Layers(
            "11...... 11...... 11...... 222..... ........ ........ ........ ........",
            "11...... 11...... 11...... 222..... ........ ........ ........ ........",
            "11...... 11...... 11...... 222..... ........ ........ ........ ........",
            "11...... 11...... 11...... 222..... ........ ........ ........ ........",
            "11...... 11...... 11...... 222..... ........ ........ ........ ........",
            "11...... 11...... 11...... 22222222 ........ ........ ........ ........",
            "11111111 11111111 11111111 22222222 44...... 55...... 44...... ........",
            "11111111 11111111 11111111 22222222 44...... 55...... 44...... ........");

        // The outboard motor in two cells: the clamp, the shaft down into the water and the screw, and the hood above them.
        private static readonly string MotorShaftVoxels = Layers(
            "........ ........ ........ ........ ........ ........ .444444. .444444.",
            "........ ........ ........ ........ ........ ........ .444444. .444444.",
            "........ ........ ........ ........ ........ ........ ...44... ...44...",
            "........ ...44... ........ ........ ........ ........ ...44... ...44...",
            "...44... ...44... ...44... ...44... ...44... ...44... ...44... ...44...",
            "...44... ...44... ...44... ...44... ...44... ...44... ...44... ...44...",
            "........ ...44... ........ ........ ........ ........ ........ ........",
            "...22... ..2222.. ...22... ........ ........ ........ ........ ........");

        private static readonly string MotorHoodVoxels = Layers(
            "........ ........ ........ ........ ........ ........ ........ ........",
            "........ ........ ........ ........ ........ ........ ........ ........",
            "..4444.. .111111. .222222. .111111. ..1111.. ........ ........ ........",
            "..4444.. .111111. .222222. .111111. .111111. ..1111.. ........ ........",
            "..4444.. .111111. .222222. .111111. .111111. ..1111.. ........ ........",
            "..4444.. .111111. .222222. .111111. .111111. ..1111.. ........ ........",
            "..4444.. .111111. .222222. .111111. .111111. ..1111.. ........ ........",
            "..4444.. .111111. .222222. .111111. ..1111.. ........ ........ ........");

        // The bow in two cells: full width where it meets the hull, a quarter of a block at its tip. The keel comes up out of the
        // water toward the tip, below a level foredeck.
        private static readonly string BowLowerVoxels = Layers(
            "........ ........ ........ ........ ........ ........ ...11... ...11...",
            "........ ........ ........ ........ ........ ........ ...11... ...11...",
            "........ ........ ........ ........ ..1111.. ..1111.. ..1111.. ..1111..",
            "........ ........ ........ ........ ..1111.. ..1111.. ..1111.. ..1111..",
            "........ ........ .111111. .111111. .111111. .111111. .111111. .111111.",
            "........ ........ .111111. .111111. .111111. .111111. .111111. .111111.",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111");

        private static readonly string BowUpperVoxels = Layers(
            "...11... ...11... ...11... ...11... ...11... ...11... ...11... ...11...",
            "...11... ...11... ...11... ...11... ...11... ...11... ...11... ...11...",
            "..1111.. ..1111.. ..1111.. ..1111.. ..1111.. ..1111.. ..1111.. ..1111..",
            "..1111.. ..1111.. ..1111.. ..1111.. ..1111.. ..1111.. ..1111.. ..1111..",
            ".111111. .111111. .111111. .111111. .111111. .111111. .111111. .111111.",
            ".111111. .111111. .111111. .111111. .111111. .111111. .111111. .111111.",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111",
            "11111111 11111111 11111111 11111111 11111111 11111111 11111111 11111111");

        /// <summary>Every vehicle form in the order of its number: a name for tests and tools, and its bitmap.</summary>
        public static IReadOnlyList<(string Name, string Voxels)> All { get; } = new[]
        {
            (nameof(SpeederFloor), SpeederFloorVoxels),
            (nameof(SeatCushion), SeatCushionVoxels),
            (nameof(SeatBack), SeatBackVoxels),
            (nameof(Console), ConsoleVoxels),
            (nameof(SteeringBar), SteeringBarVoxels),
            (nameof(Windscreen), WindscreenVoxels),
            (nameof(Headlamp), HeadlampVoxels),
            (nameof(LaserMount), LaserMountVoxels),
            (nameof(LaserLower), Flip(LaserUpperVoxels, 0, Grid - 1)),
            (nameof(LaserUpper), LaserUpperVoxels),
            (nameof(BoatFloor), BoatFloorVoxels),
            (nameof(BoatBenchBase), BoatBenchBaseVoxels),
            (nameof(BoatBench), BoatBenchVoxels),
            (nameof(BoatFootrest), BoatFootrestVoxels),
            (nameof(BoatHelm), BoatHelmVoxels),
            (nameof(GunwaleLeft), GunwaleLeftVoxels),
            (nameof(GunwaleRight), Flip(GunwaleLeftVoxels, Grid - 1, 0)),
            (nameof(GunwaleSternLeft), GunwaleSternLeftVoxels),
            (nameof(GunwaleSternRight), Flip(GunwaleSternLeftVoxels, Grid - 1, 0)),
            (nameof(MotorShaft), MotorShaftVoxels),
            (nameof(MotorHood), MotorHoodVoxels),
            (nameof(BowLower), BowLowerVoxels),
            (nameof(BowUpper), BowUpperVoxels),
        };

        /// <summary>Whether <paramref name="shapeIndex"/> is one of the vehicle forms.</summary>
        public static bool IsDefined(int shapeIndex) => shapeIndex >= First && shapeIndex < First + All.Count;

        /// <summary>The bitmap of a vehicle form; false for every other form.</summary>
        public static bool TryGetVoxels(int shapeIndex, out string voxels)
        {
            voxels = IsDefined(shapeIndex) ? All[shapeIndex - First].Voxels : string.Empty;
            return voxels.Length > 0;
        }

        /// <summary>The bitmap mirrored across and upside down, along each axis whose value is the last micro cell.</summary>
        private static string Flip(string voxels, int fx, int fy)
        {
            var cells = new char[CustomShape.LargeChars];
            for (int y = 0; y < Grid; y++)
            {
                for (int z = 0; z < Grid; z++)
                {
                    for (int x = 0; x < Grid; x++)
                    {
                        cells[CustomShape.IndexOf(x, y, z, Grid)] = voxels[CustomShape.IndexOf(
                            fx > 0 ? fx - x : x, fy > 0 ? fy - y : y, z, Grid)];
                    }
                }
            }

            return new string(cells);
        }

        private static string Layers(params string[] rowsBowToStern)
        {
            var cells = new char[CustomShape.LargeChars];
            for (int row = 0; row < Grid; row++)
            {
                string line = rowsBowToStern[row].Replace(" ", string.Empty, StringComparison.Ordinal);
                if (rowsBowToStern.Length != Grid || line.Length != Grid * Grid)
                {
                    throw new InvalidOperationException($"Row {row} of a vehicle form needs eight layers of eight cells.");
                }

                for (int i = 0; i < line.Length; i++)
                {
                    cells[CustomShape.IndexOf(i % Grid, i / Grid, Grid - 1 - row, Grid)] = line[i] == '.' ? '0' : line[i];
                }
            }

            return new string(cells);
        }
    }
}
