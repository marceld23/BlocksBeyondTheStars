// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>How a critter moves through the world — picks its motion model in the client's <c>MicroFaunaView</c>.</summary>
    public enum CritterMotion
    {
        /// <summary>Airborne flutter and bob above the ground (butterflies, flies, fireflies …).</summary>
        Fly,

        /// <summary>Hugs the surface, slow wander (beetles, worms, snails …).</summary>
        Crawl,

        /// <summary>Stays inside a water volume, schools and darts (small fish, tadpoles …).</summary>
        Swim,

        /// <summary>Mostly still, clinging near a cave ceiling with a faint glow (glow-worms).</summary>
        Cling,

        /// <summary>Parabolic ground hops with pauses (ash hoppers, frogs …).</summary>
        Hop,

        /// <summary>Very slow airborne float with a strong bob — balloon and spore feel (gas-bags …).</summary>
        Drift,

        /// <summary>#4149: runs on the water's surface, never under it (the pond strider).</summary>
        Skate,

        /// <summary>#4149: walks a floor — the bed under water, or the land beside it (crab, shrimp, starfish).</summary>
        BedCrawl,

        /// <summary>#4149: in the water, rises in pulses and sinks slowly (jellyfish).</summary>
        Pulse,
    }

    /// <summary>When a critter is active in the open across the day/night cycle. The glowing kinds of the water also live in
    /// its dark places at any hour (<see cref="MicroFaunaWater"/>).</summary>
    public enum CritterTime
    {
        Day,
        Night,
        Any,
    }

    /// <summary>The body a kind is drawn as (#3933, the client's <c>CritterBodies</c>): a handful of boxes and plates in the
    /// kind's colours. <see cref="None"/> = the kind is a LIGHT and stays a glowing sprite.</summary>
    public enum CritterBuild
    {
        None,
        Moth,
        Buzzer,
        Dragonfly,
        Beetle,
        Ant,
        Spider,
        Crawler,
        Snail,
        Fish,
        Hopper,
        Balloon,
        Fluff,
        Scorpion,
        Lizard,
        Frog,
        CapWalker,
        Jelly,
        Seahorse,
        Shrimp,
        Eel,
        Puffer,
        Ray,
        Crab,
        Star,

        /// <summary>#4271: the honey orb — a small faceted ball of light with a band round it, no wings. A body, not a
        /// light: it carries its glow in its colours.</summary>
        Orb,
    }

    /// <summary>
    /// One kind of micro-fauna ("Kleinstlebewesen"): a tiny, purely cosmetic critter that makes a planet feel alive. The
    /// data here is Unity-free so the headless tests pin it; the client turns the palette into colours and the build into a
    /// mesh. Critters never attack and are not synced between players.
    /// </summary>
    public sealed class CritterSpec
    {
        public CritterSpec(string key, int tile, CritterMotion motion, CritterTime time, bool glow, float size, float speed,
            bool groups, CritterBuild build, int[] palette, bool nearWater = false, bool dense = false)
        {
            Key = key;
            Tile = tile;
            Motion = motion;
            Time = time;
            Glow = glow;
            Size = size;
            Speed = speed;
            Groups = groups;
            Build = build;
            Palette = palette;
            NearWater = nearWater;
            Dense = dense;
        }

        /// <summary>The kind's key — the scan subject (<c>ui.scan.subject.&lt;key&gt;</c>) and its entry in the shared
        /// <c>MicroFaunaCatalog</c> the server validates scans against.</summary>
        public string Key { get; }

        /// <summary>The kind's place in the client's sprite atlas (<see cref="MicroFaunaKinds.AtlasColumns"/> wide).</summary>
        public int Tile { get; }

        public CritterMotion Motion { get; }

        public CritterTime Time { get; }

        /// <summary>The kind gives light: a sprite kind is drawn additively, a body carries the glow in its colours.</summary>
        public bool Glow { get; }

        /// <summary>World-space half-extent of the critter (about 0.06 … 0.30 blocks).</summary>
        public float Size { get; }

        /// <summary>Cruise speed in blocks per second.</summary>
        public float Speed { get; }

        /// <summary>Tends to appear in swarms and schools rather than singly.</summary>
        public bool Groups { get; }

        /// <summary>The body the kind is drawn as; <see cref="CritterBuild.None"/> for a light.</summary>
        public CritterBuild Build { get; }

        /// <summary>The kind's colours as 0xRRGGBB (sRGB); each individual picks a mix of two.</summary>
        public IReadOnlyList<int> Palette { get; }

        /// <summary>#4148: appears at the edge of a pond when one is in reach, not anywhere in the ring round the player.</summary>
        public bool NearWater { get; }

        /// <summary>#4148: flies as one tight cloud (gnats).</summary>
        public bool Dense { get; }

        /// <summary>True for a kind that lives in the water — it comes from a water roster and moves by a water motion.
        /// The crab walks the beach too (<see cref="CritterMotion.BedCrawl"/> covers both floors).</summary>
        public bool Aquatic => Motion is CritterMotion.Swim or CritterMotion.Skate or CritterMotion.Pulse or CritterMotion.BedCrawl;
    }

    /// <summary>
    /// The fixed catalogue of micro-fauna kinds. The order is part of the contract: every world rolls which kinds it hosts by
    /// a kind's place in this list (the client's <c>MicroFaunaView.RefreshPlanetSeed</c>), so the first
    /// <see cref="LegacyCount"/> kinds keep their places and new kinds are appended. Keep the keys in step with the shared
    /// <c>MicroFaunaCatalog</c> (a test compares the two sets).
    /// </summary>
    public static class MicroFaunaKinds
    {
        /// <summary>The kinds that existed before #4148/#4149 — their places and atlas tiles are fixed.</summary>
        public const int LegacyCount = 28;

        /// <summary>The sprite atlas grid (#4150: 8 × 8 = 64 tiles, it was 6 × 5).</summary>
        public const int AtlasColumns = 8;

        /// <summary>See <see cref="AtlasColumns"/>.</summary>
        public const int AtlasRows = 8;

        public static IReadOnlyList<CritterSpec> All { get; } = Build();

        private static readonly Dictionary<string, int> IndexByKey = BuildIndex();

        /// <summary>The place of a kind in <see cref="All"/>, or -1 for an unknown key.</summary>
        public static int Index(string? key) => key != null && IndexByKey.TryGetValue(key, out int i) ? i : -1;

        /// <summary>True for the kinds every world hosts whatever its roll: the aquatic and cave kinds of the first
        /// <see cref="LegacyCount"/>, so no pond and no cave ends up empty. No random number is drawn for them — that keeps
        /// the established per-world rolls of the other kinds where they were.</summary>
        public static bool AlwaysHosted(int index)
            => index >= 0 && index < LegacyCount
               && All[index].Motion is CritterMotion.Swim or CritterMotion.Skate or CritterMotion.Cling;

        private static Dictionary<string, int> BuildIndex()
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < All.Count; i++)
            {
                d[All[i].Key] = i;
            }

            return d;
        }

        private static CritterSpec[] Build()
        {
            var list = new List<CritterSpec>(64);
            AddClassic(list);
            AddAlien(list);
            AddSurface(list);
            AddWater(list);
            AddHoney(list);
            return list.ToArray();
        }

        // The first 17: the everyday kinds of air, ground, water and cave.
        private static void AddClassic(List<CritterSpec> l)
        {
            l.Add(new CritterSpec("butterfly", 0, CritterMotion.Fly, CritterTime.Day, false, 0.26f, 1.9f, true, CritterBuild.Moth,
                new[] { 0xF2A33C, 0x4C7BD9, 0xE25C8A, 0xF2D24C, 0x8E5BD9, 0xE8714C }));
            l.Add(new CritterSpec("bee", 4, CritterMotion.Fly, CritterTime.Day, false, 0.14f, 2.4f, true, CritterBuild.Buzzer,
                new[] { 0xF2C541, 0xE8A93C }));
            l.Add(new CritterSpec("dragonfly", 5, CritterMotion.Fly, CritterTime.Day, false, 0.28f, 3.2f, false, CritterBuild.Dragonfly,
                new[] { 0x4CC6C2, 0x6CD24C, 0x4C92E8 }, nearWater: true));
            l.Add(new CritterSpec("fly", 3, CritterMotion.Fly, CritterTime.Day, false, 0.10f, 2.2f, true, CritterBuild.Buzzer,
                new[] { 0x2C2E33, 0x3A3D44 }));
            l.Add(new CritterSpec("moth", 1, CritterMotion.Fly, CritterTime.Night, false, 0.22f, 1.7f, false, CritterBuild.Moth,
                new[] { 0xC9BBA0, 0x9E907A, 0xB7A98C }));
            l.Add(new CritterSpec("firefly", 2, CritterMotion.Fly, CritterTime.Night, true, 0.12f, 1.3f, true, CritterBuild.None,
                new[] { 0xE9F27A, 0xC8F26A }));
            l.Add(new CritterSpec("beetle", 6, CritterMotion.Crawl, CritterTime.Any, false, 0.16f, 0.7f, false, CritterBuild.Beetle,
                new[] { 0x2E2622, 0x3A4A2E, 0x5B3A2E }));
            l.Add(new CritterSpec("ant", 7, CritterMotion.Crawl, CritterTime.Any, false, 0.08f, 0.9f, true, CritterBuild.Ant,
                new[] { 0x2A211C, 0x4A2A1C }));
            l.Add(new CritterSpec("caterpillar", 8, CritterMotion.Crawl, CritterTime.Day, false, 0.14f, 0.45f, false, CritterBuild.Crawler,
                new[] { 0x7AC24C, 0xC2A24C, 0x4CB0C2 }));
            l.Add(new CritterSpec("worm", 9, CritterMotion.Crawl, CritterTime.Any, false, 0.12f, 0.5f, false, CritterBuild.Crawler,
                new[] { 0xD08C8C, 0xB07A6A }));
            l.Add(new CritterSpec("snail", 10, CritterMotion.Crawl, CritterTime.Any, false, 0.16f, 0.35f, false, CritterBuild.Snail,
                new[] { 0xB29A6A, 0x9A7A5A }));
            l.Add(new CritterSpec("spider", 11, CritterMotion.Crawl, CritterTime.Any, false, 0.14f, 1.0f, false, CritterBuild.Spider,
                new[] { 0x24201E, 0x3A2A24 }));
            l.Add(new CritterSpec("fish", 12, CritterMotion.Swim, CritterTime.Any, false, 0.18f, 2.0f, true, CritterBuild.Fish,
                new[] { 0xE2904C, 0x4CA6E2, 0xE2C84C, 0xD24C6A }));
            l.Add(new CritterSpec("tadpole", 13, CritterMotion.Swim, CritterTime.Any, false, 0.10f, 1.4f, true, CritterBuild.Fish,
                new[] { 0x2E2A26, 0x3A352E }));
            l.Add(new CritterSpec("waterbeetle", 14, CritterMotion.Swim, CritterTime.Any, false, 0.14f, 1.6f, false, CritterBuild.Beetle,
                new[] { 0x243028, 0x2E3A30 }));
            // #4149: the pond strider runs ON the water now (it swam inside it).
            l.Add(new CritterSpec("strider", 15, CritterMotion.Skate, CritterTime.Any, false, 0.14f, 1.8f, true, CritterBuild.Spider,
                new[] { 0x2A2622, 0x3A322A }));
            l.Add(new CritterSpec("glowworm", 16, CritterMotion.Cling, CritterTime.Night, true, 0.12f, 0.0f, true, CritterBuild.None,
                new[] { 0x6CF2C8, 0x8CF29A, 0x6CC8F2 }));
        }

        // The alien kinds of the exotic worlds (#725). The wisp uses tile 28, which has no bundled sprite on purpose: the
        // atlas paints its radial glow, and the near-white palette lets the per-world hue own the colour (#752).
        private static void AddAlien(List<CritterSpec> l)
        {
            l.Add(new CritterSpec("prismwing", 17, CritterMotion.Fly, CritterTime.Day, true, 0.24f, 1.6f, true, CritterBuild.Moth,
                new[] { 0x6CE8F2, 0xE86CF2, 0x9A6CF2, 0x6CF2B8 }));
            l.Add(new CritterSpec("crystalbeetle", 18, CritterMotion.Crawl, CritterTime.Any, false, 0.16f, 0.6f, false, CritterBuild.Beetle,
                new[] { 0x7AE2E8, 0xE87AD0, 0xA88AF0, 0x8AF0C8 }));
            l.Add(new CritterSpec("embermite", 19, CritterMotion.Hop, CritterTime.Night, true, 0.10f, 1.2f, true, CritterBuild.None,
                new[] { 0xF2914C, 0xF25C3C, 0xF2C44C }));
            l.Add(new CritterSpec("ashhopper", 20, CritterMotion.Hop, CritterTime.Day, false, 0.14f, 1.6f, false, CritterBuild.Hopper,
                new[] { 0x8A8580, 0xA89A80, 0x6A6660 }));
            l.Add(new CritterSpec("frostmite", 21, CritterMotion.Crawl, CritterTime.Any, false, 0.09f, 0.5f, true, CritterBuild.Beetle,
                new[] { 0xCFE4F2, 0xE8F0F6, 0xA8C8E2 }));
            l.Add(new CritterSpec("gasbag", 22, CritterMotion.Drift, CritterTime.Any, false, 0.22f, 0.4f, true, CritterBuild.Balloon,
                new[] { 0xC8A8E8, 0x9AD8D2, 0xE8A8C4, 0xB8D89A }));
            l.Add(new CritterSpec("sporedrifter", 23, CritterMotion.Drift, CritterTime.Night, true, 0.13f, 0.3f, true, CritterBuild.None,
                new[] { 0xA8F26A, 0x6AF2C4, 0xC4F26A }));
            l.Add(new CritterSpec("wisp", 28, CritterMotion.Drift, CritterTime.Any, true, 0.14f, 0.6f, false, CritterBuild.None,
                new[] { 0xF2F0E4 }));
            l.Add(new CritterSpec("sandskimmer", 25, CritterMotion.Fly, CritterTime.Day, false, 0.16f, 3.4f, true, CritterBuild.Buzzer,
                new[] { 0xD2B27A, 0xC29A5A, 0xE2C48A }));
            l.Add(new CritterSpec("glowplankton", 26, CritterMotion.Swim, CritterTime.Night, true, 0.09f, 0.8f, true, CritterBuild.None,
                new[] { 0x6AE8F2, 0x8AF2C8, 0x6AC0F2 }));
            l.Add(new CritterSpec("cavemoth", 27, CritterMotion.Fly, CritterTime.Any, false, 0.20f, 1.5f, false, CritterBuild.Moth,
                new[] { 0xB0A8C2, 0x9A94A8, 0xC2BCD0 }));
        }

        // #4148: fifteen more kinds of the land and the air.
        private static void AddSurface(List<CritterSpec> l)
        {
            l.Add(new CritterSpec("ladybug", 30, CritterMotion.Crawl, CritterTime.Day, false, 0.10f, 0.6f, false, CritterBuild.Beetle,
                new[] { 0xE0392B, 0xF28C28, 0xF2C230 }));
            l.Add(new CritterSpec("grasshopper", 31, CritterMotion.Hop, CritterTime.Day, false, 0.14f, 1.5f, false, CritterBuild.Hopper,
                new[] { 0x7CB84A, 0xA6B24A, 0xC2A66A }));
            l.Add(new CritterSpec("gnat", 32, CritterMotion.Fly, CritterTime.Any, false, 0.06f, 1.6f, true, CritterBuild.Buzzer,
                new[] { 0x3A3A3A, 0x5A5148 }, nearWater: true, dense: true));
            l.Add(new CritterSpec("fluffseed", 33, CritterMotion.Drift, CritterTime.Day, false, 0.12f, 0.35f, true, CritterBuild.Fluff,
                new[] { 0xF4F1E6, 0xEDE3C2 }));
            l.Add(new CritterSpec("scarab", 34, CritterMotion.Crawl, CritterTime.Any, false, 0.17f, 0.6f, false, CritterBuild.Beetle,
                new[] { 0x2E8C7A, 0x9A6B2E, 0x2A3550 }));
            l.Add(new CritterSpec("sandscorpion", 35, CritterMotion.Crawl, CritterTime.Night, false, 0.16f, 0.8f, false, CritterBuild.Scorpion,
                new[] { 0xC8A96A, 0xB8843A, 0x8A6A40 }));
            l.Add(new CritterSpec("gecko", 36, CritterMotion.Crawl, CritterTime.Any, false, 0.18f, 1.3f, false, CritterBuild.Lizard,
                new[] { 0x6BB86A, 0xC9B37A, 0x4FB0A0, 0xE0943C }));
            l.Add(new CritterSpec("frog", 37, CritterMotion.Hop, CritterTime.Any, false, 0.15f, 1.3f, false, CritterBuild.Frog,
                new[] { 0x5FAF4A, 0x8A9A3A, 0x8A6A3A, 0x3FA88A }, nearWater: true));
            l.Add(new CritterSpec("sporeling", 38, CritterMotion.Crawl, CritterTime.Any, false, 0.15f, 0.4f, true, CritterBuild.CapWalker,
                new[] { 0xB48AE0, 0x6AC8B8, 0xE8A05A, 0xD86A8A }));
            l.Add(new CritterSpec("snowflea", 39, CritterMotion.Hop, CritterTime.Any, false, 0.07f, 1.0f, true, CritterBuild.Hopper,
                new[] { 0xEAF2F8, 0xC4DCEC }));
            l.Add(new CritterSpec("frostwing", 40, CritterMotion.Fly, CritterTime.Any, false, 0.20f, 1.4f, false, CritterBuild.Moth,
                new[] { 0xBFE0F2, 0xEEF6FA, 0xCFCBEA }));
            l.Add(new CritterSpec("cinderfly", 41, CritterMotion.Fly, CritterTime.Any, true, 0.09f, 2.0f, true, CritterBuild.Buzzer,
                new[] { 0xF28A3C, 0xF2553C, 0xF2C24C }));
            l.Add(new CritterSpec("embersnail", 42, CritterMotion.Crawl, CritterTime.Any, true, 0.16f, 0.25f, false, CritterBuild.Snail,
                new[] { 0xF26A3C, 0xF2A03C }));
            l.Add(new CritterSpec("shardhopper", 43, CritterMotion.Hop, CritterTime.Any, true, 0.12f, 1.4f, false, CritterBuild.Hopper,
                new[] { 0x7AE2E8, 0xE87AD0, 0xA88AF0 }));
            l.Add(new CritterSpec("glimmerworm", 44, CritterMotion.Crawl, CritterTime.Any, true, 0.13f, 0.45f, false, CritterBuild.Crawler,
                new[] { 0x5AF2D0, 0xF25AD0, 0xB8F25A }));
        }

        // #4149: twelve more kinds of the water — the open water, the dark and the bed.
        private static void AddWater(List<CritterSpec> l)
        {
            l.Add(new CritterSpec("jellyfish", 45, CritterMotion.Pulse, CritterTime.Any, false, 0.20f, 0.35f, true, CritterBuild.Jelly,
                new[] { 0xF2B8D8, 0xC8B8F2, 0xB8DCF2, 0xF2E6D8 }));
            l.Add(new CritterSpec("glowjelly", 46, CritterMotion.Pulse, CritterTime.Any, true, 0.18f, 0.3f, true, CritterBuild.Jelly,
                new[] { 0x6AE8F2, 0xA88AF2, 0x8AF2C8 }));
            l.Add(new CritterSpec("seahorse", 47, CritterMotion.Swim, CritterTime.Any, false, 0.16f, 0.5f, false, CritterBuild.Seahorse,
                new[] { 0xF2D24C, 0xF2944C, 0xE87AA8, 0x4CC6B0 }));
            l.Add(new CritterSpec("reeffish", 48, CritterMotion.Swim, CritterTime.Any, false, 0.16f, 2.2f, true, CritterBuild.Fish,
                new[] { 0xF2553C, 0xF2C230, 0x3C8CF2, 0xF27AC8, 0x3CC8A0 }));
            l.Add(new CritterSpec("krill", 49, CritterMotion.Swim, CritterTime.Any, false, 0.06f, 1.2f, true, CritterBuild.Shrimp,
                new[] { 0xF2A08C, 0xF2C0A8 }, dense: true));
            l.Add(new CritterSpec("shrimp", 50, CritterMotion.BedCrawl, CritterTime.Any, false, 0.10f, 0.9f, false, CritterBuild.Shrimp,
                new[] { 0xF28C6A, 0xE8B89A, 0xD8563C }));
            l.Add(new CritterSpec("eel", 51, CritterMotion.Swim, CritterTime.Any, false, 0.24f, 1.3f, false, CritterBuild.Eel,
                new[] { 0x6A7A3A, 0x4A5A4A, 0xA89A6A }));
            l.Add(new CritterSpec("lanternfish", 52, CritterMotion.Swim, CritterTime.Any, true, 0.15f, 1.2f, false, CritterBuild.Fish,
                new[] { 0x6AE8F2, 0xF2E86A, 0x8AF2A8 }));
            l.Add(new CritterSpec("puffer", 53, CritterMotion.Swim, CritterTime.Any, false, 0.20f, 0.7f, false, CritterBuild.Puffer,
                new[] { 0xE8D25A, 0xD8C08A, 0x8AD2C8 }));
            l.Add(new CritterSpec("ray", 54, CritterMotion.Swim, CritterTime.Any, false, 0.30f, 1.1f, false, CritterBuild.Ray,
                new[] { 0x5A6A8A, 0xB8A888, 0x4A5670 }));
            l.Add(new CritterSpec("crab", 55, CritterMotion.BedCrawl, CritterTime.Any, false, 0.16f, 0.9f, false, CritterBuild.Crab,
                new[] { 0xD2553C, 0xE8943C, 0x4C7AC8, 0xC8A878 }));
            l.Add(new CritterSpec("starfish", 56, CritterMotion.BedCrawl, CritterTime.Any, false, 0.16f, 0.05f, false, CritterBuild.Star,
                new[] { 0xF2944C, 0xE0553C, 0x9A6AC8, 0x4C8CD8 }));
        }

        // #4271: the two other honey insects. Neither stands on a roster of its own: a world whose honey insect
        // (Shared's HoneyInsects) is one of them shows it wherever the bee would be (MicroFaunaRules.SurfaceKinds) and
        // round its hives. Their colour is the world's honey colour; the palettes here are only a fallback.
        private static void AddHoney(List<CritterSpec> l)
        {
            l.Add(new CritterSpec("honeyorb", 57, CritterMotion.Fly, CritterTime.Day, true, 0.12f, 1.8f, true, CritterBuild.Orb,
                new[] { 0xF2C541, 0xF2D86A }));
            l.Add(new CritterSpec("giantbee", 58, CritterMotion.Fly, CritterTime.Day, false, 0.24f, 1.9f, true, CritterBuild.Buzzer,
                new[] { 0xF2C541, 0xE8A93C }));
        }
    }
}
