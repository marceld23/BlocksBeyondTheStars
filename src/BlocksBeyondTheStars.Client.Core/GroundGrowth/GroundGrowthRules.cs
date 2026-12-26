// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The small growth on natural ground: tufts, stones, shells, twigs, moss … in GROUPS at the places where such things
    /// gather — the foot of a rock, a tree, a shore, a step — with calm ground between them. Before, a tuft stood on every
    /// seventh cell and a pebble on every seventeenth, evenly over the whole land: many tiny dots, no cluster anywhere.
    /// A group is dense and tall in its heart and thin and low at its rim; the leaders of its heart are still drawn where the rest
    /// is too small to see (<see cref="GrowthItem.Far"/>).
    /// <para>
    /// Display only and decided from the world's own blocks and a hash of the cell, so every client sees the same ground.
    /// What may never happen is pinned here: nothing on a built block or beside one, nothing taller than
    /// <see cref="MaxHeight"/> (a real plant is a block tall and can be collected; this must never look like one), nothing
    /// alive on a world without plants or on Mars's red ground.
    /// </para>
    /// Unity-free, so the headless suite tests it; <c>ChunkMesher.GroundGrowth.cs</c> asks it per ground cell and
    /// <c>GrassClumps.Growth.cs</c> draws what it says.
    /// </summary>
    public static class GroundGrowthRules
    {
        /// <summary>No growth is taller than this, in metres: a real plant fills its cell, this reaches a third of it.</summary>
        public const float MaxHeight = 0.35f;

        /// <summary>The number of <see cref="GrowthKind"/>s.</summary>
        public const int Kinds = 15;

        /// <summary>The fullest a group gets (the heart of it); 0 = bare ground.</summary>
        public const int MaxLevel = 3;

        // How tall each kind's mesh is, in metres (GrassClumps.GrowthForms.cs builds to it).
        private static readonly float[] Heights =
        {
            0.20f, // TuftLow
            0.34f, // TuftTall
            0.34f, // Reed
            0.09f, // Chips
            0.18f, // Stone
            0.08f, // Shell
            0.10f, // Twig
            0.18f, // Succulent
            0.22f, // Shard: well below the crystal it lies beside, which is the one to collect
            0.18f, // GlowDot
            0.10f, // Moss
            0.16f, // Mushroom
            0.30f, // Needle
            0.15f, // Lump
            0.10f, // Ember
        };

        // How far the dark foot of each kind reaches on the ground, in metres at scale 1.
        private static readonly float[] Feet =
        {
            0.24f, 0.24f, 0.16f, 0.34f, 0.26f, 0.17f, 0.22f, 0.22f, 0.20f, 0.14f, 0.26f, 0.18f, 0.20f, 0.30f, 0.18f,
        };

        /// <summary>The height of a kind's mesh at scale 1, in metres.</summary>
        public static float HeightOf(GrowthKind kind) => Heights[(int)kind];

        /// <summary>Whether a kind is a bunch of blades, which bend and widen with distance, or a small body.</summary>
        public static bool IsBlades(GrowthKind kind) => kind is GrowthKind.TuftLow or GrowthKind.TuftTall or GrowthKind.Reed;

        /// <summary>Whether a kind lives — such things grow only where the world has plants.</summary>
        public static bool IsAlive(GrowthKind kind)
            => kind is not (GrowthKind.Chips or GrowthKind.Stone or GrowthKind.Shard or GrowthKind.Needle or GrowthKind.Lump or GrowthKind.Ember);

        // ------------------------------------------------------------------ what the blocks are

        /// <summary>The ground a block's top is. Natural blocks only; everything else grows nothing.</summary>
        public static GrowthGround GroundOf(string? key) => key switch
        {
            "grass" or "alien_grass" or "mycelium" => GrowthGround.Grass,
            "dirt" or "mud" or "peat" or "chime_moss" => GrowthGround.Earth,
            "sand" or "black_sand" => GrowthGround.Sand,
            "salt" => GrowthGround.Salt,
            "ash" or "tainted_soil" => GrowthGround.Ash,
            "stone" or "basalt" or "granite" or "sandstone" or "moss_stone" or "deepslate" or "dark_sandstone"
                or "blackened_sandstone" or "coral_rock" or "sulfur_stone" or "scree" or "carbon" or "tainted_stone" => GrowthGround.Rock,
            "red_sand" or "red_rock" => GrowthGround.Barren,
            "ice" => GrowthGround.Ice,
            "snow" => GrowthGround.Snow,
            "crystal" => GrowthGround.Crystal,
            _ => GrowthGround.None,
        };

        /// <summary>The ice of a frozen lake or sea, one or two blocks thick (<paramref name="below"/> and <paramref name="deeper"/>
        /// = the two blocks under it; world generation, too, counts such a sheet as water): from a few steps away it looks like
        /// water, and stones on it like litter that floats there. It stays bare; a glacier does not.</summary>
        public static bool IsLakeIce(GrowthGround ground, GrowthGround below, GrowthGround deeper)
            => ground == GrowthGround.Ice && (below != GrowthGround.Ice || deeper != GrowthGround.Ice);

        /// <summary>What a block is to the growth beside it. <paramref name="solid"/> = one cannot walk through it.</summary>
        public static GrowthBeside BesideOf(string? key, bool solid)
        {
            switch (key)
            {
                case null or "" or "air":
                    return GrowthBeside.Open;
                case "water":
                    return GrowthBeside.Water;
                case "lava":
                    return GrowthBeside.Lava;
                case "crystal" or "resonance_crystal" or "flora_crystal" or "flora_shardbloom" or "flora_prismbloom" or "flora_prismcluster":
                    return GrowthBeside.Crystal;
                case "flora_glowcap" or "flora_glowmoss" or "flora_glowvine" or "flora_glowthread" or "flora_emberbloom" or "flora_cinderbush":
                    return GrowthBeside.GlowPlant;
                case "mushroom_stem" or "saguaro" or "paul_stem" or "fifi_stem" or "tainted_log":
                    return GrowthBeside.Trunk;
            }

            if (TreeWood.IsKey(key))
            {
                return GrowthBeside.Trunk;
            }

            if (key!.StartsWith("flora_", StringComparison.Ordinal))
            {
                return GrowthBeside.Plant;
            }

            if (GroundOf(key) != GrowthGround.None || IsOtherNature(key))
            {
                return GrowthBeside.Ground;
            }

            return solid && !IsCrown(key) ? GrowthBeside.Built : GrowthBeside.Open;
        }

        /// <summary>What a neighbour is when a stored edit put it there: a house of plain stone, a log cabin and a crystal lantern
        /// are built, though their blocks are those of a cliff, a tree and a cave. A plant that grew back and water that ran on are
        /// stored edits too, but nobody built them.</summary>
        public static GrowthBeside AsPlaced(GrowthBeside what)
            => what is GrowthBeside.Ground or GrowthBeside.Trunk or GrowthBeside.Crystal ? GrowthBeside.Built : what;

        /// <summary>Natural solid ground that grows nothing itself but may stand beside a group: ores and the special rocks.</summary>
        private static bool IsOtherNature(string key) => key.EndsWith("_ore", StringComparison.Ordinal)
            || key is "silicate" or "obsidian" or "travertine" or "dripstone" or "tar" or "geyser_vent"
                or "tainted_subsoil" or "bone" or "bedrock";

        private static bool IsCrown(string key) => key.EndsWith("_leaves", StringComparison.Ordinal)
            || key is "tree_leaves_b" or "tree_leaves_c" or "pine_needles" or "palm_frond" or "mushroom_cap" or "paul_leaf"
                or "paul_petals" or "fifi_leaf" or "fifi_blossom" or "glow_leaves";

        // ------------------------------------------------------------------ where a group stands

        private static readonly int[] SideX = { 1, -1, 0, 0 };
        private static readonly int[] SideZ = { 0, 0, 1, -1 };

        /// <summary>Looks around the ground cell (its top open to the air): what a group here would lean on. False = the ground
        /// stays bare, because something built stands beside it, or because it is the top of a lone crystal pillar and not a
        /// floor of crystal (<paramref name="ground"/>). Twelve blocks are read, up to four more at walls and edges.</summary>
        public static bool Read(IGrowthWorld world, int x, int y, int z, out GrowthSite site, GrowthGround ground = GrowthGround.None)
        {
            site = default;
            bool onCrystal = ground == GrowthGround.Crystal;
            if (onCrystal && !IsCrystalFloor(world, x, y, z))
            {
                return false;
            }

            int best = 0;
            for (int side = 0; side < 4; side++)
            {
                if (!ReadSide(world, x, y, z, side, onCrystal, ref site, ref best))
                {
                    return false;
                }
            }

            for (int corner = 0; corner < 4; corner++)
            {
                int dx = (corner & 1) == 0 ? 1 : -1, dz = (corner & 2) == 0 ? 1 : -1;
                var up = world.At(x + dx, y + 1, z + dz);
                if (up is GrowthBeside.Trunk or GrowthBeside.Crystal or GrowthBeside.GlowPlant)
                {
                    Stands(ref site, ref best, up, dx, 1, dz, 0.7f);
                }
            }

            float length = (float)Math.Sqrt((site.TowardX * site.TowardX) + (site.TowardZ * site.TowardZ));
            if (length > 1f)
            {
                site.TowardX /= length;
                site.TowardZ /= length;
            }

            return true;
        }

        /// <summary>Whether crystal goes on at the same height on three sides at least.</summary>
        private static bool IsCrystalFloor(IGrowthWorld world, int x, int y, int z)
        {
            int beside = 0;
            for (int side = 0; side < 4; side++)
            {
                beside += world.At(x + SideX[side], y, z + SideZ[side]) == GrowthBeside.Crystal ? 1 : 0;
            }

            return beside >= 3;
        }

        /// <summary>One side of the cell: what stands there, or how the ground ends. False = something built.</summary>
        private static bool ReadSide(IGrowthWorld world, int x, int y, int z, int side, bool onCrystal, ref GrowthSite site, ref int best)
        {
            int dx = SideX[side], dz = SideZ[side];
            var up = world.At(x + dx, y + 1, z + dz);
            var level = world.At(x + dx, y, z + dz);
            if (up == GrowthBeside.Built || level == GrowthBeside.Built)
            {
                return false;
            }

            if (Stands(ref site, ref best, up, dx, 1, dz, 1f))
            {
                if (up == GrowthBeside.Ground && world.At(x + dx, y + 2, z + dz) == GrowthBeside.Ground)
                {
                    site.Anchors |= GrowthAnchors.Cliff;
                }

                return true;
            }

            if (level == GrowthBeside.Crystal && !onCrystal)
            {
                Stands(ref site, ref best, level, dx, 0, dz, 1f);
                return true;
            }

            var end = EndOf(up, level, world, x + dx, y - 1, z + dz);
            if (end != GrowthAnchors.None)
            {
                site.Anchors |= end;
                site.OpenSides |= 1 << side;
            }

            return true;
        }

        /// <summary>How the ground ends at a side: at water, at lava, in a drop, or not at all. A shore is also a top one block above
        /// the water, as on most beaches.</summary>
        private static GrowthAnchors EndOf(GrowthBeside up, GrowthBeside level, IGrowthWorld world, int x, int under, int z)
        {
            if (up == GrowthBeside.Water || level == GrowthBeside.Water)
            {
                return GrowthAnchors.Shore;
            }

            if (up == GrowthBeside.Lava || level == GrowthBeside.Lava)
            {
                return GrowthAnchors.Lava;
            }

            if (level != GrowthBeside.Open)
            {
                return GrowthAnchors.None;
            }

            return world.At(x, under, z) switch
            {
                GrowthBeside.Water => GrowthAnchors.Shore,
                GrowthBeside.Lava => GrowthAnchors.Lava,
                _ => GrowthAnchors.Edge,
            };
        }

        /// <summary>Something that stands beside the cell and a group leans on; false when it is not such a thing.</summary>
        private static bool Stands(ref GrowthSite site, ref int best, GrowthBeside what, int dx, int dy, int dz, float weight)
        {
            int rank;
            switch (what)
            {
                case GrowthBeside.Ground:
                    site.Anchors |= GrowthAnchors.Foot;
                    rank = 1;
                    break;
                case GrowthBeside.Trunk:
                    site.Anchors |= GrowthAnchors.Tree;
                    rank = 2;
                    break;
                case GrowthBeside.GlowPlant:
                    site.Anchors |= GrowthAnchors.Glow;
                    site.BesidePlant = true;
                    rank = 3;
                    break;
                case GrowthBeside.Crystal:
                    site.Anchors |= GrowthAnchors.Crystal;
                    rank = 4;
                    break;
                case GrowthBeside.Plant:
                    site.BesidePlant = true;
                    return true;
                default:
                    return false;
            }

            site.TowardX += dx * weight;
            site.TowardZ += dz * weight;
            if (rank > best)
            {
                best = rank; // the group's colours come from the rarest thing beside it
                site.StuffX = dx;
                site.StuffY = dy;
                site.StuffZ = dz;
            }

            return true;
        }

        /// <summary>How full the group on this cell is: 0 = calm, bare ground … <see cref="MaxLevel"/> = its heart. Where things
        /// gather the patch field decides, everywhere the net of free groups (<see cref="Groups"/>); both are smooth, so
        /// neighbouring cells belong to one group that thins out toward its rim. <paramref name="circumference"/> = the world's
        /// (0 = the classic size): it is round, and both close with it.</summary>
        public static int LevelAt(int wx, int wz, GrowthAnchors anchors, int circumference)
        {
            float free = Groups(wx, wz, circumference);
            int level = free <= 0f ? 0 : free < 0.28f ? 1 : free < 0.55f ? 2 : MaxLevel;
            if (anchors == GrowthAnchors.None || level == MaxLevel)
            {
                return level;
            }

            float above = Patch(wx, wz, circumference) - StartOf(anchors);
            return Math.Max(level, above <= 0f ? 0 : above < 0.06f ? 1 : above < 0.14f ? 2 : MaxLevel);
        }

        // How high the patch field must stand before a group begins, by what the cell lies at. The field runs 0..1 around 0.5
        // (a sixth of the land above 0.65), so the place beside a crystal is nearly never bare.
        private static float StartOf(GrowthAnchors a)
        {
            float start = 1f;
            int count = 0;
            void Take(GrowthAnchors flag, float at)
            {
                if ((a & flag) != 0)
                {
                    start = Math.Min(start, at);
                    count++;
                }
            }

            Take(GrowthAnchors.Edge, 0.60f);
            Take(GrowthAnchors.Foot, 0.53f);
            Take(GrowthAnchors.Shore, 0.50f);
            Take(GrowthAnchors.Lava, 0.46f);
            Take(GrowthAnchors.Cliff, 0.45f);
            Take(GrowthAnchors.Tree, 0.40f);
            Take(GrowthAnchors.Crystal, 0.30f);
            Take(GrowthAnchors.Glow, 0.30f);

            // A slope of steps one block wide is foot and edge at once on every cell: it would be overgrown from end to end.
            const GrowthAnchors ledge = GrowthAnchors.Foot | GrowthAnchors.Edge;
            return (a & ledge) == ledge ? start + 0.06f : start - (0.03f * Math.Max(0, count - 1));
        }

        // The net of the free groups: squares about so wide, how many of them carry a group, how far one reaches.
        private const float GroupNet = 7f, GroupShare = 0.8f, GroupRadius = 1.35f, GroupMore = 1.15f;

        /// <summary>The groups on free ground: 1 in the heart of one, 0 at its rim, below that between them. A net of loose places,
        /// not a threshold on a smooth field: a field leaves bare holes thirty blocks wide, and whoever stood in one saw no group
        /// at all, while in the net four groups in five have the next one some seven blocks away.</summary>
        public static float Groups(int wx, int wz, int circumference)
        {
            int around = circumference > 0 ? circumference : WorldConstants.Circumference;
            Square(wx, around, out int cellsX, out float wideX, out double atX);
            Square(wz, WorldConstants.LatitudePeriodFor(around), out int cellsZ, out float wideZ, out double atZ);
            int middleX = (int)atX, middleZ = (int)atZ;
            float best = -9f;
            for (int near = 0; near < 9; near++)
            {
                int gx = middleX + (near % 3) - 1, gz = middleZ + (near / 3) - 1;
                uint h = Mix(unchecked((uint)(((gx + cellsX) % cellsX) * 73856093) ^ (uint)(((gz + cellsZ) % cellsZ) * 19349663) ^ (0x6E1Du * 2654435761u)));
                if ((h & 0xFFu) / 255f >= GroupShare)
                {
                    continue; // this square is empty: the net must not show as one
                }

                float dx = (float)(gx + 0.2 + (0.6 * ((h >> 8) & 0xFFu) / 255.0) - atX) * wideX;
                float dz = (float)(gz + 0.2 + (0.6 * ((h >> 16) & 0xFFu) / 255.0) - atZ) * wideZ;
                float radius = GroupRadius + (GroupMore * (Mix(h ^ 0x6d2b79f5u) & 0xFFu) / 255f);
                best = Math.Max(best, 1f - ((float)Math.Sqrt((dx * dx) + (dz * dz)) / radius));
            }

            return best + ((Field(wx, wz, circumference, 2.7f, 0x91C5u) - 0.5f) * 0.55f); // an uneven outline, not a disc
        }

        /// <summary>The net on one axis, stretched so that a whole number of squares closes around the world (<see cref="Axis"/>).</summary>
        private static void Square(int at, int period, out int cells, out float wide, out double place)
        {
            if (period <= 0)
            {
                period = WorldConstants.Circumference;
            }

            cells = Math.Max(1, (int)Math.Round(period / GroupNet));
            wide = period / (float)cells;
            place = (((at % period) + period) % period) * (double)cells / period;
        }

        /// <summary>The patch field: 0..1, smooth, groups about five blocks wide with a finer ripple in their outline.</summary>
        public static float Patch(int wx, int wz, int circumference)
            => (0.68f * Field(wx, wz, circumference, 5.5f, 0x3A7Du)) + (0.32f * Field(wx, wz, circumference, 2.7f, 0x91C5u));

        /// <summary>The meadow's own field: 0 = low, calm grass … 1 = thick, high grass; slow swells about eleven blocks wide.</summary>
        public static float Meadow(int wx, int wz, int circumference)
        {
            float v = (0.7f * Field(wx, wz, circumference, 11f, 0x5C1Bu)) + (0.3f * Field(wx, wz, circumference, 4.3f, 0xE21Fu));
            float t = Math.Min(1f, Math.Max(0f, (v - 0.32f) / 0.36f));
            return t * t * (3f - (2f * t));
        }

        private static float Field(int wx, int wz, int circumference, float cell, uint salt)
        {
            int around = circumference > 0 ? circumference : WorldConstants.Circumference;
            Axis(wx, around, cell, out int x0, out int x1, out float tx);
            Axis(wz, WorldConstants.LatitudePeriodFor(around), cell, out int z0, out int z1, out float tz);
            float a = Lattice(x0, z0, salt), b = Lattice(x1, z0, salt);
            float c = Lattice(x0, z1, salt), d = Lattice(x1, z1, salt);
            float near = a + ((b - a) * tx), far = c + ((d - c) * tx);
            return near + ((far - near) * tz);
        }

        /// <summary>The lattice points around a coordinate on an axis that closes after <paramref name="period"/> blocks, and the
        /// smooth way between them. The cells are stretched a hair so that a whole number of them fits around the world: groups and
        /// meadow would break off in a straight line at its seam otherwise (as in <see cref="TreeTintJitter"/>).</summary>
        private static void Axis(int at, int period, float cell, out int i0, out int i1, out float t)
        {
            if (period <= 0)
            {
                period = WorldConstants.Circumference; // a world too small for a latitude period of its own
            }

            int cells = Math.Max(1, (int)Math.Round(period / cell));
            double place = (((at % period) + period) % period) * (double)cells / period;
            i0 = (int)place;
            i1 = i0 + 1 >= cells ? 0 : i0 + 1;
            float f = (float)(place - i0);
            t = f * f * (3f - (2f * f));
        }

        private static float Lattice(int x, int z, uint salt) => (Mix(unchecked((uint)(x * 73856093) ^ (uint)(z * 19349663) ^ (salt * 2654435761u))) & 0xFFFFu) / 65535f;

        private static uint Mix(uint h)
        {
            unchecked
            {
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                h *= 0x2c1b3c6du;
                return h ^ (h >> 16);
            }
        }

        // ------------------------------------------------------------------ what stands in it

        /// <summary>How many things a cell of a group carries. <paramref name="thin"/> = the thinner version (Medium, about a third).</summary>
        public static int CountAt(int level, bool thin, uint hash)
        {
            if (level <= 0)
            {
                return 0;
            }

            int spread = (int)(hash >> 29) & 1;
            return thin ? (level + 1) / 2 : (2 * level) - 1 + spread; // 1-2, 3-4, 5-6; thin: 1, 1, 2
        }

        /// <summary>The things of one group cell, one per slot (0 = the leader, the tallest). <paramref name="alive"/> = the world
        /// has plants. Deterministic by <paramref name="hash"/>; pinned: inside the cell, clear of its open edges and of the
        /// piece a terrain step broke out (<paramref name="notch"/>), never taller than <see cref="MaxHeight"/>.</summary>
        public static GrowthItem ItemAt(GrowthGround ground, in GrowthSite site, int level, int slot, uint hash, bool alive, TopNotch notch)
        {
            uint h = Mix(unchecked(hash + ((uint)(slot + 1) * 0x9e3779b9u)));
            var kind = KindAt(ground, site.Anchors, slot, h, alive, rim: level == 1);
            uint r = Mix(h ^ 0x6d2b79f5u);
            float size = SizeAt(level, slot, (r & 0xFFu) / 255f);
            if (site.BesidePlant && IsBlades(kind))
            {
                size *= 0.7f; // the real plant beside it keeps its place in the picture
            }

            size = Math.Min(size, MaxHeight / HeightOf(kind));
            var (x, z) = PlaceAt(site, slot, ((r >> 8) & 0xFFu) / 255f, ((r >> 16) & 0xFFu) / 255f, notch);
            bool far = level > 1 && slot == 0; // the tallest thing of a cell stands for all of them from afar
            return new GrowthItem(kind, x, z, (r >> 24) * (360f / 256f), size, far, FootAt(site, Feet[(int)kind] * size, x, z, notch));
        }

        /// <summary>The heart of a group stands high, its rim low: that is what makes a heap of small things one group.</summary>
        private static float SizeAt(int level, int slot, float roll)
            => slot == 0 ? 0.56f + (0.17f * level) + (0.13f * roll) : 0.42f + (0.12f * level) + (0.24f * roll);

        /// <summary>How far the dark foot may reach: not over an open edge or a corner of the cell, where it would hang in the
        /// air.</summary>
        private static float FootAt(in GrowthSite site, float foot, float x, float z, TopNotch notch)
        {
            if (notch.Any)
            {
                return Math.Min(foot, 0.08f);
            }

            float right = 0.5f - x, left = 0.5f + x, front = 0.5f - z, back = 0.5f + z;
            foot = Math.Min(foot, (site.OpenSides & 1) != 0 ? right : foot);
            foot = Math.Min(foot, (site.OpenSides & 2) != 0 ? left : foot);
            foot = Math.Min(foot, (site.OpenSides & 4) != 0 ? front : foot);
            foot = Math.Min(foot, (site.OpenSides & 8) != 0 ? back : foot);
            float cornerX = Math.Min(right, left), cornerZ = Math.Min(front, back);
            return Math.Min(foot, 0.08f + (float)Math.Sqrt((cornerX * cornerX) + (cornerZ * cornerZ)));
        }

        /// <summary>The leader stands close to what the group leans on, the others around it; on free ground they spread over the
        /// whole cell, or every cell of a group would show as a bunch of its own.</summary>
        private static (float X, float Z) PlaceAt(in GrowthSite site, int slot, float a, float b, TopNotch notch)
        {
            bool leans = site.TowardX != 0f || site.TowardZ != 0f;
            float lean = slot == 0 ? 0.27f : 0.19f, wide = slot == 0 ? 0.13f : leans ? 0.30f : 0.46f;
            double angle = a * Math.PI * 2.0, radius = Math.Sqrt(b) * wide;
            float x = (site.TowardX * lean) + (float)(Math.Cos(angle) * radius);
            float z = (site.TowardZ * lean) + (float)(Math.Sin(angle) * radius);
            if (notch.Any)
            {
                x += notch.MiddleX;
                z += notch.MiddleZ;
            }

            // Nothing hangs over an edge, and nothing grows into the neighbour's cell.
            x = Clamp(x, (site.OpenSides & 2) != 0 ? -0.33f : -0.42f, (site.OpenSides & 1) != 0 ? 0.33f : 0.42f);
            z = Clamp(z, (site.OpenSides & 8) != 0 ? -0.33f : -0.42f, (site.OpenSides & 4) != 0 ? 0.33f : 0.42f);
            return notch.KeepClear(x, z, 0.06f);
        }

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>The kind in one slot: from the mix of the ground and of what the group stands at. The first four of a mix are
        /// its leaders; at the <paramref name="rim"/> of a group stands nothing of them, only what fills it.</summary>
        public static GrowthKind KindAt(GrowthGround ground, GrowthAnchors anchors, int slot, uint hash, bool alive, bool rim = false)
        {
            var mix = MixOf(ground, anchors);
            var kind = mix[slot == 0 ? (hash & 3u) + (rim ? 4u : 0u) : hash & 7u];
            if (!IsAlive(kind) || (alive && ground != GrowthGround.Barren))
            {
                return kind;
            }

            return (hash & 8u) == 0u ? GrowthKind.Chips : GrowthKind.Stone; // nothing lives here: stones only
        }

        private static GrowthKind[] MixOf(GrowthGround ground, GrowthAnchors a)
        {
            if ((a & GrowthAnchors.Lava) != 0)
            {
                return GrowthMixes.AtLava;
            }

            if ((a & GrowthAnchors.Crystal) != 0)
            {
                return GrowthMixes.AtCrystal;
            }

            if ((a & GrowthAnchors.Glow) != 0)
            {
                return GrowthMixes.AtGlow;
            }

            if (ground == GrowthGround.Crystal)
            {
                return GrowthMixes.OnCrystal;
            }

            if (ground == GrowthGround.Ice)
            {
                return GrowthMixes.OnIce;
            }

            if (ground == GrowthGround.Snow)
            {
                return (a & GrowthAnchors.Tree) != 0 ? GrowthMixes.SnowAtTree : GrowthMixes.OnSnow;
            }

            int spot = (a & GrowthAnchors.Shore) != 0 ? GrowthMixes.Shore
                : (a & GrowthAnchors.Tree) != 0 ? GrowthMixes.Tree
                : (a & GrowthAnchors.Foot) != 0 ? GrowthMixes.Foot : GrowthMixes.Free;
            return GrowthMixes.Of(ground, spot);
        }
    }
}
