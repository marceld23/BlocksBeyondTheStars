// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The light, the coat and the eyes of an animal: the shade of the whole body (<see cref="CreatureBodyShade"/>), the surface of
/// its hide (<see cref="CreatureHideSurface"/>), the fine eye (<see cref="CreatureEyes.DrawFine"/>), and that the shaders and the
/// scripts hold the same numbers and all of it goes with the look switch.
/// </summary>
public sealed class CreatureSkinLightTests
{
    // ---------------- one body ----------------

    private const int Trunk = 0, Leg = 1, Neck = 2, Head = 3, Ear = 4;

    private static CreatureBodyShade.Part Box(Vector3 middle, Vector3 half, bool trunk = false, bool thin = false)
        => new(middle, new Vector3(half.X, 0f, 0f), new Vector3(0f, half.Y, 0f), new Vector3(0f, 0f, half.Z), trunk, thin);

    private static CreatureBodyShade.Part[] Grazer() => new[]
    {
        Box(new Vector3(0f, 1f, 0f), new Vector3(0.3f, 0.25f, 0.6f), trunk: true),
        Box(new Vector3(0.2f, 0.42f, 0.45f), new Vector3(0.08f, 0.42f, 0.08f)),
        Box(new Vector3(0f, 1.3f, 0.6f), new Vector3(0.12f, 0.25f, 0.12f)),
        Box(new Vector3(0f, 1.62f, 0.75f), new Vector3(0.2f, 0.18f, 0.25f)),
        Box(new Vector3(0.12f, 1.9f, 0.7f), new Vector3(0.08f, 0.12f, 0.02f), thin: true),
    };

    [Fact]
    public void ABody_IsShadedAsAWhole_FromTheFeetToTheBack()
    {
        var parts = Grazer();
        var shades = CreatureBodyShade.Measure(parts);
        float At(int part, float y) => shades[part].Height + (shades[part].Slope * (y - parts[part].Middle.Y));

        Assert.Equal(-1f, At(Leg, 0f), 2);
        Assert.Equal(CreatureBodyShade.BellyHeight, At(Trunk, 0.75f), 2);
        Assert.Equal(1f, At(Trunk, 1.25f), 2);

        // Where the leg goes into the belly both have the same shade: no part starts anew.
        Assert.InRange(At(Leg, 0.75f), CreatureBodyShade.BellyHeight - 0.25f, CreatureBodyShade.BellyHeight + 0.25f);

        // What stands above the back is light, with a soft underside.
        Assert.True(At(Head, 1.44f) >= 0f && At(Head, 1.8f) > 0.8f);
    }

    [Fact]
    public void AJoint_ShadesTheSmallerPart_AndNoChainOfEqualOnes()
    {
        var shades = CreatureBodyShade.Measure(Grazer());
        Assert.Equal(CreatureBodyShade.Top, shades[Leg].Joined);
        Assert.NotEqual(0, shades[Neck].Joined & CreatureBodyShade.Top);
        Assert.InRange(shades[Leg].Reach, 0.05f, 0.3f);
        Assert.Equal(0, shades[Trunk].Joined);
        Assert.Equal(0, shades[Head].Joined);
        Assert.Equal(0, shades[Ear].Joined);

        var worm = Enumerable.Range(0, 4).Select(i => Box(new Vector3(0f, 0.5f, i * -0.5f), new Vector3(0.3f, 0.25f, 0.3f), trunk: true)).ToArray();
        Assert.All(CreatureBodyShade.Measure(worm), s => Assert.Equal(0, s.Joined));
    }

    /// <summary>An open eyelid is folded to no height at all. Measured by that, a closing one ran from full light to full shade.</summary>
    [Fact]
    public void ALyingPlate_TakesTheShadeOfWhatItLiesOn_OrOneShade()
    {
        var lid = new CreatureBodyShade.Part(new Vector3(0.1f, 1.66f, 0.99f), new Vector3(0.05f, 0f, 0f), Vector3.Zero, new Vector3(0f, 0f, 0.05f), false, false);
        var wing = Box(new Vector3(0.9f, 1.3f, 0f), new Vector3(0.5f, 0.01f, 0.2f), thin: true);
        var shades = CreatureBodyShade.Measure(Grazer().Append(lid).Append(wing).ToArray());

        var head = shades[Head];
        Assert.Equal(head.Slope, shades[Ear + 1].Slope, 3);
        Assert.Equal(head.Height + (head.Slope * 0.04f), shades[Ear + 1].Height, 3);
        Assert.Equal(0, shades[Ear + 1].Joined);

        Assert.Equal(0f, shades[Ear + 2].Slope);
        Assert.Equal(1f, shades[Ear + 2].Height, 2);
    }

