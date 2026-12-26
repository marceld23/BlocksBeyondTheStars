// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The shipped surface forms (<c>client/SurfaceForms/form_*.bytes</c>, raw height for the desktop's near relief): the ten
/// files exist in the agreed size, wrap without a seam, stand level and use their range; both sync scripts copy them, and
/// the browser build does not carry them.
/// </summary>
public sealed class SurfaceFormFilesTests
{
    private const int Size = 512;

    /// <summary>In the order of the client's layers.</summary>
    public static TheoryData<string> Forms => new()
    {
        "sand", "earth", "rock", "layered_rock", "coarse_rock", "snow", "ice", "crystal", "bark", "wood",
    };

    private static string Repo(params string[] parts) => Path.Combine(new[] { ClientTestPaths.RepoRoot() }.Concat(parts).ToArray());

    private static byte[] Load(string form) => File.ReadAllBytes(Repo("client", "SurfaceForms", $"form_{form}.bytes"));

    /// <summary>The mean absolute step from line <paramref name="i"/> to the next one, round the border.</summary>
    private static double Step(byte[] h, int i, bool rows)
    {
        int next = (i + 1) % Size;
        long sum = 0;
        for (int k = 0; k < Size; k++)
        {
            int a = rows ? h[(i * Size) + k] : h[(k * Size) + i];
            int b = rows ? h[(next * Size) + k] : h[(k * Size) + next];
            sum += Math.Abs(b - a);
        }

        return sum / (double)Size;
    }

    [Fact]
    public void Folder_HoldsExactlyTheTenForms()
    {
        var files = Directory.GetFiles(Repo("client", "SurfaceForms"), "*.bytes").Select(Path.GetFileNameWithoutExtension);
        Assert.Equal(Forms.Select(row => "form_" + (string)row[0]).OrderBy(n => n, StringComparer.Ordinal), files.OrderBy(n => n, StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public void Form_HasOneBytePerTexel(string form) => Assert.Equal(Size * Size, Load(form).Length);

    [Theory]
    [MemberData(nameof(Forms))]
    public void Form_WrapsOnBothAxes(string form)
    {
        byte[] h = Load(form);
        foreach (bool rows in new[] { true, false })
        {
            // A seam would be the roughest line of the whole picture; the border is an ordinary one.
            double roughestInside = Enumerable.Range(0, Size - 1).Max(i => Step(h, i, rows));
            double border = Step(h, Size - 1, rows);
            Assert.True(border <= roughestInside, $"form_{form}: border step {border:F2}, roughest inside {roughestInside:F2} (rows: {rows})");
            Assert.True(border > 0, $"form_{form}: the border repeats a line");
        }
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public void Form_StandsLevel(string form)
    {
        // Without the border step: a picture that is a ramp (or was lit from one side) would show here.
        byte[] h = Load(form);
        double right = 0;
        double up = 0;
        for (int k = 0; k < Size; k++)
        {
            right += h[(k * Size) + Size - 1] - h[k * Size];
            up += h[((Size - 1) * Size) + k] - h[k];
        }

        double lines = Size * (Size - 1.0);
        Assert.InRange(right / lines, -0.02, 0.02); // levels per texel; the forms' typical slope is 1.5 to 9
        Assert.InRange(up / lines, -0.02, 0.02);
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public void Form_UsesTheWholeRangeWithoutFlatEnds(string form)
    {
        byte[] h = Load(form);
        Assert.Equal(0, h.Min());
        Assert.Equal(255, h.Max());
        Assert.InRange(h.Average(b => (double)b), 80, 175);
        byte[] sorted = h.OrderBy(b => b).ToArray();
        Assert.True(sorted[sorted.Length * 95 / 100] - sorted[sorted.Length * 5 / 100] > 100, $"form_{form}: too little contrast");

        // A hard clip would leave plateaus at both ends.
        Assert.True(h.Count(b => b is 0 or 255) < h.Length / 100, $"form_{form}: clipped");
    }

    [Fact]
    public void Forms_AreCopiedForTheDesktop_AndKeptOutOfTheBrowserBuild()
    {
        Assert.Contains("client/SurfaceForms/*.bytes", File.ReadAllText(Repo("scripts", "sync-client-libs.ps1")), StringComparison.Ordinal);
        Assert.Contains("client/SurfaceForms/\"*.bytes", File.ReadAllText(Repo("scripts", "sync-client-libs.sh")), StringComparison.Ordinal);
        string build = File.ReadAllText(Repo("client", "Assets", "BlocksBeyondTheStars", "Editor", "BuildScript.cs"));
        Assert.Contains("                StripSurfaceFormsFromWebGLOutput(outDir);", build, StringComparison.Ordinal);
        Assert.Contains("StripFromWebGLOutput(outDir, \"surface_forms\"", build, StringComparison.Ordinal);

        // Under Resources they would be baked into the data file every browser visitor downloads.
        Assert.False(Directory.EnumerateFiles(Repo("client", "Assets", "Resources"), "form_*.bytes", SearchOption.AllDirectories).Any());
    }
}
