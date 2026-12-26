// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Menus on a screen that is not 16:9 (docs/developer/UI_LAYOUT.md § "Screens that are not 16:9"). A menu canvas is 1920 × 1080
/// only on a 16:9 screen; on 16:10 it is 1920 × 1200, on 3:2 1920 × 1280, on 21:9 2520 × 1080. A backdrop built with a fixed
/// 1920 × 1080 rect left a strip along the bottom or the right that was not dimmed, and clicks went through it.
/// <para>The guard reads the Unity scripts as text (they cannot load headless — the <see cref="SeamWiringTests"/> pattern) and
/// fails on every such backdrop. How the helpers behave on each screen shape is checked with real rects by the EditMode twin,
/// <c>MenuScreenShapeEditModeTests</c>, which does not run in the PR checks.</para>
/// </summary>
public sealed class MenuScreenShapeTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(5);

    /// <summary>A drawn element placed at 0, 0 — an image or a panel; the size is looked at afterwards. A group without a picture
    /// (<c>UiKit.Place</c> on an empty object) is no backdrop and stays out.</summary>
    private static readonly Regex DrawnAtTheCorner = new(
        @"\b(?<call>Add(?:Image|Panel|Card|DialogPanel)\([^,;{}]+,\s*0(?:\.0+)?f?\s*,\s*0(?:\.0+)?f?\s*,\s*(?<w>[\w.]+)\s*,\s*(?<h>[\w.]+))\s*[,)]",
        RegexOptions.ExplicitCapture, RegexTimeout);

    /// <summary>A constant that names a number or another constant, also as the second one of a line (<c>W = 1920f, H = 1080f</c>).</summary>
    private static readonly Regex Constant = new(@"\bconst\s+(?:float|int)\s+(?<list>[^;]+);", RegexOptions.ExplicitCapture, RegexTimeout);

    /// <summary>The width and the height of a full canvas: the menus' stage, the HUD's reference and the editors' frame.</summary>
    private static readonly string[] FullWidths = { "1920", "UiKit.StageW", "UiKit.HudRefW", "EditorShellLayout.CanvasW" };

    private static readonly string[] FullHeights = { "1080", "UiKit.StageH", "UiKit.HudRefH", "EditorShellLayout.CanvasH" };

    /// <summary>The backdrops that may keep a fixed rect, as "file: call". Only for one that covers every screen shape in another
    /// way; say here how. An entry whose call is gone fails too, so the list cannot go stale.</summary>
    private static readonly string[] Allowed =
    {
        // The in-game menu stretches it over the whole canvas with anchors right after it is built — TheInGameMenu_ReachesTheBottom pins that.
        "CraftingTechShipUI.Header.cs: AddImage(root, 0, 0, W, H",
    };

    private static string ScriptsDir()
        => Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");

    private static string Script(string file) => File.ReadAllText(Path.Combine(ScriptsDir(), file));

    /// <summary>The body of the member that starts at <paramref name="signature"/> (up to the next doc comment).</summary>
    private static string Body(string src, string signature)
    {
        int start = src.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"'{signature}' not found");
        int end = src.IndexOf("/// <summary>", start, StringComparison.Ordinal);
        return end < 0 ? src.Substring(start) : src.Substring(start, end - start);
    }

    [Fact]
    public void NoBackdrop_EndsAt1920By1080()
    {
        var files = Directory.GetFiles(ScriptsDir(), "*.cs", SearchOption.AllDirectories)
            .Select(path => (Name: Path.GetFileName(path), Text: File.ReadAllText(path)))
            .Where(f => !IsTheKit(f.Name))
            .OrderBy(f => f.Name, StringComparer.Ordinal)
            .ToList();
        Assert.True(files.Count > 500, $"only {files.Count} client scripts found — did they move?");

        var found = new List<string>();
        var offenders = new List<string>();
        foreach (var type in files.GroupBy(f => f.Name.Split('.')[0], StringComparer.Ordinal))
        {
            // A constant may stand in another part of the same class (CraftingTechShipUI.cs and CraftingTechShipUI.Header.cs).
            var constants = Constants(string.Join("\n", type.Select(f => f.Text)));
            foreach (var (name, text) in type)
            {
                foreach (var (call, line) in FixedBackdrops(text, constants))
                {
                    found.Add($"{name}: {call}");
                    if (!Allowed.Contains($"{name}: {call}", StringComparer.Ordinal))
                    {
                        offenders.Add($"{name}:{line}: {call}, …)");
                    }
                }
            }
        }

        Assert.True(offenders.Count == 0,
            "A backdrop with a fixed 1920 × 1080 rect ends there: on a 16:10, 3:2 or 21:9 screen a strip stays uncovered and lets clicks through. "
            + "Behind a dialog use UiKit.AddModalDim / UiKit.AddModalOverlay, for any other backdrop UiKit.AddScreenFill, and hang what belongs in "
            + "the middle of the screen on it (docs/developer/UI_LAYOUT.md, \"Screens that are not 16:9\"):\n"
            + string.Join("\n", offenders));

        var gone = Allowed.Except(found, StringComparer.Ordinal).ToList();
        Assert.True(gone.Count == 0, "These exceptions are no longer in the code, take them out of the list: " + string.Join("; ", gone));
    }

    /// <summary>The scan itself: every spelling of a full canvas is found, a smaller element at 0, 0 is not.</summary>
    [Theory]
    [InlineData("UiKit.AddImage(_panel.transform, 0, 0, 1920, 1080, UiKit.SolidSprite, dark);", true)]
    [InlineData("UiKit.AddImage(root, 0f, 0f, 1920f, 1080f, null, dark).raycastTarget = true;", true)]
    [InlineData("private const float W = 1920f, H = 1080f; void B() { UiKit.AddImage(_root, 0, 0, W, H, UiKit.SolidSprite, dark); }", true)]
    [InlineData("private const float W = UiKit.HudRefW, H = UiKit.HudRefH; void B() { AddImage(root, 0f, 0f, W, H, sprite, dark); }", true)]
    [InlineData("UiKit.AddImage(root, 0f, 0f, UiKit.StageW, UiKit.StageH, UiKit.SolidSprite, dark);", true)]
    [InlineData("UiKit.AddImage(work, 0f, 0f, EditorShellLayout.CanvasW, EditorShellLayout.CanvasH, UiKit.SolidSprite, dark);", true)]
    [InlineData("UiKit.AddImage(\n    _canvas.transform, 0, 0,\n    UiKit.HudRefW, UiKit.HudRefH, UiKit.SolidSprite, dark);", true)]
    [InlineData("UiHolo.AddPanel(root, 0f, 0f, 1920f, 1080f, dark);", true)]
    [InlineData("UiKit.AddImage(bar, 0f, 0f, EditorShellLayout.CanvasW, 2f, UiKit.SolidSprite, line);", false)]
    [InlineData("private const float W = 720f, H = 480f; void B() { UiKit.AddImage(card, 0, 0, W, H, UiKit.SolidSprite, dark); }", false)]
    [InlineData("UiKit.AddImage(card, 0f, 0f, w, h, UiKit.SolidSprite, dark);", false)]
    [InlineData("UiKit.Place(group, 0, 0, 1920, 1080);", false)]
    [InlineData("UiKit.AddScreenFill(root, UiKit.SolidSprite, dark);", false)]
    public void TheScan_KnowsAFullCanvas_InEverySpelling(string source, bool backdrop)
        => Assert.Equal(backdrop, FixedBackdrops(source, Constants(source)).Any());

    /// <summary>The dim behind every dialog covers the whole screen and still catches the clicks meant for the dialog.</summary>
    [Fact]
    public void TheDialogDim_IsAScreenFill()
    {
        string kit = Script("UiKit.cs");
        string dim = Body(kit, "public static Image AddModalDim(");
        Assert.Contains("AddScreenFill(parent, SolidSprite, new Color(0f, 0f, 0f, alpha));", dim);
        Assert.Contains("dim.raycastTarget = true;", dim);
        Assert.Contains("AddModalDim(parent, scrim);", Body(kit, "AddModalOverlay(Transform parent,"));
        Assert.Contains("raycastPadding = new Vector4(-Reach, -Reach, -Reach, -Reach);", Script("UiScreenFill.cs"));
        Assert.Contains("rect.xMin - Reach, rect.yMin - Reach", Script("UiScreenFill.cs")); // … and what it draws is as large
        Assert.Contains("rect.xMax + Reach, rect.yMax + Reach", Script("UiScreenFill.cs"));
    }

    /// <summary>The in-game menu: the backdrop is stretched, and the panes and the two footer lines are bound to the bottom edge once
    /// all of them exist. The list pane is placed anew on every page and has to be bound again each time.</summary>
    [Fact]
    public void TheInGameMenu_ReachesTheBottom()
    {
        string build = Body(Script("CraftingTechShipUI.cs"), "private void EnsureBuilt()");
        int feedback = build.IndexOf("_feedback = UiKit.AddText(", StringComparison.Ordinal);
        int reach = build.IndexOf("ReachTheBottom();", StringComparison.Ordinal);
        Assert.True(feedback > 0 && reach > feedback, "EnsureBuilt calls ReachTheBottom() after the last footer line is built");

        string header = Script("CraftingTechShipUI.Header.cs");
        string bind = Body(header, "private void ReachTheBottom()");
        foreach (string line in new[]
        {
            "UiKit.GrowDown((RectTransform)_sidebar.parent);", "UiKit.GrowDown((RectTransform)_detail.parent);", "ApplyPaneLayout();",
            "UiKit.DockBottom(_footer.rectTransform);", "UiKit.DockBottom(_feedback.rectTransform);",
        })
        {
            Assert.Contains(line, bind);
        }

        string panes = Body(header, "private void ApplyPaneLayout()");
        Assert.Contains("UiKit.GrowDown(UiKit.Place(_frames[1].gameObject,", panes);
        Assert.Contains("UiKit.GrowDown(UiKit.Place(_listContent.parent.gameObject,", panes);

        string backdrop = Body(header, "private static void AddBackdrop(");
        Assert.Contains("rect.anchorMin = Vector2.zero;", backdrop);
        Assert.Contains("rect.anchorMax = Vector2.one;", backdrop);
        Assert.Contains("rect.offsetMin = rect.offsetMax = Vector2.zero;", backdrop);
    }

    /// <summary>The scaler applies its settings when it is enabled. Switched off and on again after they are set, the canvas has its
    /// real size at once, and a list that reads its grown height in the frame it is built reads the right one.</summary>
    [Fact]
    public void ANewCanvas_HasItsRealSizeAtOnce()
    {
        string create = Body(Script("UiKit.cs"), "public static Canvas CreateCanvas(");
        int mode = create.IndexOf("scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;", StringComparison.Ordinal);
        int off = create.IndexOf("scaler.enabled = false;", StringComparison.Ordinal);
        int on = create.IndexOf("scaler.enabled = true;", StringComparison.Ordinal);
        Assert.True(mode > 0 && off > mode && on > off, "CreateCanvas switches the scaler off and on again after its last setting");
    }

    /// <summary>The kit itself: it builds the fill, and its helpers take the size from their callers.</summary>
    private static bool IsTheKit(string file)
        => file is "UiKit.cs" or "UiScreenFill.cs" || file.StartsWith("UiKit.", StringComparison.Ordinal);

    /// <summary>The backdrops of <paramref name="source"/> that are as large as a full canvas and no larger: the call up to the
    /// height, on one line, and the line it starts in.</summary>
    private static IEnumerable<(string Call, int Line)> FixedBackdrops(string source, ILookup<string, string> constants)
        => DrawnAtTheCorner.Matches(source)
            .Where(m => IsFull(m.Groups["w"].Value, constants, FullWidths) && IsFull(m.Groups["h"].Value, constants, FullHeights))
            .Select(m => (
                Regex.Replace(m.Groups["call"].Value, @"\s+", " ", RegexOptions.None, RegexTimeout).Replace("( ", "(", StringComparison.Ordinal),
                source.AsSpan(0, m.Index).Count('\n') + 1));

    private static bool IsFull(string size, ILookup<string, string> constants, string[] full)
        => full.Contains(Plain(size), StringComparer.Ordinal) || constants[size].Any(value => full.Contains(value, StringComparer.Ordinal));

    /// <summary>Every constant of a class by name. Two methods may use one name for different numbers, so a name can have several.</summary>
    private static ILookup<string, string> Constants(string source)
        => Constant.Matches(source)
            .SelectMany(m => m.Groups["list"].Value.Split(','))
            .Select(part => part.Split('='))
            .Where(pair => pair.Length == 2)
            .ToLookup(pair => pair[0].Trim(), pair => Plain(pair[1].Trim()), StringComparer.Ordinal);

    /// <summary>A number without its suffix (<c>1920.0f</c> is <c>1920</c>); a name stays as it is.</summary>
    private static string Plain(string value)
        => value.Length > 0 && char.IsAsciiDigit(value[0])
            ? Regex.Replace(value, @"(?:\.0*)?f?$", string.Empty, RegexOptions.IgnoreCase, RegexTimeout)
            : value;
}
