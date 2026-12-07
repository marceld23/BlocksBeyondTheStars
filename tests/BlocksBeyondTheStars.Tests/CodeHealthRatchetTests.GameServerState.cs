// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The state ratchet on <c>GameServer</c> (#4294): the number of instance fields and auto-properties declared directly in
/// <c>partial class GameServer</c> (every <c>src/BlocksBeyondTheStars.GameServer/GameServer*.cs</c> except
/// <c>GameServer.Systems.cs</c>, whose one field per subsystem is the wanted route) may not grow past the committed total in
/// <c>tests/BlocksBeyondTheStars.Tests/Fixtures/gameserver_state_baseline.json</c>. A new feature keeps its state in a
/// subsystem class behind <c>IServerHost</c> (ADR 0019; DEVELOPER.md § "Starting a new feature as a subsystem"). The
/// total only — a state member may move between partials. When the total shrinks the gate passes and prints the rebase
/// command, like the code-health ratchet, with the same <c>BBS_CODE_HEALTH_REBASE</c> variable.
/// </summary>
public sealed partial class CodeHealthRatchetTests
{
    private const string StateBaselinePath = "tests/BlocksBeyondTheStars.Tests/Fixtures/gameserver_state_baseline.json";
    private const string StateGateFilter = "FullyQualifiedName~CodeHealthRatchetTests.GameServer_DoesNotGainStatePastTheBaseline";
    private const string StateBashRebase = CodeHealthBaseline.RebaseVariable + "=1 dotnet test tests/BlocksBeyondTheStars.Tests/BlocksBeyondTheStars.Tests.csproj --filter " + StateGateFilter;
    private const string StatePwshRebase = "$env:" + CodeHealthBaseline.RebaseVariable + "=1; dotnet test tests/BlocksBeyondTheStars.Tests/BlocksBeyondTheStars.Tests.csproj --filter " + StateGateFilter + "; Remove-Item Env:" + CodeHealthBaseline.RebaseVariable;

    private static readonly string[] StateOfTheSample = { "_plain", "_first", "_second", "Ticks", "Name", "Backed", "Changed" };

    [Fact]
    public void StateCounter_CountsInstanceFieldsAndAutoProperties_OfGameServerOnly()
    {
        const string text = """
            namespace Sample;

            public sealed partial class GameServer : IServerHost
            {
                private const int Limit = 3;
                private static readonly object Gate = new();
                private static int StaticAuto { get; set; }
                private int _plain;
                private readonly int _first = 1, _second = 2;
                public long Ticks { get; private set; }
                public string Name { get; } = "x";
                public int Computed => _plain + 1;
                public int WithBody { get { return _plain; } set { _plain = value; } }
                public int Backed { get => field; set => field = value; }
                public event System.Action? Changed;

                private sealed class Nested
                {
                    private int _nestedField;
                    public int NestedAuto { get; set; }
                }
            }

            public sealed class Other
            {
                private int _otherField;
            }
            """;

        IReadOnlyList<string> members = CodeHealthScanner.GameServerStateMembers(text);

        Assert.Equal(StateOfTheSample, members);
    }

    [Fact]
    public void StateCounter_FindsNothingOutsideGameServer()
    {
        Assert.Empty(CodeHealthScanner.GameServerStateMembers("namespace S; public sealed partial class GameServerHelper { private int _x; }"));
        Assert.Empty(CodeHealthScanner.GameServerStateMembers("namespace S; public sealed partial class GameServer { public void Tick() { int local = 0; } }"));
    }

    [Fact]
    public void GameServer_DoesNotGainStatePastTheBaseline()
    {
        string repoRoot = TestPaths.RepoRoot();
        var files = CodeHealthScanner.ScanGameServerState(repoRoot);
        int total = files.Sum(f => f.Members.Count);
        Assert.True(files.Count >= 50, $"only {files.Count} GameServer partials with state found — did the scan miss the sources?");

        string baselinePath = Path.Combine(repoRoot, StateBaselinePath.Replace('/', Path.DirectorySeparatorChar));
        string rendered = RenderStateBaseline(total);
        if (string.Equals(Environment.GetEnvironmentVariable(CodeHealthBaseline.RebaseVariable), "1", StringComparison.Ordinal))
        {
            RebaseState(baselinePath, rendered);
            return;
        }

        Assert.True(File.Exists(baselinePath), $"{StateBaselinePath} is missing — write it with:\n{StateRebaseCommands()}");
        int baseline = ReadStateBaseline(baselinePath);
        if (total < baseline)
        {
            _output.WriteLine($"GameServer holds {total} state members, the baseline {baseline} — rebase with: {StateBashRebase} or {StatePwshRebase}");
        }

        Assert.True(total <= baseline,
            $"GameServer gained state: {total} instance fields and auto-properties in its partials, the baseline allows {baseline}. "
            + "Put the new state into a subsystem class that reaches the server through IServerHost, with a one-line facade "
            + "partial on GameServer (ADR 0019; docs/developer/DEVELOPER.md § \"Starting a new feature as a subsystem\"). "
            + "Largest partials now: " + string.Join(", ", files.OrderByDescending(f => f.Members.Count).Take(5).Select(f => $"{Path.GetFileName(f.Path)} {f.Members.Count}"))
            + ".\nIf the growth is deliberate and reviewed, rebase the baseline in the same PR:\n" + StateRebaseCommands());
    }

    /// <summary>The baseline text: one number, LF line endings, final newline.</summary>
    private static string RenderStateBaseline(int total)
    {
        var text = new StringBuilder();
        text.Append("{\n");
        text.Append("  \"_comment\": \"GameServer state ratchet (CodeHealthRatchetTests): instance fields and auto-properties declared ")
            .Append("directly in partial class GameServer, GameServer.Systems.cs exempt. May only shrink. Rebase: ")
            .Append(StateBashRebase).Append("\",\n");
        text.Append(string.Create(CultureInfo.InvariantCulture, $"  \"stateMembers\": {total}\n"));
        text.Append("}\n");
        return text.ToString();
    }

    private static int ReadStateBaseline(string path)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("stateMembers").GetInt32();
    }

    /// <summary>Rebase mode: writes the baseline when it differs and fails once, so the rewrite is never silent.</summary>
    private void RebaseState(string baselinePath, string rendered)
    {
        if (File.Exists(baselinePath) && string.Equals(File.ReadAllText(baselinePath), rendered, StringComparison.Ordinal))
        {
            _output.WriteLine($"{StateBaselinePath} is up to date.");
            return;
        }

        File.WriteAllText(baselinePath, rendered, new UTF8Encoding(false));
        Assert.Fail($"Baseline rewritten at {StateBaselinePath} — review the diff, commit it, and run the test again without "
                    + $"{CodeHealthBaseline.RebaseVariable}.");
    }

    private static string StateRebaseCommands() => $"  bash: {StateBashRebase}\n  pwsh: {StatePwshRebase}";
}
