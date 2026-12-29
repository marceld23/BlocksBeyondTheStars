// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Client.People;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4776: the head turns about the neck, and the sum of everything that moves it stays within what the neck, the chest and the
/// clothes allow.</summary>
public sealed class HeadLimitsTests
{
    private const float Deg = MathF.PI / 180f;
    private static readonly HeadWear[] Wears = { HeadWear.Free, HeadWear.Helmet, HeadWear.Collar };

    [Fact]
    public void EveryOutfit_HasItsOwnTurn_AndItOnlyShrinksWhenTheHeadTips()
    {
        Assert.Equal((60f, 45f, 30f), (HeadLimits.Turn(HeadWear.Free), HeadLimits.Turn(HeadWear.Helmet), HeadLimits.Turn(HeadWear.Collar)));
        foreach (var wear in Wears)
        {
            foreach (bool plate in new[] { false, true })
            {
                float down = HeadLimits.Turn(wear, plate, 0f), up = down;
                Assert.Equal(plate ? 30f : HeadLimits.Turn(wear), down);
                for (int pitch = 1; pitch <= 55; pitch++)
                {
                    float nextDown = HeadLimits.Turn(wear, plate, pitch), nextUp = HeadLimits.Turn(wear, plate, -pitch);
                    Assert.True(nextDown <= down && nextUp <= up, $"{wear} at {pitch}");
                    Assert.True(down - nextDown < 2.5f && up - nextUp < 2.5f, $"{wear} at {pitch}: no jump"); // a head that nods does not twitch
                    (down, up) = (nextDown, nextUp);
                }
            }
        }
    }

    [Theory]
    [InlineData(HeadStance.Upright, -45f, 40f)]
    [InlineData(HeadStance.Swimming, -55f, 40f)]
    [InlineData(HeadStance.Defeated, -45f, 42f)]
    public void TheSum_StopsAtTheLimitOfTheStance(HeadStance stance, float up, float down)
    {
        Assert.Equal(up, HeadLimits.Pitch(-120f, stance));
        Assert.Equal(down, HeadLimits.Pitch(120f, stance));
        Assert.Equal(12f, HeadLimits.Pitch(12f, stance));
    }

    /// <summary>The lowest corners of the widest open mouth, in every pose the limits allow: before the chest plate or above it, never in
    /// it. Without a plate the middle of the mouth stays out of the chest.</summary>
    [Fact]
    public void AnOpenMouth_NeverGoesIntoTheChest()
    {
        const float lowest = -0.298f, front = 0.51f, half = 0.13f; // units of the head
        foreach (var wear in Wears)
        {
            foreach (bool plate in new[] { false, true })
            {
                var chest = plate ? AvatarArmourFit.ChestPlate : AvatarArmourFit.Chest;
                for (int pitch = -45; pitch <= 40; pitch++)
                {
                    float room = HeadLimits.Turn(wear, plate, pitch);
                    for (float yaw = -room; yaw <= room; yaw += 1f)
                    {
                        foreach (float x in plate ? new[] { -half, half } : new[] { 0f })
                        {
                            var at = OnHead(new Vector3(x, lowest, front), pitch, yaw, ChildFigure.HeadCentre, ChildFigure.HeadSize);
                            bool inside = at.Y < chest.Top - 0.002f && at.Z < chest.Front - 0.002f && MathF.Abs(at.X) < chest.Right;
                            Assert.False(inside, $"{wear}, plate {plate}: {pitch} down, {yaw} round is at {at}");
                        }
                    }
                }
            }
        }
    }

    /// <summary>A helmet's opening lies between its chin bar and the face. The panel on the suit's chest and its light must not stand in it,
    /// however far the head is down and turned; at rest and at a small nod they are where they always were.</summary>
    [Fact]
    public void TheChestPanel_NeverStandsInsideTheHelmet()
    {
        const float chinBar = -0.49f, face = 0.5f, side = 0.48f, tolerance = 0.004f; // the upper edge of the bar, the face, the bars left and right
        foreach (var stance in new[] { HeadStance.Upright, HeadStance.Defeated })
        {
            for (float pitch = 0f; pitch <= HeadLimits.Pitch(90f, stance); pitch += 0.5f)
            {
                float room = HeadLimits.Turn(HeadWear.Helmet, chestPiece: false, pitch), back = HeadLimits.PanelIn(pitch);
                foreach (var part in new[] { AvatarArmourFit.ChestPanel, AvatarArmourFit.StatusLight })
                {
                    float front = part.Front - back;
                    if (front <= AvatarArmourFit.Chest.Front)
                    {
                        continue; // inside the chest
                    }

                    for (float yaw = -room; yaw <= room; yaw += 3f)
                    {
                        for (int i = 0; i <= 100; i++)
                        {
                            float x = part.Left + (part.Width * (i % 10) / 9f), y = part.Bottom + (part.Height * (i / 10) / 10f);
                            var at = InHead(new Vector3(x, y, front), pitch, yaw);
                            bool inside = at.Y > chinBar && at.Z > face + (tolerance / ChildFigure.HeadSize) && MathF.Abs(at.X) < side;
                            Assert.False(inside, $"{stance}: {pitch} down, {yaw} round, a point of the panel is at {at} of the head");
                        }
                    }
                }
            }
        }

        Assert.Equal(0f, HeadLimits.PanelIn(0f));
        Assert.Equal(0f, HeadLimits.PanelIn(-40f));
        Assert.Equal(0f, HeadLimits.PanelIn(12f));
        Assert.True(AvatarArmourFit.StatusLight.Front - HeadLimits.PanelIn(20f) < AvatarArmourFit.Chest.Front, "all of it is in the chest");
        Assert.Contains("PlaceChestPanel(_headPose.Pitch);", Script("PlayerAvatar.cs"));
    }

