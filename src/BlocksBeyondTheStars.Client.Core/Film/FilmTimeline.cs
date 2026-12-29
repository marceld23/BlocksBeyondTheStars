// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>A film: its shots one after the other with hard cuts, and their captions and sounds on one clock.</summary>
public sealed class FilmTimeline
{
    private readonly List<FilmShot> _shots = new List<FilmShot>();
    private readonly List<float> _starts = new List<float>();
    private readonly List<(FilmCaption Caption, float Start)> _captions = new List<(FilmCaption, float)>();
    private readonly List<(FilmSound Sound, float Start)> _sounds = new List<(FilmSound, float)>();

    public FilmTimeline(params IEnumerable<FilmShot>[] parts)
    {
        foreach (var part in parts)
        {
            foreach (var shot in part)
            {
                Add(shot);
            }
        }

        if (_shots.Count == 0)
        {
            throw new ArgumentException("A film needs at least one shot.", nameof(parts));
        }
    }

    public IReadOnlyList<FilmShot> Shots => _shots;

    /// <summary>Every sound with its start on the film's clock.</summary>
    public IReadOnlyList<(FilmSound Sound, float Start)> Sounds => _sounds;

    /// <summary>Every caption with its start on the film's clock.</summary>
    public IReadOnlyList<(FilmCaption Caption, float Start)> Captions => _captions;

    public float Total { get; private set; }

    public float StartOf(int shot) => _starts[shot];

    /// <summary>The shot at a moment of the film, and the seconds since its cut. Clamped to the first and the last picture.</summary>
    public (int Index, FilmShot Shot, float Time) At(float time)
    {
        int i = _shots.Count - 1;
        while (i > 0 && time < _starts[i])
        {
            i--;
        }

        return (i, _shots[i], Math.Clamp(time - _starts[i], 0f, _shots[i].Length));
    }

    /// <summary>The caption at a moment and its strength; an empty key where there is none.</summary>
    public (string Key, float Alpha) Caption(float time)
    {
        (string Key, float Alpha) best = (string.Empty, 0f);
        foreach (var (caption, start) in _captions)
        {
            float alpha = CinematicTimeline.FadeWindow(time, start, start + caption.Length, FilmCaption.Fade);
            if (alpha > best.Alpha)
            {
                best = (caption.Key, alpha);
            }
        }

        return best;
    }

    private void Add(FilmShot shot)
    {
        _shots.Add(shot);
        _starts.Add(Total);
        foreach (var caption in shot.Captions)
        {
            _captions.Add((caption, Total + caption.Start));
        }

        foreach (var sound in shot.Sounds)
        {
            _sounds.Add((sound, Total + sound.Start));
        }

        Total += shot.Length;
    }
}
