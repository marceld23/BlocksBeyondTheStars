// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using BlocksBeyondTheStars.Client.Film;
using BlocksBeyondTheStars.Client.Showcase;
using BlocksBeyondTheStars.Shared.Content;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The first-start film (#4769) proved by calculation: nobody looks at every second of it on every screen, so these tests put the ship,
/// the rock, the star and the world of every quarter second into the picture and measure where they stand and how big they are.
/// </summary>
public sealed class IntroFilmTests
{
    private const float Step = 0.25f;

    /// <summary>The middle 4:3 with a little air, and what the black bars leave free of the height.</summary>
    private const float SafeX = 1.31f, SafeY = 1f - (2f * FilmLens.Bars);

    public static IEnumerable<object[]> Shots()
        => IntroFilm.Space.Concat(IntroFilm.Rest).SelectMany(s => new[] { new object[] { s.Id, false }, new object[] { s.Id, true } });

    [Theory]
    [MemberData(nameof(Shots))]
    public void Ship_Rock_And_Star_StayInTheMiddleOfThePicture(string id, bool still)
    {
        foreach (var (shot, t, frame) in Moments(id, still))
        {
            foreach (var corner in Hull(frame))
            {
                Inside(corner, frame, SafeX, SafeY, $"{id} {t:0.00} s ship");
            }

            if (shot.Rock is { } rock)
            {
                Assert.All(Outline(frame, rock, IntroFilm.RockRadius), p => Inside(p, frame, SafeX, SafeY, $"{id} {t:0.00} s rock"));
            }

            if (shot.StarRadius > 0f)
            {
                var star = Star(frame, shot);
                Assert.All(Outline(frame, star.At, star.Radius), p => Inside(p, frame, SafeX, SafeY, $"{id} {t:0.00} s star"));
            }
            else
            {
                Assert.True(Vector3.Dot(frame.Aim, IntroFilm.StarWay) < -0.3f, $"{id} {t:0.00} s: the star must be behind the camera");
            }
        }
    }

    [Theory]
    [InlineData("light", 0f, 0.010f, 0.030f)] // a light among the stars
    [InlineData("light", 5.5f, 0.14f, 0.20f)] // now a ship
    [InlineData("flyby", 0f, 0.05f, 0.14f)]
    [InlineData("flyby", 1.5f, 0.85f, 1.0f)] // it fills half of a wide screen
    [InlineData("star", 0f, 0.12f, 0.155f)]   // small before the star
    [InlineData("star", 4f, 0.12f, 0.155f)]
    [InlineData("sunrise", 0f, 0.15f, 0.26f)]
    [InlineData("sunrise", 5.5f, 0.005f, 0.03f)] // it really flies away
    public void TheShip_HasTheSizeTheShotNeeds(string id, float time, float from, float to)
    {
        var frame = Shot(id).Frame(time, still: false);
        var at = Hull(frame).Select(p => FilmLens.Project(frame, p)).ToList();
        float size = Math.Max(at.Max(p => p.X) - at.Min(p => p.X), at.Max(p => p.Y) - at.Min(p => p.Y)) / 2f; // shares of the height
        Assert.InRange(size, from, to);
    }

    [Theory]
    [MemberData(nameof(Shots))]
    public void NoCamera_IsInsideOrTooCloseToAnything(string id, bool still)
    {
        foreach (var (shot, t, frame) in Moments(id, still))
        {
            Assert.True((frame.Ship - frame.Eye).Length() > 15f, $"{id} {t:0.00} s: the ship is too close");
            if (shot.Rock is { } rock)
            {
                Assert.True((rock - frame.Eye).Length() > IntroFilm.RockRadius * 3f, $"{id} {t:0.00} s: the camera is at the rock");
                Assert.True((rock - frame.Ship).Length() > IntroFilm.RockRadius + IntroFilm.ShipHalf.Length() + 4f, $"{id} {t:0.00} s: the ship hits the rock");
            }

            if (shot.Planet)
            {
                Assert.True(frame.Eye.Length() > IntroFilm.WorldRadius * 1.5f && frame.Ship.Length() > IntroFilm.WorldRadius * 1.1f, $"{id} {t:0.00} s: inside the air");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Shots))]
    public void TheCamera_TurnsCalmly(string id, bool still)
    {
        FilmFrame? before = null;
        foreach (var (_, t, frame) in Moments(id, still))
        {
            if (before is { } b)
            {
                float turned = MathF.Acos(Math.Clamp(Vector3.Dot(b.Aim, frame.Aim), -1f, 1f)) * 180f / MathF.PI / Step;
                Assert.True(turned < (still ? 0.01f : 30f), $"{id} {t:0.00} s turns {turned:0} degrees a second");
                Assert.True(!still || b.Eye == frame.Eye, $"{id}: the standing camera moved");
            }

            before = frame;
        }
    }

    [Fact]
    public void TheRing_IsCrossedOutsideIt_ByCameraAndShip()
    {
        var up = RingUp();
        var track = Moments("sunrise", false).Concat(Moments("rest", false)).ToList();
        foreach (var path in new[] { track.Select(m => m.Frame.Eye).ToList(), track.Select(m => m.Frame.Ship).ToList() })
        {
            Assert.True(Vector3.Dot(path[0], up) < 0f && Vector3.Dot(path[^1], up) > 0f, "the way leads from under the ring to above it");
            for (int i = 1; i < path.Count; i++)
            {
                float a = Vector3.Dot(path[i - 1], up), b = Vector3.Dot(path[i], up);
                if (a * b <= 0f)
                {
                    float off = (path[i] - (up * b)).Length();
                    Assert.True(off > IntroFilm.RingOuter * IntroFilm.WorldRadius * 1.2f, $"through the ring at {off / IntroFilm.WorldRadius:0.00} radii");
                }
            }
        }

        Assert.True(Vector3.Dot(IntroFilm.StarWay, up) > 0.1f, "the side of the ring that is seen in the end lies in the light");
    }

    [Fact]
    public void TheStar_RisesOverTheRim_DuringShot4()
    {
        var shot = Shot("sunrise");
        float Over(float t) => FilmLight.OverRim(shot.Frame(t, false).Eye, IntroFilm.StarWay, IntroFilm.WorldRadius);
        Assert.True(Over(0f) < -shot.StarRadius - 2f, "hidden at first");
        Assert.InRange(Over(shot.Length), 5.5f, 8f); // free of the rim, still close to it
        Assert.True(Over(shot.Length) > shot.StarRadius + 0.8f);
        for (float t = Step; t <= shot.Length; t += Step)
        {
            Assert.True(Over(t) > Over(t - Step));
        }

        float held = FilmLight.OverRim(shot.Frame(0f, true).Eye, IntroFilm.StarWay, IntroFilm.WorldRadius);
        Assert.True(held > shot.StarRadius, "the standing camera shows the risen star");

        float Lit(float t) => FilmLight.Daylight(shot.Frame(t, false).Ship, IntroFilm.StarWay, IntroFilm.WorldRadius);
        Assert.Equal(0f, Lit(0f));
        Assert.Equal(1f, Lit(shot.Length));
        Assert.Equal(1f, FilmLight.Daylight(Vector3.Zero, IntroFilm.StarWay, IntroFilm.WorldRadius));
    }

    [Fact]
    public void Shot3_ShowsTheStormsOfTheStar_AndTheBallIsDrawnWhereverThereIsAStar()
    {
        StarSight Sight(string id)
        {
            var shot = Shot(id);
            var star = Star(shot.Frame(0f, false), shot);
            return new StarSight((star.At - shot.Frame(0f, false).Eye).Length(), star.Radius);
        }

        Assert.True(Sight("star").Storms > 0.95f);
        Assert.Equal(1f, Sight("star").Shown);
        Assert.Equal(1f, Sight("sunrise").Shown);
        Assert.InRange(Shot("star").Lens, 35f, 50f);
    }

    [Fact]
    public void Shot1_ShowsAMovingLightFromTheFirstSecond()
    {
        var shot = Shot("light");
        var start = FilmLens.Project(shot.Frame(0f, false), shot.Frame(0f, false).Ship);
        var later = FilmLens.Project(shot.Frame(1f, false), shot.Frame(1f, false).Ship);
        Assert.True(MathF.Abs(start.X) < 1f && MathF.Abs(start.Y) < SafeY);
        Assert.True(MathF.Abs(later.X - start.X) > 0.08f, "it moves among the stars");

        var (width, strength) = FilmLight.Beacon((shot.Frame(0.5f, false).Ship - shot.Frame(0.5f, false).Eye).Length(), shot.Lens);
        Assert.True(strength > 0.95f);
        Assert.InRange(width / (2f * 1370f * FilmLens.Reach(shot.Lens)), 0.04f, 0.07f);
        Assert.Equal(0f, FilmLight.Beacon(110f, shot.Lens).Strength); // the ship itself takes over only in the last picture
        Assert.Equal(110f, (shot.Frame(shot.Length, false).Ship - shot.Frame(shot.Length, false).Eye).Length(), 0.1f);
        Assert.True(FilmLight.Beacon(440f, shot.Lens).Strength > 0.95f, "a light until it is near");
        Assert.True(IntroFilm.FadeIn < 1f);
    }

    [Fact]
    public void TheShip_CrossesTheSpaceShots_FromTheLeftToTheRight()
    {
        foreach (string id in new[] { "light", "flyby", "star" })
        {
            var shot = Shot(id);
            float X(float t) => FilmLens.Project(shot.Frame(t, false), shot.Frame(t, false).Ship).X;
            Assert.True(X(shot.Length) > X(0f) + 0.3f, id);
        }

        var boost = Shot("flyby").Sounds.Single(s => s.Clip == "ship_boost");
        Assert.InRange(boost.Start, 0.85f, 1.05f); // it swells for half a second and is there as the ship passes
    }

    [Theory]
    [InlineData(0.05f, true, true, false)] // the key that closed the studio logo
    [InlineData(0.1f, true, true, false)]  // also after the longest step the clock takes
    [InlineData(0.2f, true, true, true)]
    [InlineData(0.2f, false, true, false)]
    [InlineData(0.8f, false, true, true)]
    [InlineData(5f, false, false, false)]
    public void Skip_WaitsForTheLogosKeyToGoUp(float open, bool button, bool anything, bool skipped)
        => Assert.Equal(skipped, StartOrder.FilmSkipped(open, button, anything));

    private sealed class Stage : IFilmStage
    {
        public string Breaks { get; init; } = string.Empty;

        public int Left { get; private set; }

        public bool Ready { get; set; }

        public bool Failed { get; set; }

        public bool NeedsDark => true;

        public void Prepare(float seconds) => Ready = Breaks == "prepare" ? throw new InvalidOperationException(Breaks) : true;

        public float Draw(FilmShot shot, float time, FilmFrame frame) => Breaks == "draw" ? throw new InvalidOperationException(Breaks) : 0.5f;

        public void Leave() => Left = Breaks == "leave" ? throw new InvalidOperationException(Breaks) : Left + 1;
    }

    [Theory]
    [InlineData("")]
    [InlineData("prepare")]
    [InlineData("draw")]
    [InlineData("leave")]
    public void ABrokenStage_IsToldOnce_AndNeverHoldsTheFilm(string breaks)
    {
        var told = new List<string>();
        var stage = new Stage { Breaks = breaks };
        var safe = new SafeFilmStage(stage, e => told.Add(e.Message));
        Assert.True(safe.NeedsDark && !safe.Ready && !safe.Failed);
        safe.Prepare(0.02f);
        Assert.Equal(breaks != "prepare", safe.Ready);
        Assert.False(safe.NeedsDark); // ready or broken: either way the picture need not wait
        var shot = Shot("light");
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(breaks is "draw" or "prepare" ? 0f : 0.5f, safe.Draw(shot, 0f, shot.Frame(0f, false)));
        }

        Assert.Equal(breaks is "draw" or "prepare", safe.Failed);
        safe.Leave();
        safe.Leave();
        Assert.Equal(breaks == "leave" ? 0 : 1, stage.Left);
        Assert.Equal(breaks.Length == 0 ? Array.Empty<string>() : new[] { breaks }, told);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Captions_StandLongEnough_AndNeverTwoAtOnce(bool whole)
    {
        if (whole && !IntroFilm.HasSurface)
        {
            return; // the ground is not part of the film yet
        }

        var film = whole ? IntroFilm.Whole : IntroFilm.Short;
        Assert.Equal(new[] { "ui.intro.card1", "ui.intro.card2", "ui.intro.card3" }, film.Captions.Select(c => c.Caption.Key));
        float free = 0f;
        foreach (var (caption, start) in film.Captions)
        {
            Assert.True(caption.Full >= 4f, $"{caption.Key} stands for {caption.Full:0.0} s");
            Assert.True(start >= free, $"{caption.Key} comes before the last one is gone");
            free = start + caption.Length;
        }

        Assert.True(free <= film.Total - IntroFilm.FadeOut + 0.7f, "the last one is read before the picture goes dark");
    }

    [Fact]
    public void Captions_AreShortEnoughToRead()
    {
        foreach (string locale in new[] { "de", "en" })
        {
            var table = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", locale + ".json"))).RootElement;
            foreach (var (caption, _) in IntroFilm.Short.Captions)
            {
                string text = table.GetProperty(caption.Key).GetString()!;
                Assert.True(text.Length / caption.Full < 15f, $"{locale} {caption.Key}: {text.Length} characters in {caption.Full:0.0} s");
            }
        }
    }

    [Fact]
    public void Timeline_CutsOnTheClock_AndBothFilmsShareTheirHead()
    {
        var film = IntroFilm.Short;
        Assert.InRange(film.Total, 18f, 26f);
        Assert.InRange(IntroFilm.Fork, 16f, 20f);
        Assert.Equal((0, 0f), (film.At(-1f).Index, film.At(-1f).Time));
        Assert.Equal(film.Shots.Count - 1, film.At(999f).Index);
        for (int i = 0; i < film.Shots.Count; i++)
        {
            Assert.Equal((i, 0f), (film.At(film.StartOf(i)).Index, film.At(film.StartOf(i)).Time));
        }

        for (int i = 0; i < IntroFilm.Space.Count; i++)
        {
            Assert.Same(film.Shots[i], IntroFilm.Whole.Shots[i]);
            Assert.Equal(film.StartOf(i), IntroFilm.Whole.StartOf(i));
        }

        // The rest goes on where the sunrise ends: no cut, no jump of camera or ship.
        FilmFrame end = Shot("sunrise").Frame(99f, false), on = Shot("rest").Frame(0f, false);
        Assert.Equal((end.Eye, end.Aim, end.Lens, end.Ship), (on.Eye, on.Aim, on.Lens, on.Ship));
        Assert.All(IntroFilm.Surface, s => Assert.Equal(FilmPlace.Surface, s.Place));
    }

    [Fact]
    public void Sounds_AreThere_AndStartNoLoudJump()
    {
        string audio = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "audio");
        foreach (var (sound, start) in IntroFilm.Short.Sounds)
        {
            Assert.True(File.Exists(Path.Combine(audio, sound.Clip + ".mp3")) || File.Exists(Path.Combine(audio, sound.Clip + ".wav"))
                || File.Exists(Path.Combine(audio, sound.Clip + ".ogg")), sound.Clip);
            Assert.True(start >= 0f && start + sound.Length <= IntroFilm.Short.Total);
            Assert.Equal(0f, sound.At(0f).Volume);
            Assert.Equal(0f, sound.At(sound.Length).Volume);
            Assert.All(Enumerable.Range(0, 40), i => Assert.InRange(sound.At(sound.Length * i / 40f).Volume, 0f, 0.45f)); // under the music
        }
    }

    [Theory]
    [InlineData(4f / 3f, 50f)]
    [InlineData(16f / 10f, 50f)]
    [InlineData(21f / 9f, 50f)]
    [InlineData(1f, 63.7f)]
    [InlineData(9f / 16f, 95.7f)]
    public void Lens_KeepsTheMiddleOnEveryScreen(float aspect, float expected)
    {
        float lens = FilmLens.Vertical(50f, aspect);
        Assert.Equal(expected, lens, 0.3f);
        Assert.True(FilmLens.Reach(lens) * aspect >= (FilmLens.Reach(50f) * FilmLens.Safe) - 1e-3f);
    }

    [Fact]
    public void Rock_IsALumpOfRealBlocks_InsideItsBall()
    {
        var rock = FilmRock.Design(TestContent.Shared)!;
        Assert.InRange(rock.Block.Length, 800, 3000);
        Assert.True(rock.Block.Distinct().Count() >= 2);
        Vector3 low = new Vector3(rock.X.Min(), rock.Y.Min(), rock.Z.Min()), high = new Vector3(rock.X.Max() + 1, rock.Y.Max() + 1, rock.Z.Max() + 1);
        var middle = (low + high) / 2f; // the mesher hangs it up here
        for (int i = 0; i < rock.Block.Length; i++)
        {
            Assert.True((new Vector3(rock.X[i] + 0.5f, rock.Y[i] + 0.5f, rock.Z[i] + 0.5f) - middle).Length() <= IntroFilm.RockRadius + 0.5f);
        }

        Assert.Null(FilmRock.Design(null));
    }

    [Fact]
    public void ShipBox_IsTheThunderbolt()
    {
        var ship = ShowcaseMotif.ShipDesign(TestContent.Shared)!;
        var box = new Vector3(ship.X.Max() - ship.X.Min() + 1, ship.Y.Max() - ship.Y.Min() + 1, ship.Z.Max() - ship.Z.Min() + 1);
        Assert.Equal(IntroFilm.ShipHalf * 2f, box);
    }

    [Fact]
    public void Path_GoesThroughItsPoints_AndRestsBeforeAndAfter()
    {
        var path = new FilmPath((0f, Vector3.Zero), (1f, new Vector3(4f, 0f, 0f)), (3f, new Vector3(4f, 6f, 0f)));
        Assert.Equal(Vector3.Zero, path.At(-1f));
        Assert.Equal(4f, path.At(1f).X, 3);
        Assert.Equal(new Vector3(4f, 6f, 0f), path.At(9f));
        Assert.True(path.Way(0f).X > 0.9f && path.Way(9f).Y > 0.9f);
        Assert.Equal(Vector3.UnitZ, new FilmPath((0f, Vector3.One)).Way(0f));
        Assert.Throws<ArgumentException>(() => new FilmPath((1f, Vector3.Zero), (1f, Vector3.One)));
        Assert.Throws<ArgumentException>(() => new FilmPath());
        Assert.Throws<ArgumentException>(() => new FilmTimeline());
    }

    [Fact]
    public void StartOrder_FilmThenTitleOnAComputer_TitleThenFilmInTheBrowser()
    {
        Assert.True(StartOrder.FilmAfterStudio(browser: false, seen: false, capture: false, content: true));
        Assert.False(StartOrder.FilmAfterStudio(false, true, false, true));
        Assert.False(StartOrder.FilmAfterStudio(false, false, true, true));
        Assert.False(StartOrder.FilmAfterStudio(false, false, false, false));
        Assert.False(StartOrder.FilmAfterStudio(true, false, false, true));
        Assert.True(StartOrder.FilmAfterTitle(browser: true, seen: false, capture: false));
        Assert.False(StartOrder.FilmAfterTitle(true, true, false));
        Assert.False(StartOrder.FilmAfterTitle(false, false, false)); // a computer without its data went on to the title: no film after it
        Assert.True(StartOrder.TitleAfterFilm(false));
        Assert.False(StartOrder.TitleAfterFilm(true));
        Assert.Equal(new[] { false, true, true, true }, Enumerable.Range(0, 4).Select(p => StartOrder.WantsSurface(false, p)));
        Assert.False(StartOrder.WantsSurface(true, QualityCalibration.High));
    }

    [Fact]
    public void TheFilm_IsNoYardstickForTheAutomaticPreset()
    {
        var clock = new ShellSampleClock(6f, 15f);
        int Count(int frames, bool film) => Enumerable.Range(0, frames).Count(_ => clock.Take(0.1f, film));
        Assert.Equal(0, Count(50, false));   // studio logo
        Assert.Equal(0, Count(450, true));   // the film only warms the machine up
        Assert.False(clock.Full);
        Assert.InRange(Count(400, false), 148, 152);
        Assert.True(clock.Full);
        Assert.False(clock.Take(0.1f, false));

        var second = new ShellSampleClock(6f, 15f);
        Assert.Equal(0, Enumerable.Range(0, 300).Count(_ => second.Take(0.1f, true)));
        Assert.False(second.Full); // a film alone never gives a verdict
    }

    private static FilmShot Shot(string id) => IntroFilm.Space.Concat(IntroFilm.Rest).Single(s => s.Id == id);

    private static IEnumerable<(FilmShot Shot, float Time, FilmFrame Frame)> Moments(string id, bool still)
    {
        var shot = Shot(id);
        for (float t = 0f; t <= shot.Length + 1e-3f; t += Step)
        {
            yield return (shot, t, shot.Frame(t, still));
        }
    }

    private static void Inside(Vector3 point, in FilmFrame frame, float x, float y, string what)
    {
        var at = FilmLens.Project(frame, point);
        Assert.True(at.Ahead > 1f && MathF.Abs(at.X) <= x && MathF.Abs(at.Y) <= y, $"{what} stands at {at.X:0.00}, {at.Y:0.00} (ahead {at.Ahead:0})");
    }

    /// <summary>The eight corners of the ship's box.</summary>
    private static List<Vector3> Hull(FilmFrame frame)
    {
        var (right, up) = FilmLens.Sides(frame.ShipWay);
        float lean = -frame.Bank * MathF.PI / 180f;
        Vector3 r = (right * MathF.Cos(lean)) + (up * MathF.Sin(lean)), u = (up * MathF.Cos(lean)) - (right * MathF.Sin(lean));
        var corners = new List<Vector3>();
        for (int i = 0; i < 8; i++)
        {
            corners.Add(frame.Ship + (r * IntroFilm.ShipHalf.X * ((i & 1) == 0 ? -1f : 1f)) + (u * IntroFilm.ShipHalf.Y * ((i & 2) == 0 ? -1f : 1f))
                + (frame.ShipWay * IntroFilm.ShipHalf.Z * ((i & 4) == 0 ? -1f : 1f)));
        }

        return corners;
    }

    private static (Vector3 At, float Radius) Star(FilmFrame frame, FilmShot shot)
        => (frame.Eye + (IntroFilm.StarWay * 6000f), 6000f * MathF.Sin(shot.StarRadius * MathF.PI / 180f));

    /// <summary>The ball's outline as the eye sees it.</summary>
    private static IEnumerable<Vector3> Outline(FilmFrame frame, Vector3 middle, float radius)
    {
        Vector3 to = middle - frame.Eye;
        var sight = new StarSight(to.Length(), radius);
        var ahead = Vector3.Normalize(to);
        var (right, up) = FilmLens.Sides(ahead);
        for (int i = 0; i < 24; i++)
        {
            float a = i * MathF.PI / 12f;
            yield return frame.Eye + (ahead * sight.Plane) + (((right * MathF.Cos(a)) + (up * MathF.Sin(a))) * sight.Outline);
        }
    }

    /// <summary>The ring's upward normal in <c>ShowcaseScene.RingPose</c>: 14 degrees toward the camera, 7 to the side.</summary>
    private static Vector3 RingUp()
    {
        const float d = MathF.PI / 180f;
        return new Vector3(-MathF.Sin(7f * d) * MathF.Cos(14f * d), MathF.Cos(7f * d) * MathF.Cos(14f * d), -MathF.Sin(14f * d));
    }
}
