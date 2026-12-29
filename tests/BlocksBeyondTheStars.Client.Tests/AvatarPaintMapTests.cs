// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4774: a painted skin keeps every dot at its place, whatever shape the figure's boxes get. <see cref="Pinned"/> is a literal
/// copy of the formula the painted skins were drawn for (the state before the figure got real joints): the boxes the painting is
/// laid over, the side each face shows, the way a top or a bottom goes on with its sides. It is written out on purpose and calls
/// nothing of the game: when a number of the game moves, this test says so. Do not "update" it to follow the game.
/// </summary>
public sealed class AvatarPaintMapTests
{
    /// <summary>The formula as it was, number by number.</summary>
    private static class Pinned
    {
        public const int Texels = 32;

        /// <summary>Name, part (0 torso, 1 arms, 2 legs, 3 helmet), row (1 = the right limb), centre, size, the strip of a helmet
        /// bar's front lip (-1 = none) and the edge it runs past (1 right, 2 left, 3 chin, 4 top).</summary>
        public static readonly (string Name, int Part, int Row, Vector3 Center, Vector3 Size, int LipChunk, int Lip)[] Segments =
        {
            ("Pelvis", 0, 0, new(0f, 0.97f, 0f), new(0.46f, 0.22f, 0.28f), -1, 0),
            ("Abdomen", 0, 0, new(0f, 1.18f, 0f), new(0.46f, 0.26f, 0.30f), -1, 0),
            ("Chest", 0, 0, new(0f, 1.45f, 0f), new(0.58f, 0.40f, 0.34f), -1, 0),
            ("ShoulderL", 0, 0, new(-0.30f, 1.55f, 0f), new(0.18f, 0.18f, 0.30f), -1, 0),
            ("ShoulderR", 0, 0, new(0.30f, 1.55f, 0f), new(0.18f, 0.18f, 0.30f), -1, 0),
            ("ArmLeftUpper", 1, 0, new(0f, -0.21f, 0f), new(0.16f, 0.42f, 0.16f), -1, 0),
            ("ArmLeftLower", 1, 0, new(0f, -0.63f, 0f), new(0.15f, 0.42f, 0.15f), -1, 0),
            ("ArmLeftElbowJoint", 1, 0, new(0f, -0.42f, 0f), new(0.17f, 0.12f, 0.17f), -1, 0),
            ("ArmLeftHandMesh", 1, 0, new(0f, -0.92f, 0f), new(0.2f, 0.16f, 0.2f), -1, 0),
            ("ArmRightUpper", 1, 1, new(0f, -0.21f, 0f), new(0.16f, 0.42f, 0.16f), -1, 0),
            ("ArmRightLower", 1, 1, new(0f, -0.63f, 0f), new(0.15f, 0.42f, 0.15f), -1, 0),
            ("ArmRightElbowJoint", 1, 1, new(0f, -0.42f, 0f), new(0.17f, 0.12f, 0.17f), -1, 0),
            ("ArmRightHandMesh", 1, 1, new(0f, -0.92f, 0f), new(0.2f, 0.16f, 0.2f), -1, 0),
            ("LegLeftUpper", 2, 0, new(0f, -0.23f, 0f), new(0.22f, 0.46f, 0.22f), -1, 0),
            ("LegLeftLower", 2, 0, new(0f, -0.67f, 0f), new(0.20f, 0.42f, 0.20f), -1, 0),
            ("LegLeftKneeJoint", 2, 0, new(0f, -0.46f, 0f), new(0.23f, 0.13f, 0.21f), -1, 0),
            ("LegLeftFoot", 2, 0, new(0f, -0.90f, 0.06f), new(0.24f, 0.12f, 0.32f), -1, 0),
            ("LegRightUpper", 2, 1, new(0f, -0.23f, 0f), new(0.22f, 0.46f, 0.22f), -1, 0),
            ("LegRightLower", 2, 1, new(0f, -0.67f, 0f), new(0.20f, 0.42f, 0.20f), -1, 0),
            ("LegRightKneeJoint", 2, 1, new(0f, -0.46f, 0f), new(0.23f, 0.13f, 0.21f), -1, 0),
            ("LegRightFoot", 2, 1, new(0f, -0.90f, 0.06f), new(0.24f, 0.12f, 0.32f), -1, 0),
            ("SuitHelmetTop", 3, 0, new(0f, 0.56f, 0f), new(1.16f, 0.16f, 1.16f), 4, 4),
            ("SuitHelmetBack", 3, 0, new(0f, 0.04f, -0.55f), new(1.16f, 1.2f, 0.14f), -1, 0),
            ("SuitHelmetL", 3, 0, new(-0.55f, 0.04f, 0.03f), new(0.14f, 1.2f, 1.1f), 0, 2),
            ("SuitHelmetR", 3, 0, new(0.55f, 0.04f, 0.03f), new(0.14f, 1.2f, 1.1f), 2, 1),
            ("SuitHelmetChin", 3, 0, new(0f, -0.56f, 0.03f), new(1.16f, 0.14f, 1.1f), 3, 3),
        };

