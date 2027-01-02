// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Client.Aquaris;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The living Grand Technician (#4924) as numbers: its size, that none of its floating stones runs into another however it moves, that
/// nothing jumps from one frame to the next, that it stands still with Reduced effects, and the timetable of its waking — the eye from
/// white over pink to red, the stones one after another from the ground up, the last moment exactly the living figure's first.
/// </summary>
public sealed class AquarisTechnicianTests
{
    private const float Frame = 1f / 60f;
    private static readonly TechnicianGroup[] Groups = Enum.GetValues<TechnicianGroup>();
    private readonly ITestOutputHelper _out;

    public AquarisTechnicianTests(ITestOutputHelper output) => _out = output;

    private static OrientedBox Placed(TechnicianStone s, GroupPose pose)
        => Placed(s.Group, s.Centre, s.Size, s.Turn, pose);

    private static OrientedBox Placed(TechnicianGroup group, Vector3 centre, Vector3 size, Quaternion turn, GroupPose pose)
        => new(TechnicianBody.Pivot(group) + pose.Offset + Vector3.Transform(centre * pose.Scale, pose.Turn), size * 0.5f * pose.Scale,
            Quaternion.Concatenate(turn, pose.Turn));

    /// <summary>The eye's octagon fits into a box as wide as the circle around it; a box as wide as the eye would claim corners it has not.</summary>
    private static IEnumerable<OrientedBox> EyeBoxes(GroupPose pose)
    {
        for (int i = 0; i < 2; i++)
        {
            float flat = TechnicianBody.EyeWidth - (i == 0 ? 2f * TechnicianBody.EyeCut.X : 0f);
            float other = TechnicianBody.EyeWidth - (i == 0 ? 0f : 2f * TechnicianBody.EyeCut.X);
            yield return Placed(TechnicianGroup.Eye, Vector3.Zero, new Vector3(flat, other, TechnicianBody.EyeDepth - (2f * TechnicianBody.EyeCut.Z)), Quaternion.Identity, pose);
        }
    }

    private static List<(TechnicianGroup Group, OrientedBox Box)> Figure(TechnicianMotion motion, bool calm)
    {
        var boxes = TechnicianBody.Stones.Select(s => (s.Group, Placed(s, motion.Pose(s.Group, calm)))).ToList();
        boxes.AddRange(EyeBoxes(motion.Pose(TechnicianGroup.Eye, calm)).Select(b => (TechnicianGroup.Eye, b)));
        return boxes;
    }

    private static TechnicianMotion Living(float seconds = 0f, bool talks = false, Vector3? player = null, bool calm = false)
    {
        var m = new TechnicianMotion();
        m.Restart(0f);
        for (float t = 0f; t < seconds; t += Frame)
        {
            if (talks)
            {
                m.Speak(0.5f);
            }

            m.Step(Frame, 0f, player.HasValue, player ?? Vector3.Zero, calm);
        }

        return m;
    }

    [Fact]
    public void ItIsAsBigAsThePlanSays_AndFitsARoomOfTwoByThree()
    {
        var all = Figure(Living(), calm: true).Select(b => b.Box).ToList();
        float left = all.Min(b => b.Centre.X - b.Reach(Vector3.UnitX)), right = all.Max(b => b.Centre.X + b.Reach(Vector3.UnitX));
        float low = all.Min(b => b.Centre.Y - b.Reach(Vector3.UnitY)), high = all.Max(b => b.Centre.Y + b.Reach(Vector3.UnitY));
        float back = all.Min(b => b.Centre.Z - b.Reach(Vector3.UnitZ)), front = all.Max(b => b.Centre.Z + b.Reach(Vector3.UnitZ));
        _out.WriteLine($"width {right - left:0.00}, {low:0.00}..{high:0.00} high, {back:0.00}..{front:0.00} deep");

        Assert.InRange(right - left, 1.6f, 1.75f);
        Assert.InRange(high, 2.1f, 2.3f);
        Assert.InRange(low, 0.4f, 0.7f); // it floats: an ordinary figure's shins are free under it
        Assert.InRange(front - back, 0.5f, 1.0f);
        Assert.Equal(0.60f, TechnicianBody.EyeWidth);
        Assert.Equal(TechnicianBody.CollarStones + TechnicianBody.HaloStones + (2 * TechnicianBody.WingStones), TechnicianBody.Stones.Count);
        Assert.Equal(TechnicianBody.Groups, Groups.Length);
    }

