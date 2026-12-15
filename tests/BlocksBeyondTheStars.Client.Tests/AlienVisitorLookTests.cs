// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4407: the looks of the two alien visitors (ML11, Zorby) as plain data — the painted face and the body paintings in the
/// formats the avatar takes (a wrong length would be dropped without a word and the figure would stand there with a
/// villager's face), and the extra boxes that make each one what the class drew: ML11's two antennae with a ball and its
/// three-finger gloves, Zorby's one antenna, its pointed head and its three toes.
/// </summary>
public sealed class AlienVisitorLookTests
{
    [Fact]
    public void OnlyTheTwoVisitors_HaveALook()
    {
        Assert.True(AlienVisitorLook.Is(IncidentWire.Ml11Look));
        Assert.True(AlienVisitorLook.Is(IncidentWire.ZorbyLook));
        Assert.False(AlienVisitorLook.Is(IncidentWire.TumbliLook));
        Assert.False(AlienVisitorLook.Is("settler"));
        Assert.False(AlienVisitorLook.Is(null));
        Assert.Equal(string.Empty, AlienVisitorLook.FaceFor("settler"));
        Assert.Equal(string.Empty, AlienVisitorLook.BodyPaintFor("settler", BodyPaint.Torso));
        Assert.Empty(AlienVisitorLook.PartsFor("settler"));
    }

    [Theory]
    [InlineData(AlienVisitorLook.Ml11)]
    [InlineData(AlienVisitorLook.Zorby)]
    public void TheFace_IsAFullPixelFace_WithEyesAndAMouth(string look)
    {
        string face = AlienVisitorLook.FaceFor(look);

        Assert.Equal(AlienVisitorLook.Size * AlienVisitorLook.Size, face.Length);
        Assert.All(face, c => Assert.Contains(c, PixelSkins.Alphabet));
        Assert.True(face.Count(c => c != '0') > 60, "eyes and a mouth are painted");
        Assert.True(face.Count(c => c == '0') > 300, "the skin shows through around them");

        // Both eyes: the face is painted left and right of the middle, in the upper half.
        int left = 0, right = 0;
        for (int y = 6; y < 20; y++)
        {
            for (int x = 0; x < AlienVisitorLook.Size; x++)
            {
                if (face[(y * AlienVisitorLook.Size) + x] != '0')
                {
                    if (x < 16)
                    {
                        left++;
                    }
                    else
                    {
                        right++;
                    }
                }
            }
        }

        Assert.True(left > 15 && right > 15, $"an eye on each side (left {left}, right {right})");
    }

    [Theory]
    [InlineData(AlienVisitorLook.Ml11)]
    [InlineData(AlienVisitorLook.Zorby)]
    public void ABodyPainting_IsEmptyOrExactlyThePartsSize(string look)
    {
        for (int part = 0; part < BodyPaint.PartCount; part++)
        {
            string paint = AlienVisitorLook.BodyPaintFor(look, part);
            if (paint.Length == 0)
            {
                continue;
            }

            Assert.Equal(BodyPaint.ExpectedLength(part), paint.Length);
            Assert.All(paint, c => Assert.Contains(c, PixelSkins.Alphabet));
        }

        Assert.Equal(string.Empty, AlienVisitorLook.BodyPaintFor(look, BodyPaint.Helmet)); // neither wears a helmet
        Assert.Equal(string.Empty, AlienVisitorLook.BodyPaintFor(look, -1));
        Assert.Equal(string.Empty, AlienVisitorLook.BodyPaintFor(look, BodyPaint.PartCount));
    }

    [Fact]
    public void Ml11_WearsASuit_AndZorbyNothingButItsPaleBelly()
    {
        Assert.NotEqual(string.Empty, AlienVisitorLook.BodyPaintFor(AlienVisitorLook.Ml11, BodyPaint.Torso));
        Assert.NotEqual(string.Empty, AlienVisitorLook.BodyPaintFor(AlienVisitorLook.Ml11, BodyPaint.Arms));
        Assert.NotEqual(string.Empty, AlienVisitorLook.BodyPaintFor(AlienVisitorLook.Ml11, BodyPaint.Legs));
        Assert.DoesNotContain('0', AlienVisitorLook.BodyPaintFor(AlienVisitorLook.Ml11, BodyPaint.Torso)); // the suit covers it all

        string belly = AlienVisitorLook.BodyPaintFor(AlienVisitorLook.Zorby, BodyPaint.Torso);
        Assert.NotEqual(string.Empty, belly);
        Assert.Contains('0', belly); // its own green shows around the belly
        Assert.Equal(string.Empty, AlienVisitorLook.BodyPaintFor(AlienVisitorLook.Zorby, BodyPaint.Arms));
        Assert.Equal(string.Empty, AlienVisitorLook.BodyPaintFor(AlienVisitorLook.Zorby, BodyPaint.Legs));
    }

