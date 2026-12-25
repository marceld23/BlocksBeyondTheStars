// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The arm painting as cloth (<see cref="HandCloth"/>): flecks calm down, what the player drew stays.</summary>
public sealed class HandClothTests
{
    private const int Face = 32, Width = (4 * Face) + 4, Height = 2 * Face;

    private static readonly byte[] White = { 240, 240, 236 }, Pale = { 198, 198, 204 }, Red = { 196, 60, 50 }, Green = { 48, 110, 56 };

    private static byte[] Painting(byte[] ground)
    {
        var dots = new byte[Width * Height * 4];
        for (int i = 0; i < Width * Height; i++)
        {
            Dot(dots, i % Width, i / Width, ground);
        }

        return dots;
    }

    private static void Dot(byte[] dots, int x, int y, byte[] colour)
    {
        int at = ((y * Width) + x) * 4;
        colour.CopyTo(dots, at);
        dots[at + 3] = 255;
    }

    /// <summary>The cloth's mean colour over one dot of the painting: the threads cancel out there.</summary>
    private static double[] Seen(byte[] cloth, int x, int y)
    {
        var sum = new double[3];
        for (int v = 0; v < HandCloth.Scale; v++)
        {
            for (int u = 0; u < HandCloth.Scale; u++)
            {
                int at = ((((y * HandCloth.Scale) + v) * Width * HandCloth.Scale) + (x * HandCloth.Scale) + u) * 4;
                for (int k = 0; k < 3; k++)
                {
                    sum[k] += cloth[at + k] / (double)(HandCloth.Scale * HandCloth.Scale);
                }
            }
        }

        return sum;
    }

    private static double Apart(double[] a, byte[] b) => Math.Max(Math.Abs(a[0] - b[0]), Math.Max(Math.Abs(a[1] - b[1]), Math.Abs(a[2] - b[2])));

    [Fact]
    public void AGreyFleckOnFur_SinksIn()
    {
        var dots = Painting(White);
        Dot(dots, 10, 10, Pale);
        Dot(dots, 10, 11, Pale);
        var cloth = HandCloth.Weave(dots, Width, Height, Face);
        Assert.Equal(Width * Height * 4 * HandCloth.Scale * HandCloth.Scale, cloth.Length);
        Assert.InRange(Apart(Seen(cloth, 10, 10), White), 2.0, 16.0); // 42 apart in the painting: a hint of it stays
    }

    [Fact]
    public void WhatThePlayerDrew_KeepsItsColour()
    {
        var dots = Painting(Green);
        for (int y = 4; y < 20; y++)
        {
            Dot(dots, 15, y, Red); // a line one dot wide
            for (int x = 40; x < 46; x++)
            {
                Dot(dots, x, y, White); // a wide stripe on the next side
            }
        }

        Dot(dots, 25, 25, Red); // a single button
        var cloth = HandCloth.Weave(dots, Width, Height, Face);
        Assert.InRange(Apart(Seen(cloth, 42, 10), White), 0.0, 2.0);
        Assert.InRange(Apart(Seen(cloth, 5, 5), Green), 0.0, 2.0);
        Assert.InRange(Apart(Seen(cloth, 15, 10), Red), 0.0, 30.0); // 148 from the green: only its edges are softer
        Assert.InRange(Apart(Seen(cloth, 25, 25), Red), 0.0, 60.0);
    }

    [Fact]
    public void NoSideTakesColourFromItsNeighbour()
    {
        var dots = Painting(Green);
        for (int y = 0; y < Height; y++)
        {
            for (int x = Face; x < 2 * Face; x++)
            {
                Dot(dots, x, y, Red);
            }
        }

        var cloth = HandCloth.Weave(dots, Width, Height, Face);
        Assert.InRange(Apart(Seen(cloth, Face - 1, 3), Green), 0.0, 2.0);
        Assert.InRange(Apart(Seen(cloth, Face, 3), Red), 0.0, 2.0);
    }
}
