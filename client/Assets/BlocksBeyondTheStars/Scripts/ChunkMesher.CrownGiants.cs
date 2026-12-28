// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The crown of a giant conifer. Its leaves are the same block as every giant's, so the forms of the small conifer
    /// (ChunkMesher.CrownForms.cs: needles, a trunk within three cells) never reached it, and it stood there as a stack of blocks.
    /// Here the tree is told by its trunk and the leaves around it (<see cref="GiantTrunkFinder"/>); the hollow crowns of the other giants
    /// stay as they are.
    /// <list type="bullet">
    /// <item>The outermost leaf cell of each layer becomes a bough that points outward and down: the longest on every full
    /// layer, short ones on the two between, so the tree wears a skirt every third metre;</item>
    /// <item>the upper leaf cell on the axis becomes the spire;</item>
    /// <item>the trunk stands bare in its last metres: boughs close it there, in air cells, display only.</item>
    /// </list>
    /// A leaf cell a player placed stays the leaf cube, and a pillar of giant logs a player built is no tree.
    /// Only the picture changes, near and far (<see cref="CrownFarForms"/>); blocks, light and mining stay. Medium and High on a
    /// desktop (<see cref="GameLook.RecordCrownCells"/>). The answer rests on the blocks around the chunk; where they change it, by a
    /// chunk that streams in later or by a player who digs, the other chunks of the crown are meshed again (<see cref="GiantCrownEdits"/>).
    /// </summary>
    public static partial class ChunkMesher
    {
        private sealed partial class BlockTraits
        {
            private int _giantLog = -1, _giantLeaves = -1;

            /// <summary>The giant trunk block's id, 0 when the content has none. Looked up once.</summary>
            public ushort GiantLogOf()
            {
                if (_giantLog < 0)
                {
                    _giantLog = Content.GetBlock(TreeWood.GiantLogKey)?.NumericId.Value ?? 0;
                }

                return (ushort)_giantLog;
            }

            /// <summary>The giant leaf block's id, 0 when the content has none. Looked up once.</summary>
            public ushort GiantLeavesOf()
            {
                if (_giantLeaves < 0)
                {
                    _giantLeaves = Content.GetBlock(TreeFoliage.GiantLeavesKey)?.NumericId.Value ?? 0;
                }

                return (ushort)_giantLeaves;
            }
        }

        /// <summary>The giant conifers around one chunk, looked for at the first giant leaf the build meets. A chunk without one asks nothing.</summary>
        private sealed class GiantConiferField
        {
            private readonly GiantTrunkFinder _finder = new GiantTrunkFinder();
            private readonly System.Func<int, int, int, bool> _edited;
            private MeshBuild _ctx;
            private Vector3i _origin;
            private ushort _log, _leaves;
            private bool _on;

            public GiantConiferField() => _edited = (x, y, z) => _ctx.Edited(x, y, z);

            public void Begin(MeshBuild ctx, Vector3i origin)
            {
                _ctx = ctx;
                _origin = origin;
                _on = ctx.RecordCrowns && ctx.CrownForms && !LookProbe.GiantBoughsOff;
                _log = _on ? ctx.Traits.GiantLogOf() : (ushort)0;
                _leaves = _on ? ctx.Traits.GiantLeavesOf() : (ushort)0;
                _on = _log != 0 && _leaves != 0;
                _finder.Begin(ctx.World, _edited, _log, _leaves, origin);
            }

            public void End()
            {
                _finder.End();
                _ctx = null;
            }

            /// <summary>The form of a giant leaf cell; left alone when it stays a leaf cube.</summary>
            public void ShapeOf(int wx, int wy, int wz, ref byte form, ref byte variant, ref float yaw)
            {
                if (!_on || form != BlockShapeGeometry.CrownFormLeaf)
                {
                    return;
                }

                switch (_finder.FormOf(wx, wy, wz, out var tree))
                {
                    case GiantLeafForm.Spire:
                        form = (byte)BlockShapeGeometry.CrownFormNeedleTip;
                        break;
                    case GiantLeafForm.Bough:
                        int hash = HashOf(wx, wy, wz);
                        form = (byte)BlockShapeGeometry.CrownFormNeedleBough;
                        variant = (byte)Mathf.Min(LongestAt(tree, wy), tree.Full(wy) ? 2 : (hash & 3) == 0 ? 1 : 0);
                        yaw = YawOf(wx - tree.X, wz - tree.Z, hash);
                        break;
                }
            }

            /// <summary>Whether a neighbour cell is drawn as a form, so a leaf cube beside it must draw its face toward it.</summary>
            public bool FormedAt(BlockId id, int wx, int wy, int wz)
                => _on && id.Value == _leaves && _finder.FormOf(wx, wy, wz, out _) != GiantLeafForm.Cube;

            /// <summary>The variant of a cell's far form (<see cref="CrownFarForms"/>), or the form's own where the cell is no giant's bough.</summary>
            public int FarVariant(BlockId id, int wx, int wy, int wz, byte form, byte variant)
                => _on && id.Value == _leaves && form == BlockShapeGeometry.CrownFormNeedleBough && _finder.TryTree(wx, wy, wz, out var tree)
                    ? variant | FarBits(tree, wy) : variant;

            /// <summary>A crown has hundreds of boughs, so the far ones go without what nobody sees: the side toward the trunk, and between two
            /// full layers, whose long boughs stand out over them, the box shape. That side looks into the crown, and a full layer closes the crown every
            /// three metres: who could see it stands inside, nearer than far forms are drawn. Above the trunk nothing stands behind a bough.</summary>
            private static int FarBits(GiantTrunk tree, int y) => y > tree.Top ? 0 : tree.Full(y) ? CrownFarForms.RootHidden : CrownFarForms.Light;

            /// <summary>The boughs around the bare end of each trunk whose axis runs through this chunk, and on its top; none where a player
            /// cut a leaf away.</summary>
            public void AddCaps(ChunkMeshData data)
            {
                if (!_on) // without a giant leaf in the chunk no trunk was looked for
                {
                    return;
                }

                const int n = WorldConstants.ChunkSize;
                foreach (var tree in _finder.Trunks)
                {
                    if (!tree.Tip || (uint)(tree.X - _origin.X) >= n || (uint)(tree.Z - _origin.Z) >= n)
                    {
                        continue;
                    }

                    for (int y = Mathf.Max(_origin.Y, tree.Top - GiantTrunk.BareRows); y <= Mathf.Min(_origin.Y + n - 1, tree.Top + 2); y++)
                    {
                        AddCapRow(data, tree, y);
                    }
                }
            }

            /// <summary>One ring of boughs: around the trunk below its top, then one step further in per row above it.</summary>
            private void AddCapRow(ChunkMeshData data, GiantTrunk tree, int y)
            {
                int inset = y <= tree.Top ? -1 : y - tree.Top - 1;
                int lo = tree.Lo + inset, hi = tree.Hi - inset;
                float mid = (lo + hi) * 0.5f;
                var leaf = new BlockId(_leaves);
                for (int dx = lo; dx <= hi; dx++)
                {
                    for (int dz = lo; dz <= hi; dz++)
                    {
                        int wx = tree.X + dx, wz = tree.Z + dz;
                        bool ring = dx == lo || dx == hi || dz == lo || dz == hi;
                        if (!ring || (dx == 0 && dz == 0) || !_ctx.World(wx, y, wz).IsAir || _finder.LeafCut(tree, dx, y, dz) || !_finder.Outermost(wx, y, wz, dx - mid, dz - mid))
                        {
                            continue;
                        }

                        byte reach = (byte)(y > tree.Top ? 1 : Mathf.Min(LongestAt(tree, y), tree.Full(y) ? 2 : 1));
                        AddCrownDisplay(data, _ctx, leaf, GroveTint(leaf, wx, wz), new Vector3(wx - _origin.X, y - _origin.Y, wz - _origin.Z),
                            new Vector3i(wx, y, wz), (byte)BlockShapeGeometry.CrownFormNeedleBough, reach, YawOf(dx - mid, dz - mid, HashOf(wx, y, wz)),
                            FarBits(tree, y));
                    }
                }
            }

            /// <summary>The colour the tree's own leaves have in this column (the mesher's grove drift).</summary>
            private Color GroveTint(BlockId leaf, int wx, int wz)
            {
                Color tint = _ctx.FloraTint(leaf);
                if (tint == Color.black)
                {
                    return tint;
                }

                var (hueShift, value) = TreeTintJitter.At(wx, wz, GroveCircumference);
                var (r, g, b) = TreeTintJitter.Apply((tint.r, tint.g, tint.b), hueShift, value, LinearColorSpace);
                return new Color(r, g, b);
            }

            /// <summary>The longest bough the cone leaves room for under the tip.</summary>
            private static int LongestAt(GiantTrunk tree, int y) => y >= tree.Top - 1 ? 0 : y >= tree.Top - 3 ? 1 : 2;

            /// <summary>The turn that points a form's +X away from the axis, a few degrees off so that the boughs do not stand in rows.</summary>
            private static float YawOf(float dx, float dz, int hash) => (Mathf.Atan2(-dz, dx) * Mathf.Rad2Deg) + (((uint)hash >> 4) % 17u) - 8f;

            private static int HashOf(int wx, int wy, int wz) => unchecked((wx * 92837111) ^ (wy * 689287499) ^ (wz * 283923481));
        }
    }
}