        /// <summary>The strip chunk of each face (+x, -x, +y, -y, +z, -z), by part and row; -1 = none.</summary>
        private static readonly int[][] Chunks =
        {
            new[] { 3, 1, -1, -1, 0, 2 }, // torso
            new[] { 3, 1, -1, -1, 0, 2 }, // left limb
            new[] { 5, 7, -1, -1, 4, 6 }, // right limb
            new[] { 2, 0, 4, 3, -1, 1 },  // helmet
        };

        public static (Vector3 Min, Vector3 Max) Box(int part, int row)
        {
            Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
            foreach (var s in Segments.Where(s => s.Part == part && s.Row == row))
            {
                min = Vector3.Min(min, s.Center - (s.Size * 0.5f));
                max = Vector3.Max(max, s.Center + (s.Size * 0.5f));
            }

            return (min, max);
        }

        /// <summary>The character of the painting at a point of a face (the point in units of the box, -0.5 to 0.5), or '#' for the
        /// plain colour beside the strips.</summary>
        public static char Symbol(int segment, int face, Vector3 unit, string pixels)
        {
            var s = Segments[segment];
            var (min, max) = Box(s.Part, s.Row);
            int[] chunks = Chunks[s.Part == 3 ? 3 : s.Part == 0 ? 0 : 1 + s.Row];
            Vector3 p = s.Center + (unit * s.Size);
            int chunk = chunks[face];
            if (chunk < 0 && (face == 2 || face == 3))
            {
                // A top or bottom: four triangles, each going on with the last row its side shows.
                int side = MathF.Abs(unit.X) >= MathF.Abs(unit.Z) ? (unit.X > 0f ? 0 : 1) : unit.Z > 0f ? 4 : 5;
                float edge = Clamp01((s.Center.Y + ((face == 2 ? 0.5f : -0.5f) * s.Size.Y) - min.Y) / (max.Y - min.Y)) * Texels;
                int row = face == 2 ? (int)MathF.Ceiling(edge - 1e-4f) - 1 : (int)MathF.Floor(edge + 1e-4f);
                return At(chunks[side], U(side, p, min, max), (Math.Clamp(row, 0, Texels - 1) + 0.5f) / Texels, pixels);
            }

            if (chunk >= 0)
            {
                return At(chunk, U(face, p, min, max), V(face, p, min, max), pixels);
            }

            if (face != 4 || s.LipChunk < 0)
            {
                return '#';
            }

            float xf = (p.X - (s.Center.X - (s.Size.X * 0.5f))) / s.Size.X, yf = (p.Y - (s.Center.Y - (s.Size.Y * 0.5f))) / s.Size.Y;
            float across = 1f - ((p.X - min.X) / (max.X - min.X)), up = (p.Y - min.Y) / (max.Y - min.Y);
            var (u, v) = s.Lip switch
            {
                1 => (1f - ((1f - xf) * 0.125f), up),
                2 => (xf * 0.125f, up),
                3 => (across, 1f - (yf * 0.125f)),
                _ => (across, (1f - yf) * 0.125f),
            };
            return At(s.LipChunk, u, v, pixels);
        }

        private static float U(int face, Vector3 p, Vector3 min, Vector3 max) => face switch
        {
            0 => (p.Z - min.Z) / (max.Z - min.Z),
            1 => (p.Z - max.Z) / (min.Z - max.Z),
            5 => (p.X - min.X) / (max.X - min.X),
            _ => 1f - ((p.X - min.X) / (max.X - min.X)),
        };

        private static float V(int face, Vector3 p, Vector3 min, Vector3 max) => face switch
        {
            2 => (p.Z - max.Z) / (min.Z - max.Z),
            3 => (p.Z - min.Z) / (max.Z - min.Z),
            _ => (p.Y - min.Y) / (max.Y - min.Y),
        };

        private static float Clamp01(float f) => MathF.Max(0f, MathF.Min(1f, f));

