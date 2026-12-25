// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a natural ground block is to the small growth on it (<see cref="GroundGrowthRules.GroundOf"/>).</summary>
    public enum GrowthGround : byte
    {
        None = 0, // nothing grows here: built blocks, ores, special blocks
        Grass,
        Earth,
        Sand,
        Salt,
        Ash,
        Rock,
        Barren, // Mars's red ground: stone chips only, nothing alive (#4018)
        Ice,
        Snow,
        Crystal, // a floor of crystal; a lone pillar's top grows nothing (GroundGrowthRules.Read)
    }

    /// <summary>What stands beside a ground cell, as far as the small growth cares (<see cref="GroundGrowthRules.BesideOf"/>).</summary>
    public enum GrowthBeside : byte
    {
        Open = 0, // air, gas, leaves, anything one walks through
        Ground,   // natural solid ground: a wall when it stands higher
        Trunk,
        Crystal,
        GlowPlant,
        Plant,    // any other real plant, one that can be collected: the growth keeps low beside it
        Water,
        Lava,
        Built,    // a player's or a town's block: the ground beside it stays bare
    }

    /// <summary>Why a group stands where it stands: what the ground cell lies at.</summary>
    [Flags]
    public enum GrowthAnchors : byte
    {
        None = 0,
        Foot = 1,    // natural ground one block higher beside it
        Cliff = 2,   // two blocks higher or more (always together with Foot)
        Tree = 4,
        Edge = 8,    // the ground drops away
        Shore = 16,
        Lava = 32,
        Crystal = 64,
        Glow = 128,
    }

    /// <summary>The kinds of small growth, one mesh each (GrassClumps.GrowthForms.cs); the order is the drawer's.</summary>
    public enum GrowthKind : byte
    {
        TuftLow = 0,
        TuftTall,
        Reed,
        Chips,
        Stone,
        Shell,
        Twig,
        Succulent,
        Shard,
        GlowDot,
        Moss,
        Mushroom,
        Needle,
        Lump,
        Ember,
    }

    /// <summary>The blocks around a ground cell, for <see cref="GroundGrowthRules.Read"/>.</summary>
    public interface IGrowthWorld
    {
        GrowthBeside At(int x, int y, int z);
    }

    /// <summary>What <see cref="GroundGrowthRules.Read"/> found around a ground cell.</summary>
    public struct GrowthSite
    {
        public GrowthAnchors Anchors;

        /// <summary>The way toward what the group leans on (a wall, a trunk, a crystal), at most one block long; zero where the
        /// group stands free or at an edge.</summary>
        public float TowardX, TowardZ;

        /// <summary>The cell the group leans on, relative to the ground cell (Y 1 = the block standing beside it).</summary>
        public int StuffX, StuffY, StuffZ;

        /// <summary>The sides where the ground drops away or water begins (1 = +X, 2 = −X, 4 = +Z, 8 = −Z).</summary>
        public int OpenSides;

        /// <summary>A real plant stands beside the cell.</summary>
        public bool BesidePlant;
    }

    /// <summary>One small thing of a group: what, where on the cell's top (from its middle, in blocks), its turn and size.</summary>
    public readonly struct GrowthItem
    {
        public GrowthItem(GrowthKind kind, float x, float z, float yaw, float scale, bool far, float foot)
        {
            Kind = kind;
            X = x;
            Z = z;
            Yaw = yaw;
            Scale = scale;
            Far = far;
            Foot = foot;
        }

        public GrowthKind Kind { get; }

        public float X { get; }

        public float Z { get; }

        /// <summary>Degrees.</summary>
        public float Yaw { get; }

        public float Scale { get; }

        /// <summary>It leads a cell in the tall middle of a group: it is drawn farther than the rest.</summary>
        public bool Far { get; }

        /// <summary>How far its dark foot reaches on the ground, in metres.</summary>
        public float Foot { get; }

        /// <summary>How tall it stands, in metres.</summary>
        public float Height => Scale * GroundGrowthRules.HeightOf(Kind);
    }
}