    [Fact]
    public void AtRest_TheHeadIsWhereItAlwaysWas_AChildsToo()
    {
        foreach (float centre in new[] { ChildFigure.HeadCentre, ChildFigure.ChildHeadCentre })
        {
            Assert.InRange(Vector3.Distance(OnHead(Vector3.Zero, 0f, 0f, centre, 1f), new Vector3(0f, centre, 0f)), 0f, 0.0001f);
            // The slow look round and a breath do not move it by more than two centimetres.
            Assert.InRange(Vector3.Distance(OnHead(Vector3.Zero, 2f, 9f, centre, 1f), new Vector3(0f, centre, 0f)), 0f, 0.02f);
        }

        // Tipped back it goes back, and the chin comes up: it does not turn on the spot any more.
        var back = OnHead(Vector3.Zero, -45f, 0f, ChildFigure.HeadCentre, 1f);
        Assert.InRange(back.Z, -0.17f, -0.1f);
    }

    [Fact]
    public void AShake_IsStillAShake_UnderAnyCollar()
    {
        foreach (var wear in Wears)
        {
            foreach (float look in new[] { 0f, 40f, -70f })
            {
                float room = HeadLimits.Turn(wear), least = 90f, most = -90f;
                for (int i = 0; i <= 200; i++)
                {
                    float yaw = HeadGestures.Yaw(0f, look, 1f, HeadGestures.Shake(i / 200f), room);
                    Assert.InRange(yaw, -room - 0.001f, room + 0.001f);
                    (least, most) = (MathF.Min(least, yaw), MathF.Max(most, yaw));
                }

                Assert.True(most - least > 40f, $"{wear}, look {look}: {most - least:0} degrees from side to side");
            }
        }
    }

    [Fact]
    public void TheFigure_PlacesItsHeadByThis()
    {
        string head = Script("AvatarHead.cs");
        Assert.Contains("new Vector3(0f, HeadLimits.NeckY, HeadLimits.NeckZ)", head);
        Assert.Contains("head.localPosition = NeckPoint + (head.localRotation * (rest - NeckPoint));", head);
        Assert.Contains("HeadLimits.Pitch(_pitch + nod - steadyPitch, _stance)", head);
        Assert.Contains("HeadLimits.Turn(_wear, _chestPiece, pitch)", head);
        Assert.Contains("AvatarHead.Place(_head);", Script("PlayerAvatar.cs"));
        Assert.Contains("HeadLimits.UpperTurn(ChestPieceWorn)", Script("PlayerAvatar.Gait.cs"));
        Assert.Equal((20f, 8f), (HeadLimits.UpperTurn(chestPiece: false), HeadLimits.UpperTurn(chestPiece: true)));
    }

    /// <summary>Where a point of the body is on the head, in the head's own units: the way back of <see cref="OnHead"/>.</summary>
    private static Vector3 InHead(Vector3 at, float pitch, float yaw)
    {
        var neck = new Vector3(0f, HeadLimits.NeckY, HeadLimits.NeckZ);
        var v = at - neck;
        float s = MathF.Sin(-yaw * Deg), c = MathF.Cos(-yaw * Deg);
        v = new Vector3((c * v.X) + (s * v.Z), v.Y, (c * v.Z) - (s * v.X));
        (s, c) = (MathF.Sin(-pitch * Deg), MathF.Cos(-pitch * Deg));
        v = new Vector3(v.X, (c * v.Y) - (s * v.Z), (s * v.Y) + (c * v.Z));
        return (v + neck - new Vector3(0f, ChildFigure.HeadCentre, 0f)) / ChildFigure.HeadSize;
    }

    /// <summary>Where a point of the head (in its own units) is on the body: turned about the neck, first nodded, then turned round.</summary>
    private static Vector3 OnHead(Vector3 unit, float pitch, float yaw, float centre, float size)
    {
        var neck = new Vector3(0f, HeadLimits.NeckY, HeadLimits.NeckZ);
        var v = new Vector3(0f, centre, 0f) + (unit * size) - neck;
        float s = MathF.Sin(pitch * Deg), c = MathF.Cos(pitch * Deg);
        v = new Vector3(v.X, (c * v.Y) - (s * v.Z), (s * v.Y) + (c * v.Z));
        (s, c) = (MathF.Sin(yaw * Deg), MathF.Cos(yaw * Deg));
        return new Vector3((c * v.X) + (s * v.Z), v.Y, (c * v.Z) - (s * v.X)) + neck;
    }

    private static string Script(string name)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));
}
