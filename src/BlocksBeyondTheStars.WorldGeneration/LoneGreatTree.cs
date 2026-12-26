// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>The outline of a great tree.</summary>
public enum GreatTreeForm
{
    /// <summary>A dome on branches.</summary>
    Broadleaf,

    /// <summary>A tall cone.</summary>
    Conifer,

    /// <summary>A wide, flat roof on a very tall trunk.</summary>
    Jungle,
}

/// <summary>How big a giant tree is: its trunk's height and thickness, its crown's half width and half height (a cone's crown
/// reaches down to a quarter of the trunk instead).</summary>
public readonly struct GreatTreeSize
{
    public GreatTreeSize(int height, int trunk, int crownRadius, int crownHalfHeight)
    {
        Height = height;
        Trunk = trunk;
        CrownRadius = crownRadius;
        CrownHalfHeight = crownHalfHeight;
    }

    public int Height { get; }

    public int Trunk { get; }

    public int CrownRadius { get; }

    public int CrownHalfHeight { get; }
}

/// <summary>A lone great tree of terrain generation 62 as the far view needs it (<see cref="WorldGenerator.LoneGreatTreesIn"/>):
/// where it roots, its outline and its size.</summary>
public readonly struct LoneGreatTree
{
    public LoneGreatTree(int x, int z, int baseY, GreatTreeForm form, GreatTreeSize size)
    {
        X = x;
        Z = z;
        BaseY = baseY;
        Form = form;
        Size = size;
    }

    public int X { get; }

    public int Z { get; }

    /// <summary>The lowest ground row under the trunk, which starts one above it.</summary>
    public int BaseY { get; }

    public GreatTreeForm Form { get; }

    public GreatTreeSize Size { get; }
}
