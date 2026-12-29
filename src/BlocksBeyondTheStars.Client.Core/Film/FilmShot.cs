// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>Where a shot plays: which set the client shows for it.</summary>
public enum FilmPlace
{
    /// <summary>The ship, the rock, the star and the ringed world: <c>IntroFilmSet</c>.</summary>
    Space,

    /// <summary>A piece of landscape: a stage of its own (<c>IFilmStage</c>).</summary>
    Surface,
}

/// <summary>A line of text over the picture. Times count from the start of its shot; it may run on over the next cut.</summary>
public sealed class FilmCaption
{
    /// <summary>How long it takes to come and to go.</summary>
    public const float Fade = 0.45f;

    /// <param name="key">Its localization key.</param>
    /// <param name="start">When it begins to fade in, seconds.</param>
    /// <param name="length">From the first to the last trace of it, seconds.</param>
    public FilmCaption(string key, float start, float length) => (Key, Start, Length) = (key, start, length);

    public string Key { get; }

    public float Start { get; }

    public float Length { get; }

    /// <summary>How long it stands at full strength.</summary>
    public float Full => Length - (2f * Fade);
}

/// <summary>One sound of a shot: a clip of <c>Resources/audio</c>, once or as a loop. Volume and pitch go evenly from the first value
/// to the second. Times count from the start of its shot.</summary>
public sealed class FilmSound
{
    public FilmSound(string clip, float start, float length) => (Clip, Start, Length) = (clip, start, length);

    public string Clip { get; }

    public float Start { get; }

    public float Length { get; }

    /// <summary>Where in the clip it begins, seconds: past the slow start of a sound that has to be there at once.</summary>
    public float From { get; set; }

    public bool Loop { get; set; }

    public float Volume { get; set; } = 0.3f;

    /// <summary>The volume at the end; below 0 = as at the start.</summary>
    public float VolumeTo { get; set; } = -1f;

    public float Pitch { get; set; } = 1f;

    /// <summary>The pitch at the end; 0 = as at the start.</summary>
    public float PitchTo { get; set; }

    /// <summary>How long it takes to come in and to go out, on top of <see cref="Volume"/>.</summary>
    public float Fade { get; set; } = 0.15f;

    /// <summary>Volume and pitch <paramref name="time"/> seconds after its start; silent outside its length.</summary>
    public (float Volume, float Pitch) At(float time)
    {
        float share = Math.Clamp(time / Length, 0f, 1f);
        float volume = VolumeTo < 0f ? Volume : Volume + ((VolumeTo - Volume) * share);
        float pitch = PitchTo <= 0f ? Pitch : Pitch + ((PitchTo - Pitch) * share);
        return (volume * CinematicTimeline.FadeWindow(time, 0f, Length, Fade), pitch);
    }
}

/// <summary>A lamp of the film crew: a soft light that stands in one shot only, for what the low sun leaves black.</summary>
public sealed class FilmLamp
{
    /// <param name="at">Its place.</param>
    /// <param name="color">Red, green and blue, 0 to 1.</param>
    /// <param name="strength">1 is a bright lamp.</param>
    /// <param name="radius">How far it reaches, blocks.</param>
    public FilmLamp(Vector3 at, Vector3 color, float strength, float radius) => (At, Color, Strength, Radius) = (at, color, strength, radius);

    public Vector3 At { get; }

    public Vector3 Color { get; }

    public float Strength { get; }

    public float Radius { get; }
}

/// <summary>A camera that stands: its place, the way it looks and its lens.</summary>
public sealed class FilmPose
{
    /// <param name="eye">Its place.</param>
    /// <param name="aim">The way it looks.</param>
    /// <param name="lens">The vertical angle of view, degrees.</param>
    public FilmPose(Vector3 eye, Vector3 aim, float lens) => (Eye, Aim, Lens) = (eye, aim, lens);

    public Vector3 Eye { get; }

    public Vector3 Aim { get; }

    public float Lens { get; }
}

