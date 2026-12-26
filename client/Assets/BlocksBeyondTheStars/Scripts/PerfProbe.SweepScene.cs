// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What keeps the scene of PerfProbe's sweep still, and the table of costs at its end. A sweep runs for minutes: without this
    /// it started to rain, night fell, and a creature killed the player, so that later parts were measured in the ship's cabin.
    /// Only the sweep is held; the outdoor phase before it stays comparable with older runs.
    /// </summary>
    public sealed partial class PerfProbe
    {
        private const float SweepLeftBlocks = 4f; // a player this far from the spot sees another picture

        private List<SweepPlan.Cost> _sweepCosts = new List<SweepPlan.Cost>();

        /// <summary>One line of the cost table in the JSON file.</summary>
        [Serializable]
        private sealed class SweepCostRow
        {
            public string part;
            public int rounds;
            public float gpuSavingMs, gpuSavingMinMs, gpuSavingMaxMs, mainSavingMs;
            public bool withinNoise;
        }

        /// <summary>Clear weather, one hour of the day and a player nobody harms, on the server and in the picture.</summary>
        private sealed class SweepScene
        {
            private const float Hour = 0.4f;
            private const string HourText = "0.4";
            private const string GodOn = "@srv.admin.god_on", GodOff = "@srv.admin.god_off";

            private readonly GameBootstrap _boot;
            private readonly Vector3 _spot;
            private bool? _unharmed; // what the server answered last; null = nothing yet

            public SweepScene(GameBootstrap boot, Vector3 spot)
            {
                _boot = boot;
                _spot = spot;
            }

            public bool PlayerLeft { get; private set; }

            public IEnumerator Hold()
            {
                _boot.Network.ServerMessageReceived += OnServerMessage;
                _boot.Network.SendAdminCommand("set_weather", stringArg: "clear");
                _boot.Network.SendAdminCommand("set_time", stringArg: HourText);
                _boot.Network.SendAdminCommand("godmode");
                _boot.SetCaptureEnvironment(Hour, "clear");
                yield return new WaitForSecondsRealtime(1f);
                if (_unharmed == false)
                {
                    _boot.Network.SendAdminCommand("godmode"); // a toggle the save keeps: an aborted sweep had left it on
                }

                _boot.RequestCaptureSnap(); // wet ground and clouds would else drift through the first samples
                yield return new WaitForSecondsRealtime(2f);
                _boot.ShowMessage(string.Empty); // the answers would stand in the picture as toasts
                if (_unharmed != true)
                {
                    Debug.LogWarning("[PerfProbe] Sweep: the server did not take godmode; a creature can end the run.");
                }
            }

            /// <summary>The hour again: the server's clock runs on under the pinned picture, and its night brings creatures.</summary>
            public IEnumerator NextRound()
            {
                _boot.Network.SendAdminCommand("set_time", stringArg: HourText);
                yield return new WaitForSecondsRealtime(1f);
                _boot.ShowMessage(string.Empty);
            }

            /// <summary>After every sample: whether it was still taken at the spot.</summary>
            public bool StillThere()
            {
                PlayerLeft = PlayerLeft || Vector3.Distance(_boot.PlayerPosition, _spot) > SweepLeftBlocks;
                return !PlayerLeft;
            }

            public IEnumerator Release()
            {
                if (_unharmed == true)
                {
                    _boot.Network.SendAdminCommand("godmode");
                    yield return new WaitForSecondsRealtime(0.5f); // on its way before the game quits
                }

                _boot.Network.ServerMessageReceived -= OnServerMessage;
                _boot.ShowMessage(string.Empty);
            }

            private void OnServerMessage(ServerMessage m)
                => _unharmed = m.Text == GodOn ? true : m.Text == GodOff ? false : _unharmed;
        }

        /// <summary>The cost table for the log, the text file and the JSON file; nothing without a sweep.</summary>
        private void ReportSweep(ProbeResult result, StringBuilder txt)
        {
            if (_sweepCosts.Count == 0)
            {
                return;
            }

            result.sweepCosts = _sweepCosts.ConvertAll(c => new SweepCostRow
            {
                part = c.Part,
                rounds = c.Rounds,
                gpuSavingMs = c.GpuMs,
                gpuSavingMinMs = c.GpuMinMs,
                gpuSavingMaxMs = c.GpuMaxMs,
                mainSavingMs = c.MainMs,
                withinNoise = c.WithinNoise,
            }).ToArray();

            float least = float.MaxValue, most = 0f;
            foreach (var phase in result.phases)
            {
                if (phase.name == SweepBase)
                {
                    least = Mathf.Min(least, phase.gpuP50Ms);
                    most = Mathf.Max(most, phase.gpuP50Ms);
                }
            }

            txt.AppendLine($"Sweep: what a frame saves without a part, in ms (the whole picture took {least:0.00} to {most:0.00} ms on the GPU)");
            txt.AppendLine($"  {"part",-34} {"rounds",6} {"GPU",7} {"least",7} {"most",7} {"main",7}");
            foreach (var c in _sweepCosts)
            {
                string note = c.Rounds == 0 ? "  no GPU time" : c.WithinNoise ? "  within noise" : string.Empty;
                txt.AppendLine($"  {c.Part,-34} {c.Rounds,6} {c.GpuMs,7:0.00} {c.GpuMinMs,7:0.00} {c.GpuMaxMs,7:0.00} {c.MainMs,7:0.00}{note}");
            }
        }
    }
}
