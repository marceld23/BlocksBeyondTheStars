// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;
using System.Numerics;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client;

/// <summary>
/// What goes on on a star's surface (#4725): its gas storms, its eruptions and the arcs of gas that stand on it — where, how big and
/// how strong at a moment. All of it comes from the star's id, so every pilot sees the same star, and nothing is saved or sent.
/// Everything swells and sinks over many seconds; nothing here may blink. Directions are in the star's own frame (y = its axis);
/// the shader (<c>StarSurface.hlsl</c>) draws the gas between them and turns it by the same <see cref="TurnRate"/>.
/// </summary>
public sealed class StarWeather
{
    public const int MaxStorms = 6, BurstCount = 3, ArcCount = 5;

    /// <summary>How many arcs stand on a star all round. Most of them are on its far side or lie flat before the disc; of those that
    /// stand on the edge the shader draws up to <see cref="ArcCount"/> (<see cref="Strongest"/>).</summary>
    public const int ArcSites = 16;

    /// <summary>How long gas is followed along its band before it is taken up anew (<see cref="Shear"/>), seconds.</summary>
    public const float ShearSeconds = 44f;

    private const float TwoPi = MathF.PI * 2f;

    private readonly string _id;
    private readonly Storm[] _storms;
    private readonly Site[] _bursts = new Site[BurstCount], _arcs = new Site[ArcSites];

    public StarWeather(string? starId)
    {
        _id = starId ?? string.Empty;
        _storms = new Storm[4 + StableHashing.Index(Key("storms"), MaxStorms - 3)]; // 4 to 6
        for (int i = 0; i < _storms.Length; i++)
        {
            _storms[i] = Roll(i);
        }

        for (int i = 0; i < BurstCount; i++)
        {
            _bursts[i] = new Site(this, "burst" + Text(i), 26f, 18f);
        }

        for (int i = 0; i < ArcSites; i++)
        {
            _arcs[i] = new Site(this, "arc" + Text(i), 60f, 40f);
        }
    }

    /// <summary>One storm: a whirl that travels with its band.</summary>
    public readonly struct Storm
    {
        public Storm(float latitude, float longitude, float size, float strength, float turn, float wind)
            => (Latitude, Longitude, Size, Strength, Turn, Wind) = (latitude, longitude, size, strength, turn, wind);

        public float Latitude { get; }

        public float Longitude { get; }

        /// <summary>Its radius on a ball of radius 1.</summary>
        public float Size { get; }

        /// <summary>Above 0 brighter than the gas around it, below 0 darker.</summary>
        public float Strength { get; }

        /// <summary>How fast its arms turn, radians a second; the two halves of a star turn them opposite ways.</summary>
        public float Turn { get; }

        /// <summary>How far its arms are wound up from the edge to the eye, radians.</summary>
        public float Wind { get; }
    }

    public int StormCount => _storms.Length;

    public Storm StormAt(int index) => _storms[index];

    /// <summary>How fast the gas at a latitude (its sine) turns against the ball, radians a second: fast at the equator, backward
    /// near the poles, and in bands between. The shader has the same line.</summary>
    public static float TurnRate(float sine) => 0.012f * (0.6f - (1.1f * sine * sine) + (0.3f * MathF.Sin(11f * sine)));

    /// <summary>The direction to a latitude and longitude, and the ways east and north from there.</summary>
    public static (Vector3 At, Vector3 East, Vector3 North) Frame(float latitude, float longitude)
    {
        float cl = MathF.Cos(latitude), sl = MathF.Sin(latitude), co = MathF.Cos(longitude), so = MathF.Sin(longitude);
        return (new Vector3(cl * co, sl, cl * so), new Vector3(-so, 0f, co), new Vector3(-sl * co, cl, -sl * so));
    }

    /// <summary>A storm at a moment: where it is, and by how much its arms have turned and are wound. They wind up and loosen again
    /// slowly, by a quarter.</summary>
    public (Vector3 At, Vector3 East, Vector3 North, float Turned, float Wind) StormNow(int index, double seconds)
    {
        var s = _storms[index];
        var (at, east, north) = Frame(s.Latitude, Turned(s.Longitude, TurnRate(MathF.Sin(s.Latitude)), seconds));
        float wind = s.Wind * (1f + (0.25f * MathF.Sin(Turned(s.Longitude * 3f, 0.045f, seconds))));
        return (at, east, north, Turned(0f, s.Turn, seconds), wind);
    }

    /// <summary>An eruption at a moment: its place and how strong it is, 0 to 1. Each one swells and sinks for 20 seconds and more,
    /// then the next comes up somewhere else.</summary>
    public (Vector3 At, float Strength) BurstNow(int slot, double seconds)
    {
        var site = _bursts[slot].At(seconds, this);
        return (site.Foot, Swell(site.Age / 0.8f) * (0.6f + (0.4f * site.Roll)));
    }

    /// <summary>An arc of gas at a moment: its foot, the way it stretches along the surface, its height as a share of the ball's
    /// radius and how strong it is. It grows out of the surface and falls back over a minute and more.</summary>
    public (Vector3 At, Vector3 Along, float Height, float Strength) ArcNow(int slot, double seconds)
    {
        var site = _arcs[slot].At(seconds, this);
        float swell = Swell(site.Age / 0.85f);
        return (site.Foot, site.Along, (0.18f + (0.24f * site.Roll)) * (0.35f + (0.65f * swell)), swell);
    }

