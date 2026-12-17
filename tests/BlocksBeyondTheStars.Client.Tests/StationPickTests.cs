// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Which ship station the crosshair picks (<see cref="StationPick"/>) and which stations get their free-standing decor
/// (<see cref="StationDecorForms.HasRoomAbove"/>), #4434: the Guardian drone's three stations stand in one column on its
/// front wall — medbay, cockpit and cargo at x = 1, z = 3, y = 1..3 — and every other ship keeps its stations on the cabin
/// floor and must pick exactly as before.
/// </summary>
public sealed class StationPickTests
{
    private static NetShipStation At(string type, int x, int y, int z) => new() { Type = type, X = x + 0.5f, Y = y, Z = z + 0.5f };

    /// <summary>The Guardian drone's column (ship_guardian_drone.json, origin 0).</summary>
    private static readonly NetShipStation[] Column =
    {
        At("medbay", 1, 1, 3),
        At("cockpit", 1, 2, 3),
        At("cargo", 1, 3, 3),
    };

    /// <summary>A floor layout with neighbours side by side and corner to corner (the scout's row and two more).</summary>
    private static readonly NetShipStation[] Floor =
    {
        At("cargo", 1, 1, 3),
        At("cockpit", 2, 1, 3),
        At("medbay", 3, 1, 3),
        At("workshop", 2, 1, 1),
        At("console", 3, 1, 2),
    };

    /// <summary>The rule before #4434: the station nearest the hit point within 1.6, to its floor centre.</summary>
    private static string OldLooked(IEnumerable<NetShipStation> stations, float px, float py, float pz)
    {
        string best = string.Empty;
        float bestSq = 1.6f * 1.6f;
        foreach (var s in stations)
        {
            float dx = s.X - px, dy = s.Y - py, dz = s.Z - pz;
            float d = dx * dx + dy * dy + dz * dz;
            if (d < bestSq)
            {
                bestSq = d;
                best = s.Type;
            }
        }

        return best;
    }

    private static string Looked(IReadOnlyList<NetShipStation> stations, float px, float py, float pz, float nx, float ny, float nz)
        => StationPick.Looked(stations, px, py, pz, nx, ny, nz, circumference: 0)?.Type ?? string.Empty;

    [Theory]
    [InlineData(1.05f, "medbay")]
    [InlineData(1.5f, "medbay")]
    [InlineData(1.95f, "medbay")]
    [InlineData(2.05f, "cockpit")]
    [InlineData(2.5f, "cockpit")]
    [InlineData(2.95f, "cockpit")]
    [InlineData(3.05f, "cargo")]
    [InlineData(3.5f, "cargo")]
    [InlineData(3.95f, "cargo")]
    public void InAStackedColumn_TheBlockInTheCrosshairWins(float height, string expected)
    {
        // From the standing cell (1, 1, 2) the pilot looks along +Z at the column's face z = 3 (its normal toward them, −Z).
        Assert.Equal(expected, Looked(Column, 1.4f, height, 3f, 0f, 0f, -1f));
    }

    [Fact]
    public void InAStackedColumn_TheOldRuleTookTheUpperHalfOfABlockForTheStationAbove()
    {
        // The bug the cell rule fixes: the upper half of the cockpit's block is nearer the cargo's floor centre.
        Assert.Equal("cargo", OldLooked(Column, 1.5f, 2.7f, 3f));
        Assert.Equal("cockpit", Looked(Column, 1.5f, 2.7f, 3f, 0f, 0f, -1f));
    }

    [Fact]
    public void AHitBesideEveryStationBlock_FallsBackToTheNearestStation()
    {
        // The floor in front of the column (cell (1, 0, 2), its top face): no station block, the medbay is nearest.
        Assert.Equal("medbay", Looked(Column, 1.5f, 1f, 2.6f, 0f, 1f, 0f));

        // Far from every station: nothing.
        Assert.Equal(string.Empty, Looked(Column, 8.5f, 1f, 8.5f, 0f, 1f, 0f));
    }

