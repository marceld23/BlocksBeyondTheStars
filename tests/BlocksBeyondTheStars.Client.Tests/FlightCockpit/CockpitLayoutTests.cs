// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Client.FlightCockpit;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.FlightCockpit;

/// <summary>
/// The 3D cockpit of the first-person flight view (#4676). Nobody sees it before the owner does, so the numbers have to
/// carry it: every part is projected like the game's camera does it — for each field of view of the settings, each picture
/// shape and every way the cockpit can lean — and may not touch the free middle of the picture nor the near plane.
/// </summary>
public sealed class CockpitLayoutTests
{
    /// <summary>The game camera's near plane (WorldRig).</summary>
    private const float NearPlane = 0.1f;

    /// <summary>HUD reference canvas (UiKit.HudRefW × HudRefH).</summary>
    private const float HudW = 1536f, HudH = 864f;

    private static readonly float[] Aspects = { 0.6f, 0.8f, 1f, 4f / 3f, 1.5f, 1.6f, 16f / 9f, 2f, 21f / 9f, 2.4f };
    private static readonly float[] Fovs = { 50f, 60f, 70f, 80f, 90f, 100f };

    public static IEnumerable<object[]> Pictures()
        => from aspect in Aspects from fov in Fovs from touch in new[] { false, true } select new object[] { aspect, fov, touch };

    /// <summary>The picture as the view hands it over: the flight strip is 540 HUD units wide, 270 to each side.</summary>
    private static CockpitView View(float aspect, bool touch)
    {
        float canvasH = Math.Max(HudH, HudW / aspect);
        return new CockpitView(aspect, 270f / (canvasH / 2f), touch, 0.14f);
    }

    private static CockpitLayout Build(float aspect, bool touch) => CockpitLayout.Build(View(aspect, touch), CockpitPalette.For(CockpitPalette.FactoryGrey));

    /// <summary>The cockpit at rest and pushed to the end of its lean in every combination of directions.</summary>
    private static IEnumerable<(float X, float Y, float Z, float Roll)> Leans(float aspect, bool touch)
    {
        var most = CockpitLean.Limits(View(aspect, touch));
        yield return (0f, 0f, 0f, 0f);
        for (int i = 0; i < 16; i++)
        {
            yield return (((i & 1) == 0 ? -1 : 1) * most.X, ((i & 2) == 0 ? -1 : 1) * most.Y,
                ((i & 4) == 0 ? -1 : 1) * most.Z, ((i & 8) == 0 ? -1 : 1) * most.Roll);
        }
    }

    /// <summary>A vertex of the mesh in eye space, the way the view hangs it on the camera.</summary>
    private static Vector3 InEyeSpace(Vector3 p, float fov, (float X, float Y, float Z, float Roll) lean)
    {
        float tan = MathF.Tan(fov * MathF.PI / 360f), roll = lean.Roll * MathF.PI / 180f;
        float x = p.X * tan, y = p.Y * tan;
        return new Vector3(
            (x * MathF.Cos(roll)) - (y * MathF.Sin(roll)) + (lean.X * tan),
            (x * MathF.Sin(roll)) + (y * MathF.Cos(roll)) + (lean.Y * tan),
            p.Z + lean.Z);
    }

    /// <summary>Unity's perspective camera: −1…1 across the width and the height of the picture.</summary>
    private static Vector2 Project(Vector3 eye, float fov, float aspect)
    {
        float tan = MathF.Tan(fov * MathF.PI / 360f);
        return new Vector2(eye.X / (eye.Z * tan * aspect), eye.Y / (eye.Z * tan));
    }

