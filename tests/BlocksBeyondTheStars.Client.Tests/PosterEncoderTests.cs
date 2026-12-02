// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Posters;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4140 — a camera photo becomes a poster picture (<see cref="PosterEncoder"/>) and back (<see cref="PosterDecoder"/>):
/// the exact wire size for every poster size, a palette of exactly 32 colours, an image with two colours stays two
/// colours, the centre crop, the row order Unity hands over, and the same text for the same photo every time.
/// </summary>
public sealed class PosterEncoderTests
{
    private const int Red = 0xFF0000, Green = 0x00FF00, Blue = 0x0000FF, White = 0xFFFFFF, Black = 0x000000;

    /// <summary>A top-down RGB(A) image whose pixel (x, y from the top) is <paramref name="colour"/>(x, y).</summary>
    private static byte[] Image(int width, int height, int bpp, Func<int, int, int> colour)
    {
        var bytes = new byte[width * height * bpp];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int c = colour(x, y), p = ((y * width) + x) * bpp;
                bytes[p] = (byte)(c >> 16);
                bytes[p + 1] = (byte)(c >> 8);
                bytes[p + 2] = (byte)c;
                if (bpp == 4)
                {
                    bytes[p + 3] = 255;
                }
            }
        }

        return bytes;
    }

    private static int[] Palette(PosterPicture p)
    {
        Assert.True(PosterDecoder.TryParsePalette(p.Palette, out int[] colours));
        return colours;
    }

    /// <summary>The colour of picture pixel (x, y from the top).</summary>
    private static int PixelColour(PosterPicture p, int x, int y)
        => Palette(p)[PosterPalette.SymbolValue(p.Pixels[(y * p.W * PosterFormat.CellPixels) + x])];

    [Fact]
    public void EverySize_GivesAValidPictureOfExactlyItsLength_FromAFullHdPhoto()
    {
        var photo = Image(1920, 1080, 3, (x, y) => ((x * 255 / 1919) << 16) | ((y * 255 / 1079) << 8) | ((x + y) & 0xFF));
        foreach (var (w, h) in PosterFormat.Sizes)
        {
            var p = PosterEncoder.Encode(photo, 1920, 1080, 3, bottomUp: true, w, h);
            Assert.Equal(w, p.W);
            Assert.Equal(h, p.H);
            Assert.Equal(PosterFormat.PaletteChars, p.Palette.Length);
            Assert.Equal(PosterFormat.PixelCount(w, h), p.Pixels.Length);
            Assert.True(PosterFormat.IsValid(w, h, p.Palette, p.Pixels));
        }
    }

    [Fact]
    public void AColourfulPhoto_UsesAllThirtyTwoPaletteColours()
    {
        var photo = Image(256, 256, 3, (x, y) => (x << 16) | (y << 8) | ((x * y) & 0xFF));
        var p = PosterEncoder.Encode(photo, 256, 256, 3, bottomUp: false, 1, 1);

        Assert.Equal(32, Palette(p).Distinct().Count());
        Assert.Equal(32, p.Pixels.Distinct().Count()); // and every one of them is used
    }

    [Fact]
    public void ATwoColourImage_StaysExactlyTwoColours_AndThePaletteIsPaddedWithBlack()
    {
        var photo = Image(128, 64, 3, (x, _) => x < 64 ? Red : Blue);
        var p = PosterEncoder.Encode(photo, 128, 64, 3, bottomUp: false, 2, 1);

        Assert.Equal(2, p.Pixels.Distinct().Count());
        Assert.Equal(Red, PixelColour(p, 0, 0));
        Assert.Equal(Red, PixelColour(p, 63, 63));
        Assert.Equal(Blue, PixelColour(p, 64, 0));
        Assert.Equal(Blue, PixelColour(p, 127, 63));
        int[] palette = Palette(p);
        Assert.Equal(new[] { Red, Blue }.OrderBy(c => c), palette.Take(2).OrderBy(c => c));
        Assert.All(palette.Skip(2), c => Assert.Equal(Black, c));
    }

    [Fact]
    public void AWidePhoto_IsCroppedToItsMiddle_AndATallOneToo()
    {
        // Three square bands side by side: a square poster sees only the middle one.
        var wide = Image(192, 64, 3, (x, _) => x < 64 ? Green : x < 128 ? Red : Blue);
        var p = PosterEncoder.Encode(wide, 192, 64, 3, bottomUp: false, 1, 1);
        Assert.Single(p.Pixels.Distinct());
        Assert.Equal(Red, PixelColour(p, 0, 0));

        var tall = Image(64, 192, 3, (_, y) => y < 64 ? Green : y < 128 ? Red : Blue);
        p = PosterEncoder.Encode(tall, 64, 192, 3, bottomUp: false, 1, 1);
        Assert.Equal(Red, PixelColour(p, 63, 63));

        // A 2 × 1 poster of a 4:1 strip keeps its middle half.
        var strip = Image(256, 64, 3, (x, _) => x < 64 || x >= 192 ? Green : Red);
        p = PosterEncoder.Encode(strip, 256, 64, 3, bottomUp: false, 2, 1);
        Assert.Single(p.Pixels.Distinct());
        Assert.Equal(Red, PixelColour(p, 100, 10));
    }

    [Fact]
    public void TheRowOrder_FollowsTheFlag_SoUnitysBottomUpDataIsNotUpsideDown()
    {
        var topWhite = Image(64, 64, 3, (_, y) => y < 32 ? White : Black); // top-down bytes: the top half white

        var asTopDown = PosterEncoder.Encode(topWhite, 64, 64, 3, bottomUp: false, 1, 1);
        Assert.Equal(White, PixelColour(asTopDown, 5, 0));
        Assert.Equal(Black, PixelColour(asTopDown, 5, 63));

        var asBottomUp = PosterEncoder.Encode(topWhite, 64, 64, 3, bottomUp: true, 1, 1); // the same bytes read as Unity's
        Assert.Equal(Black, PixelColour(asBottomUp, 5, 0));
        Assert.Equal(White, PixelColour(asBottomUp, 5, 63));
    }

    [Fact]
    public void FourBytesPerPixel_GiveTheSamePicture_AsThree()
    {
        Func<int, int, int> colour = (x, y) => ((x * 3) << 16) | ((y * 2) << 8) | ((x ^ y) & 0xFF);
        var rgb = PosterEncoder.Encode(Image(90, 70, 3, colour), 90, 70, 3, bottomUp: true, 2, 2);
        var rgba = PosterEncoder.Encode(Image(90, 70, 4, colour), 90, 70, 4, bottomUp: true, 2, 2);

        Assert.Equal(rgb.Palette, rgba.Palette);
        Assert.Equal(rgb.Pixels, rgba.Pixels);
    }

    [Fact]
    public void TheSamePhoto_AlwaysGivesTheSameText()
    {
        var photo = Image(640, 480, 3, (x, y) => ((x * 7) & 0xFF) << 16 | ((y * 5) & 0xFF) << 8 | ((x * y) & 0xFF));
        var a = PosterEncoder.Encode(photo, 640, 480, 3, bottomUp: true, 3, 2);
        var b = PosterEncoder.Encode(photo, 640, 480, 3, bottomUp: true, 3, 2);

        Assert.Equal(a.Palette, b.Palette);
        Assert.Equal(a.Pixels, b.Pixels);
    }

    [Fact]
    public void ASmallPhoto_IsBlownUp_NotRejected()
    {
        var tiny = Image(4, 4, 3, (x, _) => x < 2 ? Red : Blue);
        var p = PosterEncoder.Encode(tiny, 4, 4, 3, bottomUp: false, 2, 3);

        Assert.True(PosterFormat.IsValid(2, 3, p.Palette, p.Pixels));
        Assert.Equal(2, p.Pixels.Distinct().Count());
    }

    [Fact]
    public void BadInput_IsRefused()
    {
        var photo = Image(64, 64, 3, (_, _) => Red);
        Assert.Throws<ArgumentNullException>(() => PosterEncoder.Encode(null!, 64, 64, 3, false, 1, 1));
        Assert.Throws<ArgumentException>(() => PosterEncoder.Encode(photo, 65, 64, 3, false, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PosterEncoder.Encode(photo, 32, 32, 2, false, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PosterEncoder.Encode(photo, 64, 64, 3, false, 3, 3));
    }

    [Fact]
    public void TheDecoder_IsTheInverse_WithUnitysBottomRowFirst()
    {
        var photo = Image(128, 64, 3, (x, y) => x < 64 ? (y < 32 ? Red : Green) : (y < 32 ? Blue : White));
        var p = PosterEncoder.Encode(photo, 128, 64, 3, bottomUp: false, 2, 1);

        byte[] topDown = PosterDecoder.ToRgba32(p, bottomUp: false)!;
        byte[] bottomUp = PosterDecoder.ToRgba32(p)!;
        Assert.Equal(128 * 64 * 4, topDown.Length);
        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 128; x++)
            {
                int src = ((y * 128) + x) * 3;
                int dst = ((y * 128) + x) * 4;
                Assert.Equal(photo[src], topDown[dst]);
                Assert.Equal(photo[src + 1], topDown[dst + 1]);
                Assert.Equal(photo[src + 2], topDown[dst + 2]);
                Assert.Equal(255, topDown[dst + 3]);

                int flipped = (((63 - y) * 128) + x) * 4;
                Assert.Equal(topDown[dst], bottomUp[flipped]);
            }
        }
    }

    [Fact]
    public void TheDecoder_RefusesWhatIsNoPoster()
    {
        string palette = new string('0', PosterFormat.PaletteChars);
        string pixels = new string('v', PosterFormat.PixelCount(1, 1));
        Assert.NotNull(PosterDecoder.ToRgba32(palette, pixels, 1, 1));
        Assert.Null(PosterDecoder.ToRgba32(palette, pixels, 2, 1));           // wrong length for the size
        Assert.Null(PosterDecoder.ToRgba32(palette, pixels.Replace('v', 'w'), 1, 1)); // outside the alphabet
        Assert.Null(PosterDecoder.ToRgba32(palette.Substring(6), pixels, 1, 1)); // a palette short of one colour
        Assert.False(PosterDecoder.TryParsePalette("zz" + palette.Substring(2), out _));
    }
}