    [Fact]
    public void OnAFloorLayout_EveryHit_PicksWhatTheOldRulePicked()
    {
        // Every face a ray can reach of every cell around the stations, hit at points off the cell edges (an exact tie
        // between two stations may go either way under either rule).
        var faces = new (int Nx, int Ny, int Nz)[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) };
        var rng = new Random(4434);
        int compared = 0, onStations = 0;
        for (int x = 0; x <= 5; x++)
        {
            for (int y = 0; y <= 3; y++)
            {
                for (int z = 0; z <= 5; z++)
                {
                    foreach (var (nx, ny, nz) in faces)
                    {
                        if (StationPick.At(Floor, x + nx, y + ny, z + nz, 0) != null)
                        {
                            continue; // a face against a station block is hidden — no ray hits it
                        }

                        for (int i = 0; i < 6; i++)
                        {
                            float u = 0.03f + (0.94f * (float)rng.NextDouble());
                            float v = 0.03f + (0.94f * (float)rng.NextDouble());
                            var (px, py, pz) = FacePoint(x, y, z, nx, ny, nz, u, v);
                            string old = OldLooked(Floor, px, py, pz);
                            string now = Looked(Floor, px, py, pz, nx, ny, nz);
                            Assert.True(old == now, $"hit ({px}, {py}, {pz}) on cell ({x}, {y}, {z}) face ({nx}, {ny}, {nz}): was '{old}', now '{now}'");
                            compared++;
                            if (StationPick.At(Floor, x, y, z, 0) != null)
                            {
                                onStations++;
                            }
                        }
                    }
                }
            }
        }

        Assert.True(onStations > 100 && compared > 1000, $"{onStations} hits on station blocks of {compared}");
    }

    /// <summary>A point on the face of cell (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) whose outward
    /// normal is (<paramref name="nx"/>, <paramref name="ny"/>, <paramref name="nz"/>), at (<paramref name="u"/>,
    /// <paramref name="v"/>) across it.</summary>
    private static (float X, float Y, float Z) FacePoint(int x, int y, int z, int nx, int ny, int nz, float u, float v)
    {
        float fx = nx != 0 ? (nx > 0 ? 1f : 0f) : u;
        float fy = ny != 0 ? (ny > 0 ? 1f : 0f) : (nx != 0 ? u : v);
        float fz = nz != 0 ? (nz > 0 ? 1f : 0f) : v;
        return (x + fx, y + fy, z + fz);
    }

    [Fact]
    public void Nearest_IsTheClosestFloorCentreInRange_TheShortWayRoundTheSeam()
    {
        Assert.Equal("cockpit", StationPick.Nearest(Floor, 2.4f, 1f, 3.4f, 3f, 0)?.Type);
        Assert.Null(StationPick.Nearest(Floor, 20f, 1f, 20f, 3f, 0));

        const int circumference = 1024;
        var seam = new[] { At("medbay", circumference - 1, 1, 10) };
        Assert.Equal("medbay", StationPick.Nearest(seam, 0.2f, 1f, 10.5f, 3f, circumference)?.Type); // across the seam
        Assert.Equal("medbay", StationPick.Looked(seam, 0f, 1.5f, 10.5f, 1f, 0f, 0f, circumference)?.Type); // its east face, past the seam
    }

    // ---------------- the decor needs the cell above ----------------

    [Fact]
    public void InAStackedColumn_OnlyAStationWithAFreeCellAbove_GetsItsDecor()
    {
        static bool Roof(int x, int y, int z) => y >= 4; // the drone's roof row
        Assert.False(StationDecorForms.HasRoomAbove(Column, Column[0], Roof, 0)); // the cockpit's block is above the medbay
        Assert.False(StationDecorForms.HasRoomAbove(Column, Column[1], Roof, 0)); // the cargo's block is above the cockpit
        Assert.False(StationDecorForms.HasRoomAbove(Column, Column[2], Roof, 0)); // the roof is above the cargo
        Assert.False(StationDecorForms.HasRoomAbove(Column, Column[0], null, 0)); // stations count even with no cells known
        Assert.True(StationDecorForms.HasRoomAbove(Column, Column[2], null, 0));  // nothing known above the top one
    }

    [Fact]
    public void OnAFloorLayout_EveryStationKeepsItsDecor()
    {
        static bool Hull(int x, int y, int z) => y <= 0 || y >= 4; // floor and roof
        foreach (var s in Floor)
        {
            Assert.True(StationDecorForms.HasRoomAbove(Floor, s, Hull, 0), s.Type);
        }

        // A solid cell above takes the decor away (a self-built ship with a low ceiling over its helm).
        Assert.False(StationDecorForms.HasRoomAbove(Floor, Floor[1], (x, y, z) => x == 2 && y == 2 && z == 3, 0));
    }
}