    [Fact]
    public void NoStoneRunsIntoAnother_HoweverItMoves()
    {
        float worst = float.MaxValue;
        string who = string.Empty;
        foreach (var player in new Vector3?[] { null, new Vector3(4f, 3f, 1f), new Vector3(-4f, -3f, 1f) })
        {
            var m = new TechnicianMotion();
            m.Restart(0f);
            for (int i = 0; i < 60 * 45; i++)
            {
                if (i % 400 < 200)
                {
                    m.Speak(0.1f);
                }

                if (i % 900 == 300)
                {
                    m.Spin();
                }

                m.Step(Frame, 0f, player.HasValue, player ?? Vector3.Zero, calm: false);
                if (i % 6 != 0)
                {
                    continue;
                }

                var boxes = Figure(m, calm: false);
                for (int a = 0; a < boxes.Count; a++)
                {
                    for (int b = a + 1; b < boxes.Count; b++)
                    {
                        if (boxes[a].Group == TechnicianGroup.Eye && boxes[b].Group == TechnicianGroup.Eye)
                        {
                            continue;
                        }

                        float gap = boxes[a].Box.Gap(boxes[b].Box);
                        if (gap < worst)
                        {
                            (worst, who) = (gap, $"{boxes[a].Group} {a} / {boxes[b].Group} {b} in frame {i}");
                        }
                    }
                }
            }
        }

        _out.WriteLine($"closest {worst * 100f:0.0} cm: {who}");
        Assert.True(worst > 0.005f, $"{who} are {worst * 100f:0.0} cm apart");
    }

    [Fact]
    public void TheWingsShow_FromTheFrontAndFromTheSide()
    {
        var boxes = Figure(Living(1f), calm: false);
        foreach (var (name, eye, share) in new[] { ("front", new Vector3(0f, 1.6f, 4f), 0.35f), ("half side", new Vector3(3f, 1.6f, 3f), 0.35f), ("side", new Vector3(4f, 1.6f, -0.5f), 0.3f) })
        {
            int seen = 0, asked = 0;
            for (int i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].Group is not (TechnicianGroup.WingLeft or TechnicianGroup.WingRight) || (boxes[i].Group == TechnicianGroup.WingLeft && eye.X > 0f))
                {
                    continue; // from the side the near wing counts
                }

                for (int k = 0; k < 9; k++)
                {
                    var on = boxes[i].Box;
                    var p = on.Centre + Vector3.Transform(on.Half * new Vector3(((k % 3) - 1) * 0.8f, ((k / 3) - 1) * 0.8f, 0f), on.Turn);
                    asked++;
                    seen += Enumerable.Range(0, boxes.Count).Any(j => j != i && boxes[j].Box.Blocks(eye, p)) ? 0 : 1;
                }
            }

