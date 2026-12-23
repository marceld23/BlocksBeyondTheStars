// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
#if (UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN) && !UNITY_WEBGL
using System.Runtime.InteropServices;
using UnityEngine;
#endif

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The two triggers of an Xbox pad, read apart (#4571). The legacy Input Manager has them only as one combined axis whose
    /// sign tells the sides apart — and a wrong sign swaps mine and place, which is how Justus' left trigger came to drill.
    /// XInput names them, so on Windows (and a Windows build under Proton) it decides; elsewhere, and for a pad XInput does not
    /// know, the combined axis stays (<see cref="PadTriggers"/>). Every error is swallowed: a missing library just means "no".
    /// </summary>
    internal static class XInputTriggers
    {
#if (UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN) && !UNITY_WEBGL
        private const int MaxPads = 4;

        // Asking an EMPTY slot is slow (Windows looks for new hardware), so only known pads are read every frame.
        private const float RescanSeconds = 2f;

        [StructLayout(LayoutKind.Sequential)]
        private struct State
        {
            public uint Packet;
            public ushort Buttons;
            public byte LeftTrigger;
            public byte RightTrigger;
            public short LeftX;
            public short LeftY;
            public short RightX;
            public short RightY;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        private static extern uint GetState14(uint userIndex, out State state);

        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
        private static extern uint GetState910(uint userIndex, out State state);

        /// <summary>0 = xinput1_4, 1 = xinput9_1_0, 2 = none found.</summary>
        private static int _api;
        private static readonly bool[] Connected = new bool[MaxPads];
        private static float _rescanAt = -1f;
#endif

        /// <summary>The strongest pull of each trigger over the connected pads, 0..1. False when XInput knows no pad.</summary>
        public static bool TryRead(out float left, out float right)
        {
            left = 0f;
            right = 0f;
#if (UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN) && !UNITY_WEBGL
            float now = Time.unscaledTime;
            bool rescan = now >= _rescanAt;
            if (rescan)
            {
                _rescanAt = now + RescanSeconds;
            }

            bool any = false;
            for (int i = 0; i < MaxPads && _api < 2; i++)
            {
                if (!rescan && !Connected[i])
                {
                    continue;
                }

                Connected[i] = Read((uint)i, out var state);
                if (Connected[i])
                {
                    any = true;
                    left = Math.Max(left, state.LeftTrigger / 255f);
                    right = Math.Max(right, state.RightTrigger / 255f);
                }
            }

            return any;
#else
            return false;
#endif
        }

#if (UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN) && !UNITY_WEBGL
        private static bool Read(uint index, out State state)
        {
            state = default;
            while (_api < 2)
            {
                try
                {
                    uint result = _api == 0 ? GetState14(index, out state) : GetState910(index, out state);
                    return result == 0; // ERROR_SUCCESS; an empty slot answers "device not connected"
                }
                catch (DllNotFoundException)
                {
                    _api++;
                }
                catch (EntryPointNotFoundException)
                {
                    _api++;
                }
                catch (Exception)
                {
                    _api = 2; // anything else: leave it to the combined axis for this session
                }
            }

            return false;
        }
#endif
    }
}
