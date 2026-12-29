// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Threading.Tasks;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The bells and plates of one station, derelict or giant ship in the flight scene. A giant has over a hundred thousand blocks, so its
    /// plan is made on a worker; its chunks wait for it (<see cref="Ready"/>) behind the far skin. The browser has no workers and makes
    /// it at once.
    /// </summary>
    internal sealed class StructureHullDetails
    {
        private readonly List<Vector3i> _changed = new List<Vector3i>();
        private Task<HullDetailPlan> _task;

        /// <summary>The plan, null while it is being made.</summary>
        public HullDetailPlan Plan { get; private set; }

        /// <summary>True once the chunks may be meshed.</summary>
        public bool Ready
        {
            get
            {
                if (_task == null || !_task.IsCompleted)
                {
                    return _task == null;
                }

                if (_task.Status == TaskStatus.RanToCompletion)
                {
                    Plan = _task.Result;
                    foreach (var cell in _changed)
                    {
                        Plan.ForgetAround(cell);
                    }
                }
                else
                {
                    Debug.LogWarning($"[HullDetails] A hull is drawn without its bells and plates: {_task.Exception?.GetBaseException().Message}");
                }

                _changed.Clear();
                _task = null;
                return true;
            }
        }

        /// <summary>Starts the plan of a structure; null for one that is no hull (an asteroid, floating debris).</summary>
        public static StructureHullDetails Begin(SpaceView.VoxStruct vs, GameContent content)
        {
            if (content == null || vs.Kind == "asteroid" || vs.Kind == "debris")
            {
                return null;
            }

            var cells = HullDetails.CellsOf(vs.Cells, vs.Mods, vs.Shapes);
            var options = new HullDetailOptions
            {
                Level = HullDetails.LevelNow,
                Large = vs.IsStation || vs.BigHull,
                Plates = !vs.Id.StartsWith("pstation:", System.StringComparison.Ordinal), // a player's own station stays as it was built
            };
            var details = new StructureHullDetails();
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                details.Plan = HullDetailPlan.Build(cells, content, options);
            }
            else
            {
                details._task = Task.Run(() => HullDetailPlan.Build(cells, content, options));
            }

            return details;
        }

        /// <summary>A block of the structure changed: the details on and beside it go.</summary>
        public void CellChanged(Vector3i cell)
        {
            if (_task != null)
            {
                _changed.Add(cell);
            }
            else
            {
                Plan?.ForgetAround(cell);
            }
        }
    }
}
