// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// A test takes the game content from <c>TestContent</c> (<c>Helpers/TestContent.cs</c> in each test project), not from
/// its own <c>ContentLoader.LoadFromDirectory</c> call (#4295): one load parses about 18 MB of JSON, and the suites used to
/// do that about 5,000 times per run. This guard scans both test projects (sub-folders included) for a direct load.
/// The files in <see cref="AllowedDirectLoads"/> load on purpose — they test the loader (a user content folder, the
/// warning and error callbacks, an eager locale) or load a modified copy of <c>data/</c> from a temporary folder.
/// </summary>
public sealed class ContentLoadGuardTests
{
    private static readonly string[] Projects = { "BlocksBeyondTheStars.Tests", "BlocksBeyondTheStars.Client.Tests" };

    /// <summary>Files (under <c>tests/</c>) that may call the loader directly.</summary>
    private static readonly HashSet<string> AllowedDirectLoads = new(StringComparer.Ordinal)
    {
        // The helpers themselves.
        "BlocksBeyondTheStars.Tests/Helpers/TestContent.cs",
        "BlocksBeyondTheStars.Client.Tests/Helpers/TestContent.cs",
        // This guard (its text names the call).
        "BlocksBeyondTheStars.Tests/ContentLoadGuardTests.cs",
        // The loader with a user content folder, the warning/error callbacks or an eager locale.
        "BlocksBeyondTheStars.Tests/CivilizationFrameworkTests.cs",
        "BlocksBeyondTheStars.Tests/GiantShipDeviceTests.cs",
        "BlocksBeyondTheStars.Tests/GiantShipTemplateTests.cs",
        "BlocksBeyondTheStars.Tests/LandmarkTemplateTests.cs",
        "BlocksBeyondTheStars.Tests/LegacyCivilizationTagsTests.cs",
        "BlocksBeyondTheStars.Tests/LocaleCoverageManifestTests.cs",
        "BlocksBeyondTheStars.Tests/SideStoryPilotTests.cs",
        "BlocksBeyondTheStars.Tests/StoryPackGuardTests.cs",
        "BlocksBeyondTheStars.Tests/StructureKitTests.cs",
        "BlocksBeyondTheStars.Tests/StructureTemplateTests.cs",
        "BlocksBeyondTheStars.Tests/TemplatePipelineTests.cs",
        "BlocksBeyondTheStars.Tests/UndergroundStructureFlagTests.cs",
        "BlocksBeyondTheStars.Tests/UserShipTests.cs",
        // A modified copy of data/ in a temporary folder.
        "BlocksBeyondTheStars.Tests/DrawnShipsTests.cs",
        "BlocksBeyondTheStars.Tests/HammerheadShipTests.cs",
        "BlocksBeyondTheStars.Tests/ShipCabinBedTests.cs",
        "BlocksBeyondTheStars.Tests/ShipInteriorLightingTests.cs",
        "BlocksBeyondTheStars.Tests/ShipLayoutTests.cs",
    };

    private static readonly Regex DirectLoad = new(@"\bContentLoader\.LoadFromDirectory\(", RegexOptions.None, TimeSpan.FromSeconds(5));
    private static readonly Regex LineComment = new(@"//[^\n]*", RegexOptions.None, TimeSpan.FromSeconds(5));

    [Fact]
    public void Tests_TakeTheSharedContent_NotAnOwnLoad()
    {
        var hits = new List<string>();
        string testsDir = Path.Combine(TestPaths.RepoRoot(), "tests");
        foreach (string project in Projects)
        {
            foreach (string file in SourceFiles(Path.Combine(testsDir, project)))
            {
                string rel = Path.GetRelativePath(testsDir, file).Replace('\\', '/');
                if (!AllowedDirectLoads.Contains(rel) && DirectLoad.IsMatch(LineComment.Replace(File.ReadAllText(file), string.Empty)))
                {
                    hits.Add(rel);
                }
            }
        }

        Assert.True(hits.Count == 0,
            "Take the game content from TestContent.Shared (read only) or TestContent.Fresh() (a test that changes the "
            + "content: a GameContent Set…/Register… call, a write to a definition), not from ContentLoader.LoadFromDirectory "
            + "(see docs/developer/SERVER_TESTING.md). A test of the loader itself goes on the allow-list of "
            + "ContentLoadGuardTests:\n  " + string.Join("\n  ", hits));
    }

    [Fact]
    public void AllowList_NamesFilesThatExist()
    {
        string testsDir = Path.Combine(TestPaths.RepoRoot(), "tests");
        var missing = AllowedDirectLoads.Where(f => !File.Exists(Path.Combine(testsDir, f))).ToList();

        Assert.True(missing.Count == 0, "ContentLoadGuardTests allows files that no longer exist — drop them:\n  " + string.Join("\n  ", missing));
    }

    private static IEnumerable<string> SourceFiles(string dir)
    {
        char sep = Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}bin{sep}", StringComparison.Ordinal) && !f.Contains($"{sep}obj{sep}", StringComparison.Ordinal))
            .OrderBy(f => f, StringComparer.Ordinal);
    }
}
