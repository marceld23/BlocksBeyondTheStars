// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// The generation gate of the rolled landmark (<c>PlanLandmark</c>): a template younger than the world
/// (<see cref="StructureTemplate.MinTerrainGeneration"/> above its terrain generation) leaves the candidate list BEFORE the
/// weighted pick, so an older world draws among exactly the candidates it always had, with the same total weight and the
/// same hash — a landmark added later (the school club's at 39, the Blocks Restaurant at 52, #4216) never moves its pick.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Drops the candidates younger than <paramref name="generation"/> (in place, the order of the rest kept).</summary>
    internal static void RemoveYoungerLandmarks(List<StructureTemplate> candidates, int generation)
        => candidates.RemoveAll(t => t.MinTerrainGeneration > generation);

    /// <summary>The fixed landmarks the active world's body carries (<see cref="Shared.Content.GameContent.FixedLandmarksFor"/>,
    /// each with its record index): the type's list without the templates younger than the world. #4446: the DISTRU plants
    /// name <c>minTerrainGeneration</c> 56, so a Toxica-Maxima of generation 55 or older has no fixed landmark and rolls its
    /// one landmark exactly as before (the plants' <c>planetTypes</c> and the gate above keep them out of that roll too).
    /// Soaniri's pair names 39, the generation every world taking fixed landmarks has, so it is never dropped.</summary>
    private IReadOnlyList<(int Index, StructureTemplate Template)> FixedLandmarksHere(PlanetType planet)
    {
        int generation = PipelineGeneration(_generator.TerrainGeneration);
        return _content.FixedLandmarksFor(planet).Where(f => f.Template.MinTerrainGeneration <= generation).ToList();
    }

    /// <summary>Test seam (#4216): <c>PlanLandmark</c>'s generation gate and first weighted pick (lane
    /// <c>landmark:pick:&lt;body&gt;</c>, this world's seed) over <paramref name="pool"/> — the key picked, "" when none is left.</summary>
    internal string LandmarkPickForTest(IEnumerable<StructureTemplate> pool, int generation, string body)
    {
        var candidates = pool.ToList();
        RemoveYoungerLandmarks(candidates, generation);
        return candidates.Count == 0 ? string.Empty : PickLandmark(candidates, "landmark:pick:" + body).Key;
    }
}
