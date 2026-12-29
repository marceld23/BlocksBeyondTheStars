// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Client.Feel;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.Feel;

/// <summary>#4778: where the cubes of a stock face lie in every mood. The face at rest is the one from before, no cube runs into
/// another, and two moods never look alike, on no skin and behind no beard.</summary>
public sealed class FaceExpressionsTests
{
    private const int Seeds = 4000;

    private static readonly FaceMood[] Moods = Enum.GetValues<FaceMood>();
    private static readonly LowerFace[] Lowers = Enum.GetValues<LowerFace>();

    /// <summary>The skin tones the server gives its people (<c>MakeNpc</c>), the four of the androids and the guard's.</summary>
    private static readonly int[] Skins = { 0xFFE0C4, 0xF2C9A0, 0xE8B98A, 0xD9A066, 0xC68642, 0xA9713A, 0x8D5524, 0x6B3F1E, 0x4A2A15 };

    private static readonly int[] Machines = { 0xBFC7CF, 0xD5DBE1, 0xA8B2BC, 0xC9CCB8, 0x3A1F5C, 0xE8EDF2 };

    private static readonly (float R, float G, float B) DefaultBrow = (0.18f, 0.14f, 0.11f);

    private static FaceBox[] Boxes(in FaceShape face, in FacePose pose)
    {
        var boxes = new FaceBox[FaceExpressions.PartCount];
        FaceExpressions.Boxes(face, pose, boxes);
        return boxes;
    }

    /// <summary>Every pose a face can be asked for: the moods, the talking mouth, the startle.</summary>
    private static IEnumerable<(string Name, FacePose Pose)> Poses(FaceShape face)
        => Moods.Select(m => (m.ToString(), FaceExpressions.Of(m, face)))
            .Concat(Enumerable.Range(0, FaceExpressions.TalkShapes).Select(i => ("talk " + i, FaceExpressions.Talking(i))))
            .Append(("startle", FaceMotion.Startled));

    private static FaceBox Of(FaceBox[] boxes, FacePart part) => boxes[(int)part];

    private static void Near(FaceBox box, float x, float y, float z, float w, float h, float d)
    {
        foreach (var (now, then) in new[] { (box.X, x), (box.Y, y), (box.Z, z), (box.W, w), (box.H, h), (box.D, d), (box.Roll, 0f) })
        {
            Assert.InRange(now, then - 1e-5f, then + 1e-5f);
        }
    }

    [Fact]
    public void AtRest_APlayersFace_IsTheFaceFromBefore_AndSoAreEverybodysEyesAndMouth()
    {
        for (int seed = 0; seed < Seeds; seed++)
        {
            // A literal copy of the numbers the figure was built from until #4778.
            float eyeDX = 0.11f, eyeY = 0.075f, browY = 0.175f, browW = 0.38f, mouthW = 0.20f, mouthY = -0.175f, pupilW = 0.085f;
            if (seed != 0)
            {
                eyeDX += Jit(seed, 1) * 0.02f;
                eyeY += Jit(seed, 2) * 0.02f;
                browY += Jit(seed, 3) * 0.025f;
                browW += Jit(seed, 4) * 0.06f;
                mouthW += Jit(seed, 5) * 0.06f;
                mouthY += Jit(seed, 6) * 0.015f;
                pupilW += Jit(seed, 7) * 0.012f;
            }

            foreach (var lower in new[] { LowerFace.Breather, LowerFace.Bare })
            {
                var rest = Boxes(FaceShape.For(seed, lower, lower == LowerFace.Breather), default);
                Near(Of(rest, FacePart.EyeL), -eyeDX, eyeY, 0.50f, 0.17f, 0.13f, 0.05f);
                Near(Of(rest, FacePart.EyeR), eyeDX, eyeY, 0.50f, 0.17f, 0.13f, 0.05f);
                Near(Of(rest, FacePart.PupilL), -eyeDX, eyeY - 0.015f, 0.53f, pupilW, 0.10f, 0.03f);
                Near(Of(rest, FacePart.PupilR), eyeDX, eyeY - 0.015f, 0.53f, pupilW, 0.10f, 0.03f);
                Near(Of(rest, FacePart.Mouth), 0f, mouthY, 0.49f, mouthW, 0.045f, 0.04f);
                Assert.Equal(7, rest.Count(b => b.Shown));
                if (lower == LowerFace.Breather)
                {
                    // Two halves that lie over each other in the middle: together the one bar.
                    float half = (browW * 0.5f) + 0.0205f, x = (browW - half) * 0.5f;
                    Near(Of(rest, FacePart.BrowL), -x, browY, 0.50f, half, 0.05f, 0.045f);
                    Near(Of(rest, FacePart.BrowR), x, browY, 0.50f, half, 0.05f, 0.045f);
                }
            }
        }
    }

