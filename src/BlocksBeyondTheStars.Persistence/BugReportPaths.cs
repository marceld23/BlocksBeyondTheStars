// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Persistence;

/// <summary>
/// Decides where <c>/bump</c> bug reports are written. When the server runs from inside the GitHub
/// working tree (e.g. a client build launched from <c>./client/Build/Windows/…</c>, or the Unity Editor),
/// reports go to <c>&lt;repoRoot&gt;/bugreports/server/</c> so a developer finds them next to the source.
/// Otherwise (an installed build under %LocalAppData%) they stay in the per-world fallback directory,
/// exactly where they used to live.
/// <para>#4459: the test projects' own output (below <c>&lt;repoRoot&gt;/tests/</c>) is the exception. A test server
/// keeps its reports in its temp world, which the test deletes again — otherwise the crash reports a test provokes on
/// purpose stayed in <c>bugreports/crashes/</c>, and the next local server with the feedback key uploaded them to the
/// report inbox as real crashes.</para>
/// </summary>
public static class BugReportPaths
{
    /// <summary>The repository's top-level folder of the test projects, whose processes never divert (#4459).</summary>
    public const string TestsFolder = "tests";

    /// <summary>Resolves the directory bug reports should be written to.</summary>
    /// <param name="perWorldFallback">The directory to use when no repository is detected
    /// (historically <c>&lt;world&gt;/bumps</c>).</param>
    /// <param name="startDirectory">Where to begin the upward search; defaults to the running
    /// executable's base directory.</param>
    public static string Resolve(string perWorldFallback, string? startDirectory = null)
        => ResolveIn("server", perWorldFallback, startDirectory);

    /// <summary>Resolves the directory crash reports should be written to. Mirrors <see cref="Resolve"/> but
    /// targets <c>&lt;repoRoot&gt;/bugreports/crashes/</c> in a dev checkout (so contained tick faults and
    /// process crashes land next to the source), falling back to the per-world directory in an installed build.</summary>
    public static string ResolveCrashes(string perWorldFallback, string? startDirectory = null)
        => ResolveIn("crashes", perWorldFallback, startDirectory);

    /// <summary><c>&lt;repoRoot&gt;/bugreports/&lt;folder&gt;</c> inside the checkout, outside its <c>tests/</c> folder;
    /// the per-world fallback everywhere else.</summary>
    private static string ResolveIn(string folder, string perWorldFallback, string? startDirectory)
    {
        string start = startDirectory ?? System.AppContext.BaseDirectory;
        var repoRoot = FindRepositoryRoot(start);
        return repoRoot != null && !IsInTestsFolder(repoRoot, start)
            ? Path.Combine(repoRoot, "bugreports", folder)
            : perWorldFallback;
    }

    /// <summary>True when <paramref name="startDirectory"/> lies in <paramref name="repoRoot"/>'s top-level
    /// <see cref="TestsFolder"/> — where the test projects build and run. Only the top level counts: a folder called
    /// <c>tests</c> deeper down (or <c>testsuite</c> beside it) is no test host.</summary>
    public static bool IsInTestsFolder(string repoRoot, string startDirectory)
    {
        string relative = Path.GetRelativePath(repoRoot, startDirectory);
        string first = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
        return string.Equals(first, TestsFolder, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The marker of this game's own source checkout: the solution at the repository root, which a clone and
    /// every git worktree of it carry alike.</summary>
    public const string RepositoryMarker = "BlocksBeyondTheStars.sln";

    /// <summary>Walks up from <paramref name="startDirectory"/> looking for the game's source checkout — the nearest
    /// ancestor that contains <see cref="RepositoryMarker"/>. Returns null when none is found within a bounded number
    /// of levels. #3223: any <c>.git</c> used to count too, so an install below somebody else's git working tree (a
    /// home directory kept as a dotfiles repository, the portable zip unpacked in a project folder) wrote its crash
    /// and bump reports — player names included — into that foreign repository.</summary>
    public static string? FindRepositoryRoot(string startDirectory)
    {
        if (string.IsNullOrEmpty(startDirectory))
        {
            return null;
        }

        var dir = new DirectoryInfo(startDirectory);
        for (int depth = 0; dir != null && depth < 12; depth++, dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, RepositoryMarker)))
            {
                return dir.FullName;
            }
        }

        return null;
    }
}
