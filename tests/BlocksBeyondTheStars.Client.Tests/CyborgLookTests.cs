// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4619 — an implant shop's cyborg trader on the client (<see cref="CyborgLook"/>): the look id the server sends, a selection
/// of parts per person that never changes, enough different ones, parts only where they belong and without flicker — and the
/// Unity wiring as source text (the Unity scripts cannot load headless).
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class CyborgLookTests
{
    private static readonly int[] Seeds = Enumerable.Range(0, 600).Select(i => unchecked((i * 7919) - 1_000_000)).ToArray();

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    private static string Selection(CyborgLook c) => $"{c.Joints}|{c.ForearmSide}|{c.EyeSide}|{c.Headgear}|{(c.Headgear is CyborgHeadgear.None or CyborgHeadgear.Lamp ? 0 : c.HeadgearSide)}";

    private static string Everything(CyborgLook c)
        => string.Join(";", c.Parts.Select(p => FormattableString.Invariant($"{p.Name},{p.Anchor},{p.Box.X},{p.Box.Y},{p.Box.Z},{p.Box.Width},{p.Box.Height},{p.Box.Depth},{p.Rgb:X6}")));

    [Fact]
    public void OnlyTheTradersLook_IsACyborg()
    {
        Assert.Equal(CityPosts.CyborgLook, CyborgLook.LookKey); // the server's key and the client's are one
        Assert.True(CyborgLook.Is("cyborg"));
        Assert.False(CyborgLook.Is("waiter"));
        Assert.False(CyborgLook.Is(string.Empty));
        Assert.False(CyborgLook.Is(null));
    }

    [Fact]
    public void ThePersonsSeed_PicksTheParts_TheSameOnEveryVisit()
    {
        foreach (int seed in Seeds)
        {
            Assert.Equal(Everything(CyborgLook.For(seed)), Everything(CyborgLook.For(seed)));
        }

        // Pinned: a trader met before an update looks the same after it.
        Assert.Equal("2|0|1|None|0 2|0|1|Antenna|1 13|-1|1|Plate|1 10|0|0|None|0 9|0|-1|Antenna|1", string.Join(" ", new[] { 1, 2, 3, 4, 5 }.Select(s => Selection(CyborgLook.For(s)))));
    }

    [Fact]
    public void TheTraders_LookDifferent_AndEveryKindOfPartIsSeen()
    {
        var all = Seeds.Select(CyborgLook.For).ToList();
        int distinct = all.Select(Selection).Distinct(StringComparer.Ordinal).Count();
        Assert.True(distinct >= 100, $"only {distinct} selections in {Seeds.Length} seeds");
        Assert.True(Enumerable.Range(0, 12).Select(s => Selection(CyborgLook.For(s))).Distinct(StringComparer.Ordinal).Count() >= 9); // neighbours too

        foreach (var gear in Enum.GetValues<CyborgHeadgear>())
        {
            Assert.InRange(all.Count(c => c.Headgear == gear) / (double)all.Count, 0.15, 0.35);
        }

        Assert.All(new[] { -1, 0, 1 }, side => Assert.InRange(all.Count(c => c.EyeSide == side) / (double)all.Count, 0.23, 0.43));
        Assert.InRange(all.Count(c => c.ForearmSide != 0) / (double)all.Count, 0.4, 0.6);
        Assert.Equal(CyborgLook.Metals.Count, all.Select(c => c.Metal).Distinct().Count());
        Assert.Equal(CyborgLook.Lights.Count, all.Select(c => c.Light).Distinct().Count());
    }

    [Fact]
    public void ACyborg_StaysAPerson_WithOneToThreeTechnicalJoints_AnOwnEye_AndNoRed()
    {
        foreach (int seed in Seeds)
        {
            var c = CyborgLook.For(seed);
            Assert.InRange(System.Numerics.BitOperations.PopCount((uint)c.Joints), 1, 3);
            Assert.Equal(c.Parts.Count, c.Parts.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count());
            if (c.ForearmSide != 0)
            {
                Assert.NotEqual(0, c.Joints & (c.ForearmSide < 0 ? CyborgLook.JointElbowLeft : CyborgLook.JointElbowRight)); // a metal arm hangs on a technical elbow
            }

            // Exactly the joints that were picked, on their own pivot.
            bool Has(string name, CyborgAnchor anchor) => c.Parts.Any(p => p.Name == name && p.Anchor == anchor);
            Assert.Equal((c.Joints & CyborgLook.JointElbowLeft) != 0, Has("ElbowL", CyborgAnchor.ElbowLeft));
            Assert.Equal((c.Joints & CyborgLook.JointElbowRight) != 0, Has("ElbowR", CyborgAnchor.ElbowRight));
            Assert.Equal((c.Joints & CyborgLook.JointKneeLeft) != 0, Has("KneeL", CyborgAnchor.KneeLeft));
            Assert.Equal((c.Joints & CyborgLook.JointKneeRight) != 0, Has("KneeR", CyborgAnchor.KneeRight));
            Assert.Equal(c.ForearmSide < 0, Has("HandL", CyborgAnchor.HandLeft));
            Assert.Equal(c.ForearmSide > 0, Has("HandR", CyborgAnchor.HandRight));
            Assert.Equal(c.EyeSide != 0, Has("EyePupil", CyborgAnchor.Head));

            foreach (var p in c.Parts)
            {
                int r = (p.Rgb >> 16) & 0xFF, g = (p.Rgb >> 8) & 0xFF;
                Assert.True(r < 0x60 || g > r / 2, $"{p.Name}: red is the Guardians' colour");
            }

            // In front of the face: nothing over the mouth, and nothing over the eye that stays the person's own.
            foreach (var p in c.Parts.Where(p => p.Anchor == CyborgAnchor.Head && p.Box.Front > 0.5f))
            {
                Assert.True(p.Box.Bottom > -0.05f, $"{p.Name} covers the mouth");
                if (p.Box.Bottom < 0.16f)
                {
                    Assert.True(c.EyeSide < 0 ? p.Box.Right < 0f : p.Box.Left > 0f, $"{p.Name} covers the other eye");
                }
            }
        }
    }

    [Fact]
    public void EveryPart_StandsProudOfTheBody_AndNoneFlickers()
    {
        foreach (int seed in Seeds)
        {
            var parts = CyborgLook.For(seed).Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                foreach (var body in BodyUnder(p.Anchor))
                {
                    Assert.False(AvatarArmourFit.ShareAFace(p.Box, body), $"{p.Name} lies in a plane of the body");
                    Assert.True(p.Box.Left < body.Left || p.Box.Right > body.Right || p.Box.Front > body.Front || p.Box.Back < body.Back || p.Box.Top > body.Top,
                        $"{p.Name} is hidden in the body");
                }

                foreach (var q in parts.Skip(i + 1).Where(q => q.Anchor == p.Anchor && q.Rgb != p.Rgb))
                {
                    Assert.False(AvatarArmourFit.ShareAFace(p.Box, q.Box), $"{p.Name} and {q.Name} would flicker");
                }
            }
        }
    }

    private static AvatarBox[] BodyUnder(CyborgAnchor anchor) => anchor switch
    {
        CyborgAnchor.ElbowLeft or CyborgAnchor.ElbowRight => new[] { AvatarArmourFit.LowerArm, AvatarArmourFit.ElbowJoint, AvatarArmourFit.UpperArm.From(0f, -AvatarArmourFit.ElbowDrop) },
        CyborgAnchor.KneeLeft or CyborgAnchor.KneeRight => new[] { AvatarArmourFit.LowerLeg, AvatarArmourFit.KneeJoint, AvatarArmourFit.UpperLeg.From(0f, -AvatarArmourFit.KneeDrop) },
        CyborgAnchor.Head => new[]
        {
            new AvatarBox(0f, 0f, 0f, 1f, 1f, 1f), // the head, and the hair a person may wear (PlayerAvatar.Build)
            new AvatarBox(0f, 0.56f, -0.02f, 1.08f, 0.14f, 1.06f),
            new AvatarBox(0f, 0.18f, -0.53f, 1.08f, 0.92f, 0.10f),
        },
        _ => Array.Empty<AvatarBox>(),
    };

    [Fact]
    public void TheNpcView_DrawsThePartsOverTheOrdinaryPerson_OnTheLimbsPivots()
    {
        string view = Script("NpcView.cs");
        int at = view.IndexOf("CyborgLook.Is(nd.Look)", StringComparison.Ordinal);
        Assert.True(at > 0);
        Assert.Contains("avatar.SetCyborgLook(seed);", view.Substring(at, 200), StringComparison.Ordinal);
        Assert.True(view.LastIndexOf("avatar.Build(skin, outfit", at, StringComparison.Ordinal) > 0); // after the ordinary person's build

        string avatar = Script("PlayerAvatar.Cyborg.cs");
        foreach (string pivot in new[] { "ElbowLeft => _elbowL", "ElbowRight => _elbowR", "HandLeft => _handL", "HandRight => _handR", "KneeLeft => _kneeL", "KneeRight => _kneeR", "_ => _head" })
        {
            Assert.Contains(pivot, avatar, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("Texture", avatar, StringComparison.Ordinal);
        Assert.DoesNotContain("Update(", avatar, StringComparison.Ordinal);
    }

    [Fact]
    public void TheImplantShop_HasItsDoorSignPicture()
    {
        string icon = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "icons", "place_sign_" + CityPosts.ImplantShopFunction + ".png");
        Assert.True(File.Exists(icon) && File.Exists(icon + ".meta"));
        Assert.NotEqual(File.ReadAllLines(icon.Replace("implant_shop", "restaurant", StringComparison.Ordinal) + ".meta")[1], File.ReadAllLines(icon + ".meta")[1]);
    }
}