    [Fact]
    public void TheLowerFaces_AreTheOnesFromBefore()
    {
        for (int seed = 0; seed < 400; seed++)
        {
            var face = FaceShape.For(seed, LowerFace.FullBeard);
            float top = face.MouthY + 0.0225f, bottom = face.MouthY - 0.0225f, half = face.MouthW / 2f, chin = bottom - 0.0125f, inner = half + 0.03f;
            var full = LowerFaceParts.For(face).ToDictionary(p => p.Name, p => p.Box);
            Assert.Equal(8, full.Count);
            Near(full["Moustache"], 0f, top + 0.0425f, 0.52f, Math.Max(0.26f, face.MouthW + 0.16f), 0.07f, 0.05f);
            Near(full["BeardJaw"], 0f, -0.42f, 0.26f, 1.02f, 0.20f, 0.52f);
            Near(full["BeardSideL"], -0.47f, -0.18f, 0.25f, 0.12f, 0.64f, 0.52f);
            Near(full["BeardChin"], 0f, (chin - 0.32f) / 2f, 0.51f, 1.0f, chin + 0.32f, 0.05f);
            Near(full["BeardCheekR"], (inner + 0.5f) / 2f, (top + 0.03f + chin) / 2f, 0.51f, 0.5f - inner, top + 0.03f - chin, 0.05f);
            Near(full["BeardHang"], 0f, -0.62f, 0.38f, 0.70f, 0.20f, 0.26f);

            var plain = LowerFaceParts.For(FaceShape.For(seed, LowerFace.Moustache)).ToDictionary(p => p.Name, p => p.Box);
            Near(plain["MoustacheTipR"], half + 0.05f, top + 0.0425f - 0.055f, 0.51f, 0.06f, 0.07f, 0.05f);
            var goatee = LowerFaceParts.For(FaceShape.For(seed, LowerFace.Goatee)).ToDictionary(p => p.Name, p => p.Box);
            Near(goatee["Goatee"], 0f, (bottom - 0.03f - 0.47f) / 2f, 0.51f, 0.16f, bottom - 0.03f + 0.47f, 0.05f);
            Near(goatee["GoateeTip"], 0f, -0.54f, 0.42f, 0.12f, 0.10f, 0.14f);
        }

        var visor = Assert.Single(LowerFaceParts.For(FaceShape.For(0, LowerFace.Breather)));
        Near(visor.Box, 0f, -0.10f, 0.49f, 0.34f, 0.12f, 0.05f);
        var grille = LowerFaceParts.For(FaceShape.For(0, LowerFace.Grille));
        Assert.Equal(5, grille.Count);
        Near(grille[0].Box, 0f, -0.32f, 0.50f, 0.26f, 0.12f, 0.04f);
        Near(grille[4].Box, 0.075f, -0.32f, 0.52f, 0.022f, 0.08f, 0.02f);
        Assert.Empty(LowerFaceParts.For(FaceShape.For(0, LowerFace.Bare)));
    }