    /// <summary>
    /// Picks the strongest of all arcs. Each shows only by as much as it stands out from the strongest one left out, so none comes or
    /// goes at once when they change places.
    /// </summary>
    /// <param name="seen">How strongly each arc would show, 0 to 1.</param>
    /// <param name="best">Takes the arcs' numbers, the strongest first.</param>
    /// <param name="shown">Takes how strongly each of them shows.</param>
    /// <returns>How many there are.</returns>
    public static int Strongest(ReadOnlySpan<float> seen, Span<int> best, Span<float> shown)
    {
        int count = 0;
        float below = 1f, left = 0f;
        int last = -1;
        while (true)
        {
            int next = -1;
            for (int i = 0; i < seen.Length; i++)
            {
                bool after = seen[i] < below || (seen[i] == below && i > last); // equals in their order
                if (seen[i] > 0f && after && (next < 0 || seen[i] > seen[next]))
                {
                    next = i;
                }
            }

            if (next < 0 || count == best.Length)
            {
                left = next < 0 ? 0f : seen[next];
                break;
            }

            (best[count], below, last) = (next, seen[next], next);
            count++;
        }

        for (int i = 0; i < count; i++)
        {
            float strength = seen[best[i]];
            shown[i] = strength * Math.Clamp((strength - left) / 0.12f, 0f, 1f);
        }

        return count;
    }

    /// <summary>
    /// Bands that turn at different speeds would draw every pattern out into threads. So the gas is drawn twice, each time
    /// followed for <see cref="ShearSeconds"/> from its own start, half a turn apart, and the one that starts anew is not seen then.
    /// </summary>
    /// <returns>How long the first and the second have been followed, from their middle on, and how much of the first shows.</returns>
    public static (float First, float Second, float Weight) Shear(double seconds)
    {
        float a = Fraction(seconds / ShearSeconds), b = Fraction((seconds / ShearSeconds) + 0.5);
        return ((a - 0.5f) * ShearSeconds, (b - 0.5f) * ShearSeconds, 1f - MathF.Abs((2f * a) - 1f));
    }

    private Storm Roll(int i)
    {
        // Spread over both halves and all round, each a golden angle on from the one before: so the first three alone (Low and the browser
        // draw no more) face every side as well. Between the equator and the middle latitudes, where a pilot has them before the eye.
        string key = "storm" + Text(i);
        float side = i % 2 == 0 ? 1f : -1f;
        float latitude = side * (0.10f + (0.46f * Unit(key + "a")));
        float longitude = TwoPi * Fraction((i * 0.382) + (0.14 * Unit(key + "o")));
        bool bright = i == 0 || (i > 1 && Unit(key + "b") < 0.6f); // one of each at least
        float strength = (0.75f + (0.25f * Unit(key + "s"))) * (bright ? 1f : -1f);
        float turn = side * (0.05f + (0.05f * Unit(key + "t")));
        return new Storm(latitude, longitude, 0.26f + (0.20f * Unit(key + "r")), strength, turn, 3.2f + (2.2f * Unit(key + "w")));
    }

    /// <summary>A slot whose eruptions or arcs come one after the other. The place is rolled once for each and kept: this is asked
    /// every frame.</summary>
    private sealed class Site
    {
        private readonly string _key;
        private readonly double _period, _start;
        private long _round = long.MinValue;

        public Site(StarWeather star, string key, float seconds, float more)
        {
            _key = key;
            _period = seconds + (more * star.Unit(key + "p"));
            _start = star.Unit(key + "q");
        }

        public Vector3 Foot { get; private set; }

        public Vector3 Along { get; private set; }

        public float Roll { get; private set; }

        /// <summary>How far the one of the moment is through its time, 0 to 1.</summary>
        public float Age { get; private set; }

        public Site At(double seconds, StarWeather star)
        {
            double at = (seconds / _period) + _start, round = Math.Floor(at);
            Age = (float)(at - round);
            if ((long)round != _round)
            {
                _round = (long)round;
                string key = _key + ":" + Text(_round);
                var (foot, east, north) = Frame((star.Unit(key + "a") - 0.5f) * 2.2f, star.Unit(key + "o") * TwoPi);
                float turn = star.Unit(key + "t") * TwoPi;
                Foot = foot;
                Along = (east * MathF.Cos(turn)) + (north * MathF.Sin(turn));
                Roll = star.Unit(key + "s");
            }

            return this;
        }
    }

    /// <summary>0 at both ends, 1 in the middle, without a corner; 0 beyond.</summary>
    private static float Swell(float age)
    {
        if (age <= 0f || age >= 1f)
        {
            return 0f;
        }

        float s = MathF.Sin(MathF.PI * age);
        return s * s;
    }

    /// <summary><paramref name="start"/> plus the way made since, held inside one turn: the clock may run for hours.</summary>
    private static float Turned(float start, float rate, double seconds) => (float)((start + (rate * seconds)) % (Math.PI * 2.0));

    private static float Fraction(double x) => (float)(x - Math.Floor(x));

    private static string Text(long n) => n.ToString(CultureInfo.InvariantCulture);

    private ulong Key(string what) => StableHashing.Mixed("star-face:" + _id + ":" + what);

    private float Unit(string what) => (float)StableHashing.Unit(Key(what));
}