        private static char At(int chunk, float u, float v, string pixels)
        {
            int x = Math.Min(Texels - 1, (int)(Clamp01(u) * Texels)), up = Math.Min(Texels - 1, (int)(Clamp01(v) * Texels));
            return pixels[(chunk * Texels * Texels) + ((Texels - 1 - up) * Texels) + x];
        }
    }

    /// <summary>The paintings of every template and every pioneer skin, plus a made-up one in which neighbouring dots always differ.</summary>
    private static IEnumerable<(string Name, int Part, string Pixels)> Paintings()
    {
        foreach (var skin in TestContent.Shared.Skins)
        {
            for (int part = 0; part < BodyPaint.PartCount; part++)
            {
                yield return (skin.Key, part, skin.Paint[part]);
            }
        }

        foreach (var skin in PixelSkinPool.Parse(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "pioneer_skins.json"))).Skins)
        {
            for (int part = 0; part < BodyPaint.PartCount; part++)
            {
                yield return (skin.Key, part, skin.PartPixels(part));
            }
        }

        for (int part = 0; part < BodyPaint.PartCount; part++)
        {
            int length = BodyPaint.ExpectedLength(part);
            yield return ("dots", part, string.Create(length, 0, (span, _) =>
            {
                for (int i = 0; i < span.Length; i++)
                {
                    span[i] = PixelSkins.Alphabet[((i % 32 * 7) + (i / 32 % 32 * 3) + (i / 1024 * 11)) % 31];
                }
            }));
        }
    }

    [Fact]
    public void EveryBox_StaysWhereTheSkinsWerePainted()
    {
        Assert.Equal(Pinned.Segments, AvatarPaintMap.Boxes.Select(b => (b.Name, b.Part, b.Row, b.Center, b.Size, b.LipChunk, (int)b.Lip))
            .OrderBy(b => Array.FindIndex(Pinned.Segments, s => s.Name == b.Name)));
        foreach (var s in Pinned.Segments)
        {
            Assert.Same(AvatarPaintMap.Boxes.Single(b => b.Name == s.Name), AvatarPaintMap.Of(s.Name));
            Assert.Equal(Pinned.Box(s.Part, s.Row), AvatarPaintMap.BoundsOf(s.Part, s.Row));
        }

        Assert.Throws<ArgumentException>(() => AvatarPaintMap.Of("Tail"));
    }

    [Fact]
    public void EveryDot_OfEverySkin_StaysAtItsPlace()
    {
        const int points = 64;
        foreach (var (name, part, pixels) in Paintings().Where(p => p.Pixels.Length > 0))
        {
            Assert.Equal(BodyPaint.ExpectedLength(part), pixels.Length);
            for (int segment = 0; segment < Pinned.Segments.Length; segment++)
            {
                if (Pinned.Segments[segment].Part != part)
                {
                    continue;
                }

                var box = AvatarPaintMap.Of(Pinned.Segments[segment].Name);
                for (int face = 0; face < 6; face++)
                {
                    for (int i = 0; i < points * points; i++)
                    {
                        float a = (((i % points) + 0.5f) / points) - 0.5f, b = (((i / points) + 0.5f) / points) - 0.5f;
                        var unit = face switch
                        {
                            0 or 1 => new Vector3(face == 0 ? 0.5f : -0.5f, b, a),
                            2 or 3 => new Vector3(a, face == 2 ? 0.5f : -0.5f, b),
                            _ => new Vector3(a, b, face == 4 ? 0.5f : -0.5f),
                        };
                        char was = Pinned.Symbol(segment, face, unit, pixels), now = Shown(box, face, unit, pixels);
                        if (was != now)
                        {
                            Assert.Fail($"{name}: {box.Name}, face {face}, at {unit}: '{was}' became '{now}'");
                        }
                    }
                }
            }
        }
    }

    /// <summary>What the figure shows at a point, put together from the map the way <c>PlayerAvatar.PaintMesh.cs</c> lays its
    /// corners.</summary>
    private static char Shown(PaintedBox box, int face, Vector3 unit, string pixels)
    {
        const int texels = 32;
        var (min, max) = AvatarPaintMap.BoundsOf(box.Part, box.Row);
        int[] chunks = AvatarPaintMap.ChunksOf(box.Part, box.Row);
        Vector3 p = box.Center + (unit * box.Size);
        int chunk = chunks[face];
        float u, v;
        if (chunk < 0 && (face == 2 || face == 3))
        {
            int side = MathF.Abs(unit.X) >= MathF.Abs(unit.Z) ? (unit.X > 0f ? 0 : 1) : unit.Z > 0f ? 4 : 5;
            chunk = chunks[side];
            u = AvatarPaintMap.Across(side, p, min, max);
            v = BodyPaintEdges.TexelCentre(BodyPaintEdges.EdgeTexel(AvatarPaintMap.Up(0, p, min, max), face == 2, texels), texels);
        }
        else if (chunk < 0)
        {
            if (face != 4 || box.LipChunk < 0 || box.Lip == PaintLip.None)
            {
                return '#';
            }

            chunk = box.LipChunk;
            (u, v) = AvatarPaintMap.OnLip(box.Lip, p, box.Center, box.Size, min, max);
        }
        else
        {
            (u, v) = (AvatarPaintMap.Across(face, p, min, max), AvatarPaintMap.Up(face, p, min, max));
        }

        int x = Math.Clamp((int)(u * texels), 0, texels - 1), up = Math.Clamp((int)(v * texels), 0, texels - 1);
        return pixels[(chunk * texels * texels) + ((texels - 1 - up) * texels) + x];
    }

    /// <summary>#4773: what counts as a painted body, over everything that wears a painting in the game.</summary>
    [Fact]
    public void ABodyIsPainted_WhenAnyPartOfItIs_AndADrawnFaceIsNone()
    {
        static bool Painted(Func<int, string?> part) => AvatarPaintMap.IsPainted(part(0), part(1), part(2), part(3));

        var skins = TestContent.Shared.Skins;
        Assert.Equal(6, skins.Count);
        Assert.All(skins, skin => Assert.True(Painted(i => skin.Paint[i]), skin.Key)); // blue_spacesuit paints its helmet only
        Assert.Contains(skins, skin => skin.Paint[BodyPaint.Torso].Length == 0 && skin.Paint[BodyPaint.Helmet].Length > 0);

        var pioneers = PixelSkinPool.Parse(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "pioneer_skins.json"))).Skins;
        Assert.Equal(8, pioneers.Count);
        Assert.All(pioneers, skin => Assert.True(Painted(skin.PartPixels), skin.Key));

        Assert.True(Painted(i => AlienVisitorLook.BodyPaintFor(AlienVisitorLook.Ml11, i)));
        Assert.True(Painted(i => AlienVisitorLook.BodyPaintFor(AlienVisitorLook.Zorby, i)));
        foreach (string look in new[] { "settler", IncidentWire.TumbliLook, "robber", string.Empty })
        {
            Assert.False(Painted(i => AlienVisitorLook.BodyPaintFor(look, i)), look); // a Tumbli's face is drawn, its body is not
        }

        Assert.False(AvatarPaintMap.IsPainted(null, null, null, null));
        for (int part = 0; part < BodyPaint.PartCount; part++)
        {
            int only = part;
            string right = new('0', BodyPaint.ExpectedLength(part));
            Assert.True(Painted(i => i == only ? right : string.Empty));
            Assert.False(Painted(i => i == only ? right[1..] : null)); // the figure ignores a text of the wrong length, too
        }
    }

    [Fact]
    public void TheFigure_AndTheOwnHand_ReadTheMap_AndNoCubeDecidesWhereADotLies()
    {
        string figure = ClientTestPaths.ScriptPartsText("PlayerAvatar");
        Assert.Contains("var map = AvatarPaintMap.Of(go.name);", figure);
        Assert.Contains("AvatarPaintMap.BoundsOf(map.Part, map.Row)", figure);
        Assert.Contains("private static float FaceU(PaintMeshBuild m, int f, Vector3 p) => AvatarPaintMap.Across(", figure);
        Assert.Contains("private static float FaceV(PaintMeshBuild m, int f, Vector3 p) => AvatarPaintMap.Up(", figure);
        Assert.Contains("PaintedHands = { AvatarPaintMap.Of(\"ArmLeftHandMesh\"), AvatarPaintMap.Of(\"ArmRightHandMesh\") }", figure);
        Assert.Contains("_colours.SetPainted(AvatarPaintMap.IsPainted(", figure);

        string dir = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");
        Assert.Contains("material.color = Dark ? ShaderColor.Srgb(chosen) : chosen;", File.ReadAllText(Path.Combine(dir, "AvatarColours.cs")));

        // The own hand has one correction and not two: stored in linear for every hand, put right by the view that shows it. The colour at the
        // end of that way is in HeldItemEditModeTests.
        Assert.Contains(": new Material(shader) { color = ShaderColor.Srgb(color) };", File.ReadAllText(Path.Combine(dir, "HeldItem.cs")));
        Assert.Contains("var chosen = again ? cloth.color : cloth.color.gamma;", File.ReadAllText(Path.Combine(dir, "Viewmodel.Stance.cs")));
    }
}
