// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>Where every item comes from (#4845).</summary>
public sealed partial class GameContent
{
    private OreSources? _sources;

    /// <summary>The sources of every item, read from the loaded content once, on first use.</summary>
    public OreSources Sources => _sources ??= OreSources.Build(this);
}
