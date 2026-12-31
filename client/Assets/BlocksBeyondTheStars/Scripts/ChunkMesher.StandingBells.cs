// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    // ---------------------------------------------------------------- bells of ships that stand in the world (#4891)
    //
    // A ship parked in a giant wreck or crashed on a planet is made of plain world blocks, so no HullDetailPlan knows it. Its engine
    // blocks say which side their exhaust leaves through (a cube's stored front, CubeFacing); StandingEngines groups them, across chunk
    // borders too, and the chunk that holds an engine's lowest block (seen from the stern) draws the whole bell. The bell is the one of
    // a flying ship, turned with the wreck. Its throat is dark: a wreck has no power. The collider stays the blocks'.
    public static partial class ChunkMesher
    {
        /// <summary>The bottom of a bell without fire.</summary>
        private static readonly Color ColdThroat = new Color(0.1f, 0.095f, 0.09f);

        /// <summary>Whether a block is an engine block.</summary>
        internal static bool IsEngineBlock(GameContent content, BlockId id) => !id.IsAir && id.Value == TraitsFor(content).NozzleOf();

        private sealed partial class MeshBuild
        {
            /// <summary>The engine blocks of this chunk that say where their exhaust goes (chunk-local cells).</summary>
            public readonly List<Vector3i> StandingEngineCells = new List<Vector3i>();

            /// <summary>The level of their bells, read once per build like the rest of the preset.</summary>
            public HullDetailLevel BellLevel;

            /// <summary>The side the exhaust of an engine block leaves through, -1 for any other cell. Counted from the chunk's corner; the
            /// cell may lie in a chunk next door.</summary>
            public int EngineSideAt(int x, int y, int z)
            {
                var c = WorldCell(x, y, z);
                if (World(c.X, c.Y, c.Z).Value != Traits.NozzleOf())
                {
                    return -1;
                }

                int shape = Shape != null ? Shape(c.X, c.Y, c.Z) : IsOwn(x, y, z) ? Chunk.GetShape(x, y, z) : 0;
                return CubeFacing.FrontOf(shape);
            }

            /// <summary>Whether something stands in a cell that a bell cannot reach into: a block one bumps into, no plant and no lamp.</summary>
            public bool BlocksExhaust(int x, int y, int z)
            {
                var c = WorldCell(x, y, z);
                var id = World(c.X, c.Y, c.Z);
                return !id.IsAir && !SeeThroughNeighbourOpensCollider(Traits.FlagsOf(id)); // the table counts air among the solid
            }

            /// <summary>Whether a cell counted from the chunk's corner lies in this chunk.</summary>
            public static bool IsOwn(int x, int y, int z)
                => (uint)x < WorldConstants.ChunkSize && (uint)y < WorldConstants.ChunkSize && (uint)z < WorldConstants.ChunkSize;

            public Vector3i WorldCell(int x, int y, int z)
            {
                var origin = WorldConstants.ChunkOrigin(Chunk.Coord);
                return new Vector3i(origin.X + x, origin.Y + y, origin.Z + z);
            }
        }

        /// <summary>Draws the bells of the engines whose lowest block lies in this chunk. One that the hull's own plan draws already (a
        /// parked ship one sees from outside the wreck) is left to it.</summary>
        private static void AddStandingBells(ChunkMeshData data, MeshBuild ctx, System.Func<BlockId, Color> paintTint)
        {
            if (ctx.StandingEngineCells.Count == 0)
            {
                return;
            }

            var quads = _hullQuadScratch ??= new List<HullQuad>();
            var seen = new HashSet<Vector3i>();
            foreach (var cell in ctx.StandingEngineCells)
            {
                if (seen.Contains(cell) || !StandingEngines.TryFind(cell, ctx.EngineSideAt, ctx.BlocksExhaust, seen, out var bell, out var frame))
                {
                    continue;
                }

                var anchor = frame.Cell(bell.Anchor);
                if (!MeshBuild.IsOwn(anchor.X, anchor.Y, anchor.Z) || PlanDraws(ctx, ctx.WorldCell(anchor.X, anchor.Y, anchor.Z)))
                {
                    continue;
                }

                quads.Clear();
                HullDetailGeometry.AddBell(quads, in bell, ctx.Hull != null ? ctx.Hull.Level : ctx.BellLevel);
                var (dye, glow) = ctx.Chunk.GetModifierLocal(WorldConstants.LocalIndex(anchor.X, anchor.Y, anchor.Z));
                var colors = BellColorsOf(ctx, dye, paintTint);
                colors.Hot = glow != 0; // somebody made the block glow
                colors.Throat = glow != 0 ? SrgbTint(glow) * ThroatTint : ColdThroat;
                var look = BellLookOf(ctx, in bell);
                look.Standing = true;
                look.Frame = frame;
                EmitBellFaces(data, ctx, in bell, quads, look, in colors);
            }
        }

        private static bool PlanDraws(MeshBuild ctx, Vector3i anchor)
        {
            if (ctx.Hull != null)
            {
                foreach (var bell in ctx.Hull.BellsIn(ctx.Chunk.Coord))
                {
                    if (bell.Anchor == anchor)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