    [Fact]
    public void ABodyWithoutATrunk_AndNoBodyAtAll_AreNoError()
    {
        Assert.Empty(CreatureBodyShade.Measure(Array.Empty<CreatureBodyShade.Part>()));
        var one = CreatureBodyShade.Measure(new[] { Box(Vector3.Zero, Vector3.Zero) });
        Assert.False(float.IsNaN(one[0].Height) || float.IsNaN(one[0].Slope) || float.IsInfinity(one[0].Slope));
    }

    [Theory]
    [InlineData(-1f, 0f, 0, 0f, false, false)]
    [InlineData(1f, 3.1f, CreatureBodyShade.Top, 0.14f, true, false)]
    [InlineData(-0.35f, 40f, CreatureBodyShade.Back | CreatureBodyShade.Right, 2f, false, true)]
    [InlineData(0.2f, 0.05f, 63, 0.03f, true, true)]
    public void TheBits_GiveThePartBack(float height, float slope, int joined, float reach, bool furred, bool thin)
    {
        uint bits = CreatureBodyShade.Pack(new CreatureBodyShade.Shade(height, slope, joined, reach), furred, thin);
        var back = CreatureBodyShade.Unpack(bits, out bool wasFurred, out bool wasThin);
        Assert.InRange(back.Height, height - 0.01f, height + 0.01f);
        Assert.InRange(back.Slope, slope * 0.92f, slope * 1.08f);
        Assert.Equal(joined, back.Joined);
        Assert.InRange(back.Reach, Math.Max(0.03f, reach * 0.65f), Math.Max(0.03f, reach * 1.5f));
        Assert.Equal((furred, thin), (wasFurred, wasThin));

        // They travel in a float register: a plain number, and never the 0 that means "unknown".
        float carried = BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
        Assert.True(carried > 0f && !float.IsNaN(carried) && !float.IsInfinity(carried));
    }

    [Fact]
    public void TheShader_ReadsTheBitsTheWayTheyArePacked()
    {
        string light = Shader("CreatureLight.hlsl");
        foreach (string line in new[]
                 {
                     "(bits & 0x40000000u) != 0u && _Sc_BeastLook.y > 0.0", "float(bits & 127u) / 63.5 - 1.0", "(bits >> 7) & 63u",
                     "0.02 * exp2(float(slope) * (11.0 / 63.0))", "(bits >> 13) & 63u", "(bits >> 19) & 1u", "(bits >> 20) & 1u",
                     "0.03 * exp2(float((bits >> 21) & 7u))",
                 })
        {
            Assert.Contains(line, light);
        }
    }

    // ---------------- the hides ----------------

    [Fact]
    public void EveryHide_HasASurface_OrIsFurOrFeathers()
    {
        var grown = new HashSet<string> { "fur", "velvet", "down", "bristles", "shaggy", "wool", "feathers", "finefeathers" };
        foreach (string hide in CreatureHides.All)
        {
            Assert.True(CreatureHideSurface.Of(hide) != null ^ grown.Contains(hide), hide);
        }

        Assert.Null(CreatureHideSurface.Of(null));
        Assert.Null(CreatureHideSurface.Of("nosuchhide"));

        // Each family shines in its own way.
        float Gloss(string hide) => CreatureHideSurface.Of(hide)!.Gloss;
        Assert.True(Gloss("slime") > Gloss("chitin") && Gloss("chitin") > Gloss("scales") && Gloss("scales") > Gloss("leather"));
        Assert.Equal(0f, Gloss("barkskin"));
        Assert.True(CreatureHideSurface.Of("slime")!.Wet > 0.5f && CreatureHideSurface.Of("crystalline")!.Glitter > 0f);
        Assert.All(CreatureHides.All.Select(CreatureHideSurface.Of).Where(f => f != null), f => Assert.InRange(f!.Metres, 1f, 2f));
    }

