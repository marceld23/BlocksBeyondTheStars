// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// A sleeping animal has its feet on the ground and its head on its body. The savanna's two-legged figures slept with the
/// shins upright behind the back and the big head standing on one corner; four-legged ones had their feet in the ground.
/// </summary>
public sealed class CreatureSleepPoseTests
{
    /// <summary>The thigh's share of the leg on the bodies that have legs (<c>CreatureBuilder</c>: 0.55; the Sounder 0.52, the
    /// stubs of Soaniri 0.5).</summary>
    private static readonly float[] ThighShares = { 0.5f, 0.52f, 0.55f };

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    /// <summary>One lying leg, on a body whose hips are <paramref name="hip"/> above the ground.</summary>
    private static void AssertLies(float leg, float hip, float thighShare, int knee, string who)
    {
        float upper = leg * thighShare, lower = leg - upper;
        float shift = CreatureRestPose.FootShift(1f, leg, hip, knee);
        var pose = CreatureLegSolve.At(0f, -hip, shift, upper, lower, knee);
        var foot = pose.Foot(upper, lower);
        double thigh = pose.PitchDeg * Math.PI / 180.0;

        // A leg is never drawn quite stretched (2 % short), which is all a foot may miss the ground by — and never downwards.
        Assert.InRange(hip + foot.Y, -0.003f * leg, 0.021f * leg);
        Assert.True(hip - (upper * Math.Cos(thigh)) > 0.25 * leg, $"{who}: the knee is at the ground");
        Assert.True(Math.Abs(pose.PitchDeg + pose.KneeDeg) < 60f, $"{who}: the shin stands at {pose.PitchDeg + pose.KneeDeg:0} degrees");
        Assert.True(shift * knee >= 0f, $"{who}: the foot goes to the side its knee folds to");
    }

    [Theory]
    [InlineData(1)]  // a fore leg, every leg of a many-legger, the legs of an upright figure
    [InlineData(-1)] // a hind leg, a bird's
    public void ALyingLeg_StandsOnTheGround_HoweverFarTheBodyCameDown(int knee)
    {
        foreach (float thigh in ThighShares)
        {
            for (float hip = 1f - CreatureRestPose.LieShare; hip <= 1.0001f; hip += 0.05f)
            {
                AssertLies(1f, hip, thigh, knee, $"hip {hip:0.00}");
            }
        }
    }

    [Fact]
    public void AnAnimalThatStands_KeepsItsFeetWhereTheyAre()
        => Assert.Equal(0f, CreatureRestPose.FootShift(0f, 1f, 0.98f, 1));

    /// <summary>The same over the animals of every world with air: rolled and authored, with the measures their bodies are
    /// built with.</summary>
    [Fact]
    public void EverySpecies_SleepsWithItsFeetOnTheGround()
    {
        var plans = new Dictionary<CreatureBodyPlan, int>();
        foreach (var sp in Species())
        {
            if (sp.Legs < 2 || sp.Habitat is CreatureHabitat.Water or CreatureHabitat.Air || !Measures(sp, out float leg, out float lowest, out float unit))
            {
                continue; // it does not lie down, or its body plan has a layout of its own (the theory above covers its legs)
            }

            bool giant = sp.BodyPlan == CreatureBodyPlan.Titan || sp.Size >= CreatureMotion.GiantSize;
            float drop = CreatureRestPose.BodyDrop(1f, false, 0f, leg, giant, CreatureRestPose.LieDownLimit(lowest, unit));
            foreach (int knee in sp.BodyPlan == CreatureBodyPlan.Biped ? new[] { 1 } : new[] { 1, -1 })
            {
                AssertLies(leg, leg - drop, 0.55f, knee, $"{sp.Id} ({sp.BodyPlan})");
            }

            Assert.True(lowest - drop > 0f, $"{sp.Id}: the belly is in the ground");
            plans[sp.BodyPlan] = plans.TryGetValue(sp.BodyPlan, out int n) ? n + 1 : 1;
        }

        Assert.True(plans.TryGetValue(CreatureBodyPlan.Standard, out int standard) && standard > 200, "the sample has too few animals");
        Assert.True(plans.TryGetValue(CreatureBodyPlan.Biped, out int bipeds) && bipeds > 20, "the sample has too few bipeds");
    }

    /// <summary>An upright figure's head is a cube as big as its body: tipped like a grazing animal's, half of it hung in front
    /// of the shoulders.</summary>
    [Fact]
    public void AnUprightFigure_OnlyNods()
    {
        Assert.InRange(CreatureHeadRest.Nod, 5f, CreatureHeadRest.Full * 0.5f);
        Assert.InRange(CreatureHeadRest.NodAside, 0f, CreatureHeadRest.Aside * 0.5f);
        foreach (float ratio in new[] { BipedRules.MinHeadRatio, BipedRules.MaxHeadRatio })
        {
            float edge = BipedRules.HeadEdge(1f, ratio), half = edge * 0.44f; // as deep before the neck as behind it
            var chin = new[] { new CreatureHeadRest.Corner(0f, 0f, half), new CreatureHeadRest.Corner(0f, 0f, -half) };
            float dip = -CreatureHeadRest.LowestAt(chin, CreatureHeadRest.Nod);
            Assert.InRange(dip, 0f, BipedRules.TorsoShare * 0.2f); // the chin rests on the chest …
            Assert.True(-CreatureHeadRest.LowestAt(chin, CreatureHeadRest.Full) > 2f * dip);
        }
    }

