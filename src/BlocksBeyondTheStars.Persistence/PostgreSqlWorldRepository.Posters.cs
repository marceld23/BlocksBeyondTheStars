// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Persistence;

/// <summary>The schema of the poster table (#4141, #4142) in the PostgreSQL save; the statements are shared
/// (<see cref="SqlWorldRepository"/>).</summary>
public sealed partial class PostgreSqlWorldRepository
{
    /// <summary>Creates the table on a save that has none (every save written before posters) and adds the sign columns
    /// (#4249, and #4258's <c>style</c>) to one written before signs.</summary>
    private void EnsurePosterSchema()
    {
        Execute(@"
            CREATE TABLE IF NOT EXISTS poster (
                scope TEXT NOT NULL, id INTEGER NOT NULL,
                x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL, face INTEGER NOT NULL,
                w INTEGER NOT NULL, h INTEGER NOT NULL, palette TEXT NOT NULL, pixels TEXT NOT NULL,
                owner_id TEXT NOT NULL DEFAULT '', owner_name TEXT NOT NULL DEFAULT '', created_unix BIGINT NOT NULL DEFAULT 0,
                kind INTEGER NOT NULL DEFAULT 0, text TEXT NOT NULL DEFAULT '', dir INTEGER NOT NULL DEFAULT 0,
                style INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (scope, id));");
        // #4249: signs share the table. A save written before them gets the three columns; on a fresh one the CREATE
        // above already made them (IF NOT EXISTS).
        TryExecute("ALTER TABLE poster ADD COLUMN IF NOT EXISTS kind INTEGER NOT NULL DEFAULT 0;");
        TryExecute("ALTER TABLE poster ADD COLUMN IF NOT EXISTS text TEXT NOT NULL DEFAULT '';");
        TryExecute("ALTER TABLE poster ADD COLUMN IF NOT EXISTS dir INTEGER NOT NULL DEFAULT 0;");
        // #4258: a sign's look; a save written before holo signs reads 0, wood.
        TryExecute("ALTER TABLE poster ADD COLUMN IF NOT EXISTS style INTEGER NOT NULL DEFAULT 0;");
    }
}