    [Fact]
    public void AVillagersBrows_AreTwo_AndNeverTouchTheRestingEye()
    {
        for (int seed = 0; seed < Seeds; seed++)
        {
            foreach (bool glasses in new[] { false, true })
            {
                var rest = Boxes(FaceShape.For(seed, LowerFace.Bare, glasses: glasses), default);
                FaceBox left = Of(rest, FacePart.BrowL), right = Of(rest, FacePart.BrowR), eye = Of(rest, FacePart.EyeR);
                Assert.True(right.X - (right.W / 2f) - (left.X + (left.W / 2f)) > 0.02f, $"one bar again, seed {seed}");
                Assert.True(right.Y - (right.H / 2f) >= eye.Y + (eye.H / 2f) + 0.0049f, $"the brow lies in the eye, seed {seed}");
                Assert.True(!glasses || right.Y - (right.H / 2f) > FaceExpressions.GlassesTop, "above the frame");
            }
        }
    }

    [Fact]
    public void EveryMood_KeepsItsPlace_OnEveryFace()
    {
        foreach (var lower in Lowers)
        {
            foreach (var (suited, glasses) in new[] { (false, false), (true, false), (false, true) })
            {
                for (int seed = 0; seed < Seeds; seed += lower == LowerFace.Bare ? 1 : 7)
                {
                    var face = FaceShape.For(seed, lower, suited, glasses);
                    foreach (var (name, pose) in Poses(face))
                    {
                        KeepsItsPlace(face, Boxes(face, pose), $"{name}, {lower}, suit {suited}, seed {seed}");
                    }
                }
            }
        }
    }

    private static void KeepsItsPlace(FaceShape face, FaceBox[] boxes, string what)
    {
        Assert.InRange(boxes.Count(b => b.Shown), 5, 13); // five: asleep, two lids, two brows, the mouth
        foreach (var box in boxes)
        {
            Assert.True(box.W > 0f && box.H > 0f && box.D > 0f, what);
            Assert.True(box.Y - (box.H / 2f) >= -0.30f || !box.Shown, "too low: " + what);
        }

        foreach (int side in new[] { 0, 1 })
        {
            float sign = side == 0 ? -1f : 1f;
            FaceBox eye = boxes[side], pupil = boxes[2 + side], brow = boxes[4 + side], lid = boxes[(int)FacePart.LidUpL + side];
            Assert.True((sign * eye.X) - (eye.W / 2f) > 0.003f, "the eyes meet: " + what);
            Assert.True((sign * lid.X) - (lid.W / 2f) >= (eye.Shown ? 0.01f : 0.0179f), "the lids read as one line: " + what);
            Assert.True(!pupil.Shown || (Math.Abs(pupil.X - eye.X) + (pupil.W / 2f) <= (eye.W / 2f) + 1e-4f
                && pupil.Y + (pupil.H / 2f) <= eye.Y + (eye.H / 2f) + 1e-4f && pupil.Y - (pupil.H / 2f) >= eye.Y - (eye.H / 2f) - 1e-4f), "a pupil leaves the eye: " + what);
            Assert.True(face.OneBrow || (sign * brow.X) - (brow.W / 2f) >= 0.0039f, "the brows meet: " + what);
            float high = brow.Y + (brow.H / 2f) + ((float)Math.Abs(Math.Sin(brow.Roll * Math.PI / 180.0)) * brow.W / 2f);
            Assert.True(high <= (face.Suited ? Math.Max(FaceExpressions.VisorBottom, face.BrowY + 0.025f) + 1e-4f : 0.36f), $"the brow is at {high}: {what}");
        }

        MouthKeepsItsPlace(face, boxes, what);
    }

