// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4290: the figure preview (the Inventory's figure card, the Me tab, the appearance editor, the skin-submission picture)
/// must show the whole figure — the old fixed camera cut the helmet off. The rig's framing constants are read from the
/// Unity script (it cannot load headless) and the picture's top and bottom are worked out the way the camera sees them.
/// </summary>
public sealed class AvatarPreviewFramingTests
{
    // The tallest look today: the titanium helmet's crest — the head at 1.86 m (0.46 m cube), the crest's top 0.96 head
    // units above its centre (PlayerAvatar.SetGear) → 1.86 + 0.96 × 0.46 ≈ 2.30 m. A taller hat or set needs FigureTop raised.
    private const double TallestLook = 2.30;

    // The boots stand on the figure's origin; the soles reach a hair below it.
    private const double LowestPoint = -0.02;

    private const double CameraAbove = 0.1; // the camera sits this much above its aim (EnsureBuilt)

    [Fact]
    public void TheWholeFigure_FitsThePicture_WithItsTallestHelmet()
    {
        string rig = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts",
            "AvatarPreviewRig.cs"));
        double figureTop = NumberAfter(rig, "FigureTop = "), margin = NumberAfter(rig, "FrameMargin = ");
        double nearest = NumberAfter(rig, "NearestFront = "), fov = NumberAfter(rig, "_cam.fieldOfView = ");
        Assert.Contains("float distance = (aimY + FrameMargin) / Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) + NearestFront;", rig);
        Assert.Contains("_cam.transform.LookAt(_origin + new Vector3(0f, aimY, 0f));", rig);

        double aimY = figureTop / 2.0;
        double tanHalf = Math.Tan(fov * 0.5 * Math.PI / 180.0);
        double distance = (aimY + margin) / tanHalf + nearest;

        // At the depth of the nearest front (a helmet's visor) the picture is narrowest; the slight look down lowers its top.
        double halfAtFront = (distance - nearest) * tanHalf;
        double tilt = Math.Atan(CameraAbove / distance);
        double top = aimY + (distance - nearest) * Math.Tan(Math.Atan(tanHalf) - tilt);
        double bottom = aimY - (distance - nearest) * Math.Tan(Math.Atan(tanHalf) + tilt);

        Assert.True(figureTop >= TallestLook, $"FigureTop {figureTop} is below the tallest look ({TallestLook} m)");
        Assert.True(top >= TallestLook, $"the picture ends at {top:0.00} m at the helmet's front — the crest ({TallestLook} m) is cut");
        Assert.True(bottom <= LowestPoint, $"the picture starts at {bottom:0.00} m — the boots are cut");

        // …and the figure does not shrink to a speck: it fills at least three quarters of the picture's height.
        Assert.True(TallestLook / (2 * halfAtFront) >= 0.75, $"the figure fills only {TallestLook / (2 * halfAtFront):P0} of the height");
    }

    /// <summary>The float literal after <paramref name="marker"/> (e.g. <c>"FigureTop = "</c> → 2.35).</summary>
    private static double NumberAfter(string source, string marker)
    {
        int at = source.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(at >= 0, $"'{marker}' not found in AvatarPreviewRig.cs");
        int start = at + marker.Length;
        int end = source.IndexOf('f', start);
        return double.Parse(source.AsSpan(start, end - start), CultureInfo.InvariantCulture);
    }
}
