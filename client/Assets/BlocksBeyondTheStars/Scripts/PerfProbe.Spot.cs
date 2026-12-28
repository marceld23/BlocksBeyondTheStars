// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using System.Globalization;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A chosen place for PerfProbe's outdoor phase and its sweep: <c>-perfAt x,y,z,yaw,pitch</c>. x, y, z = the block the feet stand
    /// in (whole numbers), yaw in degrees (0 = north, +Z; 90 = east, +X), pitch in degrees ABOVE the horizon (8 = a little up). Without
    /// it the phase looks for free ground near the spawn and keeps the view it finds. The view is held until the probe ends, so
    /// a touch of the mouse does not change the picture that is measured.
    /// </summary>
    public sealed partial class PerfProbe
    {
        private const float SpotStreamSeconds = 45f; // the most the chunks around a far spot may take after the usual wait

        /// <summary>The place from <c>-perfAt</c>; null without the flag, or when it cannot be read.</summary>
        private static (Vector3 Feet, float Yaw, float Up)? SpotFromArgs()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.FindIndex(args, a => string.Equals(a, "-perfAt", StringComparison.OrdinalIgnoreCase));
            if (at < 0 || at + 1 >= args.Length)
            {
                return null;
            }

            string[] parts = args[at + 1].Split(',');
            var v = new float[5];
            for (int i = 0; i < v.Length; i++)
            {
                if (parts.Length != v.Length || !float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]))
                {
                    Debug.LogWarning($"[PerfProbe] -perfAt '{args[at + 1]}' is not x,y,z,yaw,pitch — looking for a spot instead.");
                    return null;
                }
            }

            return (new Vector3(Mathf.Floor(v[0]) + 0.5f, v[1], Mathf.Floor(v[2]) + 0.5f), v[3], v[4]);
        }

        /// <summary>Puts the player onto the chosen place, turns him, and waits until the land around it is meshed.</summary>
        private IEnumerator StandAt(GameBootstrap boot, (Vector3 Feet, float Yaw, float Up) spot)
        {
            Debug.Log($"[PerfProbe] Outdoor phase: standing at {spot.Feet}, yaw {spot.Yaw:0}, {spot.Up:0} degrees up (-perfAt).");
            CrownWorkStats.Reset(); // the ring's tufts are built on arrival, before the phase is sampled: they get a line of their own
            boot.Network.SendAdminCommand("teleport_to_location", x: spot.Feet.x, y: spot.Feet.y, z: spot.Feet.z);
            StartCoroutine(HoldView(spot.Yaw, spot.Up));
            yield return new WaitForSecondsRealtime(OutdoorSettleSeconds);
            float until = Time.realtimeSinceStartup + SpotStreamSeconds;
            while ((boot.PendingMeshCount > 0 || boot.BuildsInFlight > 0 || boot.TimeSinceLastChunk < FillQuietSeconds) && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Debug.Log($"[PerfProbe] Arrival at the spot: {CrownWorkStats.Snapshot()}");
            _outdoorSpot = boot.PlayerPosition;
            if (Vector3.Distance(_outdoorSpot, spot.Feet) > SweepLeftBlocks)
            {
                Debug.LogWarning($"[PerfProbe] The player came to rest at {_outdoorSpot}, not at the spot: something stands there.");
            }
        }

        private static IEnumerator HoldView(float yaw, float up)
        {
            for (var player = FindAnyObjectByType<PlayerController>(); player != null;)
            {
                player.SetLookAngles(yaw, -up); // the game's pitch counts downward
                yield return null;
            }
        }
    }
}