    /// <summary>What is left of a flat shape inside the rectangle (half sizes <paramref name="w"/> × <paramref name="h"/>).</summary>
    private static List<Vector2> Clip(List<Vector2> shape, float w, float h)
    {
        foreach (var (nx, ny, limit) in new[] { (1f, 0f, w), (-1f, 0f, w), (0f, 1f, h), (0f, -1f, h) })
        {
            var kept = new List<Vector2>();
            for (int i = 0; i < shape.Count; i++)
            {
                Vector2 a = shape[i], b = shape[(i + 1) % shape.Count];
                float da = (a.X * nx) + (a.Y * ny) - limit, db = (b.X * nx) + (b.Y * ny) - limit;
                if (da < 0f)
                {
                    kept.Add(a);
                }

                if ((da < 0f) != (db < 0f))
                {
                    kept.Add(a + ((b - a) * (da / (da - db))));
                }
            }

            shape = kept;
        }

        return shape;
    }

    private static List<Vector2> Face(CockpitMeshData mesh, int face, float fov, float aspect, (float X, float Y, float Z, float Roll) lean)
        => Enumerable.Range(face * 4, 4).Select(i => Project(InEyeSpace(mesh.Vertices[i], fov, lean), fov, aspect)).ToList();

    [Theory]
    [MemberData(nameof(Pictures))]
    public void NoPart_EverReachesIntoTheFreeMiddle(float aspect, float fov, bool touch)
    {
        var mesh = Build(aspect, touch).Mesh;
        foreach (var lean in Leans(aspect, touch))
        {
            foreach (var part in mesh.Parts)
            {
                for (int f = part.FirstFace; f < part.FirstFace + part.FaceCount; f++)
                {
                    Assert.True(Clip(Face(mesh, f, fov, aspect, lean), CockpitLayout.FreeWidth, CockpitLayout.FreeHeight).Count == 0,
                        $"{part.Kind} (face {f}) lies in the free middle at aspect {aspect}, field of view {fov}, lean {lean}");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Pictures))]
    public void EveryPart_IsInView_AndBehindTheNearPlane(float aspect, float fov, bool touch)
    {
        var layout = Build(aspect, touch);
        var mesh = layout.Mesh;
        foreach (var part in mesh.Parts)
        {
            bool seen = Enumerable.Range(part.FirstFace, part.FaceCount).Any(f => Clip(Face(mesh, f, fov, aspect, default), 1f, 1f).Count > 2);
            Assert.True(seen, $"{part.Kind} is outside the picture at aspect {aspect}");
        }

        foreach (var lean in Leans(aspect, touch))
        {
            Assert.All(mesh.Vertices, p => Assert.True(InEyeSpace(p, fov, lean).Z > NearPlane * 3f));
        }
    }

    [Theory]
    [MemberData(nameof(Pictures))]
    public void TheDisplays_LieWhollyInThePicture_InFrontOfTheirFrames(float aspect, float fov, bool touch)
    {
        var layout = Build(aspect, touch);
        Assert.InRange(layout.Slots.Count, 4, 5); // three to five small living displays
        foreach (var lean in Leans(aspect, touch))
        {
            foreach (var slot in layout.Slots)
            {
                foreach (var (x, y) in new[] { (0f, 0f), (0f, 1f), (1f, 1f), (1f, 0f) })
                {
                    var eye = InEyeSpace(slot.At(x, y), fov, lean);
                    var at = Project(eye, fov, aspect);
                    Assert.InRange(at.X, -1f, 1f);
                    Assert.InRange(at.Y, -1f, -CockpitLayout.FreeHeight);
                    Assert.True(eye.Z > NearPlane * 3f);
                }
            }
        }

        var bezels = layout.Mesh.Parts.Where(p => p.Kind == CockpitPartKind.Bezel).ToList();
        Assert.Equal(layout.Slots.Count, bezels.Count);
    }

    [Fact]
    public void NoPartOfTheMesh_CoversADisplay()
    {
        foreach (float aspect in Aspects)
        {
            foreach (bool touch in new[] { false, true })
            {
                var layout = Build(aspect, touch);
                foreach (var slot in layout.Slots)
                {
                    foreach (var (x, y) in new[] { (0.02f, 0.02f), (0.02f, 0.98f), (0.5f, 0.5f), (0.98f, 0.98f), (0.98f, 0.02f) })
                    {
                        var at = slot.At(x, y);
                        Assert.True(NearestHit(layout.Mesh, at) > at.Z, $"{slot.Kind} is covered at aspect {aspect}, touch {touch}");
                    }
                }
            }
        }
    }

    /// <summary>The way out runs through the window only: along the picture's edges and across the dashboard no line of sight
    /// slips past the parts into space, however the cockpit leans.</summary>
    [Fact]
    public void TheFrame_HasNoHoles()
    {
        foreach (float aspect in Aspects)
        {
            foreach (bool touch in new[] { false, true })
            {
                var mesh = Build(aspect, touch).Mesh;
                foreach (var lean in Leans(aspect, touch))
                {
                    for (float u = -0.995f; u <= 1f; u += 0.0995f)
                    {
                        foreach (float v in new[] { -0.99f, -0.90f, -0.83f, 0.99f })
                        {
                            Assert.True(Covered(mesh, lean, u * aspect, v), $"a hole at ({u}, {v}), aspect {aspect}, touch {touch}, lean {lean}");
                        }

                        Assert.True(Covered(mesh, lean, -0.995f * aspect, u), $"a hole at the left edge, {u}, aspect {aspect}, lean {lean}");
                        Assert.True(Covered(mesh, lean, 0.995f * aspect, u), $"a hole at the right edge, {u}, aspect {aspect}, lean {lean}");
                    }
                }
            }
        }
    }

    /// <summary>Whether the cockpit, leaned at a field of view of 90°, covers the picture at (<paramref name="hx"/>,
    /// <paramref name="v"/>) with a face that is turned to the eye.</summary>
    private static bool Covered(CockpitMeshData mesh, (float X, float Y, float Z, float Roll) lean, float hx, float v)
    {
        var to = new Vector3(hx, v, 1f);
        for (int f = 0; f < mesh.Faces.Count; f++)
        {
            for (int half = 1; half <= 2; half++)
            {
                Vector3 a = InEyeSpace(mesh.Vertices[f * 4], 90f, lean), b = InEyeSpace(mesh.Vertices[(f * 4) + half], 90f, lean),
                    c = InEyeSpace(mesh.Vertices[(f * 4) + half + 1], 90f, lean);

                if (Vector3.Dot(Vector3.Cross(a, b), c) > -1e-7f)
                {
                    continue; // turned away or seen exactly edge-on: it covers nothing, and rounding would decide below
                }

                // Clockwise from the eye's side: all three edges leave the line of sight on the same side.
                if (Vector3.Dot(Vector3.Cross(a, b), to) <= 0f && Vector3.Dot(Vector3.Cross(b, c), to) <= 0f && Vector3.Dot(Vector3.Cross(c, a), to) <= 0f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The depth at which the way from the eye through <paramref name="to"/> first meets the mesh.</summary>
    private static float NearestHit(CockpitMeshData mesh, Vector3 to)
    {
        float nearest = float.MaxValue;
        for (int f = 0; f < mesh.Faces.Count; f++)
        {
            for (int half = 1; half <= 2; half++)
            {
                Vector3 a = mesh.Vertices[f * 4], b = mesh.Vertices[(f * 4) + half], c = mesh.Vertices[(f * 4) + half + 1];
                var n = Vector3.Cross(b - a, c - a);
                float along = Vector3.Dot(n, to);
                if (Math.Abs(along) < 1e-9f)
                {
                    continue;
                }

                var p = to * (Vector3.Dot(n, a) / along);
                bool inside = Vector3.Dot(Vector3.Cross(b - a, p - a), n) >= 0f && Vector3.Dot(Vector3.Cross(c - b, p - b), n) >= 0f
                    && Vector3.Dot(Vector3.Cross(a - c, p - c), n) >= 0f;
                if (inside && p.Z > 0f)
                {
                    nearest = Math.Min(nearest, p.Z);
                }
            }
        }

        return nearest;
    }

    /// <summary>The star's lens flare lies on the HUD, over the cockpit: it may be there exactly where the cockpit leaves
    /// the view open, whatever the shape of the picture.</summary>
    [Fact]
    public void TheWindow_IsOpenExactlyWhereNoPartCoversTheView()
    {
        foreach (float aspect in Aspects)
        {
            foreach (bool touch in new[] { false, true })
            {
                var layout = Build(aspect, touch);
                for (float u = -0.99f; u <= 1f; u += 0.0495f)
                {
                    for (float v = -0.99f; v <= 1f; v += 0.0299f)
                    {
                        float open = layout.Window(u * aspect, v);
                        Assert.InRange(open, 0f, 1f);
                        if (Covered(layout.Mesh, default, u * aspect, v))
                        {
                            Assert.True(open < 0.1f, $"glare {open} over the cockpit at ({u}, {v}), aspect {aspect}, touch {touch}");
                        }
                        else
                        {
                            Assert.True(open > 0f, $"no glare in the open window at ({u}, {v}), aspect {aspect}, touch {touch}");
                        }
                    }
                }

                Assert.Equal(1f, layout.Window(0f, 0f));
                Assert.Equal(1f, layout.Window(0.6f * aspect, 0.6f));
                Assert.Equal(1f, layout.Window(-0.6f * aspect, -0.6f));
            }
        }
    }

    [Fact]
    public void TheStarsGlare_FadesBeforeTheWindowsEdge()
    {
        var layout = Build(16f / 9f, touch: false);
        float before = 1f;
        for (float v = -0.60f; v > -0.80f; v -= 0.002f)
        {
            float open = layout.Window(1.0f, v);
            Assert.True(open <= before && before - open < 0.06f, $"the glare jumps from {before} to {open} at {v}");
            before = open;
        }

        Assert.Equal(0f, before);
    }

    public static IEnumerable<object[]> HudScales()
        => from aspect in new[] { 4f / 3f, 1.6f, 16f / 9f, 21f / 9f } from scale in new[] { 0.8f, 1f, 1.3f, 1.6f } select new object[] { aspect, scale };

    [Theory]
    [MemberData(nameof(HudScales))]
    public void TheDisplays_StandBesideTheHudsFlightStrip_AndOverItsKeyHint(float aspect, float scale)
    {
        // In HUD units: a larger UI scale is a smaller canvas on the same picture.
        float canvasH = Math.Max(HudH, HudW / aspect) / scale, canvasW = canvasH * aspect;
        var strip = new HudRect((canvasW / 2f) - 270f, canvasH - 182f, 540f, 182f);
        var hint = new HudRect(0f, canvasH - 34f, canvasW, 24f);
        float half = canvasH / 2f;
        var layout = CockpitLayout.Build(new CockpitView(aspect, 270f / half, keyHint: 34f / half), CockpitPalette.For(0));
        Assert.InRange(layout.Slots.Count, 4, 5);
        foreach (var slot in layout.Slots)
        {
            var rect = new HudRect((canvasW / 2f) + (slot.X0 * half), half - (slot.V1 * half), slot.Width * half, slot.Height * half);
            Assert.False(rect.Overlaps(strip), $"{slot.Kind} lies under the instruments at {aspect}, UI scale {scale}");
            Assert.False(rect.Overlaps(hint), $"{slot.Kind} lies under the key hint at {aspect}, UI scale {scale}");
            Assert.True(rect.W * scale > 60f && rect.H * scale > 30f, $"{slot.Kind} is too small to read at {aspect}, UI scale {scale}: {rect}");
        }
    }

    [Theory]
    [InlineData(1920f, 1080f)]
    [InlineData(2400f, 1080f)]
    [InlineData(2048f, 1536f)]
    [InlineData(1280f, 800f)]
    public void OnATouchScreen_TheDisplaysStandUnderTheButtons(float w, float h)
    {
        var touch = TouchReservation.ForScreen(TouchCluster.Flight, w, h, 1f);
        float aspect = w / h, strip = CockpitLayout.TouchStripOf(touch, CockpitLayout.TouchRowHalf(aspect));
        Assert.True(strip > 0f);
        var layout = CockpitLayout.Build(new CockpitView(aspect, 0.6f, touch: true, strip), CockpitPalette.For(0));
        Assert.Equal(5, layout.Slots.Count);
        float half = touch.CanvasH / 2f;
        foreach (var slot in layout.Slots)
        {
            var rect = new HudRect((touch.CanvasW / 2f) + (slot.X0 * half), half - (slot.V1 * half), slot.Width * half, slot.Height * half);
            Assert.False(touch.Hits(rect), $"{slot.Kind} lies under a touch control on {w} x {h}");
        }
    }

    [Fact]
    public void WithoutTouch_ThereIsNoStrip() => Assert.Equal(0f, CockpitLayout.TouchStripOf(TouchReservation.None, 0.8f));

    [Fact]
    public void TheParts_AreThere_AndTheMeshStaysSmall()
    {
        var layout = Build(16f / 9f, touch: false);
        var kinds = layout.Mesh.Parts.Select(p => p.Kind).ToList();
        Assert.Equal(2, kinds.Count(k => k == CockpitPartKind.Strut));
        Assert.Equal(2, kinds.Count(k => k == CockpitPartKind.Gusset));
        Assert.Single(kinds, CockpitPartKind.UpperFrame);
        Assert.Single(kinds, CockpitPartKind.Console);
        Assert.Equal(2, kinds.Count(k => k == CockpitPartKind.SidePanel));
        Assert.Contains(CockpitPartKind.Button, kinds);
        Assert.Equal(
            new[] { CockpitDisplayKind.Attitude, CockpitDisplayKind.Boost, CockpitDisplayKind.Speed, CockpitDisplayKind.Hull, CockpitDisplayKind.Shield },
            layout.Slots.OrderBy(s => s.X0).Select(s => s.Kind).ToArray());
        Assert.True(layout.Mesh.Vertices.Count < 1200, $"{layout.Mesh.Vertices.Count} vertices");
        Assert.Equal(layout.Mesh.Faces.Count * 4, layout.Mesh.Vertices.Count);
    }

    [Fact]
    public void EveryFace_TurnsItsClockwiseSideOutward()
    {
        // Unity shows the side a triangle's corners run round clockwise; its normal is then the cross product below.
        var mesh = Build(16f / 9f, touch: false).Mesh;
        for (int f = 0; f < mesh.Faces.Count; f++)
        {
            Vector3 a = mesh.Vertices[f * 4], b = mesh.Vertices[(f * 4) + 1], c = mesh.Vertices[(f * 4) + 2], d = mesh.Vertices[(f * 4) + 3];
            Assert.True(Vector3.Dot(Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a), mesh.Faces[f].Normal) > 0f, $"face {f}");
        }

        // The panels the pilot looks at face the pilot.
        foreach (var part in mesh.Parts.Where(p => p.Kind is CockpitPartKind.SidePanel or CockpitPartKind.Console or CockpitPartKind.Strut or CockpitPartKind.Bezel))
        {
            Assert.True(mesh.Faces[part.FirstFace].Normal.Z < -0.2f, part.Kind.ToString());
        }
    }

    [Theory]
    [InlineData(0.25f)]
    [InlineData(5f)]
    [InlineData(float.PositiveInfinity)]
    public void OddWindowShapes_StillBuild(float aspect)
    {
        foreach (bool touch in new[] { false, true })
        {
            var layout = CockpitLayout.Build(new CockpitView(aspect, 99f, touch, 0f), CockpitPalette.For(0xFF0000));
            Assert.Empty(layout.Slots); // no room for displays: none, but no crash
            Assert.DoesNotContain(layout.Mesh.Vertices, p => float.IsNaN(p.X) || float.IsNaN(p.Y) || float.IsNaN(p.Z));
        }
    }
}
