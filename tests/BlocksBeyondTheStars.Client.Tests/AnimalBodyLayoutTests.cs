// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The measured bodies of the titan, the dog and the cat, and the arms of the rolled biped: boxes that run into each other
/// instead of standing side by side, a belly and a back pattern that follow their slopes, legs that grow out of the flank,
/// eyes that stay on the face — and all of it in the room the server gives the animal.
/// </summary>
public sealed class AnimalBodyLayoutTests
{
    private static readonly float[] Girths = { 1f, 1.15f, 1.3f };

    public static IEnumerable<object[]> Titans()
        => from segments in new[] { 2, 3 } from wide in Girths select new object[] { segments, wide };

    [Fact]
    public void ABodyBox_KnowsItsSlopes()
    {
        var box = BodyBox.Between(-1f, 1f, 1f, 2f, 1f, PartTaper.Back(0.5f, 0.5f, -1f)); // narrow and low at the back, the belly level
        Assert.Equal((-1f, 1f), (box.Rear, box.Front));
        Assert.Equal(1.5f, box.TopAt(-1f), 4);
        Assert.Equal(1.75f, box.TopAt(0f), 4);
        Assert.Equal(2f, box.TopAt(1f), 4);
        Assert.Equal(1f, box.BottomAt(-1f), 4);
        Assert.Equal(0.5f, box.WidthAt(-1f), 4);
        Assert.Equal(1.5f, box.TopAt(-9f), 4); // beyond the end the end counts

        var big = box.Times(2f);
        Assert.Equal(box.TopAt(0.4f) * 2f, big.TopAt(0.8f), 4);
        Assert.Equal(box.Taper, big.Taper);
    }

    [Theory]
    [MemberData(nameof(Titans))]
    public void ATitansBack_HasShouldersASaddleAndARump_InOneLine(int segments, float wide)
    {
        var layout = new TitanLayout(segments, wide, 0);
        Assert.Equal(segments, layout.Coat.Length); // the coat reads "Body0" to "Body2"
        AssertBoxesOverlap(layout.Coat, 0.3f);
        float rear = layout.Coat[0].Rear, front = layout.Coat[^1].Front, before = layout.BackAt(rear);
        float rump = 0f, saddle = float.MaxValue, shoulders = 0f;
        for (float z = rear; z <= front; z += 0.05f)
        {
            float here = layout.BackAt(z), along = (z - rear) / (front - rear);
            Assert.InRange(here - before, -0.08f, 0.08f); // never a step
            before = here;
            rump = along < 0.35f ? Math.Max(rump, here) : rump;
            saddle = along is > 0.3f and < 0.7f ? Math.Min(saddle, here) : saddle;
            shoulders = along > 0.65f ? Math.Max(shoulders, here) : shoulders;
        }

        Assert.True(rump > saddle + 0.03f, $"no rump: {rump} over {saddle}");
        Assert.True(shoulders > rump + 0.1f, $"no shoulders: {shoulders} over {rump}");
    }

    [Theory]
    [MemberData(nameof(Titans))]
    public void ATitansBelly_IsRoundAndHangsInsideItsCoat(int segments, float wide)
    {
        var layout = new TitanLayout(segments, wide, 0);
        AssertBoxesOverlap(layout.Belly, 0.2f);
        for (int i = 0; i < layout.Coat.Length; i++)
        {
            BodyBox coat = layout.Coat[i], belly = layout.Belly[i];
            float middle = (coat.Rear + coat.Front) * 0.5f;
            Assert.True(belly.Rear > coat.Rear && belly.Front < coat.Front);
            for (float z = belly.Rear; z <= belly.Front; z += 0.05f)
            {
                Assert.True(belly.WidthAt(z) < coat.WidthAt(z), $"the belly stands out of the coat at {z}"); // no board screwed under it
                Assert.True(belly.TopAt(z) > coat.BottomAt(z) + 0.05f, $"a gap between belly and coat at {z}");
            }

            // It goes up at the chest and at the rump, and its lower edge is narrower than the body.
            Assert.True(belly.BottomAt(belly.Rear) > belly.BottomAt(middle) + 0.2f && belly.BottomAt(belly.Front) > belly.BottomAt(middle) + 0.2f);
            float x = 0.5f, y = -0.5f, along = 0f;
            belly.Taper.Warp(ref x, ref y, ref along);
            Assert.InRange(x, 0.25f, 0.38f);
        }
    }

