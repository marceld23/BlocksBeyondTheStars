// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Client;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The mouth of a rolled animal (<see cref="CreatureMouth"/>): a line that stands out of the snout by a hair all along, so that it is
/// seen everywhere and nowhere reads as a strap.</summary>
public sealed class CreatureMouthTests
{
    /// <summary>What the game rounds its boxes by from Medium up on the desktop.</summary>
    private const float Round = 0.12f;

    private static IEnumerable<(CreatureFaceKit Face, BuildShape Shape)> Snouts()
    {
        var tempers = new[] { "Passive", "Skittish", "Territorial", "Aggressive" };
        for (uint i = 0; i < 4000; i++)
        {
            var t = new BodyTraits(1 + (i * 2654435761u), 2 + (int)(i % 4 * 2), 1 + (int)(i / 7 % 4), 0.5f + (i % 11 * 0.17f), i % 3 == 0 ? "Cave" : "Land", tempers[i / 5 % 4]);
            var build = CreatureStance.BuildFor(t);
            var shape = CreatureStance.ShapeFor(t, build);
            var face = CreatureFaceKit.For(t, build, shape);
            if (!face.HasBeak && face.Muzzle != CreatureMuzzle.None)
            {
                yield return (face, shape);
            }
        }
    }

    /// <summary>How far a box stands out of one side of the snout at a place along it.</summary>
    private static float Proud(in BodyBox box, in CreatureFaceKit face, in BuildShape shape, float z)
        => (box.Hard.WidthAt(z) - CreatureMouth.SnoutWidth(face, shape, z)) * 0.5f;

    [Fact]
    public void EverySnout_Occurs()
        => Assert.Equal(5, Snouts().Select(s => s.Face.Muzzle).Distinct().Count());

    [Fact]
    public void TheLine_StandsOutByAHair_AllAlong()
    {
        foreach (var (face, shape) in Snouts())
        {
            var mouth = CreatureMouth.For(face, shape, Round);
            for (int i = 0; i <= 8; i++)
            {
                float z = mouth.Line.Rear + ((mouth.Line.Front - mouth.Line.Rear) * i / 8f);
                Assert.InRange(Proud(mouth.Line, face, shape, z), 0.0002f, 0.0078f);
            }

            Assert.InRange(mouth.Line.Front - face.Depth, 0.001f, 0.006f); // seen from the front, and no lip
            Assert.InRange(mouth.Line.Size.Y / shape.HeadH, 0.02f, 0.035f);
        }
    }

    /// <summary>The spikes at the front corners: a board with square corners on a snout with round ones.</summary>
    [Fact]
    public void AtTheTip_TheLineIsDrawnInLikeTheSnout()
    {
        foreach (var (face, shape) in Snouts())
        {
            var mouth = CreatureMouth.For(face, shape, Round);
            Assert.True(mouth.Line.Taper.Soft.Front && !mouth.Line.Taper.Soft.Back);
            Assert.True(mouth.Line.WidthAt(mouth.Line.Front) < CreatureMouth.SnoutWidth(face, shape, face.Depth) * 0.98f);
            Assert.True(CreatureMouth.For(face, shape, 0f).Line.Taper.Soft.IsNone); // square boxes get a square line
        }
    }

    [Fact]
    public void TheCorners_GoOnFromTheLine_UpTheSnout_AndEndBeforeTheSkull()
    {
        double turn = CreatureMouth.CornerDegrees * Math.PI / 180.0;
        foreach (var (face, shape) in Snouts())
        {
            var mouth = CreatureMouth.For(face, shape, Round);
            float along = mouth.Corner.Size.Z * 0.5f * (float)Math.Cos(turn), up = mouth.Corner.Size.Z * 0.5f * (float)Math.Sin(turn);
            float high = mouth.Line.Size.Y;
            Assert.InRange(mouth.Corner.At.Z + along, mouth.Line.Rear - (0.1f * high), mouth.Line.Rear + high); // no gap to the line
            Assert.InRange(mouth.Corner.At.Y - up, -high, high * 0.5f);
            Assert.True(mouth.Corner.At.Z - along > -0.02f, "it runs into the skull");
            Assert.True(mouth.Corner.At.Y + up + high < face.Upper * 0.75f, "it ends under the eyes");
            Assert.InRange(Proud(mouth.Corner, face, shape, mouth.Corner.At.Z), 0.0002f, 0.0078f);
        }
    }

    [Theory]
    [InlineData("CreatureBuilder.Face.cs", "if (LookProbe.FacesOff || !GameLook.Coats)")] // Low, Potato and the browser keep the one board
    [InlineData("CreatureBuilder.Face.cs", "new Vector3(width + (0.016f * u), thick, length), dark, narrow)")]
    [InlineData("CreatureBuilder.Face.cs", "_coat.Bare(face.Pale ? CoatPart.Belly : CoatPart.Jaw)")]
    [InlineData("CreatureBuilder.Materials.cs", "=> !LookProbe.FacesOff && GameLook.Coats && !WholeBody && _hides.For(part) == \"bristles\" && HideTex(\"fur\") != null")]
    [InlineData("LookProbe.cs", "case \"faces\": FacesOff = true; return true;")]
    public void TheFace_IsForTheDesktop_FromMediumUp(string script, string line)
        => Assert.Contains(line, File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", script)));
}
