// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The bodies of the rolled standard animals: every species has a build of its own that is the same on every client, stays
/// in the room the server gives it, and is one body instead of a row of slabs; eyes and horns sit on the head.
/// </summary>
public sealed class CreatureStanceTests
{
    private static readonly string[] Habitats = { "Land", "Cave", "Amphibian" };
    private static readonly string[] Tempers = { "Passive", "Skittish", "Territorial", "Aggressive", "PackHunter" };
    private static readonly int[] LegCounts = { 0, 2, 4, 4, 4, 6, 8 };

    /// <summary>A few thousand species over everything the generator rolls.</summary>
    private static IEnumerable<BodyTraits> Species()
    {
        for (uint i = 0; i < 6000; i++)
        {
            uint seed = 1 + (i * 2654435761u);
            int legs = LegCounts[i % 7];
            bool wings = i % 5 == 0;
            yield return new BodyTraits(seed, legs, 1 + (int)(i / 7 % 4), 0.5f + (i % 11 * 0.17f), legs == 0 ? "Water" : Habitats[i / 3 % 3], Tempers[i / 5 % 5],
                heads: i % 13 == 0 ? 2 + (int)(i % 2) : 1, eyes: (int)(i % 7), horns: (int)(i / 2 % 5), wings, feathered: wings && i % 2 == 0, tail: i % 3 != 0);
        }
    }

    private static CreatureBodyLayout Lay(in BodyTraits t, out CreatureBuild build, out CreatureFaceKit face)
    {
        build = CreatureStance.BuildFor(t);
        var shape = CreatureStance.ShapeFor(t, build);
        face = CreatureFaceKit.For(t, build, shape);
        return CreatureBodyLayout.For(t, build, shape, face.Depth);
    }

    [Fact]
    public void ASpecies_LooksTheSame_EveryTimeItIsBuilt()
    {
        foreach (var t in Species().Take(300))
        {
            var a = Lay(t, out var build, out var face);
            var b = Lay(t, out var again, out var other);
            Assert.Equal((build, face), (again, other));
            Assert.Equal(a.Torso, b.Torso);
            Assert.Equal((a.HeadY, a.HeadZ, a.LegLength, a.BellyLine), (b.HeadY, b.HeadZ, b.LegLength, b.BellyLine));
        }
    }

    [Fact]
    public void EveryBuild_Foot_Snout_AndEar_Occurs()
    {
        var builds = new HashSet<CreatureBuild>();
        var feet = new HashSet<CreatureFootKind>();
        var snouts = new HashSet<CreatureMuzzle>();
        var ears = new HashSet<CreatureEars>();
        foreach (var t in Species())
        {
            Lay(t, out var build, out var face);
            builds.Add(build);
            feet.Add(CreatureStance.FootFor(t, build));
            snouts.Add(face.Muzzle);
            ears.Add(face.Ears);
            Assert.Equal(t.Legs == 0, build == CreatureBuild.Swimmer);
        }

        Assert.Equal(Enum.GetValues<CreatureBuild>().Length, builds.Count);
        Assert.Equal(Enum.GetValues<CreatureFootKind>().Length, feet.Count);
        Assert.Equal(Enum.GetValues<CreatureMuzzle>().Length, snouts.Count);
        Assert.Equal(Enum.GetValues<CreatureEars>().Length, ears.Count);
    }

