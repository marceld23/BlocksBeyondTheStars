// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.World;

/// <summary>
/// The built-in forms a player may choose for a material, in picker order, with their localized name keys —
/// the one list behind the in-game Shape action, the hotbar's form menu and the build editors' form picker
/// (#1975). The two bed halves are deliberately absent: the server stamps them on a placed bed, they are never
/// chosen (#1846). The bench follows the low range, then the bitmap furniture from the built-in reserve (#4336). The
/// corner ramps (#4762) stand beside the ramp, the small ship parts (#4765) at the end.
/// </summary>
public static class BuiltInForms
{
    /// <summary>One pickable form: its shape index and the <c>ui.shape.*</c> key of its name.</summary>
    public readonly struct Option
    {
        public Option(int shape, string locKey)
        {
            Shape = shape;
            LocKey = locKey;
        }

        public int Shape { get; }

        public string LocKey { get; }
    }

    /// <summary>Every pickable built-in form, cube first.</summary>
    public static readonly IReadOnlyList<Option> Options = new[]
    {
        new Option((int)BlockShape.Cube, "ui.shape.cube"),
        new Option((int)BlockShape.Slab, "ui.shape.slab"),
        new Option((int)BlockShape.Pyramid, "ui.shape.pyramid"),
        new Option((int)BlockShape.Dome, "ui.shape.dome"),
        new Option((int)BlockShape.Sphere, "ui.shape.sphere"),
        new Option((int)BlockShape.Ramp, "ui.shape.ramp"),
        new Option((int)BlockShape.CornerRamp, "ui.shape.cornerramp"),
        new Option((int)BlockShape.InnerCornerRamp, "ui.shape.innercornerramp"),
        new Option((int)BlockShape.Stairs, "ui.shape.stairs"),
        new Option((int)BlockShape.Cone, "ui.shape.cone"),
        new Option((int)BlockShape.Cylinder, "ui.shape.cylinder"),
        new Option((int)BlockShape.Panel, "ui.shape.panel"),
        new Option((int)BlockShape.Post, "ui.shape.post"),
        new Option((int)BlockShape.Beam, "ui.shape.beam"),
        new Option((int)BlockShape.LowRamp, "ui.shape.lowramp"),
        new Option((int)BlockShape.QuarterCube, "ui.shape.quartercube"),
        new Option((int)BlockShape.Table, "ui.shape.table"),
        new Option((int)BlockShape.Chair, "ui.shape.chair"),
        new Option((int)BlockShape.Fence, "ui.shape.fence"),
        new Option((int)BlockShape.Sheet, "ui.shape.sheet"),
        new Option((int)BlockShape.Pot, "ui.shape.pot"),
        new Option((int)BlockShape.Bench, "ui.shape.bench"),

        // The bitmap furniture (#4336), in the order of its table.
        new Option((int)BlockShape.Armchair, "ui.shape.armchair"),
        new Option((int)BlockShape.SofaLeft, "ui.shape.sofaleft"),
        new Option((int)BlockShape.SofaRight, "ui.shape.sofaright"),
        new Option((int)BlockShape.Stool, "ui.shape.stool"),
        new Option((int)BlockShape.Shelf, "ui.shape.shelf"),
        new Option((int)BlockShape.Bookcase, "ui.shape.bookcase"),
        new Option((int)BlockShape.Counter, "ui.shape.counter"),
        new Option((int)BlockShape.Trough, "ui.shape.trough"),
        new Option((int)BlockShape.WindowFrame, "ui.shape.windowframe"),

        // The small ship parts (#4765), in the order of the same table.
        new Option((int)BlockShape.HullVent, "ui.shape.hullvent"),
        new Option((int)BlockShape.GunBarrel, "ui.shape.gunbarrel"),
        new Option((int)BlockShape.GunMuzzle, "ui.shape.gunmuzzle"),
        new Option((int)BlockShape.Antenna, "ui.shape.antenna"),
        new Option((int)BlockShape.PipeRun, "ui.shape.piperun"),
        new Option((int)BlockShape.RunningLight, "ui.shape.runninglight"),
    };

    /// <summary>The name key of a form, or null when the form is not one a player picks (the bed halves, a
    /// player-designed form).</summary>
    public static string? LocKeyOf(int shape)
    {
        for (int i = 0; i < Options.Count; i++)
        {
            if (Options[i].Shape == shape)
            {
                return Options[i].LocKey;
            }
        }

        return null;
    }
}
