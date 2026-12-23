// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The rows of the light switch's list (#4587): one per lamp the server named, with where it hangs — how far from the
    /// switch, and on which side the way the player looked when the list opened. Unity-free, so the headless suite checks
    /// the words and the order; the panel (<c>LightSwitchUi</c>) only lays them out.
    /// </summary>
    public sealed class LightSwitchRow
    {
        public LightSwitchRow(NetSwitchLamp lamp, int distance, string sideKey, string heightKey, bool canToggle)
        {
            Lamp = lamp;
            Distance = distance;
            SideKey = sideKey;
            HeightKey = heightKey;
            CanToggle = canToggle;
        }

        public NetSwitchLamp Lamp { get; }

        /// <summary>Whole blocks from the switch, at least 1.</summary>
        public int Distance { get; }

        /// <summary>The locale key of the side (ahead, right, behind, left), or empty for a lamp straight above or below.</summary>
        public string SideKey { get; }

        /// <summary>The locale key of "above" or "below", or empty for a lamp about level with the switch.</summary>
        public string HeightKey { get; }

        /// <summary>Whether the row's button does something: a picked lamp can always be dropped, another one only be picked
        /// while the switch has room.</summary>
        public bool CanToggle { get; }

        /// <summary>The locale key of what the lamp does right now: on, off, or following its Crystal Net.</summary>
        public string StateKey => Lamp.Networked ? "ui.light_switch.networked" : Lamp.On ? "ui.light_switch.on" : "ui.light_switch.off";

        /// <summary>The locale key of the row's button.</summary>
        public string ActionKey => Lamp.Picked ? "ui.light_switch.drop" : "ui.light_switch.pick";

        /// <summary>"5 blocks · left, above".</summary>
        public string Where(Localizer loc)
        {
            string side = SideKey.Length > 0 ? loc.Get(SideKey) : string.Empty;
            string height = HeightKey.Length > 0 ? loc.Get(HeightKey) : string.Empty;
            string words = side.Length > 0 && height.Length > 0 ? side + ", " + height : side + height;
            return string.Format(loc.Get(Distance == 1 ? "ui.light_switch.where_one" : "ui.light_switch.where"), Distance, words);
        }
    }

    /// <summary>Builds the rows of the light switch's list from the server's answer (#4587).</summary>
    public static class LightSwitchRows
    {
        /// <summary>
        /// The rows of <paramref name="list"/>. <paramref name="yawDegrees"/> is the player's heading (0 = +Z, 90 = +X),
        /// <paramref name="circumference"/> the world's size for the short way round its seams (0 aboard a ship). Rows shown
        /// before (<paramref name="shown"/>) keep their place, so a row does not jump away under the finger when its lamp was
        /// just picked; new ones follow in the server's order.
        /// </summary>
        public static List<LightSwitchRow> Build(LightSwitchLamps? list, float yawDegrees, int circumference,
            IReadOnlyList<LightSwitchRow>? shown = null)
        {
            var rows = new List<LightSwitchRow>();
            if (list?.Lamps == null)
            {
                return rows;
            }

            bool room = list.Picked < LightSwitchRules.MaxLamps;
            var place = new Dictionary<(int X, int Y, int Z), int>();
            for (int i = 0; shown != null && i < shown.Count; i++)
            {
                place[(shown[i].Lamp.X, shown[i].Lamp.Y, shown[i].Lamp.Z)] = i;
            }

            foreach (var lamp in list.Lamps)
            {
                rows.Add(Row(list, lamp, yawDegrees, circumference, room));
            }

            if (place.Count > 0)
            {
                var order = new Dictionary<LightSwitchRow, int>();
                for (int i = 0; i < rows.Count; i++)
                {
                    var lamp = rows[i].Lamp;
                    order[rows[i]] = place.TryGetValue((lamp.X, lamp.Y, lamp.Z), out int at) ? at : place.Count + i;
                }

                rows.Sort((a, b) => order[a].CompareTo(order[b]));
            }

            return rows;
        }

        private static LightSwitchRow Row(LightSwitchLamps list, NetSwitchLamp lamp, float yawDegrees, int circumference, bool room)
        {
            int dx = lamp.X - list.X, dy = lamp.Y - list.Y, dz = lamp.Z - list.Z;
            if (circumference > 0)
            {
                dx = WorldConstants.WrapDeltaX(dx, circumference);
                dz = WorldConstants.WrapDeltaZ(dz, circumference);
            }

            int distance = Math.Max(1, (int)Math.Round(Math.Sqrt(((double)dx * dx) + ((double)dy * dy) + ((double)dz * dz))));
            double flat = Math.Sqrt(((double)dx * dx) + ((double)dz * dz));
            bool upright = flat < 0.5 || Math.Abs(dy) > 2 * flat; // straight above or below: a side would only confuse
            string height = Math.Abs(dy) >= 2 || (upright && dy != 0) ? (dy > 0 ? "ui.light_switch.above" : "ui.light_switch.below") : string.Empty;
            return new LightSwitchRow(lamp, distance, upright ? string.Empty : SideOf(dx, dz, yawDegrees), height, lamp.Picked || room);
        }

        /// <summary>The side a step (<paramref name="dx"/>, <paramref name="dz"/>) lies on for someone looking along
        /// <paramref name="yawDegrees"/>.</summary>
        public static string SideOf(int dx, int dz, float yawDegrees)
        {
            double yaw = yawDegrees * Math.PI / 180.0;
            double ahead = (dx * Math.Sin(yaw)) + (dz * Math.Cos(yaw));
            double right = (dx * Math.Cos(yaw)) - (dz * Math.Sin(yaw));
            if (Math.Abs(ahead) >= Math.Abs(right))
            {
                return ahead >= 0 ? "ui.light_switch.ahead" : "ui.light_switch.behind";
            }

            return right >= 0 ? "ui.light_switch.right" : "ui.light_switch.left";
        }
    }
}
