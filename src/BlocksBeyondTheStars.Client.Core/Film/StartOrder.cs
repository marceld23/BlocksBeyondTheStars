// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Film;

/// <summary>
/// The way from the studio logo to the main menu. On a computer the film comes first and the title after it, as at the cinema; in the
/// browser the title stays first, because it covers the time in which the game's data still arrives.
/// </summary>
public static class StartOrder
{
    /// <summary>After the studio logo: the film, on the first start of a computer build. Not on an unattended capture run, and not
    /// before the game's data is there.</summary>
    public static bool FilmAfterStudio(bool browser, bool seen, bool capture, bool content) => !browser && !seen && !capture && content;

    /// <summary>After the title: the film, on the first visit in the browser.</summary>
    public static bool FilmAfterTitle(bool browser, bool seen, bool capture) => browser && !seen && !capture;

    /// <summary>After the film: the title. In the browser it has been shown already, so the film ends in the menu.</summary>
    public static bool TitleAfterFilm(bool browser) => !browser;

    /// <summary>Whether the film is skipped. The key that closed the studio logo is still down in the film's first frame, so nothing
    /// counts at once; then the way out that is meant as one, and a moment later any key.</summary>
    /// <param name="open">Seconds since the film came up.</param>
    /// <param name="button">Esc, the pad's cancel button or the button on the screen.</param>
    /// <param name="anything">Any key, pad button or tap.</param>
    public static bool FilmSkipped(float open, bool button, bool anything) => (button && open > SkipAfter) || (anything && open > SkipGrace);

    /// <summary>More than one step of the film's clock, which is 0.1 s at most.</summary>
    public const float SkipAfter = 0.12f;

    /// <summary>From here on any key skips, and the hint comes up.</summary>
    public const float SkipGrace = 0.7f;

    /// <summary>Whether the machine draws the film's second half: not in the browser and not on the smallest preset.</summary>
    /// <param name="browser">The browser player.</param>
    /// <param name="preset">The graphics preset on the ladder of <see cref="QualityCalibration"/>.</param>
    public static bool WantsSurface(bool browser, int preset) => !browser && preset > QualityCalibration.Potato;
}