    [Fact]
    public void AnAnimal_StaysInTheRoomTheServerGivesIt()
    {
        foreach (var t in Species())
        {
            var plan = Lay(t, out _, out _);
            float served = CreatureFootprint.Radius(new CreatureSpecies { BodySegments = t.Segments, Size = 1f }, 1f) / 0.5f;
            Assert.Equal(served, t.Reach, 3);
            Assert.InRange(plan.Nose, 0f, t.Reach);
            Assert.InRange(plan.Rear, -t.Reach, 0f);

            float tail = plan.TailZ;
            for (int i = 0; t.Tail && i < plan.Shape.TailLinks; i++)
            {
                tail -= MathF.Cos(plan.Shape.TailSlope(i) * MathF.PI / 180f) * plan.Shape.TailLength / plan.Shape.TailLinks;
            }

            Assert.True(tail >= -t.Reach - 0.4f, "the tail stands out further than the old straight one");

            float crown = plan.HeadY + plan.SkullY + (plan.Shape.HeadH * 0.5f);
            Assert.InRange(crown, 0.5f, 3f); // the name and the health bar hang above 3 units
            Assert.InRange(plan.Torso.Max(b => MathF.Max(b.TopAt(b.Rear), b.TopAt(b.Front))), 0.6f, 2.4f);
            Assert.True(crown - plan.Shape.HeadH > 0.05f, "the chin is above the ground");
        }
    }

    [Fact]
    public void TheTorso_IsOneBody()
    {
        foreach (var t in Species())
        {
            var plan = Lay(t, out _, out _);
            Assert.Equal(t.Segments, plan.Torso.Length); // the coat reads "Body0" to "Body3"
            float step = (plan.Front - plan.Rear) / t.Segments;
            for (int i = 1; i < plan.Torso.Length; i++)
            {
                var (back, fore) = (plan.Torso[i - 1], plan.Torso[i]);
                float lap = back.Front - fore.Rear, z = (back.Front + fore.Rear) * 0.5f;
                Assert.InRange(lap / step, 0.08f, 0.12f);
                Assert.InRange(MathF.Abs(back.TopAt(z) - fore.TopAt(z)), 0f, 0.09f); // a small step at most, never a ledge
                Assert.InRange(MathF.Abs(back.BottomAt(z) - fore.BottomAt(z)), 0f, 0.09f);
                Assert.NotEqual(back.WidthAt(z), fore.WidthAt(z)); // and never one surface shared by two boxes
            }
        }
    }

    /// <summary>The pale belly is the lower half of the trunk, not a board under it: inside the coat on both sides and at both
    /// ends, narrower below, and it goes up at the chest and the rump.</summary>
    [Fact]
    public void ThePaleBelly_LiesInsideTheCoat_AndRoundsUpAtBothEnds()
    {
        foreach (var t in Species())
        {
            var plan = Lay(t, out _, out _);
            Assert.True(plan.CapeLine > plan.BellyLine);
            for (int i = 0; i < plan.Torso.Length; i++)
            {
                var (coat, belly) = (plan.Coat[i], plan.Belly[i]);
                Assert.True(belly.Rear >= coat.Rear - 1e-4f && belly.Front <= coat.Front + 1e-4f, "the belly is longer than the coat");
                Assert.InRange(coat.Hard.BottomAt(coat.At.Z) - plan.BellyLine, -1e-3f, 0.01f); // the coat ends in one level line
                for (int k = 0; k <= 8; k++)
                {
                    float z = belly.Rear + (belly.Size.Z * k / 8f);
                    Assert.InRange((coat.WidthAt(z) - belly.WidthAt(z)) * 0.5f, 0.02f, 0.12f);
                    Assert.True(belly.TopAt(z) > coat.BottomAt(z), "a gap between the coat and the belly");
                }
            }

            var (rump, chest) = (plan.Belly[0], plan.Belly[^1]);
            Assert.True(rump.BottomAt(rump.Rear) > rump.Hard.BottomAt(rump.Rear) + (0.5f * rump.Hard.Size.Y * rump.Taper.ShareB), "the rump ends in a cut face");
            Assert.True(chest.BottomAt(chest.Front) > chest.Hard.BottomAt(chest.Front) + (0.5f * chest.Hard.Size.Y * chest.Taper.ShareB), "the chest ends in a cut face");
            Assert.True(plan.Coat[0].TopAt(plan.Rear) < plan.Coat[0].Hard.TopAt(plan.Rear) - 0.03f);
            Assert.True(plan.Coat[^1].TopAt(plan.Front) < plan.Coat[^1].Hard.TopAt(plan.Front) - 0.03f);
        }
    }

