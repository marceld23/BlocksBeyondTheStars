// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    // #4340: the kitchen, bath and wardrobe blocks — stove, fridge, wardrobe, toilet, sink and bathtub. Each stands on the
    // floor of its cell and turns its front (z = 0) to the player who places it ("facing": "toward"). The stove, the fridge
    // and the wardrobe are cabinets whose own picture is their FRONT (sliced onto the front faces, a little set back behind
    // their handles); the toilet, the sink and the bathtub are objects whose picture is only their inventory icon — in the
    // world they are built from the white ceramic and the brushed steel. They are solid furniture with the full-cube collider,
    // so each reaches full height somewhere (a player standing on one stands on the cube's top): the stove's back panel, the
    // toilet's cistern, the sink's splashback, the bathtub's tap. No dye: no slot is undyed (DeviceForms.SlotTintMode).
    public static partial class DeviceForms
    {
        /// <summary>#4340: white glazed ceramic (toilet, sink, bathtub, the fridge's sides).</summary>
        public const string Ceramic = "devform_ceramic";

        /// <summary>#4340: brushed stainless steel (the stove's body, taps, handles, the flush button).</summary>
        public const string Steel = "devform_steel";

        /// <summary>#4340: the stove's top — dark glass with four burner rings, one per 32 px plate.</summary>
        public const string Hob = "devform_hob";

        /// <summary>Plinth, an oven body whose front is the picture and whose top is the hob, a handle bar across the oven
        /// door, and a control panel along the back edge of the hob at full height.</summary>
        private static DeviceForm Stove()
        {
            var body = new DeviceFormSlot(Sl(Hob), Sl(Steel), Sl(Steel), DeviceFormTile.Own);
            return new DeviceForm("stove", new[]
            {
                B(0, 0, 1, 8, 1, 8, 2),     // plinth, set back
                B(0, 1, 1, 8, 7, 8, 1),     // oven body: the picture in front, the hob on top
                B(1, 5, 0, 7, 6, 1, 3),     // handle bar across the oven door
                B(0, 7, 6, 8, 8, 8, 2),     // control panel at the back of the hob
                B(1, 7, 5, 2, 8, 6, 3), B(6, 7, 5, 7, 8, 6, 3), // two knobs in front of the panel
            }, new[] { body, Mat(MetalDark), Mat(Steel) });
        }

        /// <summary>A tall white cabinet whose front is the picture (freezer and fridge door), a plinth and two handles.</summary>
        private static DeviceForm Fridge()
        {
            var body = new DeviceFormSlot(Sl(Ceramic), Sl(Ceramic), Sl(Ceramic), DeviceFormTile.Own);
            return new DeviceForm("fridge", new[]
            {
                B(0, 0, 2, 8, 1, 8, 2),     // plinth, set back
                B(0, 1, 1, 8, 8, 8, 1),     // the cabinet
                B(6, 5, 0, 7, 7, 1, 3),     // freezer handle
                B(6, 1, 0, 7, 4, 1, 3),     // fridge handle
            }, new[] { body, Mat(MetalDark), Mat(Steel) });
        }

        /// <summary>A wooden cabinet whose front is the picture (two doors), a dark plinth, a crown overhanging the doors and
        /// two brass handles.</summary>
        private static DeviceForm Wardrobe()
        {
            var body = new DeviceFormSlot(Sl("wood_planks"), Sl("wood_planks"), Sl("wood_planks"), DeviceFormTile.Own);
            return new DeviceForm("wardrobe", new[]
            {
                B(0, 0, 1, 8, 1, 8, 2),     // plinth, set back
                B(0, 1, 1, 8, 7, 8, 1),     // the cabinet: the doors in front
                B(0, 7, 0, 8, 8, 8, 2),     // crown, over the doors
                B(2, 3, 0, 3, 5, 1, 3), B(5, 3, 0, 6, 5, 1, 3), // a handle on each door
            }, new[] { body, Mat("wood_planks_mahogany"), Mat(Brass) });
        }

        /// <summary>A ceramic foot, the bowl with a light wooden lid over it, and the cistern at the back at full height with
        /// a steel flush button on its front.</summary>
        private static DeviceForm Toilet()
        {
            return new DeviceForm("toilet", new[]
            {
                B(2, 0, 2, 6, 2, 7, 1),     // foot
                B(1, 2, 1, 7, 4, 7, 1),     // bowl
                B(1, 4, 1, 7, 5, 6, 2),     // lid
                B(1, 4, 6, 7, 8, 8, 1),     // cistern
                B(3, 6, 5, 5, 7, 6, 3),     // flush button
            }, new[] { Mat(Ceramic), Mat("wood_planks_light"), Mat(Steel) });
        }

        /// <summary>A washbasin on a slim pedestal: the basin's floor and four rims round its hollow, a splashback at the back
        /// at full height and a steel tap reaching over the basin.</summary>
        private static DeviceForm Sink()
        {
            return new DeviceForm("sink", new[]
            {
                B(3, 0, 3, 5, 4, 6, 1),     // pedestal
                B(1, 4, 1, 7, 5, 7, 1),     // the basin's floor
                B(1, 5, 1, 7, 6, 2, 1),     // front rim
                B(1, 5, 6, 7, 6, 7, 1),     // back rim
                B(1, 5, 2, 2, 6, 6, 1),     // left rim
                B(6, 5, 2, 7, 6, 6, 1),     // right rim
                B(1, 4, 7, 7, 8, 8, 1),     // splashback
                B(3, 6, 6, 5, 7, 7, 2),     // tap
                B(3, 6, 5, 5, 7, 6, 2),     // its spout over the basin
            }, new[] { Mat(Ceramic), Mat(Steel) });
        }

        /// <summary>A small tub: its floor, four walls round still water, and a steel tap on a pipe at the back at full height.</summary>
        private static DeviceForm Bathtub()
        {
            return new DeviceForm("bathtub", new[]
            {
                B(0, 0, 0, 8, 1, 8, 1),     // the tub's floor
                B(0, 1, 0, 8, 4, 1, 1),     // front wall
                B(0, 1, 7, 8, 4, 8, 1),     // back wall
                B(0, 1, 1, 1, 4, 7, 1),     // left wall
                B(7, 1, 1, 8, 4, 7, 1),     // right wall
                B(1, 1, 1, 7, 3, 7, 2),     // the water
                B(3, 4, 7, 5, 8, 8, 3),     // the tap's pipe
                B(3, 7, 6, 5, 8, 7, 3),     // the tap
            }, new[] { Mat(Ceramic), Mat(LiquidTeal), Mat(Steel) });
        }

        /// <summary>Adds the six forms to the table.</summary>
        private static void AddKitchenBath(System.Action<DeviceForm> add)
        {
            add(Stove());
            add(Fridge());
            add(Wardrobe());
            add(Toilet());
            add(Sink());
            add(Bathtub());
        }
    }
}
