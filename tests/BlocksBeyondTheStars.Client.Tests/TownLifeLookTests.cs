// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4682-#4684 — the teacher, the scrap dealer and the firefighter on the client (<see cref="TownLifeLook"/>): the look ids the
/// server sends, what makes each of them recognisable, boxes that neither hide nor flicker nor cover the face — the Unity
/// wiring as source text (the Unity scripts cannot load headless) and the pictures of the three door signs.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class TownLifeLookTests
{
    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Fact]
    public void TheThreeKeepers_HaveALook_AndNobodyElse()
    {
        // The server's keys and the client's are one.
        Assert.Equal(new[] { CityPosts.TeacherLook, CityPosts.ScrapDealerLook, CityPosts.FirefighterLook },
            new[] { TownLifeLook.TeacherKey, TownLifeLook.ScrapDealerKey, TownLifeLook.FirefighterKey });
        Assert.Equal(3, TownLifeLook.Keys.Count);
        Assert.All(TownLifeLook.Keys, k => Assert.Same(TownLifeLook.For(k), TownLifeLook.For(k)));
        foreach (string? other in new[] { "waiter", "cyborg", "child", string.Empty, null })
        {
            Assert.Null(TownLifeLook.For(other));
        }
    }

    [Fact]
    public void EachLook_ShowsTheWork()
    {
        TownLifePart Part(string look, string name) => Assert.Single(TownLifeLook.For(look)!.Parts, p => p.Name == name);

        var teacher = TownLifeLook.For(TownLifeLook.TeacherKey)!;
        Assert.Equal((null, null, null), (teacher.Torso, teacher.Arms, teacher.Legs)); // the person's own clothes
        Assert.Contains(teacher.Parts, p => p.Name.StartsWith("Glasses", StringComparison.Ordinal));
        Assert.Equal(TownLifeLook.Scarf, Part(TownLifeLook.TeacherKey, "Scarf").Rgb);

        var dealer = TownLifeLook.For(TownLifeLook.ScrapDealerKey)!;
        Assert.Equal(TownLifeLook.Overalls, dealer.Legs);
        Assert.NotEqual(dealer.Torso, dealer.Legs); // the shirt shows beside the bib
        Assert.Equal(TownLifeLook.Overalls, Part(TownLifeLook.ScrapDealerKey, "Bib").Rgb);

        // The firefighter: a red helmet and bright stripes on a dark jacket, on the body, both arms and both legs.
        static int Brightness(int rgb) => ((rgb >> 16) & 0xFF) + ((rgb >> 8) & 0xFF) + (rgb & 0xFF);
        var fire = TownLifeLook.For(TownLifeLook.FirefighterKey)!;
        int helmet = Part(TownLifeLook.FirefighterKey, "HelmetShell").Rgb;
        Assert.True(((helmet >> 16) & 0xFF) > 3 * ((helmet >> 8) & 0xFF));
        Assert.True(Brightness(TownLifeLook.Stripe) > Brightness(fire.Torso!.Value) + 200);
        Assert.Equal(new[] { TownLifeAnchor.Body, TownLifeAnchor.ElbowLeft, TownLifeAnchor.ElbowRight, TownLifeAnchor.KneeLeft, TownLifeAnchor.KneeRight },
            fire.Parts.Where(p => p.Rgb == TownLifeLook.Stripe).Select(p => p.Anchor).Distinct().OrderBy(a => a));
    }

    [Fact]
    public void EveryPart_StandsProudOfTheBody_NoneFlickers_AndTheFaceStaysFree()
    {
        foreach (string key in TownLifeLook.Keys)
        {
            var parts = TownLifeLook.For(key)!.Parts;
            Assert.Equal(parts.Count, parts.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count());
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                foreach (var body in BodyUnder(p.Anchor))
                {
                    Assert.False(AvatarArmourFit.ShareAFace(p.Box, body), $"{key}: {p.Name} lies in a plane of the body");
                    Assert.True(p.Box.Left < body.Left || p.Box.Right > body.Right || p.Box.Front > body.Front || p.Box.Back < body.Back || p.Box.Top > body.Top
                                || p.Box.Bottom < body.Bottom, $"{key}: {p.Name} is hidden in the body");
                }

                foreach (var q in parts.Skip(i + 1).Where(q => q.Anchor == p.Anchor && q.Rgb != p.Rgb))
                {
                    Assert.False(AvatarArmourFit.ShareAFace(p.Box, q.Box), $"{key}: {p.Name} and {q.Name} would flicker");
                }
            }

            // Nothing over the mouth, and nothing in front of the middle of an eye (the eyes sit at x ±0.11, y 0.075).
            foreach (var p in parts.Where(p => p.Anchor == TownLifeAnchor.Head && p.Box.Front > 0.5f))
            {
                Assert.True(p.Box.Bottom > -0.05f, $"{key}: {p.Name} covers the mouth");
                foreach (float x in new[] { -0.11f, 0.11f })
                {
                    Assert.False(p.Box.Left < x && p.Box.Right > x && p.Box.Bottom < 0.075f && p.Box.Top > 0.075f, $"{key}: {p.Name} covers an eye");
                }
            }
        }
    }

    private static AvatarBox[] BodyUnder(TownLifeAnchor anchor) => anchor switch
    {
        TownLifeAnchor.ElbowLeft or TownLifeAnchor.ElbowRight => new[] { AvatarArmourFit.LowerArm, AvatarArmourFit.ElbowJoint, AvatarArmourFit.UpperArm.From(0f, -AvatarArmourFit.ElbowDrop) },
        TownLifeAnchor.KneeLeft or TownLifeAnchor.KneeRight => new[] { AvatarArmourFit.LowerLeg, AvatarArmourFit.KneeJoint, AvatarArmourFit.UpperLeg.From(0f, -AvatarArmourFit.KneeDrop) },
        TownLifeAnchor.Head => new[]
        {
            new AvatarBox(0f, 0f, 0f, 1f, 1f, 1f), // the head, and the hair a person may wear (PlayerAvatar.Build)
            new AvatarBox(0f, 0.56f, -0.02f, 1.08f, 0.14f, 1.06f),
            new AvatarBox(0f, 0.18f, -0.53f, 1.08f, 0.92f, 0.10f),
        },
        _ => new[] { AvatarArmourFit.Chest, AvatarArmourFit.Abdomen, AvatarArmourFit.Pelvis },
    };

    [Fact]
    public void TheNpcView_BuildsThePersonInTheClothes_WithTheirOwnFace()
    {
        string view = Script("NpcView.cs");
        int at = view.IndexOf("TownLifeLook.For(nd.Look)", StringComparison.Ordinal);
        Assert.True(at > 0);
        string branch = view.Substring(at, view.IndexOf("avatar.SetTownLifeLook(work);", at, StringComparison.Ordinal) - at);
        Assert.Contains("hair: hair, lowerFace: lowerFace", branch, StringComparison.Ordinal);

        string avatar = Script("PlayerAvatar.TownLife.cs");
        foreach (string pivot in new[] { "Head => _head", "ElbowLeft => _elbowL", "ElbowRight => _elbowR", "KneeLeft => _kneeL", "KneeRight => _kneeR", "_ => transform" })
        {
            Assert.Contains(pivot, avatar, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("Texture", avatar, StringComparison.Ordinal);
        Assert.DoesNotContain("Update(", avatar, StringComparison.Ordinal);
    }

    [Fact]
    public void TheThreeBuildings_HaveTheirDoorSignPictures()
    {
        string folder = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "icons");
        var guids = new HashSet<string>(StringComparer.Ordinal) { File.ReadAllLines(Path.Combine(folder, "place_sign_implant_shop.png.meta"))[1] };
        foreach (string function in new[] { CityPosts.SchoolFunction, CityPosts.ScrapyardFunction, CityPosts.FireStationFunction })
        {
            string icon = Path.Combine(folder, "place_sign_" + function + ".png");
            Assert.True(File.Exists(icon) && File.Exists(icon + ".meta"), icon);
            Assert.True(guids.Add(File.ReadAllLines(icon + ".meta")[1]), icon + ": a guid of its own");
        }
    }
}