    /// <summary>The colour on the back lies on the coat and comes down with it at the rump and the chest: neither swallowed nor a
    /// plate above it.</summary>
    [Fact]
    public void CapeAndStripe_LieOnTheCoat()
    {
        const float Proud = CreatureBodyLayout.Proud * 1.3f; // CreatureBuilder.BackBand
        foreach (var t in Species().Take(2000))
        {
            var plan = Lay(t, out _, out _);
            foreach (var coat in plan.Coat)
            {
                float back = coat.Rear - CreatureBodyLayout.Proud, front = coat.Front + CreatureBodyLayout.Proud;
                float low = MathF.Min(coat.TopAt(coat.Rear), coat.TopAt(coat.Front));
                var cape = coat.BandTo(back, front, plan.CapeLine, false, Proud);
                var stripe = coat.BandTo(back, front, low - 0.06f, false, Proud, 0.24f);
                for (int k = 0; k <= 8; k++)
                {
                    float z = coat.Rear + (coat.Size.Z * k / 8f);
                    Assert.Equal(plan.CapeLine, cape.BottomAt(z), 3);
                    Assert.InRange(cape.TopAt(z) - coat.TopAt(z), 0.004f, 0.1f);
                    Assert.InRange(stripe.TopAt(z) - coat.TopAt(z), 0.004f, 0.1f);
                    Assert.InRange((cape.WidthAt(z) - coat.WidthAt(z)) * 0.5f, 0.004f, 0.08f);
                }
            }
        }
    }

    /// <summary>On two legs the feet are under the weight, with as much body before them as behind, and more segments make no
    /// plank.</summary>
    [Fact]
    public void ATwoLeggedAnimal_StandsUnderItsWeight()
    {
        foreach (var t in Species().Where(t => t.Legs == 2))
        {
            var plan = Lay(t, out var build, out _);
            var s = plan.Shape;
            float length = plan.Front - plan.Rear, hip = plan.HipZ(0, 1);
            Assert.InRange((hip - plan.Rear) / length, 0.29f, 0.71f);
            Assert.True(length < 1.9f * s.Waist.Height, $"a {build} of {t.Segments} segments is a plank on two sticks");

            // The trunk and the head by their boxes: the middle of a foot stands under the two together.
            float trunk = plan.Torso.Sum(b => b.Size.X * b.Size.Y * b.Size.Z), head = s.HeadW * s.HeadH * s.HeadD * t.Heads;
            float weight = ((plan.Torso.Sum(b => b.Size.X * b.Size.Y * b.Size.Z * b.At.Z)) + (head * (plan.HeadZ + plan.SkullZ))) / (trunk + head);
            Assert.InRange(hip + (s.LegThick * ((s.FootLength * 0.5f) - 0.72f)) - weight, -0.3f, 0.3f);
        }
    }

    [Theory]
    [InlineData(4)]
    [InlineData(2)]
    public void TwoBuilds_DifferInTheirOutline(int legs)
    {
        var builds = legs == 4
            ? Enum.GetValues<CreatureBuild>().Where(b => b != CreatureBuild.Swimmer).ToArray()
            : new[] { CreatureBuild.Runner, CreatureBuild.Waddler, CreatureBuild.Hopper };
        var outlines = builds.Select(b => Outline(b, legs)).ToArray();
        for (int i = 0; i < builds.Length; i++)
        {
            for (int j = i + 1; j < builds.Length; j++)
            {
                int apart = outlines[i].Zip(outlines[j], (a, b) => MathF.Abs(a - b) > 0.12f * MathF.Max(a, b)).Count(d => d);
                Assert.True(apart >= 2, $"{builds[i]} and {builds[j]} are the same animal from far away");
            }
        }
    }

