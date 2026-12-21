// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The flames the flame view draws, from one look at the world to the next (#4518). The view finds the burning cells
    /// a few times a second (<see cref="FlameRules.ScanInterval"/>); this keeps what it found between two looks and gives
    /// every flame its two moments: when it was <see cref="Flame.Born"/> — a flame that appears near the player grows in
    /// from that moment — and when it <see cref="Flame.Dies"/> — a flame whose cell stopped burning shrinks out instead
    /// of vanishing, and is forgotten once it is gone. The shader does the growing and shrinking from these two times, so
    /// the mesh is written again only when the set changed. Unity-free.
    /// </summary>
    public sealed class FlameTracker
    {
        /// <summary>A burning cell as one look at the world found it.</summary>
        public struct Source
        {
            public int X, Y, Z;        // the cell
            public FlameKind Kind;
            public sbyte Mount;        // a torch's or lantern's mount (PropShapes.LightMountOf), else -1
            public bool Slab;          // a campfire on its half-height form
            public int Tint;           // 0xRRGGBB of a dyed torch or lantern, 0 = the fire's own colours
            public float Distance;     // from the player, blocks
        }

        /// <summary>A flame being drawn.</summary>
        public struct Flame
        {
            public Source Source;
            public float Born;         // the flame clock when it began to grow
            public float Dies;         // the flame clock when it is gone; below 0 = it burns
            public bool Seen;
        }

        private readonly Dictionary<(int, int, int), Flame> _flames = new Dictionary<(int, int, int), Flame>();
        private readonly List<(int, int, int)> _scratch = new List<(int, int, int)>();

        /// <summary>How many flames are kept, the dying ones included.</summary>
        public int Count => _flames.Count;

        /// <summary>The flames, in no particular order.</summary>
        public IEnumerable<Flame> Flames => _flames.Values;

        /// <summary>Forgets every flame (a world change).</summary>
        public void Clear() => _flames.Clear();

        /// <summary>
        /// Takes one look at the world: <paramref name="sources"/> are the burning cells in reach, already cut to the
        /// preset's budget. <paramref name="settled"/> (the first look at a world, a capture) lets every new flame stand
        /// at full size at once. <paramref name="ended"/> gets the flames that began to die in this look (its cell
        /// stopped burning — or only left the reach or the budget; the caller tells them apart by the cell). Returns
        /// true when the set changed — a flame appeared, changed, began to die or is gone.
        /// </summary>
        public bool Update(IReadOnlyList<Source> sources, float now, bool settled = false, List<Source>? ended = null)
        {
            _scratch.Clear();
            foreach (var key in _flames.Keys)
            {
                _scratch.Add(key);
            }

            foreach (var key in _scratch)
            {
                var f = _flames[key];
                f.Seen = false;
                _flames[key] = f;
            }

            bool changed = false;
            for (int i = 0; i < sources.Count; i++)
            {
                changed |= See(sources[i], now, settled);
            }

            return Retire(now, ended) || changed;
        }

        /// <summary>One burning cell of this look: a new flame, a flame that goes on, or a dying one that was lit again.
        /// True when that changes what is drawn.</summary>
        private bool See(Source s, float now, bool settled)
        {
            var key = (s.X, s.Y, s.Z);
            if (!_flames.TryGetValue(key, out var f))
            {
                bool grows = !settled && s.Distance <= FlameRules.GrowWithin;
                _flames[key] = new Flame { Source = s, Born = grows ? now : now - FlameRules.GrowSeconds, Dies = -1f, Seen = true };
                return true;
            }

            bool changed = f.Source.Kind != s.Kind || f.Source.Mount != s.Mount || f.Source.Slab != s.Slab || f.Source.Tint != s.Tint;
            if (f.Dies >= 0f)
            {
                // Lit again while it was shrinking: it grows back from the size it has.
                float left = System.Math.Max(0f, f.Dies - now) / FlameRules.DieSeconds;
                f.Born = now - (FlameRules.GrowSeconds * System.Math.Min(1f, left));
                f.Dies = -1f;
                changed = true;
            }

            f.Source = s;
            f.Seen = true;
            _flames[key] = f;
            return changed;
        }

        /// <summary>The flames this look did not see (the keys taken before it, in <see cref="_scratch"/>): one that
        /// still burned begins to die, one whose time is up is gone. True when either happened.</summary>
        private bool Retire(float now, List<Source>? ended)
        {
            bool changed = false;
            foreach (var key in _scratch)
            {
                var f = _flames[key];
                if (f.Seen)
                {
                    continue;
                }

                if (f.Dies < 0f)
                {
                    f.Dies = now + FlameRules.DieSeconds;
                    _flames[key] = f;
                    ended?.Add(f.Source);
                    changed = true;
                }
                else if (now >= f.Dies)
                {
                    _flames.Remove(key);
                    changed = true;
                }
            }

            return changed;
        }
    }
}