    [Fact]
    public void ARelief_IsLevelOnTheWhole_AndLeavesTheCoatAsBrightAsItWas()
    {
        foreach (string hide in CreatureHides.All.Where(h => CreatureHideSurface.Of(h) != null))
        {
            byte[]? raw = Tile(CreatureHides.TileKey(hide));
            if (raw == null)
            {
                continue;
            }

            byte[] tile = CoatBake.Normalize(raw), relief = CreatureHideSurface.Relief(tile);
            Assert.Equal(CoatBake.TileBytes, relief.Length);
            Assert.InRange(Mean(relief, 0), 118.0, 138.0);
            Assert.InRange(Mean(relief, 1), 118.0, 138.0);
            Assert.InRange(Mean(relief, 2), 117.0, 138.0);

            byte[] flat = CreatureHideSurface.Flatten(tile);
            Assert.InRange(CoatBake.Mean(flat), CoatBake.Mean(tile) - 0.04f, CoatBake.Mean(tile) + 0.04f);
            Assert.True(CoatBake.Spread(flat) < 0.45f * CoatBake.Spread(tile), hide + ": the tile still draws its pattern");
        }
    }

    [Fact]
    public void ASlope_PointsUpTheHeight()
    {
        // A tile that rises over its left half and falls over its right one.
        var tile = new byte[CoatBake.TileBytes];
        for (int i = 0; i < tile.Length / 4; i++)
        {
            int x = i % CoatMasks.Size, v = 100 + (3 * Math.Min(x, CoatMasks.Size - x));
            (tile[i * 4], tile[(i * 4) + 1], tile[(i * 4) + 2], tile[(i * 4) + 3]) = ((byte)v, (byte)v, (byte)v, 255);
        }

        byte[] relief = CreatureHideSurface.Relief(tile);
        int row = 20 * CoatMasks.Size;
        Assert.True(relief[(row + 16) * 4] > 140 && relief[(row + 48) * 4] < 116);
        Assert.Equal(128, relief[((row + 16) * 4) + 1]);
        Assert.True(relief[((row + 32) * 4) + 2] > relief[((row + 2) * 4) + 2]);
    }

    // ---------------- the eyes ----------------

    [Fact]
    public void AFineEye_HasNoPaintedHighlight_AndKeepsItsColours()
    {
        const int Iris = 0x3A78C8, S = CreatureEyes.FineSize;
        foreach (EyeLook look in Enum.GetValues(typeof(EyeLook)))
        {
            byte[] eye = CreatureEyes.DrawFine(look, Iris, false), shining = CreatureEyes.DrawFine(look, Iris, true);
            Assert.Equal(S * S * 4, eye.Length);
            Assert.All(Enumerable.Range(0, S * S), i => Assert.Equal(255, eye[(i * 4) + 3]));
            Assert.Contains(Enumerable.Range(0, S * S), i => shining[(i * 4) + 3] == 0);

            int sphere = CreatureEyes.SphereRgb(look, Iris, false);
            Assert.Equal((sphere >> 16) & 0xFF, eye[0]);
            Assert.Equal((sphere >> 8) & 0xFF, eye[1]);
            Assert.DoesNotContain(Enumerable.Range(0, S * S), i => eye[i * 4] > 250 && eye[(i * 4) + 1] > 250 && eye[(i * 4) + 2] > 250);
        }
    }

    // ---------------- the wiring ----------------

    [Fact]
    public void BodyAndFur_ShareOneLight_AndItGoesWithTheSwitch()
    {
        foreach (string file in new[] { "LitColor.shader", "CreatureCoat.shader" })
        {
            string shader = Shader(file);
            Assert.Contains("#include \"CreatureLight.hlsl\"", shader);
            Assert.Contains("BbtsPartOf(unity_RendererUserValue)", shader);
            Assert.Contains("BbtsBeastSun(", shader);
            Assert.Contains("BbtsPaleCoat(", shader);
            Assert.Contains("BbtsBeastOpen(here, ", shader);
        }

        string publish = Method(ClientTestPaths.ScriptPartsText("CreatureShade"), "Vector4 BeastLook()");
        Assert.True(publish.IndexOf("LookProbe.AnimalsOff", StringComparison.Ordinal) < publish.IndexOf("Vector4.zero", StringComparison.Ordinal));
        Assert.Contains("if (LookProbe.AnimalsOff", ClientTestPaths.ScriptPartsText("CreaturePartMarks"));
        Assert.Contains("GameLook.FineLight && !LookProbe.AnimalsOff && !AnimalOutlines.KeepsItsDrawing(c.SpeciesId)", ClientTestPaths.ScriptPartsText("CreatureHideSkins"));
        Assert.Contains("LookProbe.AnimalsOff ? 0 : Tufted", ClientTestPaths.ScriptPartsText("CoatForms"));
        Assert.Contains("bool fine = !LookProbe.AnimalsOff;", ClientTestPaths.ScriptPartsText("CreatureBuilder"));
    }

