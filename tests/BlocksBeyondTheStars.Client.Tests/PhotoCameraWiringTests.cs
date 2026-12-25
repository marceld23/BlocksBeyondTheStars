// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Source guards for the player's photo camera: the photo is the frame the player saw, without the HUD. The classes need
/// Unity and URP and cannot load here.
/// </summary>
public sealed class PhotoCameraWiringTests
{
    private static string Read(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    /// <summary>URP keeps passes of one event in the order they were enqueued. The copy has the visor's event and must be the
    /// earlier one, or the HUD is in every photo: its class subscribes before the first scene, the visor when it engages.</summary>
    [Fact]
    public void TheCopy_IsMadeBeforeTheVisorLaysTheHudOverThePicture()
    {
        string grab = Read("CameraFrameGrab.cs");
        Assert.Contains("[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]", grab);
        Assert.Contains("renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;", grab);

        string visor = Read("VisorUrpCompositor.cs");
        Assert.Contains("renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing", visor);
        Assert.Contains("RenderPipelineManager.beginCameraRendering += OnBeginCamera;", visor);
        Assert.DoesNotContain("RuntimeInitializeOnLoadMethod", visor);
    }

    /// <summary>The hand and the block frame are drawn by the view camera itself, so they hide for the photo — and come back, also
    /// when the world goes away under it.</summary>
    [Fact]
    public void TheHandAndTheBlockFrame_StepAsideAndComeBack()
    {
        string tool = Read("CameraTool.cs");
        int aside = tool.IndexOf("StepAside(true);", StringComparison.Ordinal);
        int wait = tool.IndexOf("yield return null;", StringComparison.Ordinal);
        int grab = tool.IndexOf("yield return GrabOwnFrame(", StringComparison.Ordinal);
        Assert.True(aside > 0 && wait > aside && grab > wait);
        Assert.Contains("Game.CaptureCleanView = aside || _cleanBefore;", tool);
        Assert.Contains("CameraFrameGrab.Disarm(); // the world went away under a photo", tool);
        Assert.Contains("Game.CaptureCleanView", Read("Viewmodel.cs"));
        Assert.Contains("Game.CaptureCleanView", Read("MiningFx.cs"));
    }

    /// <summary>The browser, and a frame the view camera did not draw, still give a photo.</summary>
    [Fact]
    public void WithoutACopy_ACloneOfTheViewIsRendered()
    {
        string tool = Read("CameraTool.cs");
        Assert.Contains("GrabsOwnFrame => Application.platform != RuntimePlatform.WebGLPlayer;", tool);
        Assert.Contains("if (shot == null && Source != null)", tool);
        Assert.Contains("UrpCameraClone.Sync(Source, cam,", tool);
        Assert.Equal(2, tool.Split("GpuReadback.ReadInto(rt, TextureFormat.RGB24, done)").Length - 1);
    }
}