    [Fact]
    public void TheClient_PosesSleepersByTheseRules()
    {
        string legs = Script("CreatureLegPoser.cs");
        Assert.Contains("local.z += CreatureRestPose.FootShift(m.Rest, leg.Length, -local.y, leg.KneeSign);", legs, StringComparison.Ordinal);
        Assert.DoesNotContain("LieFold", legs, StringComparison.Ordinal);

        string parts = Script("CreatureBuilder.Parts.cs");
        Assert.Contains("Upright = _arms.Count > 0,", parts, StringComparison.Ordinal);
        Assert.Contains("RestHeadPitch => _arms.Count > 0 ? CreatureHeadRest.Nod : CreatureHeadRest.Full;", parts, StringComparison.Ordinal);

        string face = Script("CreatureFacePoser.cs");
        Assert.Contains("_restAside = rig.Upright ? CreatureHeadRest.NodAside : CreatureHeadRest.Aside;", face, StringComparison.Ordinal);

        // A body that keeps its heading while it sleeps, perches or lurks does not keep the slope of its last step.
        string view = Script("CreatureView.cs");
        int facing = view.IndexOf("private void FaceTheMotion(", StringComparison.Ordinal);
        int next = view.IndexOf("private static void LevelOut(", StringComparison.Ordinal);
        Assert.True(facing > 0 && next > facing);
        Assert.Equal(3, view[facing..next].Split("LevelOut(entry, dt);").Length);
    }

    /// <summary>The arms are in place before the rig is described: that is where a body with arms becomes an upright one.</summary>
    [Theory]
    [InlineData("CreatureBuilder.BodyPlans.cs", "_arms.Add(")]
    [InlineData("CreatureBuilder.Monkey.cs", "AddMonkeyArm(body.transform")]
    [InlineData("CreatureBuilder.CrystalBiped.cs", "AddCrystalArms(body.transform")]
    [InlineData("CreatureBuilder.Robot.cs", "AddRobotArms(body.transform")]
    [InlineData("CreatureBuilder.Sounder.cs", "AddSounderArms(body.transform")]
    public void TheArmsComeBeforeTheRig(string file, string arms)
    {
        string code = Script(file);
        int hung = code.IndexOf(arms, StringComparison.Ordinal);
        int handed = code.IndexOf("rig.Arms = _arms.ToArray();", StringComparison.Ordinal);
        int described = code.LastIndexOf("Describe(c, body.transform", handed, StringComparison.Ordinal);
        Assert.True(hung > 0 && hung < described && described < handed, $"{file}: the arms are hung on after the rig is described");
    }

    private static IEnumerable<CreatureSpecies> Species()
    {
        var content = TestContent.Shared;
        foreach (var planet in content.Planets.Values.Where(p => !p.IsAirless))
        {
            var authored = content.AuthoredCreaturesFor(planet);
            for (int s = 0; s < 8; s++)
            {
                foreach (var sp in CreatureGenerator.GenerateRoster(planet, (7919L * (s + 1)) + 3, WorldDescription.CurrentTerrainGeneration, authored))
                {
                    yield return sp;
                }
            }
        }
    }

    /// <summary>The leg length, the height of the lowest part of the body and the body unit, as <c>CreatureBuilder</c> builds
    /// them; false for a plan with a layout of its own.</summary>
    private static bool Measures(CreatureSpecies sp, out float leg, out float lowest, out float unit)
    {
        unit = 0.5f * Math.Clamp(sp.Size, 0.4f, 3f);
        leg = lowest = 0f;
        if (sp.BodyPlan == CreatureBodyPlan.Biped)
        {
            float s = Math.Clamp(sp.Size, 0.3f, 2.5f);
            (unit, leg) = (0.5f * s, s * BipedRules.LegShare);
            lowest = leg - (0.015f * s); // the lower edge of the hip block
            return true;
        }

        if (sp.BodyPlan != CreatureBodyPlan.Standard)
        {
            return false;
        }

        var c = new NetCreature
        {
            Id = sp.Id,
            SpeciesId = sp.Id,
            VoiceSeed = sp.VoiceSeed,
            Size = sp.Size,
            Legs = sp.Legs,
            BodySegments = sp.BodySegments,
            Habitat = sp.Habitat.ToString(),
            Temperament = sp.Temperament.ToString(),
            Heads = sp.Heads,
            Eyes = sp.Eyes,
            Horns = sp.Horns,
            HasWings = sp.HasWings,
            HasTail = sp.HasTail,
        };
        if (!CreatureStance.Fits(c))
        {
            // An authored animal on the old body: the hips 1.1 units up, 0.9 of that times the species' own 0.75 … 1.4.
            float legLong = 0.75f + (((CreatureCoat.ProportionHash(sp.Id, sp.VoiceSeed) >> 8) & 7) / 7f * 0.65f);
            leg = unit * 1.1f * 0.9f * legLong;
            lowest = 0.52f * unit;
            return true;
        }

        var traits = BodyTraits.Of(c, feathered: false);
        var build = CreatureStance.BuildFor(traits);
        var shape = CreatureStance.ShapeFor(traits, build);
        var plan = CreatureBodyLayout.For(traits, build, shape, CreatureFaceKit.For(traits, build, shape).Depth);
        leg = plan.LegLength * unit;
        lowest = plan.Belly.Min(b => Math.Min(b.BottomAt(b.Rear), b.BottomAt(b.Front))) * unit;
        return true;
    }
}
