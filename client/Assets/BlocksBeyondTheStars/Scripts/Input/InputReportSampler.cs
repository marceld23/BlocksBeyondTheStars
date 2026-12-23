// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Feedback;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What a report says about the input (#4568): the pad, its raw axes and buttons, and what moved the hotbar lately
    /// (<see cref="InputReportInfo"/>). Read when the form opens, while the player still holds the pad.
    /// </summary>
    internal static class InputReportSampler
    {
        /// <summary>What moved the hotbar (<see cref="InputMap.HotbarScroll"/> writes it).</summary>
        internal static readonly HotbarStepLog Steps = new HotbarStepLog();

        /// <summary>The state as the last form opened; null before the first.</summary>
        internal static InputReportInfo Last { get; private set; }

        /// <summary>Reads the state now and keeps it as <see cref="Last"/>.</summary>
        internal static void Sample()
        {
            float now = Time.unscaledTime;
            var settings = GamepadInputSource.Settings;
            var info = new InputReportInfo
            {
                Device = InputMap.ActiveDevice.ToString(),
                Pads = Input.GetJoystickNames(),
                Glyphs = InputMap.PadGlyphs.ToString(),
                ButtonsDown = ButtonsDown(),
                TriggersMinePlace = settings != null && settings.PadTriggersMinePlace,
                WheelSteps = Steps.CountOf(HotbarStepSource.Wheel, now),
                DpadSteps = Steps.CountOf(HotbarStepSource.Dpad, now),
                TouchSteps = Steps.CountOf(HotbarStepSource.Touch, now),
            };
            GamepadInputSource.SampleRaw(info);
            Last = info;
        }

        private static List<int> ButtonsDown()
        {
            var down = new List<int>();
            for (var button = KeyCode.JoystickButton0; button <= KeyCode.JoystickButton19; button++)
            {
                if (Input.GetKey(button))
                {
                    down.Add(InputMap.PadButtonIndex(button));
                }
            }

            return down;
        }
    }
}
