// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// #4816: the list of forms of the rail halls. A hall is a roof on posts, open all round and one block thick, with glass over the track:
/// the general rules find neither its outside nor a wall behind its edges, so its few forms are set by place, in the hall's own
/// coordinates (<c>u</c> along the track, <c>v</c> across it). Every form is laid only where what carries it stands, so the same list
/// serves the hall that fell. Nothing is ever set over the track bed.
/// </summary>
internal sealed class RailHallLook
{
    private readonly VoxelGrid _grid;
    private readonly GameContent _content;
    private readonly Func<int, int, (int X, int Z)> _place;
    private readonly Vector3i _u;
    private readonly Vector3i _v;

    /// <param name="grid">The hall's cells; the forms go right into them.</param>
    /// <param name="content">The blocks.</param>
    /// <param name="place">Hall coordinates (u, v) to the grid's (x, z).</param>
    public RailHallLook(VoxelGrid grid, GameContent content, Func<int, int, (int X, int Z)> place)
    {
        (_grid, _content, _place) = (grid, content, place);
        var (origin, alongU, alongV) = (place(0, 0), place(1, 0), place(0, 1));
        _u = new Vector3i(alongU.X - origin.X, 0, alongU.Z - origin.Z);
        _v = new Vector3i(alongV.X - origin.X, 0, alongV.Z - origin.Z);
    }

    /// <summary>Whether the list applies: a profile that stands in for the halls' own one in a test brings none.</summary>
    private static bool Applies => LookProfiles.Swap is null;

    /// <summary>The working hall and what is left of the abandoned one: the roof slopes off all round, and braces hold it at the posts of
    /// the outer rows <paramref name="v0"/> and <paramref name="v1"/>.</summary>
    public void DressHall(int v0, int v1)
    {
        if (!Applies)
        {
            return;
        }

        int length = RailStationGenerator.Length, roof = RailStationGenerator.Height - 1;
        CutRoof(roof, length, v0, v1);
        foreach (int u in RailStationGenerator.PostsU)
        {
            foreach (var (row, inward) in new[] { (0, 1), (RailStationGenerator.Width - 1, -1) })
            {
                Brace(u, roof - 1, row, 1, 0);
                Brace(u, roof - 1, row, -1, 0);
                Brace(u, roof - 1, row, 0, inward);
            }
        }
    }

    /// <summary>The Guardian hall: heavy eaves. The roof slopes off all round; below it a lintel as deep as a block runs from post to
    /// post, sloped inside, and thickens to a haunch at every post.</summary>
    public void DressGuardianHall()
    {
        if (!Applies)
        {
            return;
        }

        int length = GuardianStationGenerator.Length, last = GuardianStationGenerator.Width - 1, roof = GuardianStationGenerator.Height - 1;
        foreach (var (row, inward) in new[] { (0, 1), (last, -1) })
        {
            for (int u = 1; u < length - 1; u++)
            {
                ushort block = At(u, roof, row);
                bool post = Solid(u, roof - 2, row);
                bool haunch = Solid(u - 1, roof - 2, row) || Solid(u + 1, roof - 2, row);
                if (!post && block != 0)
                {
                    Put(u, roof - 1, row, block, haunch ? 0 : Slope(Down, Across(inward)));
                }
            }

            for (int u = 0; u < length; u++)
            {
                if (Solid(u, 1, row))
                {
                    Brace(u, roof - 2, row, 1, 0);
                    Brace(u, roof - 2, row, -1, 0);
                }
            }
        }

        CutRoof(roof, length, 0, last);
    }

    /// <summary>The roof of the wagon that sank onto the bed of the abandoned hall falls to both sides.</summary>
    public void DressWagon()
    {
        for (int u = RailRuinGenerator.WagonU; Applies && u < RailRuinGenerator.WagonU + RailRuinGenerator.WagonLength; u++)
        {
            Cut(u, RailRuinGenerator.WagonRoofY, RailStationGenerator.TrackV - 1, 0, -1);
            Cut(u, RailRuinGenerator.WagonRoofY, RailStationGenerator.TrackV + 1, 0, 1);
        }
    }

