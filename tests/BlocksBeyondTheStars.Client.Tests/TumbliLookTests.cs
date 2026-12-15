// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4153 — the Tumblis' look (<see cref="TumbliLook"/>): the look id is the wire's, every painted face passes the rules the
/// pioneer skin pool applies to a face (<see cref="PixelSkinPool.Validate"/>: 32 × 32 symbols of the palette), the face keeps
/// the skin showing (mostly transparent) with big eyes and their highlights, the three variants differ and the seed reaches
/// all of them; and a source guard that the NPC view builds a Tumbli with the painted face and the big head.
/// </summary>
[Trait("Suite", "ClientCore")]
public sealed class TumbliLookTests
{
    [Fact]
    public void TheLookId_IsTheWires()
    {
        Assert.Equal(IncidentWire.TumbliLook, TumbliLook.LookKey);
        Assert.True(TumbliLook.Is("tumbli"));
        Assert.False(TumbliLook.Is("child"));
        Assert.False(TumbliLook.Is(null));
    }

    [Fact]
    public void EveryFace_PassesThePixelSkinRules()
    {
        for (int v = 0; v < TumbliLook.Variants; v++)
        {
            string face = TumbliLook.Face(v);
            Assert.Equal(PixelSkinPool.FacePixelCount, face.Length);
            Assert.True(PaintPayload.IsValidSymbols(face));
            string json = "{\"skins\":[{\"key\":\"tumbli" + v + "\",\"skin\":11,\"hair\":0,\"torso\":8,\"arms\":12,\"legs\":13,\"facePixels\":\"" + face + "\"}]}";
            Assert.Empty(PixelSkinPool.Validate(json));
            Assert.Equal(face, Assert.Single(PixelSkinPool.Parse(json).Skins).FacePixels);
        }
    }

    [Fact]
    public void TheFace_LetsTheSkinShow_AndHasBigEyesWithHighlights()
    {
        for (int v = 0; v < TumbliLook.Variants; v++)
        {
            string face = TumbliLook.Face(v);
            Assert.True(face.Count(c => c == '0') > 700, "mostly transparent — the mint skin shows through");
            Assert.True(face.Count(c => c == '4') >= 10, "a highlight in each eye");
            int eyeRow = 14 * TumbliLook.FaceSize;
            Assert.NotEqual('0', face[eyeRow + 6]);  // the left eye is wide …
            Assert.NotEqual('0', face[eyeRow + 25]); // … and so is the right one
            Assert.Equal('0', face[eyeRow + 0]);     // with skin at the edges
            Assert.Equal('0', face[(2 * TumbliLook.FaceSize) + 16]); // no hair painted on the brow
        }
    }

    [Fact]
    public void TheVariants_Differ_AndTheSeedReachesEachOfThem()
    {
        var faces = Enumerable.Range(0, TumbliLook.Variants).Select(TumbliLook.Face).ToList();
        Assert.Equal(TumbliLook.Variants, faces.Distinct().Count());
        var reached = new HashSet<int>();
        for (int seed = 0; seed < 200; seed++)
        {
            reached.Add(TumbliLook.VariantFor(seed));
            Assert.Equal(TumbliLook.Face(TumbliLook.VariantFor(seed)), TumbliLook.FaceFor(seed));
        }

        Assert.Equal(TumbliLook.Variants, reached.Count);
        Assert.Equal(TumbliLook.FaceFor(12345), TumbliLook.FaceFor(12345)); // the same Tumbli every visit
    }

    [Fact]
    public void TheNpcView_BuildsATumbli_WithItsFaceAndTheBigHead()
    {
        string view = File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", "NpcView.cs"));
        Assert.Contains("bool tumbli = TumbliLook.Is(nd.Look) && !nd.IsRobot;", view);
        Assert.Contains("avatar.SetFace(TumbliLook.FaceFor(seed));", view);
        Assert.Contains("else if (child || tumbli)", view);
        Assert.Contains("Child = child || tumbli || visitor,", view); // #4407: the alien visitors have the big head too
    }
}
