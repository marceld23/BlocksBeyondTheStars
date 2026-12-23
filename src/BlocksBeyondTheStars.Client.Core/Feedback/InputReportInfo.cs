// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client.Feedback
{
    /// <summary>
    /// The input state a report was filed in (#4568). "My hotbar cycles by itself with the controller" could not be pinned
    /// down from a report: it said nothing about the pad, whether a control was stuck, or what had moved the hotbar. These
    /// keys answer that. Read when the form opens, before the player lets go of the pad to type. Plain values, filled by the
    /// client on the main thread.
    /// </summary>
    public sealed class InputReportInfo
    {
        /// <summary>Joystick names are cut after this many characters, and only this many pads are listed.</summary>
        public const int MaxNameLength = 80;

        public const int MaxPads = 4;

        /// <summary>The device the player used last (KeyboardMouse, Gamepad, Touch).</summary>
        public string Device { get; set; } = string.Empty;

        /// <summary>The connected joysticks by the name the system reports.</summary>
        public IReadOnlyList<string> Pads { get; set; } = Array.Empty<string>();

        /// <summary>The button names shown in hints (Xbox, PlayStation, Nintendo).</summary>
        public string Glyphs { get; set; } = string.Empty;

        /// <summary>The pad buttons (0–19) that were down.</summary>
        public IReadOnlyList<int> ButtonsDown { get; set; } = Array.Empty<int>();

        /// <summary>The raw axes, without a dead zone: a stick that never rests shows here.</summary>
        public float LeftX { get; set; }

        public float LeftY { get; set; }

        public float RightX { get; set; }

        public float RightY { get; set; }

        public float DpadX { get; set; }

        public float DpadY { get; set; }

        /// <summary>The Input Manager's one combined trigger axis.</summary>
        public float TriggerAxis { get; set; }

        /// <summary>The triggers read apart (<see cref="PadTriggers"/>), or null where the platform cannot.</summary>
        public float? LeftTrigger { get; set; }

        public float? RightTrigger { get; set; }

        /// <summary>The settings "mine and place on the triggers" and the stick dead zone.</summary>
        public bool TriggersMinePlace { get; set; }

        public float Deadzone { get; set; }

        /// <summary>The d-pad went once round the hotbar without a release and is ignored (<see cref="StuckDpadGuard"/>).</summary>
        public bool DpadStuck { get; set; }

        /// <summary>What moved the hotbar in the last <see cref="HotbarStepLog.WindowSeconds"/> seconds.</summary>
        public int WheelSteps { get; set; }

        public int DpadSteps { get; set; }

        public int TouchSteps { get; set; }

        /// <summary>Adds the <c>input</c> node to a report's diagnostic snapshot.</summary>
        public void WriteTo(IDictionary<string, object> reportJson)
        {
            if (reportJson == null)
            {
                return;
            }

            var pads = new List<string>();
            foreach (string name in Pads)
            {
                if (!string.IsNullOrEmpty(name) && pads.Count < MaxPads)
                {
                    pads.Add(name.Length > MaxNameLength ? name.Substring(0, MaxNameLength) : name);
                }
            }

            var node = new Dictionary<string, object>
            {
                ["device"] = Device,
                ["pads"] = pads,
                ["hotbarSteps"] = new Dictionary<string, object>
                {
                    ["wheel"] = WheelSteps,
                    ["dpad"] = DpadSteps,
                    ["touch"] = TouchSteps,
                },
            };
            if (pads.Count > 0)
            {
                node["glyphs"] = Glyphs;
                node["buttonsDown"] = new List<int>(ButtonsDown);
                node["leftStick"] = Pair(LeftX, LeftY);
                node["rightStick"] = Pair(RightX, RightY);
                node["dpad"] = Pair(DpadX, DpadY);
                node["dpadStuck"] = DpadStuck;
                node["triggerAxis"] = Round(TriggerAxis);
                node["triggersMinePlace"] = TriggersMinePlace;
                node["deadzone"] = Round(Deadzone);
                if (LeftTrigger.HasValue && RightTrigger.HasValue)
                {
                    node["triggers"] = Pair(LeftTrigger.Value, RightTrigger.Value);
                }
            }

            reportJson["input"] = node;
        }

        private static List<double> Pair(float a, float b) => new List<double> { Round(a), Round(b) };

        /// <summary>Two decimals, and never a value JSON has no word for.</summary>
        private static double Round(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0 : Math.Round(v, 2);
    }

    /// <summary>What can move the hotbar by a step.</summary>
    public enum HotbarStepSource
    {
        Wheel,
        Dpad,
        Touch,
    }

    /// <summary>Remembers what moved the hotbar lately, for a report (#4568): the mouse wheel, the pad's d-pad or the tablet's
    /// buttons. Holds the last <see cref="Capacity"/> steps and allocates nothing.</summary>
    public sealed class HotbarStepLog
    {
        /// <summary>How far back a report looks.</summary>
        public const float WindowSeconds = 30f;

        public const int Capacity = 64;

        private readonly float[] _at = new float[Capacity];
        private readonly HotbarStepSource[] _source = new HotbarStepSource[Capacity];
        private int _next;
        private int _count;

        /// <summary>One step at <paramref name="now"/> (seconds on a steady clock).</summary>
        public void Add(HotbarStepSource source, float now)
        {
            _at[_next] = now;
            _source[_next] = source;
            _next = (_next + 1) % Capacity;
            _count = Math.Min(_count + 1, Capacity);
        }

        /// <summary>The steps of <paramref name="source"/> in the last <see cref="WindowSeconds"/> seconds before
        /// <paramref name="now"/> (at most <see cref="Capacity"/>).</summary>
        public int CountOf(HotbarStepSource source, float now)
        {
            int n = 0;
            for (int i = 0; i < _count; i++)
            {
                if (_source[i] == source && now - _at[i] <= WindowSeconds)
                {
                    n++;
                }
            }

            return n;
        }
    }
}
