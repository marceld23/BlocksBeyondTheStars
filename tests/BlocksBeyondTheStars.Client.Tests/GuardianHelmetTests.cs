// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4679 (Justus: "the Guardian armour should be closed at the front, like the DISTRU armour, with a small slit, but bluish"):
/// the boxes of <see cref="GuardianHelmet"/> let nobody see the face, keep the slit narrow, blue and before the eyes, and
/// share no plane with each other or with what they stand over. Everything in the head's own units (its front at z = 0.5).
/// The Unity side is guarded as source text.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class GuardianHelmetTests
{
    private const float EyeY = 0.075f, EyeJitter = 0.02f; // PlayerAvatar.Build

    /// <summary>The stock face, a beard and the drawn face all end here or before.</summary>
    private const float FaceFront = 0.545f;

    /// <summary>What sits on the head under the armour (PlayerAvatar.Build and BuildSuit).</summary>
    private static readonly (string Name, AvatarBox Box)[] Head =
    {
        ("head", new AvatarBox(0f, 0f, 0f, 1f, 1f, 1f)),
        ("hair top", new AvatarBox(0f, 0.56f, -0.02f, 1.08f, 0.14f, 1.06f)),
        ("hair back", new AvatarBox(0f, 0.18f, -0.53f, 1.08f, 0.92f, 0.10f)),
        ("suit helmet top", new AvatarBox(0f, 0.56f, 0f, 1.16f, 0.16f, 1.16f)),
        ("suit helmet back", new AvatarBox(0f, 0.04f, -0.55f, 1.16f, 1.2f, 0.14f)),
        ("suit helmet left", new AvatarBox(-0.55f, 0.04f, 0.03f, 0.14f, 1.2f, 1.1f)),
        ("suit helmet right", new AvatarBox(0.55f, 0.04f, 0.03f, 0.14f, 1.2f, 1.1f)),
        ("suit helmet chin", new AvatarBox(0f, -0.56f, 0.03f, 1.16f, 0.14f, 1.1f)),
        ("visor band", new AvatarBox(0f, 0.36f, 0.52f, 1.0f, 0.3f, 0.12f)),
        ("lamp", new AvatarBox(0.70f, 0.16f, 0.30f, 0.22f, 0.22f, 0.26f)),
    };

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static IEnumerable<AvatarBox> Boxes => GuardianHelmet.Parts.Select(p => p.Box);

    /// <summary>Whether the straight line from a point outwards meets the box.</summary>
    private static bool Hits(AvatarBox b, double[] from, double[] dir)
    {
        double near = 0, far = double.MaxValue;
        double[] low = { b.Left, b.Bottom, b.Back }, high = { b.Right, b.Top, b.Front };
        for (int i = 0; i < 3; i++)
        {
            if (Math.Abs(dir[i]) < 1e-9)
            {
                if (from[i] < low[i] || from[i] > high[i])
                {
                    return false;
                }

                continue;
            }

            double a = (low[i] - from[i]) / dir[i], c = (high[i] - from[i]) / dir[i];
            near = Math.Max(near, Math.Min(a, c));
            far = Math.Min(far, Math.Max(a, c));
        }

        return near <= far;
    }

    /// <summary>The first view (yaw and pitch in degrees, 0/0 = straight from the front) that shows a point of the face past
    /// the boxes and the suit helmet every wearer has under them, or null when the face is hidden from everywhere in front,
    /// beside, above and below.</summary>
    private static string? FirstGap(IEnumerable<AvatarBox> armour)
    {
        var helmet = armour.Concat(Head.Where(h => h.Name.StartsWith("suit helmet", StringComparison.Ordinal)).Select(h => h.Box)).ToList();
        for (float x = -0.5f; x <= 0.501f; x += 0.05f)
        {
            for (float y = -0.5f; y <= 0.501f; y += 0.025f)
            {
                double[] from = { x, y, FaceFront };
                for (int yaw = -90; yaw <= 90; yaw += 10)
                {
                    for (int pitch = -40; pitch <= 60; pitch += 10)
                    {
                        double a = yaw * Math.PI / 180, e = pitch * Math.PI / 180;
                        double[] dir = { Math.Sin(a) * Math.Cos(e), Math.Sin(e), Math.Cos(a) * Math.Cos(e) };
                        if (!helmet.Any(b => Hits(b, from, dir)))
                        {
                            return $"x {x:0.00}, y {y:0.00} from yaw {yaw}, pitch {pitch}";
                        }
                    }
                }
            }
        }

        return null;
    }

    [Fact]
    public void NobodySeesTheFace_FromTheFrontOrTheSide()
    {
        Assert.Null(FirstGap(Boxes));

        // The plate stands before everything that sits on the face, the suit's visor band (front 0.58) included.
        var front = GuardianHelmet.Parts.Where(p => p.Name is "Forehead" or "Jaw" or "Slit").Select(p => p.Box).ToList();
        Assert.Equal(3, front.Count);
        Assert.All(front, b => Assert.True(b.Back > 0.58f, "back at " + b.Back));
    }

    [Fact]
    public void TheOldHelmet_WasOpen()
    {
        // Up to v2026.12.26: a shell with a brow ridge and two cheek guards.
        var old = new List<AvatarBox>
        {
            new(0f, 0.68f, 0f, 1.34f, 0.16f, 1.34f), new(0f, 0.08f, -0.66f, 1.34f, 1.36f, 0.14f),
            new(-0.66f, 0.08f, 0f, 0.14f, 1.36f, 1.2f), new(0.66f, 0.08f, 0f, 0.14f, 1.36f, 1.2f),
            new(0f, 0.42f, 0.60f, 1.34f, 0.14f, 0.16f), new(-0.60f, -0.18f, 0.52f, 0.16f, 0.56f, 0.20f), new(0.60f, -0.18f, 0.52f, 0.16f, 0.56f, 0.20f),
        };
        Assert.NotNull(FirstGap(old));
    }

    [Fact]
    public void TheSlit_IsNarrow_Blue_AndRightBeforeTheEyes()
    {
        var light = Assert.Single(GuardianHelmet.Parts, p => p.Material == GuardianHelmetMaterial.Light);
        float height = GuardianHelmet.SlitTop - GuardianHelmet.SlitBottom;
        Assert.InRange(height, 0.05f, 0.09f); // the head is 1 high
        Assert.True(GuardianHelmet.SlitBottom < EyeY - EyeJitter && GuardianHelmet.SlitTop > EyeY + EyeJitter, "every figure's eyes sit behind it");

        // The two halves of the plate really leave that gap, the light fills it and lies back in it, and the ends are closed.
        var forehead = Assert.Single(GuardianHelmet.Parts, p => p.Name == "Forehead").Box;
        var jaw = Assert.Single(GuardianHelmet.Parts, p => p.Name == "Jaw").Box;
        Assert.Equal(GuardianHelmet.SlitTop, forehead.Bottom, 4);
        Assert.Equal(GuardianHelmet.SlitBottom, jaw.Top, 4);
        Assert.Equal(GuardianHelmet.PlateFront, forehead.Front, 4);
        Assert.Equal(GuardianHelmet.PlateFront, jaw.Front, 4);
        Assert.True(light.Box.Top > forehead.Bottom && light.Box.Bottom < jaw.Top);
        Assert.True(light.Box.Front < GuardianHelmet.PlateFront - 0.02f, "a recess, not a sticker");
        var ends = GuardianHelmet.Parts.Where(p => p.Name == "SlitEnd").Select(p => p.Box).OrderBy(b => b.X).ToList();
        Assert.Equal(2, ends.Count);
        Assert.Equal(-GuardianHelmet.SlitHalfWidth, ends[0].Right, 4);
        Assert.Equal(GuardianHelmet.SlitHalfWidth, ends[1].Left, 4);

        // Nothing stands in front of the slit.
        Assert.DoesNotContain(GuardianHelmet.Parts, p => p.Box.Front > GuardianHelmet.PlateFront && p.Box.Top > GuardianHelmet.SlitBottom
            && p.Box.Bottom < GuardianHelmet.SlitTop && p.Box.Left < GuardianHelmet.SlitHalfWidth && p.Box.Right > -GuardianHelmet.SlitHalfWidth);

        int rgb = EscortGuardLook.LightRgb;
        Assert.True((rgb & 0xFF) > ((rgb >> 8) & 0xFF) && (rgb & 0xFF) > ((rgb >> 16) & 0xFF), "blue");
    }

    [Fact]
    public void NoTwoFaces_Flicker()
    {
        var parts = GuardianHelmet.Parts;
        for (int i = 0; i < parts.Count; i++)
        {
            for (int k = i + 1; k < parts.Count; k++)
            {
                Assert.False(AvatarArmourFit.ShareAFace(parts[i].Box, parts[k].Box), parts[i].Name + " / " + parts[k].Name);
            }

            foreach (var (name, box) in Head)
            {
                Assert.False(AvatarArmourFit.ShareAFace(parts[i].Box, box), parts[i].Name + " / " + name);
            }
        }
    }

    [Fact]
    public void TheUnitySide_DrawsTheBoxes_AndHidesTheFaceUnderThem()
    {
        string sets = Script("PlayerAvatar.GearSets.cs");
        Assert.Contains("_gear.Add(AddCube(\"SetHelmet\" + part.Name, _head, part.Box, m));", sets);
        Assert.Contains("part.Material == GuardianHelmetMaterial.Light ? _setLight", sets);
        Assert.Contains("int light = EscortGuardLook.LightRgb;", sets);

        // A drawn face, a stock face and a police officer's beard: none is drawn under the closed helmet, and all come back.
        Assert.Contains("=> _gearMask >= 0 && GearLook.Has(_gearMask, GearLook.Helmet) && GearLook.HeadStyle(_gearMask) == GearLook.StyleGuardian;", sets);
        string avatar = Script("PlayerAvatar.cs");
        Assert.Contains("bool shown = _visible && !FaceCovered;", avatar);
        int setGear = avatar.IndexOf("public void SetGear(int mask)", StringComparison.Ordinal);
        int lamp = avatar.IndexOf("if (GearLook.Has(mask, GearLook.Lamp))", StringComparison.Ordinal);
        Assert.True(setGear > 0 && lamp > setGear);
        Assert.Contains("ApplyFaceVisibility();", avatar[setGear..lamp]);
    }
}
