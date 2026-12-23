// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Persistence;

/// <summary>The schema of the light switches' links (#4587) in the SQLite save: table <c>light_switch</c>, keyed by
/// (planet, x, y, z); the statements are shared (<see cref="SqlWorldRepository"/>).</summary>
public sealed partial class SqliteWorldRepository
{
    /// <summary>Creates the table on a save that has none. Additive: an older build simply never reads it.</summary>
    private void EnsureLightSwitchSchema()
        => Execute(@"
            CREATE TABLE IF NOT EXISTS light_switch (
                planet TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL,
                lamps TEXT NOT NULL DEFAULT '',
                PRIMARY KEY (planet, x, y, z)) WITHOUT ROWID;");
}
