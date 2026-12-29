// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>
/// The set of the film's second half (<see cref="FilmPlace.Surface"/>: the way down, the shore, the animal, the landing, the town). The
/// film (<c>IntroCinematic</c>) builds it while its first four shots run, asks at the end of the fourth whether it is ready,
/// and ends in orbit when it is not. What a shot shows and when is data (<see cref="IntroFilm.Surface"/>); a stage only draws it.
/// </summary>
public interface IFilmStage
{
    /// <summary>Everything the shots need stands. Asked once, at <see cref="IntroFilm.Decision"/>: from then on the film goes down.</summary>
    bool Ready { get; }

    /// <summary>It will not come, or it broke. The log says why.</summary>
    bool Failed { get; }

    /// <summary>Its next piece takes long enough to be seen: the film waits for it in the black before its first picture.</summary>
    bool NeedsDark { get; }

    /// <summary>Once per frame until <see cref="Ready"/>: build a small piece (the film is running). Nothing of it may show yet: the
    /// film's space set is on the screen.</summary>
    /// <param name="seconds">How long the last frame took: a slow machine gives longer slices.</param>
    void Prepare(float seconds);

    /// <summary>Once per frame of a surface shot, after the camera took its place, direction and lens from <paramref name="frame"/>. The
    /// space set is hidden and its light is off.</summary>
    /// <param name="shot">The shot.</param>
    /// <param name="time">Seconds since its cut.</param>
    /// <param name="frame">Its camera and ship at that moment.</param>
    /// <returns>How white the picture is, 0 to 1: the cloud that hides a change of the scene.</returns>
    float Draw(FilmShot shot, float time, FilmFrame frame);

    /// <summary>The film is over or was skipped, also in the middle of <see cref="Prepare"/>: free everything, put every global
    /// back. The objects under the film's root go with it.</summary>
    void Leave();
}

/// <summary>
/// A stage that cannot hold the film: whatever goes wrong in it is told once and turns it off. Before the choice the film then ends in
/// orbit, after it the film ends at once; the way to the title is free in every case.
/// </summary>
public sealed class SafeFilmStage : IFilmStage
{
    private readonly IFilmStage _stage;
    private readonly Action<Exception> _tell;
    private bool _broken, _left;

    /// <param name="stage">The stage itself.</param>
    /// <param name="tell">Gets the first exception, for the log.</param>
    public SafeFilmStage(IFilmStage stage, Action<Exception> tell) => (_stage, _tell) = (stage, tell);

    public bool Ready => !Failed && _stage.Ready;

    public bool Failed => _broken || _stage.Failed;

    public bool NeedsDark => !Failed && !Ready && _stage.NeedsDark;

    public void Prepare(float seconds)
    {
        if (!Failed)
        {
            Try(() => _stage.Prepare(seconds));
        }
    }

    public float Draw(FilmShot shot, float time, FilmFrame frame)
    {
        float white = 0f;
        if (!Failed)
        {
            Try(() => white = _stage.Draw(shot, time, frame));
        }

        return white;
    }

    /// <summary>Once: a second call does nothing.</summary>
    public void Leave()
    {
        if (!_left)
        {
            _left = true;
            Try(_stage.Leave);
        }
    }

    private void Try(Action part)
    {
        try
        {
            part();
        }
#pragma warning disable CA1031 // whatever it is: the first start of the game must go on
        catch (Exception e)
#pragma warning restore CA1031
        {
            if (!_broken)
            {
                _broken = true;
                _tell(e);
            }
        }
    }
}
