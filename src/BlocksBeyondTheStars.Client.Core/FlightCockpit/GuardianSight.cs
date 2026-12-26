// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.FlightCockpit
{
    /// <summary>
    /// The first-person flight view of a Guardian ship (#4676): no cockpit, but what its AI sees — a red display over the
    /// picture. The rules without Unity types: which ships have it, which things get brackets, what stands beside them, the
    /// running numbers at the edges and where there is room for them. Nothing here blinks: the only movements are scan
    /// lines that drift, a ring that turns slowly and digits that change <see cref="NumbersPerSecond"/> times a second.
    /// </summary>
    public static class GuardianSight
    {
        /// <summary>At most this many things in view get a bracket.</summary>
        public const int MaxBrackets = 8;

        /// <summary>How often the running numbers and the labels at the brackets change.</summary>
        public const float NumbersPerSecond = 4f;

        /// <summary>The scan lines' drift (HUD units a second, downward), their distance, and the ring's turn (degrees a second).</summary>
        public const float LineDrift = 9f, LinePitch = 6f, RingTurn = 7f;

        /// <summary>A Guardian ship by the catalogue's own rule — the server's too: its design belongs to the Guardian
        /// faction. Self-built ships have no catalogue entry and get the cockpit.</summary>
        public static bool IsGuardianShip(GameContent? content, string? shipType)
            => content != null && !string.IsNullOrEmpty(shipType)
               && content.GetShip(shipType!)?.Faction == ShipDefinition.FactionGuardian;

        /// <summary>Whether a thing in space gets a bracket: ships, stations, wrecks and asteroids — not loot, signals and holes.</summary>
        public static bool Marks(string? kind) => kind switch
        {
            "Asteroid" or "Wreck" or "SpaceStation" or "Drone" or "Ufo" or "Cruiser" or "BanditShip" or "HunterShuttle" or "EscapePod" => true,
            _ => false,
        };

        /// <summary>The line at a bracket: the distance and, for things that can break, the hull that is left.</summary>
        public static string Label(float distance, float hull, float hullMax, string? kmFormat)
        {
            string text = SpaceDistance.Label((int)Math.Round(Math.Max(0f, distance)), kmFormat);
            int percent = CockpitReadout.Percent(hull, hullMax);
            return percent == CockpitReadout.None ? text : text + " · " + percent.ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";
        }
    }

    /// <summary>The nearest few things in view, nearest first. One instance is reused; nothing is allocated per frame.</summary>
    public sealed class GuardianSightTargets
    {
        private readonly int[] _ids = new int[GuardianSight.MaxBrackets];
        private readonly float[] _distances = new float[GuardianSight.MaxBrackets];

        public int Count { get; private set; }

        /// <summary>The caller's number of the thing in place <paramref name="i"/>.</summary>
        public int this[int i] => _ids[i];

        public void Clear() => Count = 0;

        public void Offer(int id, float distance)
        {
            if (float.IsNaN(distance) || distance < 0f || (Count == _ids.Length && distance >= _distances[Count - 1]))
            {
                return;
            }

            int at = Count < _ids.Length ? Count++ : Count - 1;
            while (at > 0 && _distances[at - 1] > distance)
            {
                _distances[at] = _distances[at - 1];
                _ids[at] = _ids[at - 1];
                at--;
            }

            _distances[at] = distance;
            _ids[at] = id;
        }
    }

    /// <summary>The columns of running numbers at the picture's edges: six characters a row, hexadecimal, so it reads as a
    /// machine's memory and nobody looks for a meaning. Rows move up by one with every step.</summary>
    public static class GuardianNumbers
    {
        public const int Columns = 6;

        /// <summary>Room for <paramref name="rows"/> rows with their line breaks.</summary>
        public static int Length(int rows) => rows <= 0 ? 0 : (rows * (Columns + 1)) - 1;

        /// <summary>Writes the rows of step <paramref name="step"/> into <paramref name="buffer"/>; <paramref name="salt"/>
        /// tells the two edges apart. Returns the characters written.</summary>
        public static int Fill(char[] buffer, int rows, int step, int salt)
        {
            int at = 0;
            for (int row = 0; row < rows && at + Columns <= buffer.Length; row++)
            {
                if (row > 0)
                {
                    buffer[at++] = '\n';
                    if (at + Columns > buffer.Length)
                    {
                        break;
                    }
                }

                uint value = Scramble((uint)(step + row) * 2654435761u ^ (uint)salt * 40503u);
                for (int c = 0; c < Columns; c++)
                {
                    buffer[at++] = c == 2 ? ' ' : "0123456789ABCDEF"[(int)((value >> (c * 4)) & 15u)];
                }
            }

            return at;
        }

        private static uint Scramble(uint x)
        {
            x ^= x >> 15;
            x *= 2246822519u;
            x ^= x >> 13;
            x *= 3266489917u;
            return x ^ (x >> 16);
        }
    }

    /// <summary>Where the running numbers fit: the tallest stretch of a slim strip along the edge that no HUD element uses.</summary>
    public static class GuardianSightLayout
    {
        public const float ColumnW = 62f, ColumnInset = 18f, RowH = 17f, MinH = 90f, MaxH = 272f, Gap = 12f;

        /// <summary>The column at the left or right edge of a canvas; an empty rectangle when no stretch is tall enough.</summary>
        public static HudRect Column(float canvasW, float canvasH, bool right, IReadOnlyList<HudRect> taken)
        {
            float x = right ? canvasW - ColumnInset - ColumnW : ColumnInset;
            float bestTop = 0f, bestH = 0f, from = Gap;
            while (from < canvasH - Gap)
            {
                // The first thing below "from" over these columns ends the stretch; the next one starts under it.
                float until = canvasH - Gap, next = canvasH;
                for (int i = 0; i < taken.Count; i++)
                {
                    var r = taken[i];
                    if (r.OverlapsX(x - Gap, x + ColumnW + Gap) && r.Bottom + Gap > from && r.Y - Gap < until)
                    {
                        until = r.Y - Gap;
                        next = r.Bottom + Gap;
                    }
                }

                if (until - from > bestH)
                {
                    bestTop = from;
                    bestH = until - from;
                }

                from = Math.Max(from + 0.01f, next);
            }

            if (bestH < MinH)
            {
                return default;
            }

            float h = Math.Min(MaxH, bestH);
            return new HudRect(x, bestTop + ((bestH - h) / 2f), ColumnW, h);
        }

        public static int Rows(HudRect column) => (int)(column.H / RowH);
    }
}
