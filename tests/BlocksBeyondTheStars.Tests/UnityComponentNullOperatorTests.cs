// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// In the Unity Editor a lookup such as <c>GetComponent&lt;Canvas&gt;()</c> does not return <c>null</c> when a built-in
/// component is missing. It returns a placeholder object, so that the first access can raise a
/// <c>MissingComponentException</c> that names the component. C#'s <c>??</c> and <c>?.</c> look at the reference only
/// and take that placeholder for a real component: <c>GetComponent&lt;Canvas&gt;() ?? AddComponent&lt;Canvas&gt;()</c>
/// never added the Canvas, and the HUD threw on every play in the Editor (#4393). A player build returns a real
/// <c>null</c>, so the released game never showed it. A component class of the client's own comes back as a real
/// <c>null</c> in the Editor too, so those lookups are left alone. The Unity client cannot be compiled here, so the
/// scripts are read as text.
/// </summary>
public sealed class UnityComponentNullOperatorTests
{
    private const string ScriptsDir = "client/Assets/BlocksBeyondTheStars/Scripts";

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

    private static readonly Regex ClassDeclaration = new(@"\bclass\s+(?<name>\w+)", RegexOptions.ExplicitCapture, RegexTimeout);

    /// <summary>A component lookup whose result goes straight into <c>??</c> or <c>?.</c> — on one line or wrapped.</summary>
    private static readonly Regex NullOperatorOnLookup = new(
        @"GetComponent(InParent|InChildren)?<(?<type>[\w.]+)>\([^()]*\)\s*(?<op>\?\?|\?\.)",
        RegexOptions.ExplicitCapture,
        RegexTimeout);

    /// <summary>Every such lookup of a type the given sources do not declare themselves, as <c>file:line lookup op</c>.</summary>
    private static List<string> Offenders(IReadOnlyDictionary<string, string> sources)
    {
        var ownClasses = sources.Values
            .SelectMany(text => ClassDeclaration.Matches(text).Select(m => m.Groups["name"].Value))
            .ToHashSet(StringComparer.Ordinal);

        var offenders = new List<string>();
        foreach (var (file, text) in sources.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            foreach (Match m in NullOperatorOnLookup.Matches(text))
            {
                string type = m.Groups["type"].Value;
                if (ownClasses.Contains(type[(type.LastIndexOf('.') + 1)..]))
                {
                    continue;
                }

                int line = text.AsSpan(0, m.Index).Count('\n') + 1;
                offenders.Add($"{Path.GetFileName(file)}:{line} GetComponent<{type}>() {m.Groups["op"].Value}");
            }
        }

        return offenders;
    }

    [Fact]
    public void NoNullOperator_OnTheLookupOfABuiltInComponent()
    {
        var sources = TestPaths.SourceFiles(ScriptsDir).ToDictionary(f => f, File.ReadAllText, StringComparer.Ordinal);
        Assert.True(sources.Count > 100, $"only {sources.Count} client scripts under {ScriptsDir} — did they move?");

        var offenders = Offenders(sources);

        Assert.True(
            offenders.Count == 0,
            "`??` or `?.` on the lookup of a built-in Unity component: " + string.Join(", ", offenders)
            + ". In the Editor such a lookup returns a placeholder instead of null, so these operators never see the "
            + "component as missing. Keep the result in a local and compare it with `== null` / `!= null`.");
    }

    [Fact]
    public void TheScan_FindsBothOperators_AndLeavesTheClientsOwnClassesAlone()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Own.cs"] = "public sealed class SlotTick : MonoBehaviour { }",
            ["Use.cs"] = string.Join(
                '\n',
                "var canvas = go.GetComponent<Canvas>() ?? go.AddComponent<Canvas>();",
                "_mat = GetComponentInChildren<UnityEngine.Renderer>(true)",
                "    ?.sharedMaterial;",
                "(ico.GetComponent<SlotTick>() ?? ico.AddComponent<SlotTick>()).Restart();",
                "var body = GetComponent<Rigidbody>();",
                "if (body == null) { return; }"),
        };

        Assert.Equal(
            new[] { "Use.cs:1 GetComponent<Canvas>() ??", "Use.cs:2 GetComponent<UnityEngine.Renderer>() ?." },
            Offenders(sources));
    }
}