    private static void MouthKeepsItsPlace(FaceShape face, FaceBox[] boxes, string what)
    {
        FaceBox mouth = Of(boxes, FacePart.Mouth), left = Of(boxes, FacePart.MouthL), right = Of(boxes, FacePart.MouthR);
        float from = left.Shown ? left.X - (left.W / 2f) : mouth.X - (mouth.W / 2f), to = right.Shown ? right.X + (right.W / 2f) : mouth.X + (mouth.W / 2f);
        if (face.Lower is LowerFace.Moustache or LowerFace.FullBeard)
        {
            Assert.True(Math.Max(-from, to) <= (face.MouthW / 2f) + 0.0221f, "the mouth runs over the beard: " + what);
        }

        foreach (var part in new[] { FacePart.Mouth, FacePart.MouthL, FacePart.MouthR })
        {
            var box = Of(boxes, part);
            Assert.True(!box.Shown || box.Y + (box.H / 2f) <= face.MouthY + 0.0225f + 1e-5f, "the mouth only moves down: " + what);
        }

        if (left.Shown)
        {
            // The three bars of a smile always touch.
            Assert.True(Math.Abs(left.Y - mouth.Y) < 0.045f && Math.Abs(right.Y - mouth.Y) < 0.045f, what);
            Assert.True(left.X + (left.W / 2f) >= mouth.X - (mouth.W / 2f) && right.X - (right.W / 2f) <= mouth.X + (mouth.W / 2f), what);
        }

        if (face.Lower == LowerFace.Grille)
        {
            Assert.True(mouth.Y - (mouth.H / 2f) > -0.275f, "the mouth runs into the grille: " + what);
        }
    }

    [Fact]
    public void NoTwoFronts_OfDifferentTones_LieInOnePlane()
    {
        foreach (var lower in Lowers)
        {
            for (int seed = 0; seed < 150; seed++)
            {
                var face = FaceShape.For(seed, lower, suited: lower == LowerFace.Breather);
                var beard = LowerFaceParts.For(face).Select(p => (p.Box, Tone: 100 + (int)p.Material)).ToList();
                foreach (var (name, pose) in Poses(face))
                {
                    var all = Boxes(face, pose).Select((b, i) => (Box: b, Tone: ToneOf((FacePart)i))).Where(p => p.Box.Shown).Concat(beard).ToList();
                    for (int i = 0; i < all.Count; i++)
                    {
                        for (int k = i + 1; k < all.Count; k++)
                        {
                            Assert.False(all[i].Tone != all[k].Tone && Math.Abs(all[i].Box.Front - all[k].Box.Front) < 0.0024f && Cover(all[i].Box, all[k].Box),
                                $"cubes {i} and {k} flicker: {name}, {lower}, seed {seed}");
                        }
                    }
                }
            }
        }
    }

    private static int ToneOf(FacePart part) => part switch
    {
        FacePart.EyeL or FacePart.EyeR => 0,
        FacePart.PupilL or FacePart.PupilR => 1,
        FacePart.BrowL or FacePart.BrowR => 2,
        FacePart.LidUpL or FacePart.LidUpR or FacePart.LidLowL or FacePart.LidLowR => 3,
        FacePart.MouthIn => 5,
        FacePart.Teeth => 6,
        _ => 4,
    };

    private static bool Cover(FaceBox a, FaceBox b)
        => Math.Abs(a.X - b.X) < ((a.W + b.W) / 2f) - 1e-4f && Math.Abs(a.Y - b.Y) < ((a.H + b.H) / 2f) - 1e-4f;

