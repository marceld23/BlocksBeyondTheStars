// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The energy bow in the first-person view (#4184). The scripts cannot load headless, so the view is rebuilt here with
/// its own maths (Unity's angle order, the 60° reference field of view) from <see cref="HeldStances"/>,
/// <see cref="BowPose"/> and the real item model — the pattern of <see cref="HeldStanceViewTests"/> — and what the
/// player must see is checked on that: at rest the bow stands at the right of the view with its string toward the eye;
/// at the aim the arrow lies level and points at the crosshair without covering it; the hand on the string shows, and
/// neither forearm ever shows its open end or is cut by the near plane inside the view. The view's own constants are
/// guarded as source text so this mirror cannot drift from it.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class EnergyBowViewTests
{
    private const float ItemScale = 0.72f;      // Viewmodel.ItemScale
    private const float ReferenceFov = 60f;     // Viewmodel.ReferenceFov
    private const float GripLift = 0.02f;       // Viewmodel.GripLift
    private const float NearPlane = 0.1f;       // the player camera's near clip plane
    private const float Wide = 16f / 9f;        // the widest common screen: the strictest for "stays out of view"
    private const float Narrow = 16f / 10f;     // the narrower one: the strictest for "is in the view"
    private static readonly Vector3 RestPos = new Vector3(0.26f, -0.22f, 0.52f);  // Viewmodel.RestPos
    private static readonly Vector3 RestEuler = new Vector3(6f, -10f, 4f);       // Viewmodel.RestEuler
    private static readonly Vector3 BowHandEuler = new Vector3(-40f, 30f, 10f);  // Viewmodel.Bow.cs
    private static readonly Vector3 BowHandAway = new Vector3(-0.06f, -0.34f, -0.03f);
    private static readonly Vector3 OffHandFist = new Vector3(0f, 0f, 0.07f * ItemScale); // Viewmodel.Flourish.cs

    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());
    private static readonly List<HeldItemShapes.Part> Parts =
        HeldItemShapes.BowParts(new HeldItemShapes.Rgb(0.5f, 0.5f, 0.5f), Content.GetItem("energy_bow")!.HeldModel);

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    /// <summary>Unity's <c>Quaternion.Euler(x, y, z) * v</c>: roll (Z) first, then pitch (X), then yaw (Y).</summary>
    private static Vector3 Turn(Vector3 euler, Vector3 v)
    {
        float x = euler.X * MathF.PI / 180f, y = euler.Y * MathF.PI / 180f, z = euler.Z * MathF.PI / 180f;
        v = new Vector3((v.X * MathF.Cos(z)) - (v.Y * MathF.Sin(z)), (v.X * MathF.Sin(z)) + (v.Y * MathF.Cos(z)), v.Z);
        v = new Vector3(v.X, (v.Y * MathF.Cos(x)) - (v.Z * MathF.Sin(x)), (v.Y * MathF.Sin(x)) + (v.Z * MathF.Cos(x)));
        return new Vector3((v.X * MathF.Cos(y)) + (v.Z * MathF.Sin(y)), v.Y, (-v.X * MathF.Sin(y)) + (v.Z * MathF.Cos(y)));
    }

    /// <summary>The inverse of <see cref="Turn"/>.</summary>
    private static Vector3 TurnBack(Vector3 euler, Vector3 v)
    {
        float x = -euler.X * MathF.PI / 180f, y = -euler.Y * MathF.PI / 180f, z = -euler.Z * MathF.PI / 180f;
        v = new Vector3((v.X * MathF.Cos(y)) + (v.Z * MathF.Sin(y)), v.Y, (-v.X * MathF.Sin(y)) + (v.Z * MathF.Cos(y)));
        v = new Vector3(v.X, (v.Y * MathF.Cos(x)) - (v.Z * MathF.Sin(x)), (v.Y * MathF.Sin(x)) + (v.Z * MathF.Cos(x)));
        return new Vector3((v.X * MathF.Cos(z)) - (v.Y * MathF.Sin(z)), (v.X * MathF.Sin(z)) + (v.Y * MathF.Cos(z)), v.Z);
    }

    /// <summary>Unity's <c>Quaternion.AngleAxis(degrees, Vector3.forward) * v</c> — the bow's cant round the view axis.</summary>
    private static Vector3 Cant(float degrees, Vector3 v)
    {
        float z = degrees * MathF.PI / 180f;
        return new Vector3((v.X * MathF.Cos(z)) - (v.Y * MathF.Sin(z)), (v.X * MathF.Sin(z)) + (v.Y * MathF.Cos(z)), v.Z);
    }

    private static Vector2 OnScreen(Vector3 p, float aspect)
    {
        float t = MathF.Tan(ReferenceFov * 0.5f * MathF.PI / 180f);
        return new Vector2(p.X / p.Z / (t * aspect), p.Y / p.Z / t);
    }

    private static bool InView(Vector3 p, float aspect)
    {
        if (p.Z <= 0.01f)
        {
            return false;
        }

        var s = OnScreen(p, aspect);
        return MathF.Abs(s.X) <= 1f && MathF.Abs(s.Y) <= 1f;
    }

    /// <summary>The bow holder's pose with the bow <paramref name="raise"/> (0..1) up at the aim, as
    /// <c>Viewmodel.Tick</c>, <c>PoseBow</c> and <c>FinishBowPose</c> build it.</summary>
    private static (Vector3 Euler, Vector3 Pos, float Cant) Holder(float raise)
    {
        var turn = HeldStances.RestTurn(HeldStance.Bow);
        var shift = HeldStances.RestShift(HeldStance.Bow);
        var aim = BowPose.Aim(raise);
        return (RestEuler + new Vector3(turn.X, turn.Y, turn.Z) + aim.Turn,
            RestPos + new Vector3(shift.X, shift.Y + GripLift, shift.Z) + aim.Shift,
            aim.Cant);
    }

    /// <summary>A point of the bow's model (metres, model frame) in the camera's space.</summary>
    private static Vector3 Place(Vector3 model, (Vector3 Euler, Vector3 Pos, float Cant) holder)
        => holder.Pos + Cant(holder.Cant, Turn(holder.Euler, model * ItemScale));

    /// <summary>A point of the bow hand (its boxes' frame) in the bow's model frame: the hand keeps the rest pose of
    /// every level item (<see cref="HeldStances.HandKeepsRestPose"/>), turned round the palm — <c>Viewmodel.KeepHandPose</c>.</summary>
    private static Vector3 BowHandPoint(Vector3 p, List<HeldHands.Box> hand)
    {
        var turn = HeldStances.RestTurn(HeldStance.Bow);
        var centre = HeldHands.PalmCentre(hand);
        return centre + TurnBack(RestEuler + new Vector3(turn.X, turn.Y, turn.Z), Turn(RestEuler, p - centre));
    }

    /// <summary>The points along a forearm box from its hand end to its open end: its four edges, 21 steps each.</summary>
    private static IEnumerable<(Vector3 Point, bool OpenEnd)> Along(HeldHands.Box forearm, float mirrorX)
    {
        foreach (float sx in new[] { -0.5f, 0.5f })
        {
            foreach (float sy in new[] { -0.5f, 0.5f })
            {
                for (int i = 0; i <= 20; i++)
                {
                    float z = forearm.Position.Z + (forearm.Size.Z * (0.5f - (i / 20f)));
                    yield return (new Vector3((forearm.Position.X + (forearm.Size.X * sx)) * mirrorX, forearm.Position.Y + (forearm.Size.Y * sy), z), i == 20);
                }
            }
        }
    }

    /// <summary>The string hand's left holder for a bow holder pose: its fist a little behind the nock at
    /// <paramref name="draw"/>, <paramref name="hand"/> (0..1) of the way up from below — <c>Viewmodel.FinishBowPose</c>.</summary>
    private static Vector3 LeftHolder((Vector3 Euler, Vector3 Pos, float Cant) holder, float draw, float hand, out Vector3 fist)
    {
        Assert.True(BowPose.Tips(Parts, out var upper, out var lower));
        var nock = BowPose.Nock(upper, lower, draw);
        var onString = Place(new Vector3(nock.X, nock.Y + BowPose.HandBehindNock, nock.Z), holder);
        float k = hand * hand * (3f - (2f * hand));
        fist = Vector3.Lerp(onString + BowHandAway, onString, k);
        return fist - Turn(BowHandEuler, OffHandFist);
    }

    [Fact]
    public void AtRest_TheBowStandsAtTheRight_ItsStringTowardTheEye()
    {
        var rest = Holder(0f);
        Assert.True(BowPose.Tips(Parts, out var upper, out _));
        Vector3 grip = Place(Vector3.Zero, rest), top = Place(upper, rest);
        Assert.True(InView(grip, Narrow), "the grip is in the view");
        Assert.True(InView(top, Narrow), "the upper limb's tip is in the view");

        Vector2 g = OnScreen(grip, Narrow), t = OnScreen(top, Narrow);
        Assert.True(g.X > 0.3f && t.X > 0.25f, $"the bow stands in the right part of the view (grip x {g.X:0.00}, tip x {t.X:0.00})");
        var stave = new Vector2((t.X - g.X) * Narrow, t.Y - g.Y);
        float lean = MathF.Acos(Math.Clamp(Vector2.Dot(Vector2.Normalize(stave), Vector2.UnitY), -1f, 1f)) * 180f / MathF.PI;
        Assert.InRange(lean, 0f, 20f); // upright

        // The string side (+Y) is the near side: the string runs between the eye and the stave.
        Assert.True(Place(new Vector3(0f, 0.1f, 0f), rest).Z < grip.Z - 0.05f, "the string is toward the eye");
        Assert.True(Place(BowPose.Nock(upper, new Vector3(upper.X, upper.Y, -upper.Z), 0f), rest).Z > NearPlane + 0.2f);
    }

    [Fact]
    public void AtTheAim_TheArrowLiesLevel_AndPointsAtTheCrosshair_WithoutCoveringIt()
    {
        var aim = Holder(1f);
        Assert.True(BowPose.Tips(Parts, out var upper, out var lower));
        foreach (float draw in new[] { 0.2f, 0.6f, 1f })
        {
            var nockModel = BowPose.Nock(upper, lower, draw);
            Vector3 nock = Place(nockModel, aim), head = Place(BowPose.ArrowHead(nockModel), aim);
            var dir = Vector3.Normalize(head - nock);
            float off = MathF.Acos(Math.Clamp(dir.Z, -1f, 1f)) * 180f / MathF.PI;
            Assert.True(off < 4f, $"draw {draw}: the arrow points {off:0.0}° off the view direction");

            Assert.True(InView(nock, Narrow) && InView(head, Narrow), $"draw {draw}: the whole arrow is in the view");
            Assert.True(nock.Z > NearPlane + 0.15f, $"draw {draw}: the nock is {nock.Z:0.00} m from the eye, clear of the near plane");

            // The arrow lies beside and below the crosshair, never across it.
            Vector2 a = OnScreen(nock, Narrow), b = OnScreen(head, Narrow);
            var ab = b - a;
            float along = Math.Clamp(Vector2.Dot(-a, ab) / ab.LengthSquared(), 0f, 1f);
            float clear = (a + (ab * along)).Length();
            Assert.True(clear > 0.08f, $"draw {draw}: the arrow passes {clear:0.00} from the crosshair");
            Assert.True(b.Length() < 0.5f, $"draw {draw}: its head lies near the middle ({b.Length():0.00})");
        }

        // The bow came toward the middle and stands fully upright, leaning in a little.
        Vector2 g0 = OnScreen(Place(Vector3.Zero, Holder(0f)), Narrow), g1 = OnScreen(Place(Vector3.Zero, aim), Narrow);
        Assert.True(g1.X < g0.X - 0.1f, "the grip moved toward the middle");
        Vector3 grip = Place(Vector3.Zero, aim), top = Place(upper, aim);
        Assert.True(InView(top, Narrow), "the upper tip is still in the view");
        Assert.True(top.X < grip.X, "the top of the bow leans toward the middle");
        Assert.True(top.Y > grip.Y + 0.25f, "the stave stands up");
    }

    [Fact]
    public void TheBowArmsOpenEnd_StaysOutOfView_AndTheArmIsNeverCutByTheNearPlane_FromRestToTheAim()
    {
        var hand = HeldHands.For(HeldGrips.Fist, Parts, Vector3.Zero, Vector3.Zero);
        var forearm = hand.Single(b => b.Piece == HeldHands.Piece.Forearm);
        var points = Along(forearm, 1f).Select(p => (Point: BowHandPoint(p.Point, hand), p.OpenEnd)).ToList();
        for (int i = 0; i <= 20; i++)
        {
            var holder = Holder(i / 20f);
            foreach (var (point, openEnd) in points)
            {
                var p = Place(point, holder);
                bool seen = InView(p, Wide);
                Assert.False(seen && openEnd, $"raise {i / 20f:0.00}: the forearm's open end shows");
                Assert.False(seen && p.Z < NearPlane + 0.02f, $"raise {i / 20f:0.00}: the near plane cuts the forearm inside the view");
            }
        }
    }

    [Fact]
    public void TheStringHand_ShowsOnTheNock_AndItsForearmRunsOutOfTheView()
    {
        var left = HeldHands.Fist(new Vector3(0f, 0f, 0.07f)); // HeldItem.BuildClimbHand: the bare fist, mirrored
        var forearm = left.Single(b => b.Piece == HeldHands.Piece.Forearm);
        var points = Along(forearm, -1f).ToList();

        // One draw as the view plays it: the bow comes up, the hand comes up, the string comes back; then the hand
        // drops away after the release while the bow is still up.
        var frames = new List<(float Raise, float Draw, float Hand)>();
        float drawSeconds = Content.GetItem("energy_bow")!.Tool!.DrawSeconds;
        for (float t = 0f; t <= drawSeconds + 0.2f; t += 0.02f)
        {
            frames.Add((MathF.Min(1f, 6f * t), BowPose.Shown(MathF.Min(1f, t / drawSeconds)), MathF.Min(1f, 9f * t)));
        }

        foreach (float released in new[] { 0.1f, 0.5f, 1f })
        {
            for (float k = 1f; k >= 0f; k -= 0.1f)
            {
                frames.Add((1f, released, k));
            }
        }

        foreach (var (raise, draw, k) in frames)
        {
            var holder = Holder(raise);
            var origin = LeftHolder(holder, draw, k, out var fist);
            foreach (var (point, openEnd) in points)
            {
                var p = origin + Turn(BowHandEuler, point * ItemScale);
                bool seen = InView(p, Wide);
                Assert.False(seen && openEnd, $"raise {raise:0.00}, draw {draw:0.00}, hand {k:0.0}: the string arm's open end shows");
                Assert.False(seen && p.Z < NearPlane + 0.02f, $"raise {raise:0.00}, draw {draw:0.00}, hand {k:0.0}: the near plane cuts the string arm inside the view");
            }

            if (k >= 1f && raise >= 1f)
            {
                Assert.True(InView(fist, Narrow), $"draw {draw:0.00}: the fist on the string is in the view");
                Assert.True(fist.Z > NearPlane + 0.15f, $"draw {draw:0.00}: the fist is {fist.Z:0.00} m from the eye");
                Assert.True(OnScreen(fist, Narrow).Length() > 0.3f, $"draw {draw:0.00}: the fist stays off the crosshair");
            }
        }

        // Away, the fist is below the view.
        LeftHolder(Holder(1f), 1f, 0f, out var away);
        Assert.False(InView(away, Wide));
    }

    [Fact]
    public void TheMirror_MatchesTheView()
    {
        string view = Script("Viewmodel.cs");
        Assert.Contains("RestPos = new Vector3(0.26f, -0.22f, 0.52f);", view);
        Assert.Contains("RestEuler = new Vector3(6f, -10f, 4f);", view);
        Assert.Contains("private const float ItemScale = 0.72f;", view);
        Assert.Contains("private const float ReferenceFov = 60f;", view);
        Assert.Contains("private const float GripLift = 0.02f;", view);
        Assert.Contains("PoseBow(dt, ref posOff, ref rot);", view);
        Assert.Contains("FinishBowPose(dt);", view);
        Assert.Contains("AttachBow();", view);

        string bow = Script("Viewmodel.Bow.cs");
        Assert.Contains("BowHandEuler = new Vector3(-40f, 30f, 10f);", bow);
        Assert.Contains("BowHandAway = new Vector3(-0.06f, -0.34f, -0.03f);", bow);
        Assert.Contains("private const float BowRaisePerSecond = 6f;", bow);
        Assert.Contains("private const float BowHandInPerSecond = 9f;", bow);
        Assert.Contains("var (shift, turn, cant) = BowPose.Aim(_bowRaise);", bow);
        Assert.Contains("_holder.localRotation = Quaternion.AngleAxis(_bowCant, Vector3.forward) * _holder.localRotation;", bow);
        Assert.Contains("var hold = new Vector3(nock.X, nock.Y + BowPose.HandBehindNock, nock.Z) * (ItemScale * _fovScale);", bow);
        Assert.Contains("var fist = Vector3.Lerp(onString + Compensated(BowHandAway), onString, k);", bow);
        Assert.Contains("_holderL.localPosition = fist - (Quaternion.Euler(BowHandEuler) * (OffHandFist * _fovScale));", bow);
        Assert.Contains("OffHandFist = new Vector3(0f, 0f, 0.07f * ItemScale);", Script("Viewmodel.Flourish.cs"));

        // The camera's near plane and the string's own geometry, in both views.
        string strings = Script("EnergyBowString.cs");
        Assert.Contains("BowPose.Nock(", strings);
        Assert.Contains("BowPose.ArrowHead(", strings);
        Assert.Contains("BowPose.Snap(", strings);
    }
}
