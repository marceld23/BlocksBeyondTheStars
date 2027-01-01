// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The six rifle models in both hands (#4920), measured: in first person the gun and the left hand leave the crosshair free and
/// stay in front of the camera, and the forearm never shows its open end; on the figure both hands meet the gun without a
/// stretched arm, and the gun stays out of the chest. The view is rebuilt with its own numbers, like
/// <see cref="EnergyBowViewTests"/>; the last test keeps them equal to the scripts.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class RiflePoseTests
{
    private const float ItemScale = 0.72f, GripLift = 0.02f, NearPlane = 0.1f;
    private const float Widest = 20f / 9f; // a phone held sideways
    private static readonly float HalfView = MathF.Tan(30f * MathF.PI / 180f); // 60 degrees up and down
    private static readonly Vector3 RestPos = new Vector3(0.26f, -0.22f, 0.52f), RestEuler = new Vector3(6f, -10f, 4f);

    public static TheoryData<string> Rifles => new TheoryData<string>
    {
        "scrap_rifle", "gauss_rifle", "laser_rifle", "atom_rifle", "plasma_rifle", "guardian_rifle",
    };

    private static List<HeldItemShapes.Part> Parts(string item)
        => HeldItemShapes.Parts("Gun", new HeldItemShapes.Rgb(0.6f, 0.6f, 0.6f), TestContent.Shared.GetItem(item)!.HeldModel)!;

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static IEnumerable<Vector3> Surface(Vector3 centre, Vector3 size, int steps)
    {
        for (int axis = 0; axis < 3; axis++)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i <= steps; i++)
                {
                    for (int j = 0; j <= steps; j++)
                    {
                        float u = (i / (float)steps) - 0.5f, v = (j / (float)steps) - 0.5f, w = side * 0.5f;
                        var p = axis == 0 ? new Vector3(w, u, v) : axis == 1 ? new Vector3(u, w, v) : new Vector3(u, v, w);
                        yield return centre + (p * size);
                    }
                }
            }
        }
    }

    // ── first person ─────────────────────────────────────────────────────────────────────────

    private readonly record struct View(Vector3 Pos, Quaternion Turn)
    {
        public Vector3 At(Vector3 model) => Pos + Vector3.Transform(model * ItemScale, Turn);
    }

    private static Vector3 RestTurn
    {
        get
        {
            var turn = HeldStances.RestTurn(HeldStance.Rifle);
            return RestEuler + new Vector3(turn.X, turn.Y, turn.Z);
        }
    }

    private static View Holder(Vector3 offset, Vector3 euler)
    {
        var shift = HeldStances.RestShift(HeldStance.Rifle);
        return new View(RestPos + new Vector3(shift.X, shift.Y + GripLift, shift.Z) + offset, RiflePose.Euler(RestTurn + euler));
    }

    /// <summary>The gun's kick at <paramref name="t"/> 0..1 of a shot (<c>Viewmodel.Tick</c>).</summary>
    private static View Kick(float t)
    {
        float k = MathF.Sin(t * MathF.PI * 0.5f) * (1f - t) * RiflePose.KickShare;
        return Holder(new Vector3(0f, 0.045f * k, -0.11f * k), new Vector3(-24f * k, 0f, 0f));
    }

    /// <summary>Where a camera point is on the screen, in half screen heights from the crosshair; null outside a 20:9 picture.</summary>
    private static Vector2? OnScreen(Vector3 p)
    {
        if (p.Z < 0.02f)
        {
            return null;
        }

        var s = new Vector2(p.X / p.Z / HalfView, p.Y / p.Z / HalfView);
        return MathF.Abs(s.X) <= Widest && MathF.Abs(s.Y) <= 1f ? s : null;
    }

    private static List<HeldHands.Box> LeftHand => HeldHands.Fist(ClimbHandPose.FistAt, ClimbHandPose.Forearm); // HeldItem.BuildClimbHand; mirrored

    private static Vector3 HandPoint((Vector3 Position, Quaternion Turn) hand, Vector3 p)
        => hand.Position + Vector3.Transform(new Vector3(-p.X, p.Y, p.Z), hand.Turn);

    /// <summary>The smallest distance from the crosshair and from the eye of everything in the picture, and whether the arm's open
    /// end is in it.</summary>
    private static (float Gap, float Near, bool OpenEnd) Look(View view, List<HeldItemShapes.Part> parts, (Vector3, Quaternion) hand)
    {
        float gap = float.MaxValue, near = float.MaxValue;
        bool open = false;
        void See(Vector3 model)
        {
            var p = view.At(model);
            if (OnScreen(p) is { } s)
            {
                gap = MathF.Min(gap, s.Length());
                near = MathF.Min(near, p.Z);
            }
        }

        foreach (var part in parts)
        {
            foreach (var p in Surface(part.Position, part.Size, 12))
            {
                See(p);
            }
        }

        foreach (var box in LeftHand)
        {
            foreach (var p in Surface(box.Position, box.Size, 12))
            {
                var model = HandPoint(hand, p);
                See(model);
                open |= box.Piece == HeldHands.Piece.Forearm && p.Z < box.Position.Z - (box.Size.Z * 0.499f) && OnScreen(view.At(model)) != null;
            }
        }

        return (gap, near, open);
    }

    [Theory]
    [MemberData(nameof(Rifles))]
    public void AtRestAndInTheKick_TheCrosshairIsFree_AndNothingComesNearTheEye(string rifle)
    {
        var parts = Parts(rifle);
        var hand = RiflePose.ViewHand(RiflePose.ForeEnd(parts, RiflePose.ViewHold), RiflePose.Magazine(parts), RestTurn, 0f, 0f, 0f);
        for (int i = 0; i <= 10; i++)
        {
            var (gap, near, open) = Look(Kick(i / 10f), parts, hand);
            Assert.True(gap > 0.35f, $"{i}: {gap:0.00} half heights from the crosshair");
            Assert.True(near > NearPlane + 0.15f, $"{i}: {near:0.00} m from the eye");
            Assert.False(open, $"{i}: the forearm's open end shows");
        }
    }

    [Theory]
    [MemberData(nameof(Rifles))]
    public void TheLeftHandIsInThePicture_AndHoldsTheForeEnd(string rifle)
    {
        var parts = Parts(rifle);
        var foreEnd = RiflePose.ForeEnd(parts, RiflePose.ViewHold);
        var hand = RiflePose.ViewHand(foreEnd, RiflePose.Magazine(parts), RestTurn, 0f, 0f, 0f);
        var fist = HandPoint(hand, ClimbHandPose.FistAt);
        Assert.True(OnScreen(Holder(default, default).At(fist)) is { } s && MathF.Abs(s.X) < 4f / 3f, "also on a 4:3 tablet");
        Assert.Equal(RiflePose.ViewFistUnder, foreEnd.Y - fist.Y, 3);

        // The fist closes round the part at its place and round nothing else that matters: no magazine, no grip, no stock.
        var box = LeftHand.Single(b => b.Piece == HeldHands.Piece.Hand && b.Size.X > 0.1f);
        int held = 0;
        foreach (var part in parts)
        {
            bool atHand = MathF.Abs(part.Position.Z - RiflePose.ViewHold) <= (part.Size.Z * 0.5f) + 0.03f;
            var points = Surface(part.Position, part.Size, 10).ToList();
            int inside = points.Count(p =>
            {
                var q = Vector3.Transform(p - hand.Position, Quaternion.Inverse(hand.Turn));
                var d = Vector3.Abs(new Vector3(-q.X, q.Y, q.Z) - box.Position) - (box.Size * 0.5f);
                return d.X < 0f && d.Y < 0f && d.Z < 0f;
            });
            held += atHand ? inside : 0;
            Assert.True(atHand || inside <= points.Count * 0.16f, $"{inside} of {points.Count} points of the part at z {part.Position.Z:0.00} are in the fist");
        }

        Assert.True(held > 0, "the fist is on the gun");
    }

    /// <summary>The reload: the hand goes to the magazine and back, tips with the gun, and neither covers the crosshair.</summary>
    [Theory]
    [MemberData(nameof(Rifles))]
    public void WhileReloading_TheCrosshairStaysFree(string rifle)
    {
        var parts = Parts(rifle);
        Vector3 foreEnd = RiflePose.ForeEnd(parts, RiflePose.ViewHold), magazine = RiflePose.Magazine(parts);
        for (int i = 0; i <= 40; i++)
        {
            var pose = HeldFlourishes.PoseAt(HeldFlourishKind.GunReload, i / 40f);
            var hand = RiflePose.ViewHand(foreEnd, magazine, RestTurn, pose.OffHand, pose.OffHandPull, 0f);
            var (gap, near, open) = Look(Holder(pose.Offset, pose.Euler), parts, hand);
            Assert.True(gap > 0.12f, $"{i}: {gap:0.00} half heights from the crosshair");
            Assert.True(near > NearPlane + 0.1f, $"{i}: {near:0.00} m from the eye");
            Assert.False(open, $"{i}: the forearm's open end shows");
        }
    }

    [Theory]
    [MemberData(nameof(Rifles))]
    public void LettingGo_TheHandLeavesThePicture_AndNeverShowsItsOpenEnd(string rifle)
    {
        var parts = Parts(rifle);
        Vector3 foreEnd = RiflePose.ForeEnd(parts, RiflePose.ViewHold), magazine = RiflePose.Magazine(parts);
        var rest = Holder(default, default);
        var none = new List<HeldItemShapes.Part>();
        for (int i = 0; i <= 20; i++)
        {
            Assert.False(Look(rest, none, RiflePose.ViewHand(foreEnd, magazine, RestTurn, 0f, 0f, i / 20f)).OpenEnd, $"{i}");
        }

        var away = RiflePose.ViewHand(foreEnd, magazine, RestTurn, 0f, 0f, 1f);
        Assert.Null(OnScreen(rest.At(HandPoint(away, ClimbHandPose.FistAt))));
    }

    // ── on the figure ────────────────────────────────────────────────────────────────────────

    private static Vector3 HandOf(ClimbFigurePose.Arm arm, float side, Vector3 inHand)
    {
        var elbow = new Vector3(side * AvatarArmourFit.ShoulderX, AvatarArmourFit.ShoulderY, 0f)
            + Vector3.Transform(new Vector3(0f, -ClimbFigurePose.UpperArm, 0f), arm.Shoulder);
        return elbow + Vector3.Transform(new Vector3(0f, -ClimbFigurePose.LowerArm, 0f) + inHand, RiflePose.Forearm(arm));
    }

    private static float Outside(AvatarBox box, Vector3 p)
    {
        var d = Vector3.Abs(p - new Vector3(box.X, box.Y, box.Z)) - (new Vector3(box.Width, box.Height, box.Depth) * 0.5f);
        return MathF.Max(d.X, MathF.Max(d.Y, d.Z));
    }

    private static IEnumerable<(float Aim, float Look, float Kick)> FigurePoses()
    {
        foreach (float kick in new[] { 0f, 1f })
        {
            for (int i = 0; i < 10; i++)
            {
                yield return (i / 10f, 0f, kick);
            }

            foreach (float look in new[] { -80f, -45f, -20f, 0f, 20f, 45f, 80f })
            {
                yield return (1f, look, kick);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Rifles))]
    public void BothHandsMeetTheGun_WithoutAStretchedArm(string rifle)
    {
        var parts = Parts(rifle);
        Vector3 foreEnd = RiflePose.ForeEnd(parts, RiflePose.FigureHold), butt = RiflePose.Butt(parts);
        foreach (var (aim, look, kick) in FigurePoses())
        {
            string at = $"aim {aim} look {look} kick {kick}";
            var hold = RiflePose.Figure(butt, aim, look, kick);
            Assert.True(Vector3.Distance(HandOf(RiflePose.RightArm(hold), 1f, RiflePose.PalmInHand), hold.Palm) < 0.005f, $"{at}: the right hand");

            var place = hold.At(foreEnd - new Vector3(0f, RiflePose.FigureFistUnder, 0f));
            Assert.True(Vector3.Distance(HandOf(RiflePose.LeftArm(hold, foreEnd), -1f, Vector3.Zero), place) < 0.005f, $"{at}: the left hand");
            float reach = Vector3.Distance(place, new Vector3(-AvatarArmourFit.ShoulderX, AvatarArmourFit.ShoulderY, 0f));
            Assert.True(reach < ClimbFigurePose.UpperArm + ClimbFigurePose.LowerArm - 0.005f, $"{at}: the left arm reaches {reach:0.000}");
        }
    }

    [Theory]
    [MemberData(nameof(Rifles))]
    public void TheGunStaysOutOfTheBody_AlsoInArmour(string rifle)
    {
        var parts = Parts(rifle);
        var butt = RiflePose.Butt(parts);
        var body = new[] { AvatarArmourFit.ChestPlate, AvatarArmourFit.ChestPanel, AvatarArmourFit.WaistPlate, AvatarArmourFit.Neck, new AvatarBox(0f, 1.98f, 0f, 0.5f, 0.5f, 0.5f) };
        foreach (var (aim, look, kick) in FigurePoses())
        {
            var hold = RiflePose.Figure(butt, aim, look, kick);
            float clear = parts.SelectMany(p => Surface(p.Position, p.Size, 4)).Min(p => body.Min(b => Outside(b, hold.At(p))));
            Assert.True(clear > -0.012f, $"aim {aim} look {look} kick {kick}: {clear * 100f:0.0} cm"); // the stock may graze the plate on its way up
            Assert.True(aim > 0f && aim < 1f || clear >= 0f, $"aim {aim} look {look} kick {kick}: {clear * 100f:0.0} cm");
        }
    }

    [Theory]
    [MemberData(nameof(Rifles))]
    public void AtTheShoulder_TheBarrelFollowsTheLook(string rifle)
    {
        var butt = RiflePose.Butt(Parts(rifle));
        foreach (float look in new[] { -30f, 0f, 30f })
        {
            var along = Vector3.Transform(Vector3.UnitZ, RiflePose.Figure(butt, 1f, look, 0f).Turn);
            Assert.Equal(-look, MathF.Asin(along.Y) * 180f / MathF.PI, 1);
            Assert.Equal(0f, along.X, 3);
        }

        var low = Vector3.Transform(Vector3.UnitZ, RiflePose.Figure(butt, 0f, -45f, 0f).Turn);
        Assert.True(low.Y < -0.1f && low.X < -0.5f, "carried low, the muzzle down to the left, whatever the look");
    }

    /// <summary>A model a player painted may have no fore-end and no stock: the hands still get a place near the barrel.</summary>
    [Fact]
    public void AShortOrEmptyModel_StillHasPlacesForTheHands()
    {
        foreach (var parts in new[] { null, new List<HeldItemShapes.Part>(), Parts("gauss_pistol") })
        {
            Assert.InRange(RiflePose.ForeEnd(parts, RiflePose.ViewHold).Y, -0.1f, 0.02f);
            Assert.InRange(RiflePose.Magazine(parts).Y, -0.2f, 0f);
            Assert.InRange(RiflePose.Butt(parts).Z, -0.4f, -0.09f);
        }
    }

    // ── the Unity wiring ─────────────────────────────────────────────────────────────────────

    [Fact]
    public void TheMirror_MatchesTheScripts()
    {
        string view = Script("Viewmodel.cs");
        Assert.Contains("RestPos = new Vector3(0.26f, -0.22f, 0.52f);", view);
        Assert.Contains("RestEuler = new Vector3(6f, -10f, 4f);", view);
        Assert.Contains("private const float ItemScale = 0.72f;", view);
        Assert.Contains("* (1f - t) * _hands.Kick;", view);
        Assert.Contains("new Vector3(0f, 0.045f * kick, -0.11f * kick)", view);
        Assert.Contains("new Vector3(-24f * kick, 0f, 0f)", view);
        Assert.Contains("_hands.Attach(mesh, itemKey, RestEuler);", view);
        Assert.Contains("_hands.Pose(dt, RestEuler,", view);

        string hands = Script("RifleHands.cs");
        Assert.Contains("new GameObject(\"Hand\")", hands); // the name keeps it out of the muzzle
        Assert.Contains("RiflePose.ForeEnd(parts, RiflePose.ViewHold)", hands);
        Assert.Contains("HeldItem.BuildClimbHand(_hand,", hands);
        Assert.Contains("RiflePose.ViewHand(_foreEnd, _magazine,", hands);

        string hold = Script("RifleHold.cs");
        Assert.Contains("RiflePose.ForeEnd(parts, RiflePose.FigureHold)", hold);
        Assert.Contains("RiflePose.Figure(_butt, _aim, _look, Kick)", hold);

        string avatar = Script("PlayerAvatar.cs");
        int climb = avatar.IndexOf("PlaceClimbArms();", StringComparison.Ordinal), rifle = avatar.IndexOf("PlaceRifle(dt);", StringComparison.Ordinal);
        Assert.True(climb > 0 && rifle > climb && avatar.IndexOf("PlaceShoulderCaps();", StringComparison.Ordinal) > rifle);
        Assert.Contains("_viewmodel?.SetLeftHandBusy(Avatar != null && Avatar.LeftHandBusy);", Script("PlayerController.Rifle.cs"));
        Assert.Contains("_hand.localPosition", hands);
    }

    /// <summary>The model editor offers every tool's own model as a template; a rifle longer than its grid is cut, not refused.</summary>
    [Theory]
    [MemberData(nameof(Rifles))]
    public void TheEditor_OffersTheRifleAsATemplate(string rifle)
    {
        string look = ToolLookTemplate.From(Parts(rifle)).Look;
        Assert.NotEqual(string.Empty, look);
        Assert.InRange(ToolLook.Merge(look).Count, 1, ToolLook.MaxParts);
    }
}