    /// <summary>The metal ring of a robot eye stands before a brow and a lid. The brows go above it, so every mood reads on both sides;
    /// the eye itself never shuts.</summary>
    [Fact]
    public void ARobotEye_LeavesBothBrowsInSight()
    {
        foreach (var look in Enumerable.Range(0, 200).Select(CyborgLook.For).Where(l => l.EyeSide != 0).GroupBy(l => (l.EyeSide, l.Headgear)).Select(g => g.First()))
        {
            var parts = look.Parts.Where(p => p.Anchor == CyborgAnchor.Head)
                .Select(p => new FaceBox { X = p.Box.X, Y = p.Box.Y, Z = p.Box.Z, W = p.Box.Width, H = p.Box.Height, D = p.Box.Depth }).ToList();
            for (int seed = 0; seed < 300; seed++)
            {
                var face = FaceShape.For(seed, LowerFace.Bare).BehindGlasses();
                foreach (var (name, pose) in Poses(face))
                {
                    var boxes = Boxes(face, pose);
                    foreach (var brow in new[] { Of(boxes, FacePart.BrowL), Of(boxes, FacePart.BrowR) })
                    {
                        float lean = (float)Math.Abs(Math.Sin(brow.Roll * Math.PI / 180.0)) * brow.W;
                        var room = brow with { H = brow.H + lean };
                        Assert.All(parts.Where(p => Cover(p, room)), p => Assert.True(Math.Abs(brow.Front - p.Front) > 0.0024f, $"a brow flickers in the metal: {name}, seed {seed}"));
                        var ring = parts.First(p => p.W == 0.24f && p.H == 0.2f);
                        Assert.True(brow.Front > ring.Front + 0.0024f, "the ring hides a brow");
                    }
                }
            }
        }

        string figure = System.IO.File.ReadAllText(System.IO.Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "PlayerAvatar.Cyborg.cs"));
        Assert.Contains("_face.WearGlasses();", figure, StringComparison.Ordinal);
    }

    [Fact]
    public void AMachinesWidePupils_StayInTheEye()
    {
        var face = FaceShape.For(0, LowerFace.Grille).WithPupils(0.12f, 0.11f);
        foreach (float gaze in new[] { -0.06f, 0.06f })
        {
            var boxes = Boxes(face, new FacePose { GazeX = gaze });
            Assert.InRange(Math.Abs(Of(boxes, FacePart.PupilR).X - Of(boxes, FacePart.EyeR).X), 0.015f, 0.025f);
            Assert.Equal(0.12f, Of(boxes, FacePart.PupilR).W, 4);
        }
    }

    [Fact]
    public void APlayerInASuit_ShowsCuriosity_WithTheOtherBrow()
    {
        var suited = Boxes(FaceShape.For(0, LowerFace.Breather, suited: true), FaceExpressions.Of(FaceMood.Curious, FaceShape.For(0, LowerFace.Breather, suited: true)));
        Assert.True(Of(suited, FacePart.BrowR).Y - Of(suited, FacePart.BrowL).Y > 0.03f);
    }

    [Fact]
    public void VillagersBrowsAndMouths_StandOutFromEverySkin_AndKeepTheirOwnToneWhereTheyCan()
    {
        int kept = 0;
        foreach (int skin in Skins.Concat(Machines))
        {
            float around = FaceTones.SkinLight(Rgb(skin));
            var mouth = FaceTones.Mouth(Rgb(skin));
            Assert.True(FaceTones.Contrast(FaceTones.Light(mouth), around) >= FaceTones.Least, $"mouth on {skin:X6}");
            Assert.True(mouth.R > mouth.G && mouth.R > mouth.B, "lips are warm");
            var inside = FaceTones.MouthInside(Rgb(skin));
            Assert.True(FaceTones.Contrast(FaceTones.Light(inside), around) >= 1.35f, $"the inside of the mouth on {skin:X6}");
            Assert.True(FaceTones.Contrast(FaceTones.Light(FaceTones.Teeth), FaceTones.Light(inside)) > 5f, "teeth stand out in it");
            Assert.Equal(skin is 0x4A2A15 or 0x3A1F5C, inside != FaceTones.Inside); // the darkest skin and the guard, nobody else
            Assert.True(FaceTones.Contrast(FaceTones.Light(FaceTones.Lid(Rgb(skin))), around) >= 1.35f, $"lid on {skin:X6}");
            kept += mouth == FaceTones.StockMouth ? 1 : 0;
            foreach (var hair in Enumerable.Range(0, NpcLooks.HairToneCount).Select(NpcLooks.HairTone).Append(DefaultBrow))
            {
                var brow = FaceTones.Brow(Rgb(skin), hair);
                Assert.True(FaceTones.Contrast(FaceTones.Light(brow), around) >= FaceTones.Least, $"brow {hair} on {skin:X6}");
                if (FaceTones.Contrast(FaceTones.Light(hair), around) >= FaceTones.Least)
                {
                    Assert.Equal(hair, brow);
                }
            }
        }

        Assert.Equal(Skins.Length + Machines.Length - 4, kept); // the three darkest skins and the guard get lighter lips, nobody else
    }

    [Fact]
    public void NoTwoMoods_LookAlike_OnAnySkin_BehindAnyBeard()
    {
        var closest = (Near: float.MaxValue, Far: float.MaxValue, What: string.Empty, WhatFar: string.Empty);
        var hairs = Enumerable.Range(0, NpcLooks.HairToneCount).Select(NpcLooks.HairTone).ToArray();
        foreach (var lower in Lowers)
        {
            bool player = lower == LowerFace.Breather, machine = lower == LowerFace.Grille;
            var face = FaceShape.For(0, lower, suited: player);
            var near = Moods.Select(m => FacePicture.Paint(face, FaceExpressions.Of(m, face), 198)).ToArray();
            foreach (int skin in machine ? Machines : Skins)
            {
                foreach (var hair in player || machine ? new[] { DefaultBrow } : hairs)
                {
                    var tones = FacePicture.Tones(Rgb(skin), hair, player);
                    var pictures = near.Select(p => FacePicture.Shade(p, 198, tones, 2)).ToArray(); // a head 3 m away: 99 pixels
                    var small = pictures.Select(p => FacePicture.Shrink(p, 99, 37)).ToArray(); // 8 m
                    for (int a = 0; a < Moods.Length; a++)
                    {
                        for (int b = a + 1; b < Moods.Length; b++)
                        {
                            string what = $"{Moods[a]} and {Moods[b]}, {lower}, skin {skin:X6}, hair {hair}";
                            float n = FacePicture.Apart(pictures[a], pictures[b]), f = FacePicture.Apart(small[a], small[b]);
                            closest = n < closest.Near ? (n, closest.Far, what, closest.WhatFar) : closest;
                            closest = f < closest.Far ? (closest.Near, f, closest.What, what) : closest;
                        }
                    }
                }
            }
        }

        // The mean difference in brightness over the whole front of the head, 0 to 255. The closest two are 10.5 and 7.8 apart, worried and annoyed in a grey full beard.
        Assert.True(closest.Near > 9f, $"3 m: {closest.Near:0.0} between {closest.What}; 8 m: {closest.Far:0.0} between {closest.WhatFar}");
        Assert.True(closest.Far > 6.5f, $"8 m: {closest.Far:0.0} between {closest.WhatFar}");
    }

    private static (float R, float G, float B) Rgb(int c) => (((c >> 16) & 255) / 255f, ((c >> 8) & 255) / 255f, (c & 255) / 255f);

    private static float Jit(int seed, int salt)
    {
        unchecked
        {
            uint h = (uint)(seed * 73856093) ^ (uint)(salt * 19349663);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            return ((h & 0xFFFF) / 32767.5f) - 1f;
        }
    }
}

