// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text;
using System.Text.Json;
using ClassState = BlocksBeyondTheStars.Tests.CodeHealthScanner.ClassState;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The state ratchet on the big client classes (#4319), the client counterpart of the <c>GameServer</c> guard (#4294): the
/// code-health ratchet caps long methods and big files, but a class split into partial files kept growing past both. Per
/// top-level class under <c>client/Assets/BlocksBeyondTheStars/Scripts</c> the scanner counts the instance fields, field-like
/// events and auto-properties of all its partial files together. Every class above <see cref="ClassStateThreshold"/> is
/// listed with its count in <c>tests/BlocksBeyondTheStars.Tests/Fixtures/client_class_state_baseline.json</c>; the gate fails
/// when a listed class grows or another class newly crosses the threshold. A new concern with state of its own starts as a
/// class of its own (DEVELOPER.md § "Starting a new client feature as its own class"). When counts shrink the gate passes and
/// prints the rebase command, with the same <c>BBS_CODE_HEALTH_REBASE</c> variable as the other ratchets.
/// </summary>
public sealed partial class CodeHealthRatchetTests
{
    /// <summary>A client class with more state members than this is listed in the baseline and may not grow.</summary>
    internal const int ClassStateThreshold = 60;

    private const string ClassStateBaselinePath = "tests/BlocksBeyondTheStars.Tests/Fixtures/client_class_state_baseline.json";
    private const string ClassStateGateFilter = "FullyQualifiedName~CodeHealthRatchetTests.ClientClasses_DoNotGainStatePastTheBaseline";
    private const string ClassStateBashRebase = CodeHealthBaseline.RebaseVariable + "=1 dotnet test tests/BlocksBeyondTheStars.Tests/BlocksBeyondTheStars.Tests.csproj --filter " + ClassStateGateFilter;
    private const string ClassStatePwshRebase = "$env:" + CodeHealthBaseline.RebaseVariable + "=1; dotnet test tests/BlocksBeyondTheStars.Tests/BlocksBeyondTheStars.Tests.csproj --filter " + ClassStateGateFilter + "; Remove-Item Env:" + CodeHealthBaseline.RebaseVariable;

    /// <summary>Classes whose fields are the point of the class, with the reason. They are never listed.</summary>
    private static readonly Dictionary<string, string> ClassStateExempt = new(StringComparer.Ordinal)
    {
        ["ClientSettings"] = "the flat data class JsonUtility persists — a new setting is a new field by design",
        ["RigViews"] = "the registry of the world rig's views — one field per view by design (#2914)",
    };

    private static readonly string[] StateOfTheTwoParts = { "_a", "_b", "Flag", "_c" };

    [Fact]
    public void ClassStateCounter_AddsUpTheParts_OfEachTopLevelClass()
    {
        const string text = """
            namespace Sample
            {
                public sealed partial class View
                {
                    private int _a, _b;
                    public bool Flag { get; set; }
                    private static int _shared;
                    private const int Limit = 2;

                    private sealed class Row
                    {
                        private int _rowField;
                    }
                }

                public sealed partial class View
                {
                    private float _c;
                    public int Computed => _a + 1;
                }

                public sealed class Plain
                {
                    public event System.Action Changed;
                }
            }
            """;

        IReadOnlyDictionary<string, List<string>> byClass =
            CodeHealthScanner.StateMembersByClass(text, CodeHealthScanner.ClientParseOptions);

        Assert.Equal(new[] { "Plain", "View" }, byClass.Keys.OrderBy(name => name, StringComparer.Ordinal));
        Assert.Equal(StateOfTheTwoParts, byClass["View"]);
        Assert.Equal(new[] { "Changed" }, byClass["Plain"]);
    }

    [Fact]
    public void ClassStateCounter_SkipsDisabledPreprocessorBranches()
    {
        const string text = """
            public sealed class View
            {
            #if UNITY_EDITOR
                private int _editorOnly;
            #endif
            #if !UNITY_EDITOR && !UNITY_WEBGL
                private int _desktopPlayer;
            #endif
            }
            """;

        IReadOnlyDictionary<string, List<string>> byClass =
            CodeHealthScanner.StateMembersByClass(text, CodeHealthScanner.ClientParseOptions);

        Assert.Equal(new[] { "_desktopPlayer" }, byClass["View"]);
    }

    [Fact]
    public void ClientClasses_DoNotGainStatePastTheBaseline()
    {
        string repoRoot = TestPaths.RepoRoot();
        IReadOnlyList<ClassState> scanned = CodeHealthScanner.ScanClientClassState(repoRoot);
        Assert.True(scanned.Count >= 200, $"only {scanned.Count} client classes with state found — did the scan miss the sources?");
        string[] missingExempt = ClassStateExempt.Keys.Where(name => scanned.All(c => c.Name != name)).ToArray();
        Assert.True(missingExempt.Length == 0,
            $"Exempt client classes not found any more: {string.Join(", ", missingExempt)} — drop them from ClassStateExempt.");

        SortedDictionary<string, int> current = OverThreshold(scanned);
        string baselinePath = Path.Combine(repoRoot, ClassStateBaselinePath.Replace('/', Path.DirectorySeparatorChar));
        string rendered = RenderClassStateBaseline(current);
        if (string.Equals(Environment.GetEnvironmentVariable(CodeHealthBaseline.RebaseVariable), "1", StringComparison.Ordinal))
        {
            RebaseClassState(baselinePath, rendered);
            return;
        }

        Assert.True(File.Exists(baselinePath), $"{ClassStateBaselinePath} is missing — write it with:\n{ClassStateRebaseCommands()}");
        (int threshold, SortedDictionary<string, int> baseline) = ReadClassStateBaseline(baselinePath);
        Assert.True(threshold == ClassStateThreshold,
            $"The threshold changed (baseline {threshold}, test {ClassStateThreshold}) — rebase:\n{ClassStateRebaseCommands()}");

        List<string> growth = ClassStateGrowth(current, baseline, scanned);
        List<string> shrunk = baseline.Where(entry => !current.TryGetValue(entry.Key, out int now) || now < entry.Value)
            .Select(entry => $"{entry.Key} ({(current.TryGetValue(entry.Key, out int now) ? now : 0)}, baseline {entry.Value})")
            .ToList();
        if (shrunk.Count > 0)
        {
            _output.WriteLine($"Client class state shrank for: {string.Join("; ", shrunk)} — rebase with: {ClassStateBashRebase} or {ClassStatePwshRebase}");
        }

        Assert.True(growth.Count == 0,
            "These client classes gained state:\n" + string.Join('\n', growth) + "\n"
            + "Give the new concern a class of its own instead: a sibling component the class creates and calls at the old call "
            + "site (like PlayerVehicleDrive), a Unity-free state or rule class in Client.Core with tests (like StoryClientState), "
            + "or a view of its own (docs/developer/DEVELOPER.md § \"Starting a new client feature as its own class\").\n"
            + "If the growth is deliberate and reviewed, rebase the baseline in the same PR:\n" + ClassStateRebaseCommands());
    }

    /// <summary>The scanned classes above the threshold, exempt classes left out.</summary>
    private static SortedDictionary<string, int> OverThreshold(IReadOnlyList<ClassState> scanned)
        => new(scanned
                .Where(c => c.Members.Count > ClassStateThreshold && !ClassStateExempt.ContainsKey(c.Name))
                .ToDictionary(c => c.Name, c => c.Members.Count, StringComparer.Ordinal),
            StringComparer.Ordinal);

    /// <summary>One line per class that grew past its baseline count or newly crossed the threshold.</summary>
    private static List<string> ClassStateGrowth(
        SortedDictionary<string, int> current, SortedDictionary<string, int> baseline, IReadOnlyList<ClassState> scanned)
    {
        var growth = new List<string>();
        foreach ((string name, int count) in current)
        {
            int files = scanned.First(c => c.Name == name).Files.Count;
            if (!baseline.TryGetValue(name, out int allowed))
            {
                growth.Add($"{name}: {count} state members in {files} files, newly over the threshold of {ClassStateThreshold}");
            }
            else if (count > allowed)
            {
                growth.Add($"{name}: {count} state members in {files} files, the baseline allows {allowed}");
            }
        }

        return growth;
    }

    /// <summary>The baseline text: one line per class, ordinal-sorted, LF line endings, final newline.</summary>
    private static string RenderClassStateBaseline(SortedDictionary<string, int> classes)
    {
        var text = new StringBuilder();
        text.Append("{\n");
        text.Append("  \"_comment\": \"Client class state ratchet (CodeHealthRatchetTests): instance fields, field-like events and ")
            .Append("auto-properties per top-level class under client/Assets/BlocksBeyondTheStars/Scripts, summed over its partial ")
            .Append("files, for the classes above the threshold. Counts may only shrink and no class may newly cross the threshold. ")
            .Append("Rebase: ").Append(ClassStateBashRebase).Append("\",\n");
        text.Append(string.Create(CultureInfo.InvariantCulture, $"  \"threshold\": {ClassStateThreshold},\n"));
        text.Append("  \"classes\": {\n");
        text.Append(string.Join(",\n", classes.Select(entry =>
            string.Create(CultureInfo.InvariantCulture, $"    \"{entry.Key}\": {entry.Value}"))));
        text.Append(classes.Count > 0 ? "\n" : string.Empty);
        text.Append("  }\n");
        text.Append("}\n");
        return text.ToString();
    }

    private static (int Threshold, SortedDictionary<string, int> Classes) ReadClassStateBaseline(string path)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        var classes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (JsonProperty entry in document.RootElement.GetProperty("classes").EnumerateObject())
        {
            classes[entry.Name] = entry.Value.GetInt32();
        }

        return (document.RootElement.GetProperty("threshold").GetInt32(), classes);
    }

    /// <summary>Rebase mode: writes the baseline when it differs and fails once, so the rewrite is never silent.</summary>
    private void RebaseClassState(string baselinePath, string rendered)
    {
        if (File.Exists(baselinePath) && string.Equals(File.ReadAllText(baselinePath), rendered, StringComparison.Ordinal))
        {
            _output.WriteLine($"{ClassStateBaselinePath} is up to date.");
            return;
        }

        File.WriteAllText(baselinePath, rendered, new UTF8Encoding(false));
        Assert.Fail($"Baseline rewritten at {ClassStateBaselinePath} — review the diff, commit it, and run the test again without "
                    + $"{CodeHealthBaseline.RebaseVariable}.");
    }

    private static string ClassStateRebaseCommands() => $"  bash: {ClassStateBashRebase}\n  pwsh: {ClassStatePwshRebase}";
}
