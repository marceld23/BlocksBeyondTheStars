// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The bells and raised plates (<see cref="HullDetailPlan"/>, #4763, #4764) for everything in the client that draws a hull: the
    /// level by the graphics preset and the plan from a ship's cells. All ship meshers make their plan here, so a ship looks the
    /// same wherever it is drawn.
    /// </summary>
    internal static class HullDetails
    {
        /// <summary>The level of the current preset. The browser and light devices stay on Low. Main thread.</summary>
        public static HullDetailLevel LevelNow => FxKit.Preset switch
        {
            QualityPreset.Potato => HullDetailLevel.Potato,
            QualityPreset.Low => HullDetailLevel.Low,
            _ when !BlockShapeGeometry.SoftTierAllows => HullDetailLevel.Low,
            QualityPreset.Medium => HullDetailLevel.Medium,
            _ => HullDetailLevel.High,
        };

        /// <summary>The plan of a ship in its cells (<paramref name="mods"/> = dye and glow, <paramref name="shapes"/> = forms).</summary>
        public static HullDetailPlan PlanFor(GameContent content, Dictionary<Vector3i, BlockId> cells,
            Dictionary<Vector3i, (int Tint, int Glow)> mods, Dictionary<Vector3i, int> shapes, HullDetailOptions options = null)
        {
            if (content == null || cells == null)
            {
                return null;
            }

            return HullDetailPlan.Build(CellsOf(cells, mods, shapes), content, options ?? new HullDetailOptions { Level = LevelNow });
        }

        /// <summary>A copy of the cells as the plan reads them (it may then be made on a worker).</summary>
        public static List<HullCell> CellsOf(Dictionary<Vector3i, BlockId> cells, Dictionary<Vector3i, (int Tint, int Glow)> mods,
            Dictionary<Vector3i, int> shapes)
        {
            var list = new List<HullCell>(cells.Count);
            foreach (var kv in cells)
            {
                var at = kv.Key;
                int shape = shapes != null && shapes.TryGetValue(at, out int s) ? s : 0;
                int look = mods != null && mods.TryGetValue(at, out var m) ? HullCell.LookOf(m.Tint, m.Glow) : 0;
                list.Add(new HullCell(at.X, at.Y, at.Z, kv.Value.Value, shape, look));
            }

            return list;
        }

        /// <summary>The block faces of a parked ship that something hangs on; null when nothing does.</summary>
        public static HashSet<(Vector3i Cell, int Face)> FacesTaken(IReadOnlyCollection<NetPoster> posters)
        {
            if (posters == null || posters.Count == 0)
            {
                return null;
            }

            var taken = new HashSet<(Vector3i Cell, int Face)>();
            foreach (var poster in posters)
            {
                var anchor = new Vector3i(poster.X, poster.Y, poster.Z);
                if (PosterKinds.TakesOneCell(poster.Kind, poster.Face))
                {
                    taken.Add((anchor, poster.Face));
                    continue;
                }

                for (int i = 0; i < poster.W * poster.H; i++)
                {
                    taken.Add((PosterGeometry.Backing(anchor, poster.Face, i % poster.W, i / poster.W), poster.Face));
                }
            }

            return taken;
        }

        /// <summary>True for an engine block that kept its cube; one with a form is a gun or a part (#4763).</summary>
        public static bool IsEngine(GameContent content, BlockId block, Vector3i at, Dictionary<Vector3i, int> shapes)
            => ShipExhausts.IsEngineBlock(content.BlockById(block)?.Key)
               && (shapes == null || !shapes.TryGetValue(at, out int shape) || ShapeCode.IsCube(shape));
    }

    /// <summary>
    /// The plans of the parked ships (<see cref="LandedShipView"/>), one per hull. A changed block or a poster makes a hull's plan anew;
    /// the answer is the chunks whose details came out different, so only those are meshed again.
    /// </summary>
    internal sealed class LandedHullDetails
    {
        private readonly GameBootstrap _game;
        private readonly Dictionary<string, HullDetailPlan> _plans = new Dictionary<string, HullDetailPlan>();
        private readonly HashSet<string> _posterChanges = new HashSet<string>();

        public LandedHullDetails(GameBootstrap game)
        {
            _game = game;
            game.Posters.Changed += OnPostersChanged;
        }

        public void Forget(string structureId) => _plans.Remove(structureId);

        /// <summary>Stops listening for posters (the view is gone).</summary>
        public void Release() => _game.Posters.Changed -= OnPostersChanged;

        public HullDetailPlan Of(string structureId) => _plans.TryGetValue(structureId, out var plan) ? plan : null;

        /// <summary>Makes the plan of a ship anew. Null = every chunk is to be meshed (a first plan), else the chunks whose details
        /// changed.</summary>
        public HashSet<ChunkCoord> Renew(LandedShipModel ship)
        {
            if (_game.Content == null)
            {
                return null;
            }

            var taken = HullDetails.FacesTaken(_game.Posters.In(ship.StructureId));
            var plan = HullDetails.PlanFor(_game.Content, ship.Cells, ship.Mods, ship.Shapes, new HullDetailOptions
            {
                Level = HullDetails.LevelNow,
                FaceTaken = taken == null ? null : (x, y, z, face) => taken.Contains((new Vector3i(x, y, z), face)),
            });
            _plans.TryGetValue(ship.StructureId, out var old);
            _plans[ship.StructureId] = plan;
            return old != null && old.Level == plan.Level ? plan.ChunksUnlike(old) : null;
        }

        /// <summary>The ship whose posters changed since the last call, one per call; null = none.</summary>
        public string TakePosterChange()
        {
            foreach (string id in _posterChanges)
            {
                _posterChanges.Remove(id);
                return id;
            }

            return null;
        }

        private void OnPostersChanged(string frame)
        {
            if (_plans.ContainsKey(frame))
            {
                _posterChanges.Add(frame);
            }
        }
    }
}