/// <summary>A flat picture of a face from the front, for comparing two of them.</summary>
internal static class FacePicture
{
    /// <summary>Which cube lies in front at every point: 0 = skin, 1.. = the face's parts, 20.. = the lower face, 30 = the visor band.</summary>
    public static byte[] Paint(FaceShape face, FacePose pose, int size)
    {
        var boxes = new FaceBox[FaceExpressions.PartCount];
        FaceExpressions.Boxes(face, pose, boxes);
        var all = boxes.Select((b, i) => (Box: b, Label: (byte)(i + 1))).Where(p => p.Box.Shown)
            .Concat(LowerFaceParts.For(face).Select(p => (p.Box, Label: (byte)(20 + (int)p.Material)))).ToList();
        if (face.Suited)
        {
            all.Add((new FaceBox { Y = 0.36f, Z = 0.52f, W = 1f, H = 0.3f, D = 0.12f }, 30));
        }

        var picture = new byte[size * size];
        foreach (var (box, label) in all.Where(p => p.Box.Front > 0.5f).OrderBy(p => p.Box.Front))
        {
            double turn = box.Roll * Math.PI / 180.0;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            float reachX = ((Math.Abs(cos) * box.W) + (Math.Abs(sin) * box.H)) / 2f, reachY = ((Math.Abs(sin) * box.W) + (Math.Abs(cos) * box.H)) / 2f;
            for (int y = Cell(box.Y - reachY, size); y <= Cell(box.Y + reachY, size); y++)
            {
                for (int x = Cell(box.X - reachX, size); x <= Cell(box.X + reachX, size); x++)
                {
                    float dx = ((x + 0.5f) / size) - 0.5f - box.X, dy = ((y + 0.5f) / size) - 0.5f - box.Y;
                    if (Math.Abs((dx * cos) + (dy * sin)) <= box.W / 2f && Math.Abs((dy * cos) - (dx * sin)) <= box.H / 2f)
                    {
                        picture[(y * size) + x] = label;
                    }
                }
            }
        }

        return picture;
    }

