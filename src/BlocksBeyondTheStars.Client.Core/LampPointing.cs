// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a press of E does with the lamp under the crosshair while lamps are pointed out (#4745).</summary>
    public enum LampAim
    {
        /// <summary>No lamp there: the press is free for everything else.</summary>
        None,

        /// <summary>The lamp gets connected.</summary>
        Connect,

        /// <summary>The lamp is connected and gets let go.</summary>
        Disconnect,

        /// <summary>The switch holds as many lamps as it can.</summary>
        Full,

        /// <summary>The lamp is out of the switch's range.</summary>
        TooFar,
    }

    /// <summary>
    /// Connecting the lamps of a light switch by looking at them (#4745): which switch, what a press does with the aimed lamp,
    /// and when the mode ends by itself. The server's list (<see cref="LightSwitchLamps"/>) is the state, as for the panel;
    /// it answers every press with a new one. Unity-free; <c>LampPointer</c> drives and draws it.
    /// </summary>
    public sealed class LampPointing
    {
        /// <summary>Farther from the switch than this the mode ends: its range and the reach to a lamp at the end of it.</summary>
        public const float LeaveDistance = LightSwitchRules.Range + 8f;

        /// <summary>An answer to the last press may still arrive this long after the mode ended.</summary>
        private const double AnswerSeconds = 3.0;

        private LightSwitchLamps? _ended;
        private double _pressedAt = double.NegativeInfinity;

        /// <summary>The switch and its lamps, or null while no lamps are pointed out.</summary>
        public LightSwitchLamps? List { get; private set; }

        public bool Active => List != null;

        public void Begin(LightSwitchLamps list)
        {
            List = list;
            _pressedAt = double.NegativeInfinity;
        }

        public void End()
        {
            _ended = List ?? _ended;
            List = null;
        }

        /// <summary>The player asks for the panel now: the next list is for it.</summary>
        public void ExpectPanel() => _pressedAt = double.NegativeInfinity;

        /// <summary>Whether a cell is the switch whose lamps are pointed out and it has none yet: a press there asks for the
        /// panel instead of the lights.</summary>
        public bool IsEmptySwitch(Vector3i cell, string frame, int circumference)
            => List is { Picked: 0 } && frame == List.Frame
                && Step(new Vector3i(List.X, List.Y, List.Z), cell, circumference) == new Vector3i(0, 0, 0);

        /// <summary>Takes a list of the server. True when it belongs here and must not open the panel: it is about the switch
        /// whose lamps are pointed out, or a late answer to the last press.</summary>
        public bool Take(LightSwitchLamps list, double now)
        {
            if (List != null)
            {
                if (!SameSwitch(List, list))
                {
                    return false;
                }

                List = list;
                return true;
            }

            return _ended != null && SameSwitch(_ended, list) && now - _pressedAt < AnswerSeconds;
        }

        private static bool SameSwitch(LightSwitchLamps a, LightSwitchLamps b)
            => a.X == b.X && a.Y == b.Y && a.Z == b.Z && a.Frame == b.Frame;

        /// <summary>What a press does with the block at a cell. <paramref name="frame"/> is the parked ship the cell belongs to
        /// (empty: the world), <paramref name="isLamp"/> whether the block is a lamp a switch works.</summary>
        public LampAim AimAt(Vector3i cell, string frame, bool isLamp, int circumference)
        {
            if (List == null || !isLamp || frame != List.Frame)
            {
                return LampAim.None;
            }

            if (Find(cell, circumference) is { Picked: true })
            {
                return LampAim.Disconnect;
            }

            var step = Step(new Vector3i(List.X, List.Y, List.Z), cell, circumference);
            return !LightSwitchRules.InRange(step.X, step.Y, step.Z) ? LampAim.TooFar
                : List.Picked >= LightSwitchRules.MaxLamps ? LampAim.Full
                : LampAim.Connect;
        }

        /// <summary>A press on the lamp at a cell: the lamp to name in the intent.</summary>
        public NetSwitchLamp Press(Vector3i cell, int circumference, double now)
        {
            _pressedAt = now;
            return Find(cell, circumference) ?? new NetSwitchLamp { X = cell.X, Y = cell.Y, Z = cell.Z }; // hung since the last list
        }

        private NetSwitchLamp? Find(Vector3i cell, int circumference)
        {
            foreach (var lamp in List!.Lamps)
            {
                if (Step(new Vector3i(lamp.X, lamp.Y, lamp.Z), cell, circumference) == new Vector3i(0, 0, 0))
                {
                    return lamp;
                }
            }

            return null;
        }

        /// <summary>The step between two cells, the short way round a world's seams; aboard a ship there are none.</summary>
        private Vector3i Step(Vector3i from, Vector3i to, int circumference)
            => List!.Frame.Length > 0 || circumference <= 0
                ? new Vector3i(to.X - from.X, to.Y - from.Y, to.Z - from.Z)
                : new Vector3i(WorldConstants.WrapDeltaX(to.X - from.X, circumference), to.Y - from.Y,
                    WorldConstants.WrapDeltaZ(to.Z - from.Z, circumference));

        /// <summary>Whether the mode goes on: on foot in the same world, alive, no menu open, and the switch still there and not
        /// far away.</summary>
        public static bool GoesOn(bool onFoot, bool alive, bool menuOpen, bool switchThere, float distanceSquared)
            => onFoot && alive && !menuOpen && switchThere && distanceSquared <= LeaveDistance * LeaveDistance;

        /// <summary>The locale key of what a press does with the aimed lamp, or of why it does nothing.</summary>
        public static string PromptKey(LampAim aim) => aim switch
        {
            LampAim.Connect => "ui.light_switch.pick",
            LampAim.Disconnect => "ui.light_switch.drop",
            LampAim.Full => "srv.light_switch.full",
            LampAim.TooFar => "srv.light_switch.too_far",
            _ => string.Empty,
        };
    }
}
