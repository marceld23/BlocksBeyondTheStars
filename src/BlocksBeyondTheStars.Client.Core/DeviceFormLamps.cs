// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    // #4339: the furniture lamps — table, floor, ceiling and wall lamp, each lit and as the Crystal Net's "_off" twin (the
    // same boxes, the shade unlit). Slot 1 is the brass (undyed: a dyed lamp keeps its brass), slot 2 the shade (dyed, and
    // glowing with the block's emission while lit). The first three are the same from all four sides and keep no front;
    // the wall lamp hangs on the back of its cell (DeviceFormMount.BackWall) and turns its back to the clicked wall.
    // The lamps are walked through like the lantern, so they keep their own height instead of reaching the cube's top.
    // #4586: the modern lamps — neon tube, light panel and ring lamp — follow the same rules in brushed steel and milky glass.
    public static partial class DeviceForms
    {
        private static DeviceFormSlot[] LampSlots(bool lit)
            => new[] { DeviceFormSlot.AllUndyed(Sl(Brass)), lit ? Mat(LampShade, glow: true) : Mat(LampShadeOff) };

        private static string LampKey(string key, bool lit) => lit ? key : key + "_off";

        /// <summary>A round brass foot, a short stem and a wide shade with a narrower crown (seven eighths high).</summary>
        private static DeviceForm TableLamp(bool lit)
        {
            return new DeviceForm(LampKey("table_lamp", lit), new[]
            {
                B(2, 0, 2, 6, 1, 6, 1),     // foot
                B(3, 1, 3, 5, 3, 5, 1),     // stem
                B(1, 3, 1, 7, 6, 7, 2),     // shade
                B(2, 6, 2, 6, 7, 6, 2),     // shade crown
            }, LampSlots(lit));
        }

        /// <summary>A wide flat foot, a long pole and a shade at full height.</summary>
        private static DeviceForm FloorLamp(bool lit)
        {
            return new DeviceForm(LampKey("floor_lamp", lit), new[]
            {
                B(1, 0, 1, 7, 1, 7, 1),     // foot
                B(3, 1, 3, 5, 6, 5, 1),     // pole
                B(1, 6, 1, 7, 7, 7, 2),     // shade rim
                B(2, 7, 2, 6, 8, 6, 2),     // shade crown
            }, LampSlots(lit));
        }

        /// <summary>A canopy at the top of the cell, a short rod and a wide shade with a diffuser under it — hanging from
        /// the ceiling, the same from every side.</summary>
        private static DeviceForm CeilingLamp(bool lit)
        {
            return new DeviceForm(LampKey("ceiling_lamp", lit), new[]
            {
                B(2, 7, 2, 6, 8, 6, 1),     // canopy
                B(3, 5, 3, 5, 7, 5, 1),     // rod
                B(1, 3, 1, 7, 5, 7, 2),     // shade
                B(2, 2, 2, 6, 3, 6, 2),     // diffuser
            }, LampSlots(lit), DeviceFormMount.Ceiling);
        }

        /// <summary>A brass wall plate on the back of the cell, an arm and a shade with a brass cap, looking out of the wall.</summary>
        private static DeviceForm WallLamp(bool lit)
        {
            return new DeviceForm(LampKey("wall_lamp", lit), new[]
            {
                B(3, 2, 7, 5, 6, 8, 1),     // wall plate
                B(3, 4, 5, 5, 5, 7, 1),     // arm
                B(2, 3, 2, 6, 6, 5, 2),     // shade
                B(3, 6, 3, 5, 7, 4, 1),     // cap
            }, LampSlots(lit), DeviceFormMount.BackWall);
        }

        // #4586: the modern lamps wear brushed steel instead of brass and one milky diffuser tile, lit or off.
        private static DeviceFormSlot[] ModernLampSlots(bool lit)
            => new[] { DeviceFormSlot.AllUndyed(Sl(Steel)), lit ? Mat(LampDiffuser, glow: true) : Mat(LampDiffuserOff) };

        /// <summary>A long tube between two end caps on a slim rail across the wall, looking out of it.</summary>
        private static DeviceForm NeonTube(bool lit)
        {
            return new DeviceForm(LampKey("neon_tube", lit), new[]
            {
                B(0, 3, 7, 8, 5, 8, 1),                         // rail on the wall
                B(0, 3, 5, 1, 5, 7, 1), B(7, 3, 5, 8, 5, 7, 1), // end caps
                B(1, 3, 5, 7, 5, 7, 2),                         // tube
            }, ModernLampSlots(lit), DeviceFormMount.BackWall);
        }

        /// <summary>A flat field of light in a thin frame right under the ceiling, the same from every side.</summary>
        private static DeviceForm LightPanel(bool lit)
        {
            return new DeviceForm(LampKey("light_panel", lit), new[]
            {
                B(0, 7, 0, 8, 8, 1, 1), B(0, 7, 7, 8, 8, 8, 1), // frame, front and back
                B(0, 7, 1, 1, 8, 7, 1), B(7, 7, 1, 8, 8, 7, 1), // frame, left and right
                B(1, 7, 1, 7, 8, 7, 2),                         // the field of light
            }, ModernLampSlots(lit), DeviceFormMount.Ceiling);
        }

        /// <summary>A glowing ring on a steel cross, hanging from a canopy by a rod, the same from every side.</summary>
        private static DeviceForm RingLamp(bool lit)
        {
            return new DeviceForm(LampKey("ring_lamp", lit), new[]
            {
                B(2, 7, 2, 6, 8, 6, 1),                         // canopy
                B(3, 4, 3, 5, 7, 5, 1),                         // rod
                B(1, 3, 3, 7, 4, 5, 1),                         // cross, left to right
                B(3, 3, 1, 5, 4, 3, 1), B(3, 3, 5, 5, 4, 7, 1), // cross, front and back
                B(1, 3, 0, 7, 4, 1, 2), B(1, 3, 7, 7, 4, 8, 2), // ring, front and back
                B(0, 3, 1, 1, 4, 7, 2), B(7, 3, 1, 8, 4, 7, 2), // ring, left and right
                B(1, 3, 1, 2, 4, 2, 2), B(6, 3, 1, 7, 4, 2, 2), // the ring's rounded corners
                B(1, 3, 6, 2, 4, 7, 2), B(6, 3, 6, 7, 4, 7, 2),
            }, ModernLampSlots(lit), DeviceFormMount.Ceiling);
        }
    }
}