    [Theory]
    [MemberData(nameof(Titans))]
    public void ATitansHump_SitsInTheShoulders_BelowTheName(int segments, float wide)
    {
        var heights = new HashSet<float>();
        for (uint seed = 0; seed < 4; seed++)
        {
            var layout = new TitanLayout(segments, wide, seed);
            var shoulders = layout.Torso[^1];
            float under = layout.Hump.At.Y - (layout.Hump.Size.Y * 0.5f), top = layout.Hump.At.Y + (layout.Hump.Size.Y * 0.5f);
            Assert.True(under < shoulders.TopAt(layout.Hump.Rear) - 0.05f && under < shoulders.TopAt(layout.Hump.Front) - 0.05f);
            Assert.InRange(layout.Hump.Rear, shoulders.Rear, shoulders.Front);
            Assert.InRange(layout.Hump.Front, shoulders.Rear, shoulders.Front);
            Assert.InRange(top, shoulders.TopAt(layout.Hump.At.Z) + 0.1f, 3f); // the name and the health bar hang at 3 units
            heights.Add(top);
        }

        Assert.Equal(4, heights.Count); // a species is known by its hump
    }

    [Theory]
    [MemberData(nameof(Titans))]
    public void ATitansThigh_GrowsOutOfTheFlank(int segments, float wide)
    {
        var layout = new TitanLayout(segments, wide, 0);
        for (int row = 0; row < 2; row++)
        {
            var hip = layout.Hip(row, right: true);
            var left = layout.Hip(row, right: false);
            Assert.Equal((-hip.X, hip.Y, hip.Z), (left.X, left.Y, left.Z));
            Assert.Equal(TitanLayout.HipHeight, hip.Y);
            float flank = layout.FlankAt(hip.Z);
            Assert.InRange(hip.X + (TitanLayout.ThighWidth * 0.5f) - flank, 0.05f, 0.15f); // a little proud, never beside the body
            Assert.True(hip.X - (TitanLayout.ThighWidth * 0.5f) > 0f); // the two do not meet in the middle

            // CreatureBuilder.AddPillarLeg: its top draws in to 0.55 and ends inside the flank, under the back.
            Assert.True(hip.X + (TitanLayout.ThighWidth * 0.55f * 0.5f) < flank - 0.01f);
            Assert.True(hip.Y + TitanLayout.ThighRise < layout.BackAt(hip.Z) - 0.1f);

            // It stays in front of the belly down to the belly's lowest line.
            var taper = PartTaper.Bottom(0.78f, 0.68f).With(PartSoft.Crown(0.45f, 0.55f));
            float top = hip.Y + TitanLayout.ThighRise, bottom = (hip.Y * 0.45f) - 0.06f;
            foreach (var belly in layout.Belly.Where(b => hip.Z >= b.Rear && hip.Z <= b.Front))
            {
                for (float y = 1.33f; y >= belly.BottomAt(hip.Z); y -= 0.02f)
                {
                    float x = 0.5f, up = ((y - bottom) / (top - bottom)) - 0.5f, along = 0f;
                    taper.Warp(ref x, ref up, ref along);
                    Assert.True(hip.X + (x * TitanLayout.ThighWidth) > (belly.WidthAt(hip.Z) * 0.5f) + 0.005f, $"the belly shows through the thigh at {y}");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Titans))]
    public void ATitansFace_EndsWhereTheServerEndsIt(int segments, float wide)
    {
        var layout = new TitanLayout(segments, wide, 0);
        for (int neck = 0; neck <= 3; neck++)
        {
            var species = new CreatureSpecies { BodyPlan = CreatureBodyPlan.Titan, BodySegments = segments, NeckLength = neck, Size = 2f }; // its unit is 1
            float served = CreatureFootprint.Radius(species, 1f);
            Assert.Equal(served, CreatureFootprint.HeadReach(species, 1f), 4);
            Assert.InRange(layout.FaceFront(neck, 1f) - served, -0.02f, 0.02f); // a head of the middle size
            Assert.InRange(layout.FaceFront(neck, 1.2f) - served, 0f, 0.1f);    // the biggest one, as on the old body
            Assert.True(layout.Torso[^1].Front < served && -layout.Torso[0].Rear < served);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ATitansNeck_IsOneColumn_ThinnerTowardsTheHead(int count)
    {
        float step = MathF.Sqrt((TitanLayout.NeckUp * TitanLayout.NeckUp) + (TitanLayout.NeckForward * TitanLayout.NeckForward));
        for (int i = 0; i < count; i++)
        {
            var piece = TitanLayout.Neck(i, count, 1f);
            Assert.InRange(piece.Taper.ShareA, 0.4f, 0.97f);
            if (i == 0)
            {
                Assert.True(piece.Start < -0.2f); // it starts inside the shoulders
                continue;
            }

            var below = TitanLayout.Neck(i - 1, count, 1f);
            Assert.True(below.Start + below.Length - step > piece.Start + 0.05f); // no gap when the neck bends
            Assert.True(below.Width * below.Taper.ShareA <= piece.Width);         // the lower one ends inside the upper one
            Assert.True(piece.Width < below.Width);
        }
    }

    [Fact]
    public void TheBellyAndTheCape_LieOnTheSlopes_AndEndInOneLine()
    {
        const float Proud = 0.012f;
        foreach (var torso in new[] { new TitanLayout(2, 1f, 0).Torso, new TitanLayout(3, 1.3f, 1).Torso, PetLayout.Dog.Torso, PetLayout.Cat.Torso })
        {
            float level = torso.Min(b => Math.Min(b.BottomAt(b.Rear), b.BottomAt(b.Front))) + 0.26f;
            foreach (var box in torso)
            {
                var belly = box.BandTo(box.Rear - Proud, box.Front + Proud, level, true, Proud);
                Assert.Equal(level, belly.At.Y + (belly.Size.Y * 0.5f), 4);
                for (float z = box.Rear; z <= box.Front; z += 0.1f)
                {
                    Assert.InRange(box.BottomAt(z) - belly.BottomAt(z), 0f, 0.05f);         // flush: a colour, not a plate
                    Assert.InRange((belly.WidthAt(z) - box.WidthAt(z)) * 0.5f, 0f, 0.05f);
                }
            }
        }
    }

    public static IEnumerable<object[]> Pets() => new[] { new object[] { "au_dog" }, new object[] { "au_cat" } };

    [Theory]
    [MemberData(nameof(Pets))]
    public void APet_FitsTheBodyTheServerKnows(string species)
    {
        var pet = PetLayout.For(species)!;
        Assert.InRange(pet.FaceZ, 1.5f, 1.6f); // CreatureFootprint: 0.55 per segment and 0.5, and the muzzle in front of it
        Assert.Equal(2, pet.Torso.Length);
        AssertBoxesOverlap(pet.Torso, 0.15f);
        Assert.InRange(pet.Torso[0].Rear, -1.6f, -0.9f);

        // A chest, a waist and a rump: where the two boxes meet the animal is slimmer than at either end.
        float waist = (pet.Torso[0].Front + pet.Torso[1].Rear) * 0.5f;
        float middle = pet.Torso.Max(b => b.WidthAt(waist));
        Assert.True(middle < pet.Torso[0].WidthAt(pet.Torso[0].Rear) && middle < pet.Torso[1].WidthAt(pet.Torso[1].Front));

        // The legs stand under the body, and the belly is higher than the knee.
        Assert.InRange(pet.FrontZ, pet.Torso[1].Rear, pet.Torso[1].Front);
        Assert.InRange(pet.HindZ, pet.Torso[0].Rear, pet.Torso[0].Front);
        Assert.True(pet.Torso.Min(b => Math.Min(b.BottomAt(b.Rear), b.BottomAt(b.Front))) > pet.HipHeight * 0.6f);

        // The thigh stands in front of the belly's colour, on a furry animal too (there the belly is as high as the felt).
        foreach (bool front in new[] { true, false })
        {
            var thigh = (Hip: pet.HipX(front), Wide: front ? pet.FrontLeg : pet.HindLeg, Top: pet.HipHeight + PetLayout.ThighRise, Bottom: pet.HipHeight * 0.45f, PetLayout.ThighTaper(front));
            AssertThighHidesTheBelly(pet.Torso, front ? pet.FrontZ : pet.HindZ, thigh, 0.012f);
            AssertThighHidesTheBelly(pet.Torso, front ? pet.FrontZ : pet.HindZ, thigh, 0.055f);
        }

        // The head's joint lies in the neck, and the tail's thickness is given at every joint.
        Assert.True((pet.Head - pet.NeckAt).Length() < pet.Neck.Y * 0.5f);
        Assert.All(pet.Tail, t => Assert.InRange(t, 0.03f, 0.3f));
        Assert.Equal(5, pet.Tail.Count); // four links, as the hound's rig has
    }

    [Fact]
    public void OnlyTheDogAndTheCat_ArePets()
    {
        Assert.Same(PetLayout.Dog, PetLayout.For("au_dog"));
        Assert.Same(PetLayout.Cat, PetLayout.For("au_cat"));
        Assert.Null(PetLayout.For("sp3"));
        Assert.Null(PetLayout.For("au_leni"));
        Assert.Null(PetLayout.For(null));
        Assert.True(PetLayout.Cat.EyeSize > PetLayout.Dog.EyeSize);
        Assert.True(PetLayout.Cat.FrontLeg < PetLayout.Dog.FrontLeg);
    }

    [Fact]
    public void ARolledBipedsHands_StayInTheRoomTheServerGivesIt()
    {
        var species = new CreatureSpecies { BodyPlan = CreatureBodyPlan.Biped, Size = 1f, HeadRatio = BipedRules.MinHeadRatio };
        float served = CreatureFootprint.Radius(species, 1f), before = float.MaxValue;
        for (int step = 0; step < 8; step++)
        {
            float wide = 0.9f + (step / 7f * 0.25f); // the eight girths of CreatureBuilder.BuildBiped
            Assert.InRange(BipedArms.HandEdge(wide), served * 0.9f, served + 1e-4f);
            Assert.InRange(BipedArms.Lean(wide), 3f, before); // away from the body, and the less the broader it is
            before = BipedArms.Lean(wide);
        }
    }

    [Fact]
    public void EveryEye_StaysOnTheFace()
    {
        for (int count = 0; count <= 9; count++)
        {
            var eyes = HeadEyes.On(count, 0.39f, 0.37f, 0.2f, 0.19f);
            Assert.Equal(Math.Min(8, count), eyes.Count);
            Assert.All(eyes, e => Assert.True(Math.Abs(e.X) + (e.Size * 0.5f) <= 0.39f, $"{count} eyes: one hangs beside the head"));
            Assert.All(eyes, e => Assert.True(e.Size > 0.05f && e.Y + (e.Size * 0.5f) < 0.45f));
            Assert.Equal(0f, eyes.Sum(e => e.X), 4);
            for (int a = 0; a < eyes.Count; a++)
            {
                for (int b = a + 1; b < eyes.Count; b++)
                {
                    float apart = MathF.Sqrt(((eyes[a].X - eyes[b].X) * (eyes[a].X - eyes[b].X)) + ((eyes[a].Y - eyes[b].Y) * (eyes[a].Y - eyes[b].Y)));
                    Assert.True(apart >= (eyes[a].Size + eyes[b].Size) * 0.5f, $"{count} eyes: two grow into each other");
                }
            }
        }
    }

    /// <summary>The thigh thins out downwards: down to the belly's lowest line its outer side has to stay in front of the pale
    /// band, or the band shows through the leg.</summary>
    private static void AssertThighHidesTheBelly(BodyBox[] torso, float z, (float Hip, float Wide, float Top, float Bottom, PartTaper Taper) thigh, float proud)
    {
        float level = torso.Min(b => Math.Min(b.BottomAt(b.Rear), b.BottomAt(b.Front))) + 0.26f;
        foreach (var box in torso.Where(b => z >= b.Rear && z <= b.Front))
        {
            var belly = box.BandTo(box.Rear - proud, box.Front + proud, level, true, proud);
            for (float y = level; y >= belly.BottomAt(z); y -= 0.02f)
            {
                float x = 0.5f, up = ((y - thigh.Bottom) / (thigh.Top - thigh.Bottom)) - 0.5f, along = 0f;
                thigh.Taper.Warp(ref x, ref up, ref along);
                Assert.True(thigh.Hip + (x * thigh.Wide) > (belly.WidthAt(z) * 0.5f) + 0.005f, $"the belly shows through the thigh at {y}");
            }
        }
    }

    private static float Back(BodyBox[] torso, float z) => torso.Where(b => z >= b.Rear - 1e-3f && z <= b.Front + 1e-3f).Max(b => b.TopAt(z));

    private static void AssertBoxesOverlap(BodyBox[] torso, float by)
    {
        for (int i = 1; i < torso.Length; i++)
        {
            Assert.True(torso[i - 1].Front - torso[i].Rear >= by, $"box {i - 1} and {i} stand side by side");
        }
    }
}
