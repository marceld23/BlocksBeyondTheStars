// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Concurrent;
using System.Numerics;
using BlocksBeyondTheStars.Client.Film;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The second half of the first-start film (#4770) proved by calculation, over the whole length of every shot, with the moving and with the
/// held camera, on narrow and on wide screens, in the full and in the small set: the edge of the landscape never shows, the camera never
/// stands in anything, ship and animal are where the shot needs them, the animal looks up in time, and the cloud hides the seam.
/// </summary>
public sealed class IntroFilmGroundTests
{
    private const float Step = 0.5f;

    /// <summary>The middle 4:3 with a little air, and what the black bars leave free of the height (as in <see cref="IntroFilmTests"/>).</summary>
    private const float SafeX = 1.31f, SafeY = 1f - (2f * FilmLens.Bars);

    private static readonly float[] Screens = { 4f / 3f, 16f / 10f, 21f / 9f };

    private static FilmFraming Full => FilmSetTests.Full.Value;

    public static IEnumerable<object[]> Shots()
        => IntroFilm.Surface.SelectMany(s => new[] { new object[] { s.Id, false }, new object[] { s.Id, true } });

    [Theory]
    [MemberData(nameof(Shots))]
    public void TheSetsEdge_IsNeverSeen_AndTheCameraStandsFree(string id, bool still)
    {
        foreach (var (shot, t, frame) in Moments(id, still, Step))
        {
            bool town = FilmViews.HasTown(shot.Id);
            foreach (bool small in new[] { false, true })
            {
                foreach (float screen in Screens)
                {
                    var seen = (small ? FilmSetTests.Small : FilmSetTests.Full).Value.Look(frame, screen, town, columns: 48);
                    string where = $"{id} {t:0.0} s {(still ? "held " : string.Empty)}{(small ? "small" : "full")} {screen:0.00}: {seen}";
                    Assert.True(seen.Inside == FilmCellKind.Air, where);
                    Assert.False(seen.EdgeSeen(small ? FilmViews.SmallReach : FilmViews.Reach), where);
                    Assert.True(seen.Nearest > 1.5f, where);
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Shots))]
    public void TheCamera_TurnsCalmly_AndTheHorizonIsLevel(string id, bool still)
    {
        FilmFrame? before = null;
        foreach (var (_, t, frame) in Moments(id, still, 0.25f))
        {
            Assert.Equal(0f, FilmLens.Sides(frame.Aim).Right.Y, 5); // the picture never leans
            if (before is { } b)
            {
                float turned = MathF.Acos(Math.Clamp(Vector3.Dot(b.Aim, frame.Aim), -1f, 1f)) * 180f / MathF.PI / 0.25f;
                Assert.True(turned < (still ? 0.1f : 30f), $"{id} {t:0.00} s turns {turned:0} degrees a second");
                Assert.True(!still || b.Eye == frame.Eye, $"{id}: the held camera moved");
            }

            before = frame;
        }
    }

    [Theory]
    [InlineData(GroundShots.DescentShot, 1.4f, 1.4f, 3.2f)] // out of the cloud
    [InlineData(GroundShots.ShoreShot, 2.5f, 2.5f, 6.3f)]   // out from behind the leaves
    [InlineData(GroundShots.MeadowShot, 1.6f, 1.6f, 4f)]    // while the animal looks after it
    [InlineData(GroundShots.LandingShot, 0.4f, 2.4f, 5.2f)] // the held camera waits below for it
    public void TheShip_IsWholeAndUnhidden_InTheMiddleOfThePicture(string id, float moving, float held, float to)
    {
        foreach (bool still in new[] { false, true })
        {
            float from = still ? held : moving;
            foreach (var (_, t, frame) in Moments(id, still, 0.2f).Where(m => m.Time >= from && m.Time <= to))
            {
                string where = $"{id} {t:0.0} s{(still ? " held" : string.Empty)}";
                foreach (var corner in Hull(frame))
                {
                    var at = FilmLens.Project(frame, corner);
                    Assert.True(at.Ahead > 1f && MathF.Abs(at.X) <= SafeX && MathF.Abs(at.Y) <= SafeY, $"{where}: at {at.X:0.00}, {at.Y:0.00}");
                }

                var hit = Full.Between(frame.Eye, frame.Ship);
                Assert.True(hit.Kind == FilmCellKind.Air, $"{where}: {hit.Kind} after {hit.Distance:0} blocks hides it");
            }
        }
    }

    [Theory]
    [InlineData(GroundShots.DescentShot, 1.4f, 0.17f, 0.35f)]
    [InlineData(GroundShots.ShoreShot, 2.5f, 0.10f, 0.17f)] // a spark with a trail that is seen to be a ship
    [InlineData(GroundShots.ShoreShot, 6f, 0.10f, 0.17f)]
    [InlineData(GroundShots.MeadowShot, 2.5f, 0.12f, 0.20f)]
    [InlineData(GroundShots.LandingShot, 4f, 0.6f, 0.85f)] // close, and still whole on a narrow screen
    public void TheShip_HasTheSizeTheShotNeeds(string id, float time, float from, float to)
    {
        var frame = Shot(id).Frame(time, still: false);
        var at = Hull(frame).Select(p => FilmLens.Project(frame, p)).ToList();
        Assert.InRange((at.Max(p => p.X) - at.Min(p => p.X)) / 2f, from, to); // shares of the height
    }

    [Fact]
    public void TheShip_CrossesEveryPictureToTheLeft_AndTouchesNothing()
    {
        foreach (var shot in IntroFilm.Surface.Where(s => s.Ship != null))
        {
            float before = float.PositiveInfinity;
            foreach (var (_, t, frame) in Moments(shot.Id, false, 0.1f))
            {
                float x = FilmLens.Project(frame, frame.Ship).X;
                Assert.True(x <= before + 0.01f, $"{shot.Id} {t:0.0} s goes back to the right");
                before = x;

                // On its landing place the sand rises by a block under one edge of the box (FilmSetTests).
                bool lands = shot.Id == GroundShots.LandingShot && t > GroundShots.Touchdown - 0.5f;
                foreach (var point in Body(frame).Where(p => !lands || p.Y > FilmViews.Landing.Y - IntroFilm.ShipHalf.Y + 1.1f))
                {
                    var kind = Full.KindAt(point);
                    Assert.True(kind is FilmCellKind.Air or FilmCellKind.Outside or FilmCellKind.Plant, $"{shot.Id} {t:0.0} s: {kind} at {point}");
                }
            }
        }

        var landing = Shot(GroundShots.LandingShot);
        Assert.Equal(FilmViews.Landing, landing.Frame(GroundShots.Touchdown, false).Ship);
        Assert.Equal(FilmViews.Landing, landing.Frame(landing.Length, false).Ship);
        Assert.True(landing.Length - GroundShots.Touchdown >= 1.5f, "dust and steam need a moment");
        for (float t = 0.1f; t <= GroundShots.Touchdown; t += 0.1f)
        {
            Assert.True(landing.Frame(t, false).Ship.Y <= landing.Frame(t - 0.1f, false).Ship.Y + 1e-3f, $"{t:0.0} s: it only sinks");
        }

        float slow = (landing.Frame(GroundShots.Touchdown, false).Ship - landing.Frame(GroundShots.Touchdown - 0.1f, false).Ship).Length() / 0.1f;
        Assert.True(slow < 6f, $"sets down at {slow:0.0} blocks a second");
    }

    [Fact]
    public void Shore_BeginsBehindLeaves_AndOpensOntoTheSea()
    {
        var shot = Shot(GroundShots.ShoreShot);
        FilmReport At(float t) => Full.Look(shot.Frame(t, false));
        (float Share, float Top) Near(float t)
        {
            var seen = At(t);
            int rows = seen.Hits.Count / seen.Columns;
            var bush = Enumerable.Range(0, seen.Hits.Count).Where(i => seen.Hits[i].Kind == FilmCellKind.Leaves && seen.Hits[i].Distance < 9f).ToList();
            return (bush.Count / (float)seen.Hits.Count, bush.Count == 0 ? -1f : 1f - (((bush[0] / seen.Columns) + 0.5f) * 2f / rows));
        }

        Assert.True(IntroFilm.Whole.StartOf(Index(shot)) < 22f, "the first picture on the ground comes early");

        // The bush stands in the lower part of the picture and sinks out of it in two seconds: its near side has no sun, so more of it is only black.
        Assert.InRange(Near(0f).Share, 0.15f, 0.30f);
        Assert.True(Near(0f).Top < -0.2f, $"its top stands at {Near(0f).Top:0.00}");
        Assert.True(Near(1f).Share < 0.08f, $"after a second it still takes {Near(1f).Share:P0}");
        Assert.Equal(0f, Near(2f).Share);
        var end = At(shot.Length);
        Assert.True(end.Leaves < 0.2f && end.Sky > 0.35f && end.Sea > 0.06f && end.Land > 0.1f, $"{end}");
        Assert.True(shot.Trail > 0f);
    }

    [Fact]
    public void TheAnimal_StandsWhole_InFrontOfTheSea()
    {
        var shot = Shot(GroundShots.MeadowShot);
        Vector3 way = FilmLens.Way(FilmAnimal.Heading, 0f), side = FilmLens.Sides(way).Right;
        foreach (var (_, t, frame) in Moments(shot.Id, false, 1f).Concat(Moments(shot.Id, true, 5f)))
        {
            Vector2 On(float along, float up, float aside = 0f)
            {
                var point = FilmAnimal.At + (way * along) + (Vector3.UnitY * up) + (side * aside);
                var at = FilmLens.Project(frame, point);
                Assert.True(at.Ahead > 3f && MathF.Abs(at.X) < 1f && MathF.Abs(at.Y) < SafeY, $"{t:0.0} s: {along}, {up} stands at {at.X:0.00}, {at.Y:0.00}");
                return new Vector2(at.X, at.Y);
            }

            Vector2 head = On(1.5f, 2.7f), hoof = On(0.7f, 0.05f, 0.3f), rump = On(-1.05f, 1.6f);
            On(1.6f, 0.2f); // the mouth while it grazes
            Assert.InRange((head.Y - hoof.Y) / 2f, 0.35f, 0.5f); // its height, a share of the picture's
            Assert.True(head.X < rump.X, "it looks to the left, the way the ship flies");
            foreach (float up in new[] { 1.2f, 1.9f, 2.7f })
            {
                var hit = Full.Between(frame.Eye, FilmAnimal.At + (Vector3.UnitY * up));
                Assert.True(hit.Kind == FilmCellKind.Air, $"{t:0.0} s: {hit.Kind} hides it at {up}");
            }
        }
    }

    [Fact]
    public void TheAnimal_IsAPeacefulGrassEater_TheGameCanBuild()
    {
        var net = FilmAnimal.Net();
        Assert.True(CreatureStance.Fits(net));
        var traits = BodyTraits.Of(net, feathered: false);
        var build = CreatureStance.BuildFor(traits);
        Assert.Equal((CreatureBuild.Runner, CreatureFootKind.SplitHoof), (build, CreatureStance.FootFor(traits, build)));
        Assert.True(traits.IsPeaceful);
        Assert.Equal("Skittish", net.Temperament); // only a shy one lifts its head at once
        Assert.NotNull(FilmSetTests.Content.Value.GetPlanet(net.LookPlanet));
        Assert.NotEqual(net.Id, FilmAnimal.Net().SpeciesId);
        Assert.NotSame(net, FilmAnimal.Net());
    }

    [Theory]
    [InlineData(60f, 0f)]
    [InlineData(30f, 0.2f)]
    [InlineData(144f, -0.2f)]
    [InlineData(20f, 0f)]
    public void TheAnimal_Grazes_ThenLiftsItsHead_AndLooksAfterTheShip(float rate, float late)
    {
        // The rules the game's own animator asks (CreatureLife), with the ship as what it sees.
        var shot = Shot(GroundShots.MeadowShot);
        int seed = CreatureIdleActs.SeedOf(FilmAnimal.Net().Id);
        var acts = new CreatureIdleActor(seed);
        var gaze = new CreatureAttention(seed);
        int can = CreatureIdleActs.AllowedFor(new CreatureActBody { Head = true, Legs = 4, Tail = true, Ears = true });
        var head = FilmAnimal.At + (FilmLens.Way(FilmAnimal.Heading, 0f) * 1.3f) + (Vector3.UnitY * 2.5f);
        float dt = 1f / rate, clock = 0f, turned = 0f;
        for (float t = late - FilmAnimal.Lead; t < shot.Length; t += dt)
        {
            clock += dt;
            Vector3 to = shot.Frame(Math.Max(t, 0f), false).Ship - head;
            float yaw = (MathF.Atan2(to.X, to.Z) * 180f / MathF.PI) - FilmAnimal.Heading;
            bool sees = FilmAnimal.Sees(shot, t);
            gaze.Step(dt, new CreatureGazeInput
            {
                Seen = sees,
                Awake = true,
                Granted = sees,
                Shy = true,
                Distance = to.Length(),
                YawDeg = yaw,
                PitchDeg = -MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length()) * 180f / MathF.PI,
            });
            acts.Step(dt, new CreatureIdleMoment { Still = true, Free = gaze.Notice <= 0f, Clock = clock, Mood = CreatureMood.Alert, Can = can });
            float graze = acts.Pose().Graze;
            if (t > 0f && t < FilmAnimal.Notices - 0.05f)
            {
                Assert.True(graze > 0.95f, $"{t:0.00} s: its head is down when the shot begins, {graze:0.00}");
            }
            else if (t > FilmAnimal.Notices + 0.7f)
            {
                Assert.True(graze < 0.05f, $"{t:0.00} s: it goes on eating, {graze:0.00}");
                Assert.True(gaze.HeadYaw > 8f, $"{t:0.00} s: it looks {gaze.HeadYaw:0} degrees to the ship at {yaw:0}");
                turned = Math.Max(turned, gaze.HeadYaw);
            }
        }

        Assert.True(turned > 25f, $"it turns its head to the ship: {turned:0}");
        Assert.True(FilmAnimal.Notices + 0.7f < shot.Length - 2f, "there is time to see it");
        Assert.False(FilmAnimal.Awake(Shot(GroundShots.ShoreShot), 0f));
        Assert.True(FilmAnimal.Awake(shot, 0f));
    }

    [Fact]
    public void Landing_StandsBeforeTheLowSun_WithTheEnginesGoingOut()
    {
        var shot = Shot(GroundShots.LandingShot);
        var frame = shot.Frame(GroundShots.Touchdown, false);
        var sun = FilmLens.Project(frame, frame.Eye + (FilmLens.Way(FilmViews.SunriseYaw, 9f) * 1000f));
        Assert.True(MathF.Abs(sun.X) < 1.2f && sun.Y is > 0f and < SafeY, $"the sun stands at {sun.X:0.00}, {sun.Y:0.00}");
        Assert.True(GroundShots.Engines(shot, 0f) > 0.5f);
        Assert.Equal(1f, GroundShots.Engines(shot, GroundShots.Touchdown - 0.01f), 0.05f);
        Assert.Equal(0f, GroundShots.Engines(shot, shot.Length));
        Assert.Equal(0f, GroundShots.Sunk(shot, GroundShots.Touchdown));
        Assert.Equal(0.3f, GroundShots.Sunk(shot, GroundShots.Touchdown + 0.15f), 0.01f); // its weight is seen
        Assert.Equal(0f, GroundShots.Sunk(shot, GroundShots.Touchdown + 0.5f));
        Assert.Equal(0f, GroundShots.Sunk(Shot(GroundShots.MeadowShot), GroundShots.Touchdown + 0.15f));
        Assert.Equal(1f, GroundShots.Engines(Shot(GroundShots.MeadowShot), 1f));
        Assert.Equal(0f, GroundShots.Engines(Shot(FilmViews.TownShot), 1f));
    }

    [Fact]
    public void Meadow_TheShipNeverStandsBeforeTheSun()
    {
        // Its shadow would lie over the whole meadow, and the sun would go out for a moment.
        var shot = Shot(GroundShots.MeadowShot);
        foreach (var (_, t, frame) in Moments(shot.Id, false, 0.1f))
        {
            Vector3 sun = Sun(shot.Daylight!.Hour(t / shot.Length)), to = Vector3.Normalize(frame.Ship - frame.Eye);
            float apart = MathF.Acos(Math.Clamp(Vector3.Dot(sun, to), -1f, 1f)) * 180f / MathF.PI;
            Assert.True(apart > 2.8f, $"{t:0.0} s: {apart:0.0} degrees from the sun");
        }

        // The client's GameLook.SunRotation: the day's circle, tilted by 32 degrees and turned to 160.
        static Vector3 Sun(float hour)
        {
            const float Rad = MathF.PI / 180f;
            float round = ((hour * 360f) - 90f) * Rad, tilt = 32f * Rad, turn = 160f * Rad;
            float x = MathF.Sin(tilt) * MathF.Sin(round), z = MathF.Cos(round);
            return new Vector3(
                -((x * MathF.Cos(turn)) + (z * MathF.Sin(turn))),
                MathF.Cos(tilt) * MathF.Sin(round),
                (x * MathF.Sin(turn)) - (z * MathF.Cos(turn)));
        }
    }

    [Fact]
    public void EveryLampOfTheTown_ThatOpensAStep_IsSeen()
    {
        var shot = Shot(FilmViews.TownShot);
        var set = FilmSetTests.Set;
        var cells = set.Town.ToDictionary(c => c.At, c => set.Keys[c.Key]);
        var dark = Enumerable.Range(1, FilmViews.TownSteps - 1).Where(step => !set.Town.Any(c => c.Step == step
            && Seen(shot.Frame(GroundShots.FirstLamp + ((step - 1) * GroundShots.LampEvery) + 0.2f, false).Eye, c.At))).ToList();
        Assert.True(dark.Count == 0, "no lamp in sight at step " + string.Join(", ", dark));

        // The windows of the same houses go on with them.
        Assert.True(set.Town.Count(c => set.Keys[c.Dark] == "glass" && c.Step is > 0 and < FilmViews.TownSteps && c.Look.Glow != 0
            && set.Keys[c.Key] != "glass" && Seen(shot.Frame(shot.Length - 1f, false).Eye, c.At)) >= 6, "no window glows");

        // Its body, or the pane it shines through.
        bool Seen(Vector3 eye, Shared.Geometry.Vector3i lamp)
        {
            var middle = new Vector3(lamp.X + 0.5f, lamp.Y + 0.5f, lamp.Z + 0.5f);
            var way = Vector3.Normalize(middle - eye);
            var hit = Full.Cast(eye, way, town: true);
            var at = eye + (way * (hit.Distance + 0.02f));
            var cell = new Shared.Geometry.Vector3i((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y), (int)MathF.Floor(at.Z));
            return cell == lamp || (cells.TryGetValue(cell, out string? key) && key.Contains("glass", StringComparison.Ordinal) && Vector3.Distance(at, middle) < 6f);
        }
    }

    [Fact]
    public void Town_LightsUpOneAfterAnother_ThenTheCameraTurnsToTheStars()
    {
        var shot = Shot(FilmViews.TownShot);
        Assert.Equal(0, GroundShots.LampsLit(0f));
        int lit = 0;
        float last = 0f;
        for (float t = 0f; t <= shot.Length; t += 0.05f)
        {
            int now = GroundShots.LampsLit(t);
            Assert.InRange(now, lit, lit + 1);
            (last, lit) = now > lit ? (t, now) : (last, lit);
        }

        Assert.Equal(FilmViews.TownSteps, lit);
        var at = Full.Look(shot.Frame(last, false), town: true);
        Assert.True(at.Town > 0.12f && at.Sea > 0.2f, $"the last lamp and its mirror are still in the picture: {at}");
        var end = Full.Look(shot.Frame(shot.Length - IntroFilm.FadeOut, false), town: true);
        Assert.True(end.Sky > 0.8f && end.Town < 0.01f, $"only stars when it goes dark: {end}");
        Assert.True(Full.Look(shot.Frame(0f, true), town: true).Town > 0.12f, "the held camera shows the town");
    }

    [Fact]
    public void TheCloud_ClosesAndClearsOnce_AndHidesTheSeam()
    {
        Assert.Equal(0f, IntroFilm.Cloud(0f));
        Assert.Equal(0f, IntroFilm.Cloud(IntroFilm.Decision), 1e-5f); // the short film has no cloud, so none may show before the choice
        Assert.Equal(1f, IntroFilm.Cloud(IntroFilm.Fork));
        Assert.Equal(1f, IntroFilm.Cloud(IntroFilm.Fork + IntroFilm.CloudShut));
        Assert.Equal(0f, IntroFilm.Cloud(IntroFilm.Fork + 1.5f));
        Assert.Equal(0f, IntroFilm.Cloud(IntroFilm.Whole.Total));
        float before = 0f;
        int turns = 0;
        bool rising = true;
        for (float t = IntroFilm.Decision; t < IntroFilm.Fork + 3f; t += 0.05f)
        {
            float now = IntroFilm.Cloud(t);
            Assert.True(MathF.Abs(now - before) / 0.05f < 2.2f, $"{t:0.00} s: a jump of the white would be a flash");
            if (rising ? now < before : now > before)
            {
                (turns, rising) = (turns + 1, !rising);
            }

            before = now;
        }

        Assert.Equal(1, turns);
        Assert.InRange(GroundShots.OutOfCloud, IntroFilm.CloudShut, IntroFilm.CloudShut + IntroFilm.CloudOut);
        Assert.Equal(0f, IntroFilm.CloudShare(IntroFilm.Decision));
        Assert.Equal(1f, IntroFilm.CloudShare(IntroFilm.Fork + IntroFilm.CloudShut + IntroFilm.CloudOut), 1e-4f);
    }

    [Fact]
    public void TheWholeFilm_IsThreeQuartersOfAMinute_WithSoundInEveryShot()
    {
        Assert.True(IntroFilm.HasSurface);
        Assert.InRange(IntroFilm.Whole.Total, 43f, 48f);
        Assert.True(Shot(FilmViews.TownShot).Length - IntroFilm.FadeOut >= 8.4f, "the stars stand for a second before it goes dark");
        Assert.Equal(new[] { GroundShots.DescentShot, GroundShots.ShoreShot, GroundShots.MeadowShot, GroundShots.LandingShot, FilmViews.TownShot }, IntroFilm.Surface.Select(s => s.Id));
        string audio = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "audio");
        foreach (var shot in IntroFilm.Surface)
        {
            Assert.True(shot.Daylight != null && shot.Still != null, shot.Id);
            Assert.NotEmpty(shot.Sounds);
            foreach (var sound in shot.Sounds)
            {
                Assert.True(new[] { ".mp3", ".wav", ".ogg" }.Any(end => File.Exists(Path.Combine(audio, sound.Clip + end))), sound.Clip);
                Assert.Equal(0f, sound.At(0f).Volume);
                Assert.Equal(0f, sound.At(sound.Length).Volume);
                Assert.All(Enumerable.Range(0, 40), i => Assert.InRange(sound.At(sound.Length * i / 40f).Volume, 0f, 0.45f)); // under the music
            }
        }

        Assert.All(IntroFilm.Whole.Sounds, s => Assert.True(s.Start + s.Sound.Length <= IntroFilm.Whole.Total + 0.01f, s.Sound.Clip));
    }

    [Fact]
    public void ASoundThatBeginsInsideItsClip_HasSomethingLeftToPlay()
    {
        foreach (var (sound, _) in IntroFilm.Whole.Sounds.Where(s => s.Sound.From > 0f))
        {
            float clip = Mp3Seconds(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "audio", sound.Clip + ".mp3"));
            Assert.True(sound.From + (sound.Loop ? 0.1f : sound.Length * 0.9f) < clip, $"{sound.Clip} has {clip:0.0} s and is asked for from {sound.From:0.0} s on");
        }

        var rush = Assert.Single(Shot(GroundShots.DescentShot).Sounds, s => s.Clip == "cloud_rush");
        Assert.True(rush.From > 3f && rush.Start == 0f, "its loudest second lies there: the ship breaks out of the cloud to it");
    }

    /// <summary>The length of an MPEG-1/2 layer III file, frame by frame.</summary>
    private static float Mp3Seconds(string file)
    {
        byte[] b = File.ReadAllBytes(file);
        int at = b.Length > 10 && b[0] == 'I' && b[1] == 'D' && b[2] == '3' ? 10 + ((b[6] << 21) | (b[7] << 14) | (b[8] << 7) | b[9]) : 0;
        int[] one = { 0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0 }, two = { 0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0 };
        float seconds = 0f;
        while (at + 4 <= b.Length)
        {
            if (b[at] != 0xFF || (b[at + 1] & 0xE0) != 0xE0)
            {
                at++;
                continue;
            }

            bool first = ((b[at + 1] >> 3) & 3) == 3;
            int rate = new[] { 44100, 48000, 32000, 0 }[(b[at + 2] >> 2) & 3] / (first ? 1 : ((b[at + 1] >> 3) & 3) == 2 ? 2 : 4);
            int bits = (first ? one : two)[b[at + 2] >> 4] * 1000, samples = first ? 1152 : 576;
            if (rate == 0 || bits == 0)
            {
                at++;
                continue;
            }

            seconds += samples / (float)rate;
            at += (samples / 8 * bits / rate) + ((b[at + 2] >> 1) & 1);
        }

        return seconds;
    }

    [Fact]
    public void ATrail_ReachesBackBeforeTheFirstPoint()
    {
        var path = new FilmPath((0f, Vector3.Zero), (2f, new Vector3(8f, 0f, 0f)));
        Assert.Equal(-4f, path.Before(-1f).X, 3);
        Assert.Equal(path.At(1.3f), path.Before(1.3f));
        Assert.Equal(Vector3.One, new FilmPath((0f, Vector3.One)).Before(-5f));
    }

    private static FilmShot Shot(string id) => IntroFilm.Surface.Single(s => s.Id == id);

    private static int Index(FilmShot shot) => IntroFilm.Whole.Shots.ToList().IndexOf(shot);

    private static IEnumerable<(FilmShot Shot, float Time, FilmFrame Frame)> Moments(string id, bool still, float step)
    {
        var shot = Shot(id);
        for (float t = 0f; t <= shot.Length + 1e-3f; t += step)
        {
            yield return (shot, t, shot.Frame(t, still));
        }
    }

    /// <summary>A point in every block of the ship's box.</summary>
    private static IEnumerable<Vector3> Body(FilmFrame frame)
    {
        var (right, up) = FilmLens.Sides(frame.ShipWay);
        Vector3 half = IntroFilm.ShipHalf;
        for (float x = -half.X; x <= half.X; x++)
        {
            for (float y = -half.Y; y <= half.Y; y++)
            {
                for (float z = -half.Z; z <= half.Z; z++)
                {
                    yield return frame.Ship + (right * x) + (up * y) + (frame.ShipWay * z);
                }
            }
        }
    }

    /// <summary>The eight corners of the ship's box, without its lean.</summary>
    private static IEnumerable<Vector3> Hull(FilmFrame frame)
    {
        var (right, up) = FilmLens.Sides(frame.ShipWay);
        Vector3 half = IntroFilm.ShipHalf;
        for (int i = 0; i < 8; i++)
        {
            yield return frame.Ship + (right * half.X * ((i & 1) == 0 ? -1f : 1f)) + (up * half.Y * ((i & 2) == 0 ? -1f : 1f))
                + (frame.ShipWay * half.Z * ((i & 4) == 0 ? -1f : 1f));
        }
    }
}