    /// <summary>What must stay as readable as it was: an animal at night (the shade of the body goes with the day), its glow pattern
    /// (it knows no shade), its bare belly and snout (no felt, no dark skin), and the fur of an animal somebody drew.</summary>
    [Fact]
    public void TheShadeOfFurAndBody_LeavesAlone_WhatHasToBeSeen()
    {
        string body = Shader("LitColor.shader"), fur = Shader("CreatureCoat.shader");
        Assert.Contains("BbtsWholeBody(i.back, BbtsContact(part, i.local, i.size), smoothN, beastDay)", body);
        Assert.Contains("BbtsWholeBody(i.back, i.place.x, N, beastDay)", fur);
        Assert.Contains("_Color.rgb * shine * (_Glow * (1.0 - texel.a))", body);
        Assert.Contains("col += shine * (_Glow * (1.0 - texel.a));", fur);
        Assert.Contains("if (part.furred * _Furred > 0.0)", body);
        Assert.Contains("_Furred (\"Felt grows on it\", Range(0, 1)) = 0", body);

        string marks = ClientTestPaths.ScriptPartsText("CreaturePartMarks");
        Assert.Contains("materials[0] = CoatUnderFelt(materials[0]);", marks);
        Assert.Contains("Quaternion.Inverse(root.transform.rotation)", marks); // a body built anew on a tilted animal
        Assert.Contains("DeepFur = !AnimalOutlines.KeepsItsDrawing(c.SpeciesId)", ClientTestPaths.ScriptPartsText("CreatureBuilder"));
    }

    /// <summary>The SRP Batcher drops a shader whose passes do not hold the same material block.</summary>
    [Fact]
    public void EveryPassOfTheBody_HoldsTheSameMaterialBlock()
    {
        string[] blocks = Shader("LitColor.shader").Split("CBUFFER_START(UnityPerMaterial)").Skip(1)
            .Select(b => string.Join(" ", b.Substring(0, b.IndexOf("CBUFFER_END", StringComparison.Ordinal)).Split(default(char[]), StringSplitOptions.RemoveEmptyEntries)))
            .ToArray();
        Assert.Equal(4, blocks.Length);
        Assert.Single(blocks.Distinct());
        Assert.Contains("float4 _Hide; float _Wet; float _Eye; float _Furred;", blocks[0]);
    }

    /// <summary>LitColor also draws figures, doors, furniture and tools: none of them may pay for an animal's hide or eye.</summary>
    [Fact]
    public void NothingButAnAnimal_AsksForAHideOrAnEye()
    {
        string shader = Shader("LitColor.shader");
        Assert.Contains("_Hide (\"Hide: relief, shade, tiles per metre, glitter\", Vector) = (0, 0, 1, 0)", shader);
        Assert.Contains("_Eye (\"Eye\", Range(0, 1)) = 0", shader);
        Assert.Contains("if (_Hide.x > 0.0)", shader);
        Assert.Contains("if (_Eye > 0.0)", shader);
    }

    private static string Shader(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Shaders", file));

    private static byte[]? Tile(string key)
    {
        string path = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "textures", key + ".bytes");
        byte[]? raw = File.Exists(path) ? File.ReadAllBytes(path) : null;
        return raw is { Length: CoatBake.TileBytes } ? raw : null;
    }

    private static double Mean(byte[] rgba, int channel) => Enumerable.Range(0, rgba.Length / 4).Average(i => (double)rgba[(i * 4) + channel]);

    private static string Method(string script, string head)
    {
        string from = script.Substring(script.IndexOf(head, StringComparison.Ordinal));
        return from.Substring(0, from.IndexOf("\n        }\n", StringComparison.Ordinal));
    }
}
