// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The touch input fixes of 2026-12-19: a finger on the screen no longer counts as a mouse click (#4489), the touch
/// controls follow their own finger instead of uGUI's drag events, which never arrive under the locked cursor (#4490),
/// and a drag that starts on a button turns the view (#4491). The two rules are tested here; the Unity wiring as source
/// text (the scripts cannot load headless — the <see cref="ClientQuirksWiringTests"/> pattern).
/// </summary>
public sealed class TouchInputTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

    private static string Script(params string[] path)
        => File.ReadAllText(Path.Combine(new[] { ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts" }.Concat(path).ToArray()));

    // ---- #4489: the mouse guard ----------------------------------------------------------------------------------------

    [Fact]
    public void WithoutAnyTouch_TheMouseAlwaysCounts()
    {
        var guard = new TouchMouseGuard();
        Assert.True(guard.MouseCounts(0, 0f));
        Assert.True(guard.MouseCounts(0, 100f));
    }

    [Fact]
    public void WhileAFingerIsDown_TheMouseDoesNotCount()
    {
        var guard = new TouchMouseGuard();
        Assert.False(guard.MouseCounts(1, 5f));
        Assert.False(guard.MouseCounts(2, 9f)); // the second finger — Unity's simulated right click
        Assert.False(guard.MouseCounts(1, 60f)); // however long the thumb rests on the stick
    }

    [Fact]
    public void AfterTheLastFingerLeft_TheMouseWaitsOutTheGrace_ThenCountsAgain()
    {
        var guard = new TouchMouseGuard();
        Assert.False(guard.MouseCounts(1, 10f));
        Assert.False(guard.MouseCounts(0, 10.1f)); // the browser's late click after a tap
        Assert.False(guard.MouseCounts(0, 10f + TouchMouseGuard.GraceSeconds - 0.01f));
        Assert.True(guard.MouseCounts(0, 10f + TouchMouseGuard.GraceSeconds)); // a touch laptop's real mouse is back
        Assert.InRange(TouchMouseGuard.GraceSeconds, 0.2f, 1f);
    }

    [Fact]
    public void AClockThatWentBackwards_NeverKeepsTheMouseOff()
    {
        var guard = new TouchMouseGuard();
        Assert.False(guard.MouseCounts(1, 500f));
        Assert.True(guard.MouseCounts(0, 2f));
    }

    // ---- #4490: one followed finger ------------------------------------------------------------------------------------

    [Fact]
    public void AFinger_HandsOnNothing_UntilItLeavesTheTapThreshold_ThenEveryPixel()
    {
        var track = new TouchFingerTrack();
        track.Begin(3, 100f, 100f);
        Assert.True(track.Active);
        Assert.Equal(3, track.FingerId);

        Assert.Equal((0f, 0f), track.Step(104f, 100f, 10f)); // jitter inside the threshold turns nothing
        Assert.False(track.Dragging);

        Assert.Equal((8f, 0f), track.Step(112f, 100f, 10f)); // past it: this frame's movement, as uGUI's drag hands it on
        Assert.True(track.Dragging);
        Assert.Equal((-2f, 5f), track.Step(110f, 105f, 10f)); // from then on every pixel, back inside the circle too
    }

    [Fact]
    public void TheRelease_StillKnows_WhetherItEndedADragOrATap()
    {
        var track = new TouchFingerTrack();
        track.Begin(0, 50f, 50f);
        track.Step(51f, 50f, 10f);
        track.End();
        Assert.False(track.Active);
        Assert.False(track.Dragging); // a tap

        track.Begin(0, 50f, 50f);
        track.Step(90f, 50f, 10f);
        track.End();
        Assert.True(track.Dragging); // a swipe — no tap on what lies under its end
        Assert.Equal((0f, 0f), track.Step(120f, 50f, 10f)); // nothing followed any more

        track.Begin(1, 0f, 0f);
        Assert.False(track.Dragging); // a new press starts over
    }

    [Fact]
    public void AFingerOnAButton_TurnsTheViewOnlyAfterADeliberateSwipe()
    {
        // A thumb that holds MINE drifts a little; the button's wider threshold keeps that from steering (#4491).
        Assert.InRange(TouchFingerTrack.ButtonLookThresholdScale, 2f, 8f);
        float threshold = 10f * TouchFingerTrack.ButtonLookThresholdScale;
        var track = new TouchFingerTrack();
        track.Begin(2, 0f, 0f);
        Assert.Equal((0f, 0f), track.Step(25f, 0f, threshold)); // past the pad's 10 px, not past the button's
        Assert.False(track.Dragging);
        Assert.Equal((30f, 0f), track.Step(55f, 0f, threshold));
        Assert.True(track.Dragging);
    }

    [Fact]
    public void AMousePointer_FollowsNothing()
    {
        var track = new TouchFingerTrack();
        track.Begin(-1, 10f, 10f); // uGUI's left mouse button
        Assert.False(track.Active);
        Assert.Equal((0f, 0f), track.Step(80f, 10f, 10f));
    }

    // ---- The Unity wiring --------------------------------------------------------------------------------------------

    [Fact]
    public void TheDesktopSource_ReadsTheMouse_OnlyThroughTheGuard()
    {
        string src = Script("Input", "DesktopInputSource.cs");

        // Every one-line mouse read is gated on the guard in the same expression.
        var mouseLines = src.Split('\n')
            .Where(l => (l.Contains("Input.GetMouseButton", StringComparison.Ordinal) || l.Contains("GetAxis(\"Mouse", StringComparison.Ordinal))
                && l.Contains("=>", StringComparison.Ordinal))
            .ToList();
        Assert.True(mouseLines.Count >= 7, $"only {mouseLines.Count} gated mouse reads found — did the source change shape?");
        Assert.All(mouseLines, l => Assert.Matches(new Regex(@"MouseCounts (\?|&&)", RegexOptions.ExplicitCapture, RegexTimeout), l));

        // The activity probe returns before its mouse reads; bound keys pass the guard when they are mouse buttons.
        int probe = src.IndexOf("public bool HadActivityThisFrame()", StringComparison.Ordinal);
        Assert.True(probe > 0);
        int gate = src.IndexOf("if (!MouseCounts)", probe, StringComparison.Ordinal);
        int firstRead = src.IndexOf("Input.GetMouseButton", probe, StringComparison.Ordinal);
        Assert.True(gate > probe && gate < firstRead, "HadActivityThisFrame must leave before it reads the (simulated) mouse");
        Assert.Contains("(!InputMap.IsMouseKey(key) || MouseCounts)", src, StringComparison.Ordinal);
        Assert.Equal(3, Regex.Matches(src, @"return Readable\(k\) && Input\.GetKey", RegexOptions.None, RegexTimeout).Count);
        Assert.Contains("s_mouseGuard.MouseCounts(Input.touchCount, Time.unscaledTime)", src, StringComparison.Ordinal);

        // The shell samples it every frame, so no finger slips past the guard.
        Assert.Contains("_ = DesktopInputSource.MouseCounts;", Script("AppShell.cs"), StringComparison.Ordinal);
        Assert.Contains("key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6", Script("InputMap.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void TheTouchControls_FollowTheirOwnFinger_AndButtonsHandTheirDragToTheLookArea()
    {
        string src = Script("TouchControlsUi.cs");

        Assert.Contains("if (touch.fingerId == fingerId)", src, StringComparison.Ordinal);
        Assert.Contains("private readonly TouchFingerTrack _finger = new TouchFingerTrack();", src, StringComparison.Ordinal);
        Assert.Equal(3, Regex.Matches(src, @"private readonly TouchFingerTrack _finger", RegexOptions.None, RegexTimeout).Count); // button, stick, look area

        // The look area takes a finger's movement only from the finger list — the drag events are the mouse's alone.
        Assert.Contains("if (e.pointerId < 0)", src, StringComparison.Ordinal);
        Assert.Contains("private void Update() => Delta += TouchFingers.Step(_finger, TouchFingers.Threshold);", src, StringComparison.Ordinal);
        Assert.DoesNotContain("public void OnDrag(PointerEventData e) => Delta += e.delta;", src, StringComparison.Ordinal);

        // The stick follows its finger every frame and lets go when it left.
        Assert.Contains("if (TouchFingers.TryFind(_finger.FingerId, out var position))", src, StringComparison.Ordinal);

        // A swipe is no tap on what lies under its end (VEGA's pill, a HUD card).
        Assert.Contains("if (_upEndedDrag || (e.position - e.pressPosition).sqrMagnitude > threshold * threshold)", src, StringComparison.Ordinal);

        // #4491: every button knows the look area and hands its finger's drag on — past a wider threshold than the pad's.
        Assert.Contains("button.LookPad = _lookPad;", src, StringComparison.Ordinal);
        Assert.Contains("TouchFingers.Step(_finger, TouchFingers.Threshold * TouchFingerTrack.ButtonLookThresholdScale)", src, StringComparison.Ordinal);
        Assert.Contains("LookPad.AddDelta(look);", src, StringComparison.Ordinal);
        int build = src.IndexOf("_lookPad = MakeLookPad(canvas.transform);", StringComparison.Ordinal);
        int firstButton = src.IndexOf("BuildShared(canvas.transform);", StringComparison.Ordinal);
        Assert.True(build > 0 && build < firstButton, "the look area must exist before the first button is made");
    }
}