    /// <summary>The brightness (0 to 255) of every label.</summary>
    public static float[] Tones((float R, float G, float B) skin, (float R, float G, float B) hair, bool player)
    {
        var tones = new float[31];
        tones[0] = Bright(skin) * 0.784f; // the skin's texture
        for (int i = 0; i < FaceExpressions.PartCount; i++)
        {
            tones[i + 1] = Bright((FacePart)i switch
            {
                FacePart.EyeL or FacePart.EyeR => (0.96f, 0.97f, 1f),
                FacePart.PupilL or FacePart.PupilR => (0.04f, 0.04f, 0.07f),
                FacePart.BrowL or FacePart.BrowR => player ? hair : FaceTones.Brow(skin, hair),
                FacePart.LidUpL or FacePart.LidUpR or FacePart.LidLowL or FacePart.LidLowR => FaceTones.Lid(skin),
                FacePart.MouthIn => player ? FaceTones.Inside : FaceTones.MouthInside(skin),
                FacePart.Teeth => FaceTones.Teeth,
                _ => player ? FaceTones.StockMouth : FaceTones.Mouth(skin),
            });
        }

        tones[20] = Bright((0.1f, 0.4f, 0.5f));
        tones[21] = Bright(hair);
        tones[22] = Bright((0.4f, 0.43f, 0.47f));
        tones[23] = Bright((0.10f, 0.12f, 0.15f));
        tones[30] = Bright((0.1f, 0.2f, 0.25f));
        return tones;
    }

    /// <summary>The picture in brightness, <paramref name="by"/> times smaller.</summary>
    public static float[] Shade(byte[] picture, int size, float[] tones, int by)
    {
        int small = size / by;
        var shades = new float[small * small];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                shades[(y / by * small) + (x / by)] += tones[picture[(y * size) + x]] / (by * by);
            }
        }

        return shades;
    }

    public static float[] Shrink(float[] picture, int size, int to)
    {
        var small = new float[to * to];
        var weights = new int[to * to];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int at = (y * to / size * to) + (x * to / size);
                small[at] += picture[(y * size) + x];
                weights[at]++;
            }
        }

        return small.Select((v, i) => v / weights[i]).ToArray();
    }

    /// <summary>The root of the mean squared difference.</summary>
    public static float Apart(float[] a, float[] b)
    {
        double sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            sum += (a[i] - b[i]) * (double)(a[i] - b[i]);
        }

        return (float)Math.Sqrt(sum / a.Length);
    }

    private static float Bright((float R, float G, float B) c) => 255f * ((0.3f * c.R) + (0.59f * c.G) + (0.11f * c.B));

    private static int Cell(float v, int size) => Math.Clamp((int)((v + 0.5f) * size), 0, size - 1);
}