    /// <summary>What one sees of a build against the sky, averaged over many species: the air under the belly, chest against
    /// rump, width, the head's height, the legs, the height of the back, the size of the head.</summary>
    private static float[] Outline(CreatureBuild build, int legs)
    {
        var sum = new float[7];
        const int Count = 200;
        for (uint seed = 1; seed <= Count; seed++)
        {
            var t = new BodyTraits(seed * 2654435761u, legs, 2, 1f, "Land", "Passive");
            var s = CreatureStance.ShapeFor(t, build);
            var plan = CreatureBodyLayout.For(t, build, s, 0.2f);
            float back = s.Clearance + MathF.Max(s.Chest.Top, s.Rump.Top);
            var seen = new[]
            {
                s.Clearance / back, s.Chest.Height / s.Rump.Height, MathF.Max(s.Waist.Width, s.Chest.Width), (plan.HeadY + plan.SkullY) / back, s.LegThick, back, s.HeadW,
            };
            for (int i = 0; i < sum.Length; i++)
            {
                sum[i] += seen[i] / Count;
            }
        }

        return sum;
    }

    [Fact]
    public void TwoSpecies_OfOneBuild_AreNotTheSameSize()
    {
        var shapes = Enumerable.Range(1, 40)
            .Select(i => CreatureStance.ShapeFor(new BodyTraits((uint)i * 7919u, 4, 2, 1f, "Land", "Passive"), CreatureBuild.Grazer)).ToList();
        Assert.True(shapes.Max(s => s.Chest.Width) / shapes.Min(s => s.Chest.Width) > 1.15f);
        Assert.True(shapes.Max(s => s.Chest.Height) / shapes.Min(s => s.Chest.Height) > 1.08f);
        Assert.True(shapes.Max(s => s.HeadW) / shapes.Min(s => s.HeadW) > 1.12f);
    }

    [Fact]
    public void TheLegs_StandUnderTheBody()
    {
        foreach (var t in Species().Where(t => t.Legs >= 2))
        {
            var plan = Lay(t, out var build, out _);
            int rows = t.Legs / 2;
            float before = float.MaxValue;
            for (int row = 0; row < rows; row++)
            {
                float z = plan.HipZ(row, rows), thigh = Thigh(plan, row == rows - 1);
                Assert.InRange(z, plan.Rear + 0.1f, plan.Front - 0.1f);
                Assert.True(z < before, "row 0 is the front pair");
                before = z;

                plan.Across(z, out float half, out float bottom, out float top);
                Assert.InRange(plan.LegLength, bottom, top); // the hip is in the flank, whatever the belly does there
                float x = plan.HipX(z, thigh);
                Assert.True(x - (thigh * 0.5f) < half, $"a gap between the {build}'s body and its leg");
                Assert.True(x + (thigh * 0.25f) < half + 0.06f, $"the top of the {build}'s thigh, drawn in to half, stands beside the flank");
            }
        }
    }

    private static float Thigh(CreatureBodyLayout plan, bool hind) => plan.Shape.LegThick * (hind ? plan.Shape.ThighBack : plan.Shape.ThighFront);

    /// <summary>Between two neighbouring thighs one sees the trunk they hang from, on a body of one piece too.</summary>
    [Fact]
    public void NeighbouringThighs_LeaveTheFlankFree()
    {
        foreach (var t in Species().Where(t => t.Legs >= 4))
        {
            var plan = Lay(t, out var build, out _);
            int rows = t.Legs / 2;
            for (int row = 1; row < rows; row++)
            {
                bool hind = row == rows - 1;
                float before = Thigh(plan, false) * CreatureBodyLayout.ThighDepth(false), behind = Thigh(plan, hind) * CreatureBodyLayout.ThighDepth(hind);
                float way = plan.HipZ(row - 1, rows) - plan.HipZ(row, rows);
                Assert.True((before + behind) * 0.5f < 0.8f * way, $"the thighs of a {build} on {t.Legs} legs with {t.Segments} segments are one wall");
            }

            Assert.InRange(plan.Shape.LegThick, 0.07f, 0.6f);
        }
    }