    // ---------------------------------------------------------------- the forms

    private static readonly Vector3i Up = new(0, 1, 0);
    private static readonly Vector3i Down = new(0, -1, 0);

    private void CutRoof(int y, int length, int v0, int v1)
    {
        for (int u = 0; u < length; u++)
        {
            for (int v = v0; v <= v1; v++)
            {
                Cut(u, y, v, u == 0 ? -1 : u == length - 1 ? 1 : 0, v == v0 ? -1 : v == v1 ? 1 : 0);
            }
        }
    }

    /// <summary>Slopes a block of a roof's edge off toward the open side or sides, while the roof behind it still stands.</summary>
    private void Cut(int u, int y, int v, int lowU, int lowV)
    {
        if ((lowU == 0 && lowV == 0) || !TakesForm(u, y, v))
        {
            return;
        }

        bool held = (lowU == 0 || Solid(u - lowU, y, v)) && (lowV == 0 || Solid(u, y, v - lowV));
        if (held)
        {
            Put(u, y, v, At(u, y, v), lowU == 0 ? Slope(Up, Across(lowV)) : lowV == 0 ? Slope(Up, Along(lowU))
                : HullEdgeForms.OuterCorner(Up, Along(lowU), Across(lowV)));
        }
    }

    /// <summary>A brace in the corner between a post and what lies on it, falling away from the post toward (towardU, towardV).</summary>
    private void Brace(int postU, int y, int postV, int towardU, int towardV)
    {
        int u = postU + towardU, v = postV + towardV;
        if (Solid(postU, y, postV) && Solid(u, y + 1, v) && In(u, y, v) && !Solid(u, y, v))
        {
            Put(u, y, v, At(postU, y, postV), Slope(Down, towardU != 0 ? Along(towardU) : Across(towardV)));
        }
    }

    private static int Slope(Vector3i a, Vector3i b) => HullEdgeForms.Slope(a, b);

    private Vector3i Along(int way) => new(_u.X * way, 0, _u.Z * way);

    private Vector3i Across(int way) => new(_v.X * way, 0, _v.Z * way);

    // ---------------------------------------------------------------- the cells

    /// <summary>A whole block of a material that takes a form and that nothing slim or green holds on to.</summary>
    private bool TakesForm(int u, int y, int v)
    {
        if (!Solid(u, y, v) || Shape(u, y, v) != 0 || Definition(At(u, y, v)) is not { Shapeable: true })
        {
            return false;
        }

        var (x, z) = _place(u, v);
        foreach (var d in HullEdgeForms.Sides)
        {
            if (_grid.Get(x + d.X, y + d.Y, z + d.Z) is var beside and not 0 && Definition(beside) is not { Solid: true })
            {
                return false;
            }
        }

        return true;
    }

    private BlocksBeyondTheStars.Shared.Definitions.BlockDefinition? Definition(ushort block) => _content.BlockById(new(block));

    private bool In(int u, int y, int v) => _place(u, v) is var (x, z) && _grid.In(x, y, z);

    private ushort At(int u, int y, int v) => _place(u, v) is var (x, z) ? _grid.Get(x, y, z) : (ushort)0;

    private bool Solid(int u, int y, int v) => At(u, y, v) != 0;

    private int Shape(int u, int y, int v) => _place(u, v) is var (x, z) ? _grid.ShapeAt(x, y, z) : 0;

    private void Put(int u, int y, int v, ushort block, int shape)
    {
        var (x, z) = _place(u, v);
        var (tint, glow) = _grid.In(x, y, z) && _grid.Mods.TryGetValue(_grid.Index(x, y, z), out var mods) ? mods : (0, 0);
        _grid.Set(x, y, z, block, tint, glow, shape);
    }
}