/// <summary>One moment of a shot: the camera and the ship. Coordinates are the shot's own; up is y, 1 unit is 1 block.</summary>
public readonly struct FilmFrame
{
    public FilmFrame(Vector3 eye, Vector3 aim, float lens, Vector3? ship, Vector3 shipWay, float bank)
    {
        Eye = eye;
        Aim = Vector3.Normalize(aim);
        Lens = lens;
        HasShip = ship.HasValue;
        Ship = ship ?? default;
        ShipWay = shipWay;
        Bank = bank;
    }

    public Vector3 Eye { get; }

    /// <summary>The way the camera looks, length 1.</summary>
    public Vector3 Aim { get; }

    /// <summary>The vertical angle of view on a 4:3 screen and every wider one, degrees (<see cref="FilmLens.Vertical"/>).</summary>
    public float Lens { get; }

    public bool HasShip { get; }

    public Vector3 Ship { get; }

    /// <summary>The way the ship's nose points, length 1.</summary>
    public Vector3 ShipWay { get; }

    /// <summary>How far the ship leans over to its right, degrees.</summary>
    public float Bank { get; }
}

/// <summary>
/// One shot of a film as data: how long it is, the camera's track and look, its lens, the ship's course, what else is in the picture,
/// its captions and its sounds. A shot has its own coordinates, so shots can be moved, cut and tested one by one.
/// </summary>
public sealed class FilmShot
{
    public FilmShot(string id, float length, FilmPath eye, FilmPath aim, float lens)
    {
        if (length <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "A shot needs a length.");
        }

        (Id, Length, Eye, Aim, Lens) = (id, length, eye, aim, lens);
    }

    public string Id { get; }

    public float Length { get; }

    /// <summary>The camera's track.</summary>
    public FilmPath Eye { get; }

    /// <summary>The way it looks (a direction, not a point).</summary>
    public FilmPath Aim { get; }

    /// <summary>The vertical angle of view, degrees.</summary>
    public float Lens { get; }

    /// <summary>The camera for players who switched camera motion off: it stands, and the ship flies through its picture.</summary>
    public FilmPose? Still { get; set; }

    /// <summary>With the standing camera the ship keeps its place relative to the eye (a camera that moved along with it).</summary>
    public bool ShipFollowsStill { get; set; }

    /// <summary>The second of the paths this shot begins at: two shots may share one long track.</summary>
    public float From { get; set; }

    /// <summary>The ship's course; null = it is not in the shot.</summary>
    public FilmPath? Ship { get; set; }

    /// <summary>The way its nose points where that is not the way it flies (a ship that comes down upright); null = along its course.</summary>
    public FilmPath? Nose { get; set; }

    public float Bank { get; set; }

    /// <summary>How many seconds of its flight the ship's trail shows; 0 = none.</summary>
    public float Trail { get; set; }

    public FilmPlace Place { get; set; }

    /// <summary>The hour and the weather of a shot on the ground.</summary>
    public FilmDaylight? Daylight { get; set; }

    /// <summary>The lamp a shot on the ground is helped with; null = the sky alone.</summary>
    public FilmLamp? Lamp { get; set; }

    /// <summary>The star's disc in the picture: the angle from its middle to its edge, degrees. 0 = it is behind the camera.</summary>
    public float StarRadius { get; set; }

    /// <summary>The ringed world stands at the origin of the shot's coordinates.</summary>
    public bool Planet { get; set; }

    /// <summary>The rock's middle; null = none.</summary>
    public Vector3? Rock { get; set; }

    public IReadOnlyList<FilmCaption> Captions { get; set; } = Array.Empty<FilmCaption>();

    public IReadOnlyList<FilmSound> Sounds { get; set; } = Array.Empty<FilmSound>();

    /// <summary>The picture <paramref name="time"/> seconds after the shot's start.</summary>
    /// <param name="time">Seconds.</param>
    /// <param name="still">The standing camera (<see cref="Still"/>), where the shot has one.</param>
    public FilmFrame Frame(float time, bool still)
    {
        float t = From + Math.Clamp(time, 0f, Length);
        var held = still ? Still : null;
        Vector3 eye = held?.Eye ?? Eye.At(t);
        Vector3? ship = Ship?.At(t);
        if (held != null && ShipFollowsStill)
        {
            ship += held.Eye - Eye.At(t);
        }

        var way = Nose != null ? Vector3.Normalize(Nose.At(t)) : Ship?.Way(t) ?? Vector3.UnitZ;
        return new FilmFrame(eye, held?.Aim ?? Aim.At(t), held?.Lens ?? Lens, ship, way, Bank);
    }
}