    /// <summary>The fan of feathers goes on where the last link points: it must neither sweep the ground nor stand up like a
    /// wall.</summary>
    [Fact]
    public void APlumedTail_CarriesItsFanClearOfTheGround()
    {
        const float LongestFeather = 0.88f * 1.25f * 1.5f; // a streamer of the longest fan (CoatForms.TailFan, in units)
        foreach (var t in Species().Where(t => t.Feathered && t.Tail && t.Legs >= 2))
        {
            var plan = Lay(t, out var build, out _);
            var shape = plan.Shape;
            float y = plan.TailY, link = shape.TailLength / shape.TailLinks;
            for (int i = 0; i < shape.TailLinks; i++)
            {
                y += MathF.Sin(shape.TailSlope(i) * MathF.PI / 180f) * link;
            }

            float end = shape.TailSlope(shape.TailLinks - 1);
            Assert.InRange(end, -45f, 45f);
            Assert.True(y + (MathF.Sin(end * MathF.PI / 180f) * LongestFeather) > 0f, $"the {build}'s tail feathers sweep the ground");
        }
    }

    [Fact]
    public void AShutMouth_LeavesNoGap()
    {
        foreach (var build in Enum.GetValues<CreatureBuild>())
        {
            var skull = new BodyBox(System.Numerics.Vector3.Zero, System.Numerics.Vector3.One, CreatureFaceKit.SkullFor(build));
            for (int i = 0; i <= 8; i++)
            {
                Assert.Equal(-0.5f, skull.BottomAt((i / 8f) - 0.5f), 4); // the jaw below has a level top
            }
        }
    }

    [Fact]
    public void EarsAndHorns_DoNotShareAPlace()
    {
        foreach (var t in Species().Where(t => t.Horns >= 2))
        {
            Lay(t, out _, out var face);
            Assert.True(face.Ears is CreatureEars.None or CreatureEars.Sideways or CreatureEars.Drooping, $"a pair of horns goes through {face.Ears} ears");
        }
    }

    [Fact]
    public void AFace_GoesWithTheAnimal()
    {
        foreach (var t in Species())
        {
            Lay(t, out var build, out var face);
            Assert.Equal(t.IsBird, face.HasBeak);
            Assert.Equal(build == CreatureBuild.Swimmer, face.Muzzle == CreatureMuzzle.None);
            if (face.HasBeak || face.Muzzle == CreatureMuzzle.None)
            {
                Assert.Equal(CreatureEars.None, face.Ears);
            }

            var foot = CreatureStance.FootFor(t, build);
            Assert.Equal(t.IsBird, foot is CreatureFootKind.Bird or CreatureFootKind.Web);
            if (foot is CreatureFootKind.Hoof or CreatureFootKind.SplitHoof)
            {
                Assert.True(t.IsPeaceful && t.Legs == 4 && t.Habitat == "Land", "a hunter has paws");
            }
        }
    }

    [Theory]
    [InlineData(float.MinValue)]
    [InlineData(0.05f)]
    [InlineData(0.11f)]
    public void TheEyes_StayOnTheHead(float floor)
    {
        const float W = 0.9f, H = 0.85f;
        for (int count = 0; count <= 8; count++)
        {
            var eyes = CreatureHeadSpots.EyesFor(count, W, H, 0.32f, floor);
            Assert.Equal(count, eyes.Length);
            foreach (var eye in eyes)
            {
                Assert.InRange(MathF.Abs(eye.X) + (eye.Size * 0.5f), 0f, W * 0.5f);
                Assert.InRange(eye.Y + (eye.Size * 0.5f), 0f, H * 0.5f);
                Assert.True(eye.Y - (eye.Size * 0.5f) >= floor - 1e-4f, "an eye sank behind the snout");
                Assert.True(eye.Size > 0.06f);
            }

            Assert.Equal(0f, eyes.Sum(e => e.X), 4);
            if (count < CreatureHeadSpots.CrowdedFrom)
            {
                continue;
            }

            Assert.Equal(eyes[0].Size, eyes[1].Size);
            Assert.True(eyes[1].X - eyes[0].X >= eyes[0].Size, "the pair does not overlap");
            Assert.All(eyes.Skip(2), small =>
            {
                Assert.True(small.Size <= eyes[0].Size * 0.51f);
                Assert.True(small.Y - (small.Size * 0.5f) > eyes[0].Y + (eyes[0].Size * 0.5f) - 0.04f, "the small ones sit above the pair");
            });
        }
    }

