// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4112/#4113 (player reports 2026-11-29: "the pickaxe looks held by its tip", "the Guardian sword points forward — how is
/// that supposed to work?"). #3763 had tipped a pick up 44° and every blade 34°, which was not enough. The pick's head lies
/// across its handle along the model's Y, so tipping the handle up kept the head in the plane of the view direction: seen
/// end-on, 60° to the handle on screen, its top point leaning back over the hand. The sword's tip landed next to the
/// crosshair. The scripts cannot load headless, so the first-person rest pose is rebuilt here with the view's own maths
/// (Unity's angle order, the 60° reference field of view, the 16:10 screen of the report) from the stance numbers in
/// <see cref="HeldStances"/> and the real item models, and what the player must see is checked on that. The view's own
/// constants are guarded as source text so this mirror cannot drift from it.
/// </summary>
public sealed class HeldStanceViewTests
{
    private const float ItemScale = 0.72f;      // Viewmodel.ItemScale
    private const float ReferenceFov = 60f;     // Viewmodel.ReferenceFov
    private const float GripLift = 0.02f;       // Viewmodel.GripLift (every item here is held by the suit hand)
    private const float Aspect = 16f / 10f;     // the report's 3840x2400 screen — narrower than 16:9, so stricter
    private static readonly Vector3 RestPos = new Vector3(0.26f, -0.22f, 0.52f);  // Viewmodel.RestPos
    private static readonly Vector3 RestEuler = new Vector3(6f, -10f, 4f);       // Viewmodel.RestEuler

    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());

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

    /// <summary>The inverse of <see cref="Turn"/>: yaw, pitch and roll undone in the reverse order.</summary>
    private static Vector3 TurnBack(Vector3 euler, Vector3 v)
    {
        float x = -euler.X * MathF.PI / 180f, y = -euler.Y * MathF.PI / 180f, z = -euler.Z * MathF.PI / 180f;
        v = new Vector3((v.X * MathF.Cos(y)) + (v.Z * MathF.Sin(y)), v.Y, (-v.X * MathF.Sin(y)) + (v.Z * MathF.Cos(y)));
        v = new Vector3(v.X, (v.Y * MathF.Cos(x)) - (v.Z * MathF.Sin(x)), (v.Y * MathF.Sin(x)) + (v.Z * MathF.Cos(x)));
        return new Vector3((v.X * MathF.Cos(z)) - (v.Y * MathF.Sin(z)), (v.X * MathF.Sin(z)) + (v.Y * MathF.Cos(z)), v.Z);
    }

    /// <summary>A point of the hand (its boxes' frame) in the item's frame: where <see cref="HeldStances.HandKeepsRestPose"/>
    /// says so, turned round the palm by the inverse of the stance's turn — <c>Viewmodel.KeepHandPose</c> and
    /// <c>HeldItem.RefreshHand</c> — so it sits in the camera's space like under a level item.</summary>
    private static Vector3 HandPoint(Vector3 p, List<HeldHands.Box> hand, HeldStance stance)
    {
        if (!HeldStances.HandKeepsRestPose(stance))
        {
            return p;
        }

        var centre = HeldHands.PalmCentre(hand);
        return centre + TurnBack(Rest(stance).Euler, Turn(RestEuler, p - centre));
    }

    /// <summary>A point of the camera's space on the screen: x and y in −1…1 (the middle is the aim point), y up.</summary>
    private static Vector2 OnScreen(Vector3 p)
    {
        float t = MathF.Tan(ReferenceFov * 0.5f * MathF.PI / 180f);
        return new Vector2(p.X / p.Z / (t * Aspect), p.Y / p.Z / t);
    }

    private static bool InView(Vector3 p)
    {
        if (p.Z <= 0.01f)
        {
            return false;
        }

        var s = OnScreen(p);
        return MathF.Abs(s.X) <= 1f && MathF.Abs(s.Y) <= 1f;
    }

    /// <summary>The holder's rest turn and position for a stance, as <c>Viewmodel.Animate</c> builds them.</summary>
    private static (Vector3 Euler, Vector3 Pos) Rest(HeldStance stance)
    {
        var turn = HeldStances.RestTurn(stance);
        var shift = HeldStances.RestShift(stance);
        return (RestEuler + new Vector3(turn.X, turn.Y, turn.Z), RestPos + new Vector3(shift.X, shift.Y + GripLift, shift.Z));
    }

    /// <summary>A point of the held model (metres, model frame) in the camera's space for a holder pose; the pivot shift is
    /// the turn of the swing round the forearm (<c>Viewmodel</c>'s <c>pivotShift</c>), zero at rest.</summary>
    private static Vector3 Place(Vector3 model, Vector3 euler, Vector3 pos, Vector3 restEuler, Vector3 pivot)
        => pos + Turn(euler, model * ItemScale) + (Turn(restEuler, pivot * ItemScale) - Turn(euler, pivot * ItemScale));

    private static Vector3 Place(Vector3 model, (Vector3 Euler, Vector3 Pos) rest)
        => Place(model, rest.Euler, rest.Pos, rest.Euler, Vector3.Zero);

    private static List<HeldItemShapes.Part> PartsOf(string itemKey, string kind)
        => HeldItemShapes.Parts(kind, new HeldItemShapes.Rgb(0.6f, 0.6f, 0.6f), Content.GetItem(itemKey)!.HeldModel)!;

    /// <summary>The corners of the open (elbow) end of the forearm under the fist that holds <paramref name="parts"/>.</summary>
    private static List<Vector3> ForearmEnd(List<HeldHands.Box> hand)
    {
        var f = hand.Single(b => b.Piece == HeldHands.Piece.Forearm);
        float z = f.Position.Z - (f.Size.Z * 0.5f);
        var list = new List<Vector3>();
        foreach (float sx in new[] { -0.5f, 0.5f })
        {
            foreach (float sy in new[] { -0.5f, 0.5f })
            {
                list.Add(new Vector3(f.Position.X + (f.Size.X * sx), f.Position.Y + (f.Size.Y * sy), z));
            }
        }

        return list;
    }

    private static float AngleBetween(Vector2 a, Vector2 b)
        => MathF.Acos(Math.Clamp(Vector2.Dot(Vector2.Normalize(a), Vector2.Normalize(b)), -1f, 1f)) * 180f / MathF.PI;

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float t = Math.Clamp(Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0f, 1f);
        return Vector2.Distance(p, a + (ab * t));
    }

    /// <summary>The pick's handle (its longest part along +Z) and the two points of its head (the highest and the lowest
    /// face of the parts at the handle's far end), in the model frame.</summary>
    private static (Vector3 Grip, Vector3 HandleEnd, Vector3 HeadTop, Vector3 HeadBottom) PickPoints(List<HeldItemShapes.Part> parts)
    {
        var handle = parts.OrderByDescending(p => p.Size.Z).First();
        float far = handle.Position.Z + (handle.Size.Z * 0.5f);
        var head = parts.Where(p => p.Position.Z > far - 0.1f).ToList();
        var top = head.OrderByDescending(p => p.Position.Y + (p.Size.Y * 0.5f)).First();
        var bottom = head.OrderBy(p => p.Position.Y - (p.Size.Y * 0.5f)).First();
        return (HeldHands.HandlePoint(parts),
            new Vector3(handle.Position.X, handle.Position.Y, far),
            new Vector3(top.Position.X, top.Position.Y + (top.Size.Y * 0.5f), top.Position.Z),
            new Vector3(bottom.Position.X, bottom.Position.Y - (bottom.Size.Y * 0.5f), bottom.Position.Z));
    }

    [Fact]
    public void ThePick_ShowsItsSide_TheHeadAcrossTheHandlesEnd()
    {
        var parts = PartsOf("wood_pickaxe", HeldStances.PickKind);
        Assert.True(HeldStances.IsPick(parts));
        var (grip, handleEnd, headTop, headBottom) = PickPoints(parts);
        var rest = Rest(HeldStance.Pick);

        // The fist closes round the handle — it closed round the lower point of the head (a "pistol grip") before #4112.
        var handlePart = parts.OrderByDescending(p => p.Size.Z).First();
        var lo = handlePart.Position - (handlePart.Size * 0.5f);
        var hi = handlePart.Position + (handlePart.Size * 0.5f);
        Assert.True(Vector3.Clamp(grip, lo, hi) == grip, $"the fist at {grip} is on the handle");
        Assert.True(grip.Z < handleEnd.Z - 0.25f, "the fist sits at the near end of the handle, the head at the far end");

        Vector2 hand = OnScreen(Place(grip, rest)), end = OnScreen(Place(handleEnd, rest));
        Vector2 top = OnScreen(Place(headTop, rest)), bottom = OnScreen(Place(headBottom, rest));
        Vector2 Px(Vector2 v) => new Vector2(v.X * Aspect, v.Y); // screen lengths in one unit across and up

        // The head stands across the handle at about a right angle (it was 60°, leaning back over the hand) …
        float angle = AngleBetween(Px(end - hand), Px(top - bottom));
        Assert.InRange(angle, 80f, 100f);

        // … shows about as long as the handle (it was three quarters of it, seen end-on) …
        float head = Px(top - bottom).Length(), handle = Px(end - hand).Length();
        Assert.True(head >= 0.9f * handle, $"head {head:0.000} against handle {handle:0.000} on screen");

        // … crosses the handle's end, not its middle …
        Assert.True(DistanceToSegment(Px(end), Px(bottom), Px(top)) < 0.1f * head, "the handle ends at the head");

        // … and the whole head is in the view, clear of the aim point.
        Assert.True(InView(Place(headTop, rest)) && InView(Place(headBottom, rest)), "the head's points are in the view");
        Assert.True(DistanceToSegment(Vector2.Zero, Px(bottom), Px(top)) > 0.15f, "the head stays off the crosshair");
    }

    [Theory]
    [InlineData("guardian_sword")]
    [InlineData("plasma_sword")]
    public void ASword_StandsUp_ItsTipInTheUpperMiddle_OffTheCrosshair(string itemKey)
    {
        Assert.Equal(HeldStance.Upright, HeldStances.For("Blade", Content.GetItem(itemKey)!.HeldStance));
        var parts = PartsOf(itemKey, "Blade");
        var blade = parts.OrderByDescending(p => p.Size.Z).First();
        var tipModel = new Vector3(blade.Position.X, blade.Position.Y, blade.Position.Z + (blade.Size.Z * 0.5f));
        var rest = Rest(HeldStance.Upright);

        var tip3 = Place(tipModel, rest);
        Vector2 hand = OnScreen(Place(HeldHands.HandlePoint(parts), rest)), tip = OnScreen(tip3);
        Assert.True(InView(tip3), "the tip is in the view");
        Assert.True(tip.Y > 0.2f, $"the tip stands in the upper part of the view (y {tip.Y:0.00})");
        Assert.True(tip.Length() > 0.3f, $"the tip stays off the crosshair ({tip.Length():0.00})"); // it was 0.19: "points forward"

        // The blade stands: at most 30° from the vertical on screen (it was 51°), leaning in toward the middle.
        var up = new Vector2((tip.X - hand.X) * Aspect, tip.Y - hand.Y);
        Assert.InRange(AngleBetween(up, Vector2.UnitY), 0f, 30f);
        Assert.True(tip.X < hand.X, "the blade leans in toward the middle of the view");
    }

    /// <summary>Marcel's acceptance of #4113, 2026-11-29: "the hand on the sword does not look like on the drill". Built
    /// along the sword, the forearm tipped down with the blade (−72° on screen against the drill's −40°, staying as far
    /// from the eye as the fist). Turned back round the palm it reaches in from the lower right like under the drill.</summary>
    [Theory]
    [InlineData("guardian_sword")]
    [InlineData("plasma_sword")]
    public void ASwordsHand_SitsLikeTheDrills(string itemKey)
    {
        (float Angle, float Nearer) Forearm(string key, string kind, HeldStance stance)
        {
            var parts = PartsOf(key, kind);
            var hand = HeldHands.For(HeldGrips.Fist, parts, Vector3.Zero, Vector3.Zero);
            var f = hand.Single(b => b.Piece == HeldHands.Piece.Forearm);
            var palm = HeldHands.PalmCentre(hand);
            var down = new Vector3(f.Position.X, f.Position.Y, palm.Z - 0.25f); // 25 cm down the forearm from the fist
            var rest = Rest(stance);
            Vector3 a = Place(HandPoint(palm, hand, stance), rest), b = Place(HandPoint(down, hand, stance), rest);
            Vector2 sa = OnScreen(a), sb = OnScreen(b);
            return (MathF.Atan2(sb.Y - sa.Y, (sb.X - sa.X) * Aspect) * 180f / MathF.PI, a.Z - b.Z);
        }

        var drill = Forearm("titanium_drill", "Drill", HeldStance.Level);
        var sword = Forearm(itemKey, "Blade", HeldStance.Upright);
        Assert.InRange(sword.Angle, drill.Angle - 8f, drill.Angle + 8f);
        Assert.True(sword.Nearer > 0.5f * drill.Nearer, $"the forearm reaches toward the eye like the drill's ({sword.Nearer:0.00} m against {drill.Nearer:0.00} m)");

        // The machete and the pick keep the hand along the item — accepted as they are.
        Assert.False(HeldStances.HandKeepsRestPose(HeldStance.Raised));
        Assert.False(HeldStances.HandKeepsRestPose(HeldStance.Pick));
        Assert.False(HeldStances.HandKeepsRestPose(HeldStance.Level));
    }

    [Fact]
    public void TheForearmsOpenEnd_StaysOutOfView_AtRestAndThroughTheChopAndTheSlash()
    {
        foreach (var (itemKey, kind, stance) in new[]
                 {
                     ("wood_pickaxe", HeldStances.PickKind, HeldStance.Pick),
                     ("guardian_sword", "Blade", HeldStance.Upright),
                     ("plasma_sword", "Blade", HeldStance.Upright),
                     ("machete", "Blade", HeldStance.Raised),
                 })
        {
            var parts = PartsOf(itemKey, kind);
            var hand = HeldHands.For(HeldGrips.Fist, parts, Vector3.Zero, Vector3.Zero);
            var pivot = HandPoint(HeldHands.SwingPivot(hand), hand, stance);
            var ends = ForearmEnd(hand).Select(e => HandPoint(e, hand, stance)).ToList();
            var rest = Rest(stance);

            for (int i = 0; i <= 40; i++)
            {
                float t = i / 40f, jab = MathF.Sin(t * MathF.PI);
                Vector3 euler, pos;
                if (HeldStances.Chops(stance))
                {
                    // Viewmodel.PoseJabOrChop: the chop round the forearm.
                    euler = rest.Euler + new Vector3(HeldStances.ChopPitch(t) * 0.8f, -6f * jab, 0f);
                    pos = rest.Pos + (new Vector3(-0.03f, -0.05f, 0.10f) * jab);
                }
                else
                {
                    // Viewmodel.Animate: a blade's diagonal slash round the forearm.
                    euler = rest.Euler + new Vector3(40f * jab, 28f + (-56f * t), -38f * jab);
                    pos = rest.Pos + new Vector3(0.11f - (0.22f * t), -0.10f * jab, 0.08f * jab);
                }

                foreach (var corner in ends)
                {
                    Assert.False(InView(Place(corner, euler, pos, rest.Euler, pivot)),
                        $"{itemKey}: the forearm's open end shows at {t:0.00} of the swing");
                }
            }
        }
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
        Assert.Contains("posOff += new Vector3(0.11f - 0.22f * t, -0.10f * jab, 0.08f * jab);", view);
        Assert.Contains("? new Vector3(40f * jab, Mathf.Lerp(28f, -28f, t), -38f * jab)", view);
        Assert.Contains("KeepHandPose(mesh);", view);
        string stance = Script("Viewmodel.Stance.cs");
        Assert.Contains("HeldItem.TurnHand(mesh, Quaternion.Inverse(Quaternion.Euler(RestEuler + _stanceTurn)) * Quaternion.Euler(RestEuler));", stance);
        string held = Script("HeldItem.cs");
        Assert.Contains("hand.transform.localPosition = centre - (tag.HandTurn * centre);", held);
        Assert.Contains("pivot = centre + (tag.HandTurn * (pivot - centre));", held);
        Assert.Contains("float pitch = HeldStances.ChopPitch(t) * (aroundForearm ? 0.8f : 1f);", stance);
        Assert.Contains("posOff += new Vector3(-0.03f, -0.05f, 0.10f) * jab;", stance);
        Assert.Contains("rot += new Vector3(pitch, -6f * jab, 0f);", stance);
    }
}
