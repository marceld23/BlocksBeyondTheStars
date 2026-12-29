// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The parked-vehicle "player enclosed" test (#1669) against the real hull numbers: a capsule touching the
/// hull from any of the four sides is NOT enclosed (the collider stays on — blocked), feet on top of the hull
/// are NOT enclosed (you stand on it), and a player really inside the hull IS (so they can walk out).
/// </summary>
public sealed class VehicleHullTests
{
    // SpeederView.MeshOffset / BoatMeshOffset: the hull's min corner relative to the vehicle root.
    private const float SpeederOffX = -1.5f, SpeederOffY = -0.2f, SpeederOffZ = -2.5f;
    private const float BoatOffX = -1.5f, BoatOffY = -0.8f, BoatOffZ = -2.5f;
    private const float R = VehicleHull.PlayerRadius;

    [Theory]
    [InlineData(SpeederOffX, SpeederOffY, SpeederOffZ)]
    [InlineData(BoatOffX, BoatOffY, BoatOffZ)]
    public void TouchingTheHullFromOutside_IsNotEnclosed_OnAllFourSides(float ox, float oy, float oz)
    {
        float feet = oy + 0.2f; // standing on the ground the hull rests on
        float midX = ox + VehicleHull.Width / 2f, midZ = oz + VehicleHull.Length / 2f;

        Assert.False(VehicleHull.Encloses(ox - R, feet, midZ, ox, oy, oz));                       // −x side
        Assert.False(VehicleHull.Encloses(ox + VehicleHull.Width + R, feet, midZ, ox, oy, oz));   // +x side
        Assert.False(VehicleHull.Encloses(midX, feet, oz - R, ox, oy, oz));                       // −z (stern)
        Assert.False(VehicleHull.Encloses(midX, feet, oz + VehicleHull.Length + R, ox, oy, oz));  // +z (bow)
    }

    [Theory]
    [InlineData(SpeederOffX, SpeederOffY, SpeederOffZ)]
    [InlineData(BoatOffX, BoatOffY, BoatOffZ)]
    public void StandingOnTheHull_IsNotEnclosed(float ox, float oy, float oz)
    {
        float top = oy + VehicleHull.Height;
        Assert.False(VehicleHull.Encloses(ox + 1.5f, top, oz + 2.5f, ox, oy, oz));
        Assert.False(VehicleHull.Encloses(ox + 1.5f, top + 0.05f, oz + 2.5f, ox, oy, oz));
    }

    [Theory]
    [InlineData(SpeederOffX, SpeederOffY, SpeederOffZ)]
    [InlineData(BoatOffX, BoatOffY, BoatOffZ)]
    public void InsideTheHull_IsEnclosed(float ox, float oy, float oz)
    {
        Assert.True(VehicleHull.Encloses(0f, 0f, 0f, ox, oy, oz));                       // the seat (the root)
        Assert.True(VehicleHull.Encloses(ox + 1.5f, oy + 1f, oz + 2.5f, ox, oy, oz));   // standing on the hull floor
        Assert.True(VehicleHull.Encloses(ox + R + 0.05f, oy, oz + R + 0.05f, ox, oy, oz)); // just inside a corner
    }

    [Fact]
    public void TheOldRootCentredBox_WouldHaveLetTheSternThrough_TheNewOneDoesNot()
    {
        // The regression itself: the −z contact point (z = −2.85) lay inside the old |z| < 3.1 box.
        Assert.False(VehicleHull.Encloses(0.5f, 0f, SpeederOffZ - R, SpeederOffX, SpeederOffY, SpeederOffZ));
    }