    /// <summary>The eyes a species really gets are open, friendly ones, however flat its head is and however many it has, and none of
    /// them floats above the crown.</summary>
    [Fact]
    public void TheEyes_AreBigEnoughToMeetThem()
    {
        foreach (var t in Species().Where(t => t.Legs >= 2 && t.Eyes > 0))
        {
            var plan = Lay(t, out var build, out var face);
            var s = plan.Shape;
            var eyes = face.EyesOn(t.Eyes, s);
            float least = t.Eyes < CreatureHeadSpots.CrowdedFrom ? 0.26f : 0.18f;
            Assert.True(eyes[0].Size > least * s.HeadW, $"the {build} with {t.Eyes} eyes has dots for eyes");
            Assert.All(eyes, eye => Assert.True(eye.Y < (0.5f * s.HeadH) + (eye.Size * 0.1f), "an eye floats above the crown"));
        }
    }

    [Fact]
    public void Horns_StandOnTheSkull()
    {
        foreach (float length in new[] { 0.2f, 0.5f, 0.9f })
        {
            float foot = CreatureHeadSpots.HornMiddle(0.85f, length) - (length * 0.5f);
            Assert.InRange(foot, (0.85f * 0.5f) - (length * 0.2f), 0.85f * 0.5f);
        }

        for (int count = 0; count <= 4; count++)
        {
            var horns = CreatureHeadSpots.HornsFor(count);
            Assert.Equal(count, horns.Length);
            Assert.All(horns, h => Assert.True(MathF.Abs(h.X) < 0.45f && MathF.Abs(h.Z) < 0.45f));
            Assert.Equal(0f, horns.Sum(h => h.X), 4);
        }
    }

    [Fact]
    public void AuthoredAnimals_KeepTheBodyTheyWereDrawnOn()
    {
        static NetCreature Rolled() => new NetCreature { SpeciesId = "sp3", VoiceSeed = 4711 };
        Assert.True(CreatureStance.Fits(Rolled()));

        Assert.False(CreatureStance.Fits(new NetCreature { SpeciesId = CreatureCoat.AuthoredPrefix + "cow", VoiceSeed = 4711 }));
        foreach (string plan in new[] { "Hound", "Floral", "Titan", "Whale" })
        {
            var other = Rolled();
            other.BodyPlan = plan;
            Assert.False(CreatureStance.Fits(other));
        }

        var beak = Rolled();
        beak.BeakStyle = "Hooked";
        var comb = Rolled();
        comb.HasComb = true;
        var shark = Rolled();
        shark.DorsalFins = 2;
        Assert.All(new[] { beak, comb, shark }, c => Assert.False(CreatureStance.Fits(c)));
    }

    /// <summary>One switch shows the old and the new body in the same build: the new one is asked for in one place, and the
    /// two repairs on the old body — the horns' height, the crowded eyes — ask for it too.</summary>
    [Fact]
    public void TheLookSwitch_BringsTheOldBodyBack()
    {
        string builder = ClientTestPaths.ScriptPartsText("CreatureBuilder");
        Assert.Contains("private static bool WearsBuild(NetCreature c) => !LookProbe.AnimalsOff && CreatureStance.Fits(c);", builder);
        Assert.Contains("LookProbe.AnimalsOff ? unit * (0.5f * headScale + 0.25f * legLong) : CreatureHeadSpots.HornMiddle(", builder);
        Assert.Contains("!LookProbe.AnimalsOff && eyes >= CreatureHeadSpots.CrowdedFrom", builder);
    }
}