    [Fact]
    public void Ml11_HasTwoAntennaeWithABall_AndThreeFingersOnEachHand()
    {
        var parts = AlienVisitorLook.PartsFor(AlienVisitorLook.Ml11);

        Assert.Equal(2, parts.Count(p => p.Name.StartsWith("AntennaBall", StringComparison.Ordinal)));
        Assert.Equal(3, parts.Count(p => p.Anchor == AlienVisitorAnchor.HandLeft));
        Assert.Equal(3, parts.Count(p => p.Anchor == AlienVisitorAnchor.HandRight));
        Assert.DoesNotContain(parts, p => p.Anchor is AlienVisitorAnchor.FootLeft or AlienVisitorAnchor.FootRight); // boots
        var balls = parts.Where(p => p.Name.StartsWith("AntennaBall", StringComparison.Ordinal)).ToList();
        Assert.Equal(-balls[0].X, balls[1].X, 4); // one on each side of the head
        Assert.All(balls, b => Assert.True(b.Y > 0.5f, "above the head's top"));
    }

    [Fact]
    public void Zorby_HasOneAntenna_APointedHead_AndThreeToesOnEachFoot()
    {
        var parts = AlienVisitorLook.PartsFor(AlienVisitorLook.Zorby);

        Assert.Single(parts, p => p.Name == "AntennaKnob");
        Assert.Equal(2, parts.Count(p => p.Name.StartsWith("HeadTip", StringComparison.Ordinal)));
        Assert.Equal(3, parts.Count(p => p.Anchor == AlienVisitorAnchor.FootLeft));
        Assert.Equal(3, parts.Count(p => p.Anchor == AlienVisitorAnchor.FootRight));
        Assert.DoesNotContain(parts, p => p.Anchor is AlienVisitorAnchor.HandLeft or AlienVisitorAnchor.HandRight);

        // The head's tips are its own skin: they take the green the server sends.
        Assert.All(parts.Where(p => p.Name.StartsWith("Head", StringComparison.Ordinal)), p => Assert.Equal(AlienVisitorLook.SkinColour, p.Rgb));
    }

    /// <summary>The wiring in the Unity code, which no .NET test compiles: the NPC view builds a visitor with its look, keeps
    /// it out of the villagers' babble, and the world effects reach <c>VisitorFx</c>.</summary>
    [Fact]
    public void TheUnitySide_BuildsAVisitor_MutesItsBabble_AndPlaysItsEffects()
    {
        string scripts = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");
        string view = File.ReadAllText(Path.Combine(scripts, "NpcView.cs"));
        Assert.Contains("bool visitor = AlienVisitorLook.Is(nd.Look) && !nd.IsRobot;", view);
        Assert.Contains("avatar.SetAlienVisitorLook(nd.Look);", view);
        Assert.Contains("Mute = visitor,", view);

        string avatar = File.ReadAllText(Path.Combine(scripts, "PlayerAvatar.AlienVisitor.cs"));
        Assert.Contains("SetFace(AlienVisitorLook.FaceFor(look));", avatar);
        Assert.Contains("SetChildProportions();", avatar);

        string creatures = File.ReadAllText(Path.Combine(scripts, "CreatureView.cs"));
        Assert.Contains("case IncidentWire.VisitorPopFx:", creatures);
        Assert.Contains("case IncidentWire.VisitorDashFx:", creatures);
        Assert.Contains("case IncidentWire.VisitorFlyFx:", creatures);
        Assert.Contains("VisitorFx.Play(Game, fx, at);", creatures);
    }

    [Theory]
    [InlineData(AlienVisitorLook.Ml11)]
    [InlineData(AlienVisitorLook.Zorby)]
    public void EveryPart_HasAName_ARealSize_AndAColour(string look)
    {
        var parts = AlienVisitorLook.PartsFor(look);

        Assert.NotEmpty(parts);
        Assert.Equal(parts.Count, parts.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count());
        Assert.All(parts, p =>
        {
            Assert.False(string.IsNullOrEmpty(p.Name));
            Assert.True(p.SizeX > 0f && p.SizeY > 0f && p.SizeZ > 0f, p.Name);
            Assert.True(p.Rgb == AlienVisitorLook.SkinColour || (p.Rgb >= 0 && p.Rgb <= 0xFFFFFF), p.Name);
        });
    }
}
