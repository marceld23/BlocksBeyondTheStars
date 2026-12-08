// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Persistence;

/// <summary>The schema of the sound layer of the other side (#3907) in the PostgreSQL save: table <c>sound_edit</c>,
/// keyed by (planet, x, y, z); the statements are shared (<see cref="SqlWorldRepository"/>).</summary>
public sealed partial class PostgreSqlWorldRepository
{
    /// <summary>Creates the table on a save that has none (every save written before the other side).</summary>
    private void EnsureSoundLayerSchema()
        => Execute(@"
            CREATE TABLE IF NOT EXISTS sound_edit (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                glow INTEGER NOT NULL DEFAULT 0, owner TEXT NOT NULL DEFAULT '',
                PRIMARY KEY (planet, x, y, z));");
}
