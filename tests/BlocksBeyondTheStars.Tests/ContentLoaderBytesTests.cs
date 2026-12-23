// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text;
using System.Text.Json;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4577: the content loader parses the data files from their bytes, without a text copy in between — and every file that
/// loaded as text still loads. Checked through a folder of fixed systems, one of the loader's public doors.
/// </summary>
public sealed class ContentLoaderBytesTests : IDisposable
{
    private const string Json = "{ // a comment\n \"name\": \"grüner Stern\", }";

    private readonly string _dir = Directory.CreateTempSubdirectory("bbs-content-bytes-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private List<FixedSystemDefinition> Load(byte[] file, List<string> warnings)
    {
        File.WriteAllBytes(Path.Combine(_dir, "probe.json"), file);
        return ContentLoader.LoadFixedSystems(_dir, warnings.Add);
    }

    [Theory]
    [InlineData("utf-8", false)]
    [InlineData("utf-8", true)]
    [InlineData("utf-16", true)]
    [InlineData("utf-16BE", true)]
    public void AFile_LoadsInEveryEncodingTheTextReaderKnew(string encodingName, bool withMark)
    {
        var encoding = Encoding.GetEncoding(encodingName);
        byte[] mark = withMark ? encoding.GetPreamble() : Array.Empty<byte>();
        Assert.Equal(withMark, mark.Length > 0);

        var warnings = new List<string>();
        var system = Assert.Single(Load(mark.Concat(encoding.GetBytes(Json)).ToArray(), warnings));

        Assert.Equal("grüner Stern", system.Name);
        Assert.Empty(warnings);
    }

    [Fact]
    public void AFileInAnOldSingleByteEncoding_StillLoads_WithTheReplacementCharacter()
    {
        var warnings = new List<string>();
        var system = Assert.Single(Load(Encoding.Latin1.GetBytes(Json), warnings));

        Assert.Equal("gr\uFFFDner Stern", system.Name); // what File.ReadAllText made of it, too
        Assert.Empty(warnings);
    }

    [Fact]
    public void ABrokenFile_IsReportedWithTheSameMessageAsBefore()
    {
        const string broken = "{ \"name\": }";
        string expected = Assert.Throws<JsonException>(
            () => JsonSerializer.Deserialize<FixedSystemDefinition>(broken, ContentLoader.JsonOptions)).Message;

        var warnings = new List<string>();
        Assert.Empty(Load(Encoding.UTF8.GetBytes(broken), warnings));
        Assert.EndsWith(expected, Assert.Single(warnings), StringComparison.Ordinal);
    }

    [Fact]
    public void TheLoader_ReadsNoDataFileAsText()
    {
        // Two places stay: the fallback for another encoding, and a story pack's small cutscene file (it needs the document).
        string dir = Path.Combine(TestPaths.RepoRoot(), "src", "BlocksBeyondTheStars.Shared", "Content");
        var lines = Directory.GetFiles(dir, "ContentLoader*.cs")
            .SelectMany(File.ReadAllLines)
            .Where(l => l.Contains("File.ReadAllText(", StringComparison.Ordinal))
            .ToList();

        Assert.Equal(2, lines.Count);
        Assert.Single(lines, l => l.Contains("ParseCutscenes(", StringComparison.Ordinal));
    }
}
