// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using System.Numerics;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The shaped first-person hand (<see cref="HandForms"/>): a sleeve, a cuff and a glove with four fingers and a
/// thumb that stay within the hand's boxes, close round what is held and never fight it for a plane.</summary>
public sealed class HandFormsTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private static readonly HeldItemShapes.Rgb White = new(1f, 1f, 1f);

    /// <summary>How far the shaped hand may reach past the box hand: the swing, the view's edge and the item were tuned to it.</summary>
    private const float Reach = 0.03f;

    [Theory]
    [InlineData(HandForms.Curl.Bare)]
    [InlineData(HandForms.Curl.Up)]
    [InlineData(HandForms.Curl.Forward)]
    [InlineData(HandForms.Curl.Pinch)]
    public void EveryFist_StaysWhereTheBoxesAre(HandForms.Curl curl)
    {
        var boxes = HeldHands.Fist(new Vector3(0f, -0.1f, 0.02f), HeldHands.ItemForearm);
        StaysWithin(boxes, HandForms.Dress(boxes, curl));
    }

    [Theory]
    [InlineData(0.05f)]
    [InlineData(0.11f)]
    [InlineData(0.2f)]
    public void TheOpenPalm_StaysWhereItsBoxesAre_AndBelowTheItem(float halfWidth)
    {
        var bottom = new Vector3(0f, -0.11f, 0.16f);
        var boxes = HeldHands.Palm(bottom, halfWidth);
        var hand = HandForms.Dress(boxes, HandForms.Curl.Palm);
        StaysWithin(boxes, hand);
        foreach (var piece in hand.Pieces.Where(p => p.Cloth == HandForms.Cloth.Glove && p.Position.Y + (p.Size.Y * 0.5f) > bottom.Y))
        {
            Assert.True(piece.Position.X + (piece.Size.X * 0.5f) <= -halfWidth, "what rises beside the item — the thumb — stays out of it");
        }
    }

    private static void StaysWithin(System.Collections.Generic.List<HeldHands.Box> boxes, HandForms.Dressed hand)
    {
        Assert.NotEmpty(hand.Pieces);
        var min = boxes.Aggregate(new Vector3(float.MaxValue), (m, b) => Vector3.Min(m, b.Position - (b.Size * 0.5f)));
        var max = boxes.Aggregate(new Vector3(float.MinValue), (m, b) => Vector3.Max(m, b.Position + (b.Size * 0.5f)));
        foreach (var piece in hand.Pieces)
        {
            Assert.True(piece.Radius > 0f && piece.Radius < 0.5f * Math.Min(piece.Size.X, Math.Min(piece.Size.Y, piece.Size.Z)), $"{piece.Cloth}: radius {piece.Radius} of {piece.Size}");
            Vector3 low = piece.Position - (piece.Size * 0.5f), high = piece.Position + (piece.Size * 0.5f);
            Assert.True(low.X >= min.X - Reach && low.Y >= min.Y - Reach && low.Z >= min.Z - Reach, $"{piece.Cloth} at {piece.Position} leaves the hand's boxes");
            Assert.True(high.X <= max.X + Reach && high.Y <= max.Y + Reach && high.Z <= max.Z + Reach + 0.02f, $"{piece.Cloth} at {piece.Position} leaves the hand's boxes");
        }
    }

    [Fact]
    public void TheSleeve_RunsAsFarBackAsTheForearm_InFoldsThatOverlap()
    {
        var boxes = HeldHands.Fist(Vector3.Zero, HeldHands.ItemForearm);
        var forearm = boxes.Single(b => b.Piece == HeldHands.Piece.Forearm);
        var folds = HandForms.Dress(boxes, HandForms.Curl.Up).Pieces.Where(p => p.Cloth == HandForms.Cloth.Sleeve).OrderByDescending(p => p.Position.Z).ToList();
        Assert.True(folds.Count >= 3, "folds, not one box");
        Assert.Equal(forearm.Position.Z - (forearm.Size.Z * 0.5f), folds[^1].Position.Z - (folds[^1].Size.Z * 0.5f), 4);
        for (int i = 0; i + 1 < folds.Count; i++)
        {
            Assert.True(folds[i].Position.Z - (folds[i].Size.Z * 0.5f) < folds[i + 1].Position.Z + (folds[i + 1].Size.Z * 0.5f), "no gap between two folds");
        }
    }

    [Fact]
    public void AForearmAlone_IsASleeveWithoutAHand()
    {
        var arm = new HeldHands.Box(HeldHands.Piece.Forearm, new Vector3(0.02f, -0.06f, -0.17f), new Vector3(0.11f, 0.11f, 0.28f));
        var hand = HandForms.Dress(new[] { arm }, HandForms.Curl.Bare);
        Assert.DoesNotContain(hand.Pieces, p => p.Cloth == HandForms.Cloth.Glove);
        Assert.Contains(hand.Pieces, p => p.Cloth == HandForms.Cloth.Sleeve);
    }

    /// <summary>The worn climbing gear was cut for the box fist: each pad touches the shaped fist too, and each claw its pad.</summary>
    [Fact]
    public void TheClimbingGear_SitsOnTheBareFist()
    {
        var fist = HandForms.Dress(HeldHands.Fist(new Vector3(0f, 0f, 0.07f)), HandForms.Curl.Bare).Pieces;
        var pads = HeldItemShapes.ClimbGear(gloves: true, claws: false);
        foreach (var pad in pads)
        {
            Assert.True(fist.Any(p => Overlap(pad, p.Position, p.Size)), $"the pad at {pad.Position} floats beside the hand");
        }

        foreach (var claw in HeldItemShapes.ClimbGear(gloves: true, claws: true).Skip(pads.Count))
        {
            Assert.True(pads.Any(p => Overlap(claw, p.Position, p.Size)), $"the claw at {claw.Position} floats before the hand");
        }
    }

    private static bool Overlap(HeldItemShapes.Part part, Vector3 at, Vector3 size)
    {
        var apart = Vector3.Abs(part.Position - at) - ((part.Size + size) * 0.5f);
        return apart.X < 0f && apart.Y < 0f && apart.Z < 0f;
    }

    [Theory]
    [InlineData("laser_pistol", HandForms.Curl.Up)] // round the pistol grip
    [InlineData("basic_drill", HandForms.Curl.Up)]
    [InlineData("machete", HandForms.Curl.Forward)] // round the handle, the thumb along it
    [InlineData("wood_spear", HandForms.Curl.Forward)]
    [InlineData("wood_pickaxe", HandForms.Curl.Forward)]
    public void TheFingers_CloseTheWayTheHandleRuns(string item, HandForms.Curl expected)
    {
        var parts = HeldItemShapes.FromModel(Content.GetItem(item)!.HeldModel, White);
        var fist = HeldHands.PalmCentre(HeldHands.For(HeldGrips.Fist, parts, Vector3.Zero, Vector3.Zero));
        Assert.Equal(expected, HandForms.CurlOf(HeldGrips.Fist, parts, fist, turned: false));
    }

    [Fact]
    public void ASwordThatStandsUpInTheFist_AndTheOtherGrips_HaveTheirOwnHands()
    {
        var parts = HeldItemShapes.Parts("Blade", White);
        Assert.Equal(HandForms.Curl.Up, HandForms.CurlOf(HeldGrips.Fist, parts, Vector3.Zero, turned: true));
        Assert.Equal(HandForms.Curl.Palm, HandForms.CurlOf(HeldGrips.Palm, parts, Vector3.Zero, turned: false));
        Assert.Equal(HandForms.Curl.Pinch, HandForms.CurlOf(HeldGrips.Pinch, parts, Vector3.Zero, turned: false));
        Assert.Equal(HandForms.Curl.Up, HandForms.CurlOf(HeldGrips.Stem, null, Vector3.Zero, turned: false));
    }

    /// <summary>#2798 for the shaped hand: no finger lies in the plane of a face of the tool it holds.</summary>
    [Fact]
    public void NoFingerSharesAPlane_WithWhatItHolds()
    {
        var shared = new System.Collections.Generic.List<string>();
        foreach (var item in Content.Items.Values.Where(i => i.HeldModel != null && !HeldGrips.IsGloves(i)))
        {
            var parts = HeldItemShapes.FromModel(item.HeldModel, White);
            var boxes = HeldHands.For(HeldGrips.Fist, parts, Vector3.Zero, Vector3.Zero);
            var hand = HandForms.Dress(boxes, HandForms.CurlOf(HeldGrips.Fist, parts, HeldHands.PalmCentre(boxes), turned: false), parts);
            var pieces = hand.Pieces.Select(p => new HeldHands.Box(HeldHands.Piece.Hand, p.Position, p.Size)).ToList();
            var again = HeldHands.ClearOf(pieces.ToList(), parts);
            for (int i = 0; i < pieces.Count; i++)
            {
                if (Vector3.Distance(pieces[i].Position, again[i].Position) > 1e-5f || Vector3.Distance(pieces[i].Size, again[i].Size) > 1e-5f)
                {
                    shared.Add($"{item.Key}: {hand.Pieces[i].Cloth} at {pieces[i].Position}");
                }
            }
        }

        Assert.Empty(shared);
    }
}