            _out.WriteLine($"{name}: {100f * seen / asked:0} % of the wing");
            Assert.True(seen >= asked * share, $"{name}: only {seen} of {asked}");
        }
    }

    [Fact]
    public void NothingJumps_FromOneFrameToTheNext()
    {
        var m = new TechnicianMotion();
        m.Restart(20f);
        var before = Groups.Select(g => m.Pose(g, false)).ToArray();
        float yaw = m.BodyYaw, stones = m.StoneLight(false), eye = m.EyeLight(false);
        for (int i = 0; i < 60 * 60; i++)
        {
            bool sees = i % 1200 > 500;                                      // a player comes and goes …
            var at = Vector3.Transform(new Vector3(0f, 1f, 5f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, i * 0.004f)); // … and walks around it
            if (i % 700 == 350)
            {
                m.Speak(1.4f);
            }

            if (i % 1000 == 900)
            {
                m.Spin();
            }

            m.Step(Frame, 20f, sees, at, calm: false);
            for (int g = 0; g < Groups.Length; g++)
            {
                var now = m.Pose(Groups[g], false);
                Assert.True(Vector3.Distance(now.Offset, before[g].Offset) < 0.002f);
                Assert.True(Vector3.Distance(now.Scale, before[g].Scale) < (Groups[g] == TechnicianGroup.Eye ? 0.14f : 0.01f));
                float turned = 2f * MathF.Acos(Math.Min(1f, Math.Abs(Quaternion.Dot(now.Turn, before[g].Turn)))) * 180f / MathF.PI;
                Assert.True(turned < 7f, $"{Groups[g]} turned {turned:0.0} degrees in frame {i}"); // the fastest is the halo's happy round
                before[g] = now;
            }

            Assert.True(Math.Abs(Math.IEEERemainder(m.BodyYaw - yaw, 360.0)) < 1.3);
            Assert.True(Math.Abs(m.StoneLight(false) - stones) < 0.08f && Math.Abs(m.EyeLight(false) - eye) < 0.04f);
            (yaw, stones, eye) = (m.BodyYaw, m.StoneLight(false), m.EyeLight(false));
        }
    }

    [Fact]
    public void WithReducedEffects_OnlyTheEyeAndTheBodyTurn()
    {
        var m = new TechnicianMotion();
        m.Restart(0f);
        for (int i = 0; i < 600; i++)
        {
            m.Spin();
            m.Speak(0.2f);
            m.Step(Frame, 0f, true, new Vector3(5f, 0.5f, 0.5f), calm: true);
            foreach (var g in Groups)
            {
                var pose = m.Pose(g, calm: true);
                Assert.Equal(Vector3.Zero, pose.Offset);
                Assert.Equal(Vector3.One, pose.Scale);
                if (g != TechnicianGroup.Eye)
                {
                    Assert.Equal(Quaternion.Identity, pose.Turn);
                }
            }
        }

        Assert.InRange(m.GazeYaw + m.BodyYaw, 75f, 90f); // but it does look at you
    }

    [Theory]
    [InlineData(0f, 5f, 0f, 0f)]
    [InlineData(5f, 0f, 90f, 0f)]
    [InlineData(-5f, 0f, -90f, 0f)]
    [InlineData(0f, -5f, 180f, 2f)]
    public void ItLooksAtAPlayerNearby_AndBackHomeWhenTheyLeave(float x, float z, float yaw, float up)
    {
        var m = Living(6f, player: new Vector3(x, up, z));
        Assert.Equal(0.0, Math.IEEERemainder(m.BodyYaw + m.GazeYaw - yaw, 360.0), 0);
        Assert.InRange(Math.Abs(m.GazeYaw), 0f, TechnicianMotion.EyeYaw);
        Assert.Equal(up > 0f, m.GazePitch > 5f);

        for (int i = 0; i < 600; i++)
        {
            m.Step(Frame, 0f, false, Vector3.Zero, calm: false);
        }

        Assert.Equal(0f, m.BodyYaw, 0);
        Assert.Equal(0f, m.GazeYaw, 3);
    }

    [Fact]
    public void WhileItTalks_ItShinesAndTheHaloBeats_AndWithReducedFlashesTheLightOnlySwells()
    {
        var quiet = Living(2f);
        Assert.Equal(TechnicianMotion.StoneGlow, quiet.StoneLight(false));
        Assert.Equal(1f, quiet.Pose(TechnicianGroup.Halo, false).Scale.X);

        var m = new TechnicianMotion();
        m.Restart(0f);
        float brightest = 0f, widest = 0f, last = m.StoneLight(true), fastest = 0f;
        for (int i = 0; i < 240; i++)
        {
            m.Speak(i < 180 ? 0.1f : 0f);
            m.Step(Frame, 0f, false, Vector3.Zero, calm: false);
            brightest = Math.Max(brightest, m.StoneLight(false));
            widest = Math.Max(widest, m.Pose(TechnicianGroup.Halo, false).Scale.X);
            fastest = Math.Max(fastest, Math.Abs(m.StoneLight(true) - last) / Frame);
            last = m.StoneLight(true);
        }

        Assert.True(brightest > TechnicianMotion.StoneGlow * 1.7f);
        Assert.InRange(widest, 1.04f, 1.06f);
        float way = Living(2f, talks: true).StoneLight(true) - TechnicianMotion.StoneGlow;
        Assert.True(way / fastest >= TechnicianMotion.SlowestFlash, $"{way:0.00} in {way / fastest:0.00} s");
        Assert.Equal(TechnicianMotion.StoneGlow, last, 3); // and it goes out again
    }

    // ------------------------------------------------------------------------------------------ the waking

    [Fact]
    public void TheEye_GoesFromWhiteOverPinkToRed()
    {
        var (white, pink, red) = (TechnicianEye.Colour(0f), TechnicianEye.Colour(0.5f), TechnicianEye.Colour(1f));
        Assert.True(white.G > 220 && white.B > 210);
        Assert.InRange((int)pink.G, 120, 180);
        Assert.True(red.R > 240 && red.G < 90 && red.B < 60 && red.G > red.B, "a warm red, not the Guardians' cold one");

        foreach (bool calm in new[] { false, true })
        {
            float last = 0f;
            Assert.Equal(0f, TechnicianWake.Warmth(0f, calm));
            for (float t = 0f; t <= TechnicianWake.Length(calm); t += Frame)
            {
                float w = TechnicianWake.Warmth(t, calm);
                Assert.True(w >= last && w - last <= Frame / TechnicianMotion.SlowestFlash);
                last = w;
            }

            Assert.Equal(1f, TechnicianWake.Warmth(TechnicianWake.Length(calm), calm));
        }

        // The picture: a white rim, an iris that shines (alpha 0), a dark pupil and a point of light that do not.
        byte[] picture = TechnicianEye.Paint(1f);
        int lit = Enumerable.Range(0, TechnicianEye.Size * TechnicianEye.Size).Count(i => picture[(i * 4) + 3] == 0);
        Assert.InRange(lit / (float)(TechnicianEye.Size * TechnicianEye.Size), 0.25f, 0.45f);
        int middle = ((TechnicianEye.Size * TechnicianEye.Size / 2) + (TechnicianEye.Size / 2) - 2) * 4;
        Assert.True(picture[middle] < 120 && picture[middle + 3] == 255);
        Assert.True(picture[0] > 220 && picture[1] > 220 && picture[3] == 255);
    }

    [Fact]
    public void TheStonesRiseOneAfterAnother_FromTheGround_TheLowestOfEachPartFirst()
    {
        int n = TechnicianBody.Stones.Count;
        Assert.Equal(Enumerable.Range(0, n), Enumerable.Range(0, n).Select(TechnicianWake.OrderOf).Order());
        for (int i = 0; i < n; i++)
        {
            float start = TechnicianWake.StartOf(i);
            Assert.True(start >= TechnicianWake.FirstStone - 1e-4f && start + TechnicianWake.RiseSeconds < TechnicianWake.Seconds - 0.5f);
            Assert.Equal(0f, TechnicianWake.Stone(i, start, false).Scale);
            Assert.InRange(TechnicianWake.Ground(i).Y, 0f, 0.1f);
            Assert.InRange(new Vector2(TechnicianWake.Ground(i).X, TechnicianWake.Ground(i).Z).Length(), 0.4f, 0.85f);
            for (int j = 0; j < n; j++)
            {
                var (a, b) = (TechnicianBody.Stones[i], TechnicianBody.Stones[j]);
                if (a.Group == b.Group && a.Centre.Y < b.Centre.Y - 1e-4f)
                {
                    Assert.True(TechnicianWake.OrderOf(i) < TechnicianWake.OrderOf(j));
                }
            }
        }

        Assert.Equal(9f, TechnicianWake.Seconds);
    }

    /// <summary>The recording: a hum for 1.2 s, eleven notes 0.56 s apart, the chord at 7.36 s, silence at 9 s.</summary>
    [Fact]
    public void TheSceneKeepsTimeWithItsSound()
    {
        var starts = Enumerable.Range(0, TechnicianBody.Stones.Count).Select(TechnicianWake.StartOf).Order().ToList();
        Assert.Equal(starts.Count, starts.Distinct().Count());
        for (int note = 0; note < 11; note++)
        {
            float at = 1.2f + (0.56f * note);
            Assert.Contains(starts, s => Math.Abs(s - at) < 0.001f);
            Assert.InRange(starts.Count(s => s >= at - 0.001f && s < at + 0.25f), 2, 3);
        }

        Assert.DoesNotContain(starts, s => s > 7.0f);
        static float Lid(float t)
        {
            TechnicianWake.Eye(t, Vector3.Zero, false, out float lid);
            return lid;
        }

        Assert.Equal(1f, Lid(6.7f));
        Assert.InRange(Lid(7.36f), 0.05f, 0.15f); // closed when the chord begins …
        Assert.Equal(1f, Lid(7.9f));              // … and open while it sounds
        Assert.Equal(0.5f, TechnicianWake.Warmth(6.8f, false), 3); // pink until then
        Assert.Equal(1f, TechnicianWake.Warmth(7.9f, false), 3);
        for (float t = 0f; t < 9f; t += Frame)
        {
            Assert.True(Math.Abs(Lid(t + Frame) - Lid(t)) < 0.06f);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheScene_NeverJumps_AndEndsExactlyAsTheLivingFigureBegins(bool calm)
    {
        var block = new Vector3(0.1f, 0.5f, -0.2f);
        float length = TechnicianWake.Length(calm);
        for (int i = 0; i < TechnicianBody.Stones.Count; i++)
        {
            var last = TechnicianWake.Stone(i, 0f, calm);
            Assert.Equal(0f, last.Scale);
            for (float t = Frame; t < length + Frame; t += Frame)
            {
                var now = TechnicianWake.Stone(i, t, calm);
                Assert.True(Vector3.Distance(now.At, last.At) < (calm ? 1e-5f : 0.07f));
                Assert.True(Math.Abs(now.Scale - last.Scale) < 0.08f);
                Assert.True(Math.Abs(now.Glow - last.Glow) <= TechnicianMotion.StoneGlow * Frame / TechnicianMotion.SlowestFlash + 1e-4f);
                last = now;
            }

            var s = TechnicianBody.Stones[i];
            Assert.True(Vector3.Distance(last.At, TechnicianBody.Pivot(s.Group) + s.Centre) < 1e-4f);
            Assert.True(Math.Abs(Quaternion.Dot(last.Turn, s.Turn)) > 0.99999f);
            Assert.Equal(1f, last.Scale);
            Assert.Equal(TechnicianMotion.StoneGlow, last.Glow, 4);
        }

        var eye = TechnicianWake.Eye(length, block, calm, out float lid);
        Assert.True(Vector3.Distance(eye.At, TechnicianBody.Pivot(TechnicianGroup.Eye)) < 1e-4f);
        Assert.Equal((1f, 1f), (eye.Scale, lid));
        Assert.Equal(TechnicianMotion.EyeGlow, eye.Glow, 4);
        Assert.Equal(0f, TechnicianWake.Shake(length, calm));
        if (!calm)
        {
            var first = TechnicianWake.Eye(0f, block, false, out _);
            Assert.Equal(block, first.At);
            Assert.Equal(1f, first.Scale * TechnicianBody.EyeWidth, 3); // as big as the eye stone it was
            Assert.True(Enumerable.Range(0, 540).Max(i => Math.Abs(TechnicianWake.Shake(i * Frame, false))) is > 3f and < 6f);
        }

        var living = Living();
        Assert.Equal(TechnicianMotion.StoneGlow, living.StoneLight(false));
        foreach (var g in Groups)
        {
            Assert.Equal(Vector3.Zero, living.Pose(g, false).Offset);
            Assert.Equal(Vector3.One, living.Pose(g, false).Scale);
            Assert.True(Math.Abs(living.Pose(g, false).Turn.W) > 0.99999f);
        }
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(4f)]  // the usual farthest place
    [InlineData(20f)] // walled in: twelve blocks on every axis
    public void TheEye_FliesToAPlaceFurtherOff_AndIsThereBeforeItCloses(float away)
    {
        var block = new Vector3(away, 0.5f, 0f);
        var home = TechnicianBody.Pivot(TechnicianGroup.Eye);
        var last = TechnicianWake.Eye(0f, block, false, out _).At;
        for (int i = 1; i < 540; i++)
        {
            var at = TechnicianWake.Eye(i * Frame, block, false, out _).At;
            Assert.True(Vector3.Distance(at, last) / Frame < 6f, $"{Vector3.Distance(at, last) / Frame:0.0} m/s at {i * Frame:0.0} s");
            last = at;
        }

        Assert.True(Vector3.Distance(TechnicianWake.Eye(TechnicianWake.ChordAt - 0.6f, block, false, out _).At, home) < 1e-3f);
        Assert.Equal(block, TechnicianWake.Eye(0.9f, block, false, out _).At); // it waits in its block for the figure's place
    }

    /// <summary>The server's message starts the scene, and the same message plays the clip.</summary>
    [Fact]
    public void TheServersSound_StartsTheScene()
    {
        string game = ClientTestPaths.ScriptPartsText("GameBootstrap");
        Assert.Contains("SoundFxReceived += m => ClientAudio.Instance?.Fx(m,", game);
        Assert.Contains("SoundFxReceived += m => AquarisWakeScene.OnSound(this, m);", game);
        string server = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "src", "BlocksBeyondTheStars.GameServer", "Aquaris", "AquarisSystem.cs"));
        Assert.Contains($"WakeSound = \"{TechnicianWake.Sound}\";", server);
        Assert.Contains($"Look = \"{TechnicianBody.LookKey}\";", server);
    }

    /// <summary>The wiring in the Unity code, which no .NET test compiles.</summary>
    [Fact]
    public void TheUnitySide_BuildsTheFigure_AndHidesItWhileItWakes()
    {
        string view = ClientTestPaths.ScriptPartsText("NpcView");
        Assert.Contains("AttachTechnician(n, nd);", view);
        Assert.Contains("TickTechnician(n);", view);
        Assert.Contains("n.Technician?.Speak(", view);
        Assert.Contains("AquarisWakeScene.Stop();", view);

        string scene = ClientTestPaths.ScriptPartsText("AquarisWakeScene");
        Assert.DoesNotContain("ClientAudio", scene); // the clip plays once, on the ordinary sound path
        Assert.Contains("TechnicianFigure.Near(", scene);
        Assert.Matches(@"OnDestroy\(\)[\s\S]*_figure\.Hidden = false;", scene); // however it ends, the figure shows
        Assert.Contains("n.Technician.Hidden", view); // no name over a figure that is not there yet
        Assert.Contains("FxKit.ReducedEffects", scene);
        Assert.Contains("FxKit.Preset > QualityPreset.Potato", scene);
    }
}