    /// <summary>#4771: the middle of the box is over the root, so the driver stands in the middle of the seat's cell (1, _, 2); before, on
    /// that cell's corner. The view takes these numbers for the standard vehicles and for the workshop's designs.</summary>
    [Fact]
    public void TheDriver_StandsInTheMiddleOfTheSeatsCell()
    {
        Assert.Equal((SpeederOffX, SpeederOffZ), (VehicleHull.OffsetX, VehicleHull.OffsetZ));
        Assert.Equal((SpeederOffY, BoatOffY), (VehicleHull.SpeederOffsetY, VehicleHull.BoatOffsetY));
        Assert.Equal((1.5f, 2.5f), (-VehicleHull.OffsetX, -VehicleHull.OffsetZ));
        string view = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "client", "Assets", "BlocksBeyondTheStars", "Scripts", "SpeederView.cs"));
        Assert.Contains("MeshOffset = new Vector3(VehicleHull.OffsetX, VehicleHull.SpeederOffsetY, VehicleHull.OffsetZ);", view, StringComparison.Ordinal);
        Assert.Contains("BoatMeshOffset = new Vector3(VehicleHull.OffsetX, VehicleHull.BoatOffsetY, VehicleHull.OffsetZ);", view, StringComparison.Ordinal);
        Assert.Contains("EngineGlows = { new Vector3(-1f, 0.45f, -2.45f), new Vector3(1f, 0.45f, -2.45f) };", view, StringComparison.Ordinal);
    }

    /// <summary>#4771: the server unfolds a speeder with its middle 2.5 blocks ahead, so the stern plane goes through the player who set
    /// it up. The hull must not turn solid around them, and must not wait a step longer than that.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AVehicleUnfoldedOnThePlayer_TurnsSolidOnlyWhenTheyAreClearOfIt(bool standard)
    {
        var cells = standard ? VehicleBlocksTests.Cells("speeder") : null; // a workshop design is judged by its box
        float height = standard ? VehicleHull.Height : VehicleHull.DesignHeight;
        bool Solid(bool now, float x, float z) => VehicleHull.IsSolidFor(now, cells, x, 0f, z, SpeederOffX, SpeederOffY, SpeederOffZ, height);

        Assert.False(Solid(false, 0f, -2.5f));                         // where the player stands when it unfolds
        Assert.False(Solid(false, 0f, SpeederOffZ - R + 0.02f));       // still touching the stern
        Assert.True(Solid(false, 0f, SpeederOffZ - R - 0.01f));        // clear of it
        Assert.True(Solid(false, SpeederOffX - R - 0.01f, 0f));        // the driver, put down beside it
        Assert.True(Solid(true, 0f, SpeederOffZ - R + 0.02f));         // from then on pressing against it changes nothing
        Assert.False(Solid(true, 0f, 0f));                             // left in the seat: may walk out

        string view = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "client", "Assets", "BlocksBeyondTheStars", "Scripts", "SpeederView.cs"));
        Assert.Contains("obj.Solid = !driven && VehicleHull.IsSolidFor(obj.Solid, obj.Cells,", view, StringComparison.Ordinal);
        Assert.Contains("mc.enabled = obj.Solid;", view, StringComparison.Ordinal); // never on before the player's place was looked at
    }

    /// <summary>A vehicle is meshed again with every colour and preset, and Unity never frees a mesh by itself: both go with the object.</summary>
    [Fact]
    public void TheCollidersMesh_IsFreedWithTheVehicle()
    {
        string scripts = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "client", "Assets", "BlocksBeyondTheStars", "Scripts");
        string owner = File.ReadAllText(Path.Combine(scripts, "ShipMeshBuilder.cs"));
        Assert.Contains("Destroy(body.sharedMesh);", owner[owner.IndexOf("class OwnedProceduralMesh", StringComparison.Ordinal)..], StringComparison.Ordinal);
        Assert.Contains("go.AddComponent<OwnedProceduralMesh>();", File.ReadAllText(Path.Combine(scripts, "SpeederView.cs")), StringComparison.Ordinal);
    }

    /// <summary>#4771: the decks are lower than the box. Whoever stands on the nose, on a side deck or on an engine stands on the vehicle;
    /// whoever is left in the driver's place, or has a deck above the feet, is inside and may walk out.</summary>
    [Theory]
    [InlineData("speeder", 1.5f, 4.3f)]
    [InlineData("speeder", 0.6f, 2.5f)]
    [InlineData("speeder", 0.5f, 1.4f)]
    [InlineData("speeder", 0.5f, 0.5f)]
    [InlineData("guardian_speeder", 2.4f, 2.5f)]
    [InlineData("boat", 0.6f, 2.5f)]
    [InlineData("boat", 1.5f, 4.4f)]
    public void StandingOnALowDeck_IsNotEnclosed(string kind, float x, float z)
    {
        var cells = VehicleBlocksTests.Cells(kind);
        float top = VehicleSolids.TopAt(cells, x, z);
        Assert.InRange(top, 0.5f, VehicleHull.Height);
        Assert.True(VehicleHull.StandsOn(cells, x, top + 0.02f, z));
        Assert.False(VehicleHull.StandsOn(cells, x, top - 0.4f, z));
        Assert.False(VehicleHull.StandsOn(cells, 1.5f, kind == "boat" ? 0.8f : 0.2f, 2.5f)); // the driver's place
    }
}
