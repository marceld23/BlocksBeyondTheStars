// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Draws and moves the monorail trains (#2113). Every wagon is a hand-authored voxel grid (like the speeder hull) meshed
    /// once by <see cref="ChunkMesher"/> — a floor, low side walls with wide door openings, a roof on posts, the cab's
    /// windscreen and the seats of a seat wagon — with a <see cref="MeshCollider"/> that is always solid: riders stand on
    /// the floor and walk between the walls. Each frame every wagon is posed on the shared <see cref="RailSpline"/> at its
    /// arc (the cab's arc from the server, extrapolated by speed and direction between updates — bouncing off a line's
    /// ends like the server — and eased to each new one, see <see cref="TrainDrawArc"/>; the wagons hang behind it by the
    /// train's spacing and its fixed facing, #2741, so a reversal moves no wagon); a wagon's transform IS the rider's
    /// frame: local X across, Y up from the floor, Z toward the cab — the player controller parents itself to it while
    /// aboard and the remote avatars are placed with <see cref="Transform.TransformPoint"/>. It runs early in the frame (#2129) so the wagons are posed before
    /// the player controller syncs physics and moves a rider standing in one.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class TrainView : MonoBehaviour
    {
        public GameBootstrap Game;
        public RailView Rails;

        private sealed class Wagon
        {
            public GameObject Root;
            public string Item;
        }

        private sealed class Train
        {
            public GameObject Root;
            public readonly List<Wagon> Wagons = new List<Wagon>();
            public float DrawArc;
            public int DrawDirection = 1; // the drawing's own direction of travel (#2741: it bounces like the server's)
            public bool HasArc;
            public string Key = string.Empty; // the wagon list, to notice a coupling
            public int Horn = -1; // #3658: the server's honk count last heard (−1 = not yet seen)
            public int Facing; // #4507: the facing last posed (a Guardian train turned round at a line end snaps)
            public RailSpline Line; // #4755: the line last posed on, and the train list it was posed from
            public double PosedFrom;
            public double StaleList = -1.0; // the list that still counts on the line before (−1 = none)
        }

        /// <summary>#3658: the horn's clip and how loud it plays at the cab (positional, so it fades with distance).</summary>
        private const string HornClip = "train_horn";
        private const float HornVolume = 0.75f;

        private readonly Dictionary<string, Train> _trains = new Dictionary<string, Train>();
        private readonly HashSet<string> _live = new HashSet<string>();
        private readonly List<string> _stale = new List<string>();

        /// <summary>The wagon transform of a frame id (train:wagon), for the local player and the remote avatars.</summary>
        public bool TryGetWagon(string frameId, out Transform wagon)
        {
            wagon = null;
            if (!RailRules.TryParseFrame(frameId, out string trainId, out int index) || !_trains.TryGetValue(trainId, out var t))
            {
                return false;
            }

            if (index < 0 || index >= t.Wagons.Count || t.Wagons[index].Root == null)
            {
                return false;
            }

            wagon = t.Wagons[index].Root.transform;
            return true;
        }

        /// <summary>The nearest wagon of any train to a scene point (its train, its index, the distance), or null.</summary>
        public NetTrain NearestWagon(Vector3 scenePos, out int wagon, out float distance)
        {
            wagon = 0;
            distance = float.MaxValue;
            NetTrain best = null;
            if (Game?.Trains == null)
            {
                return null;
            }

            foreach (var t in Game.Trains)
            {
                if (t == null || !_trains.TryGetValue(t.Id, out var view))
                {
                    continue;
                }

                for (int i = 0; i < view.Wagons.Count; i++)
                {
                    var root = view.Wagons[i].Root;
                    if (root == null)
                    {
                        continue;
                    }

                    // The wagon's box, not its centre: a rider at a door is beside the wall, not at the middle.
                    var local = root.transform.InverseTransformPoint(scenePos);
                    float dx = Mathf.Max(0f, Mathf.Abs(local.x) - RailRules.HalfWidthOf(view.Wagons[i].Item));
                    float dz = Mathf.Max(0f, Mathf.Abs(local.z) - RailRules.WagonLength * 0.5f);
                    float dy = Mathf.Max(0f, Mathf.Abs(local.y - 1.2f) - 1.6f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (d < distance)
                    {
                        distance = d;
                        best = t;
                        wagon = i;
                    }
                }
            }

            return best;
        }

        /// <summary>#2129: the train whose wagon holds the feet at <paramref name="scenePos"/> — inside the walls, from just
        /// under the floor to below the roof — or null. Standing on the roof or beside the train is not inside. With an
        /// <paramref name="endSlack"/> a point up to that far past a wagon's open end still counts (the gap between two
        /// coupled wagons); the wagon it overshoots least wins.</summary>
        public NetTrain WagonAt(Vector3 scenePos, out int wagon, float endSlack = 0f)
        {
            wagon = 0;
            NetTrain best = null;
            float bestOver = float.MaxValue;
            if (Game?.Trains == null)
            {
                return null;
            }

            foreach (var t in Game.Trains)
            {
                if (t == null || !_trains.TryGetValue(t.Id, out var view) || view.Root == null || !view.Root.activeSelf)
                {
                    continue;
                }

                for (int i = 0; i < view.Wagons.Count; i++)
                {
                    var root = view.Wagons[i].Root;
                    if (root == null)
                    {
                        continue;
                    }

                    var local = root.transform.InverseTransformPoint(scenePos);
                    float over = Mathf.Max(0f, Mathf.Abs(local.z) - (RailRules.WagonLength * 0.5f));
                    if (Mathf.Abs(local.x) <= RailRules.HalfWidthOf(view.Wagons[i].Item) - 0.1f
                        && over <= endSlack && over < bestOver
                        && local.y >= -0.3f && local.y <= RailRules.WagonHeight - 0.4f)
                    {
                        best = t;
                        bestOver = over;
                        wagon = i;
                    }
                }
            }

            return best;
        }

        private void Update()
        {
            if (Game == null || Game.Trains == null || Rails == null)
            {
                return;
            }

            Reconcile();
            Pose();
            PlayHorns();
        }

        /// <summary>#3658: a train honks at an animal on its track — the server counts every honk up (<c>NetTrain.Horn</c>,
        /// at most one every few seconds), and each time the count grows the horn plays once at the cab. A train seen for
        /// the first time only remembers its count, so joining near a waiting train does not replay old honks.</summary>
        private void PlayHorns()
        {
            foreach (var t in Game.Trains)
            {
                if (t == null || !_trains.TryGetValue(t.Id, out var view))
                {
                    continue;
                }

                int heard = view.Horn;
                view.Horn = t.Horn;
                if (heard < 0 || t.Horn <= heard || view.Wagons.Count == 0 || view.Wagons[0].Root == null)
                {
                    continue;
                }

                ClientAudio.Instance?.At(HornClip, view.Wagons[0].Root.transform.position, 1f, HornVolume);
            }
        }

        private void Reconcile()
        {
            _live.Clear();
            foreach (var t in Game.Trains)
            {
                if (t != null && !string.IsNullOrEmpty(t.Id))
                {
                    _live.Add(t.Id);
                }
            }

            _stale.Clear();
            foreach (var kv in _trains)
            {
                if (!_live.Contains(kv.Key))
                {
                    _stale.Add(kv.Key);
                }
            }

            foreach (var id in _stale)
            {
                if (_trains[id].Root != null)
                {
                    Destroy(_trains[id].Root);
                }

                _trains.Remove(id);
            }

            foreach (var t in Game.Trains)
            {
                if (t == null || string.IsNullOrEmpty(t.Id))
                {
                    continue;
                }

                if (!_trains.TryGetValue(t.Id, out var view) || view.Root == null)
                {
                    view = new Train { Root = new GameObject("Train " + t.Id) };
                    view.Root.transform.SetParent(transform, false);
                    _trains[t.Id] = view;
                }

                string key = string.Join("+", t.Wagons ?? System.Array.Empty<string>());
                if (key != view.Key)
                {
                    view.Key = key;
                    RebuildWagons(view, t);
                }
            }
        }

        private void RebuildWagons(Train view, NetTrain t)
        {
            foreach (var w in view.Wagons)
            {
                if (w.Root != null)
                {
                    Destroy(w.Root);
                }
            }

            view.Wagons.Clear();
            var wagons = t.Wagons ?? System.Array.Empty<string>();
            for (int i = 0; i < wagons.Length; i++)
            {
                var root = new GameObject("Wagon " + i + " " + wagons[i]);
                root.transform.SetParent(view.Root.transform, false);
                BuildWagonMesh(root, wagons[i], i == 0);
                view.Wagons.Add(new Wagon { Root = root, Item = wagons[i] });
            }
        }

        /// <summary>The train's drawn arc: the server's last arc run on by its speed (#3444: the velocity it sends) and
        /// direction, eased toward each update.</summary>
        private void Pose()
        {
            double now = Time.timeAsDouble;
            foreach (var t in Game.Trains)
            {
                if (t == null || !_trains.TryGetValue(t.Id, out var view))
                {
                    continue;
                }

                var spline = Rails.SplineOf(t.LineId);
                if (spline == null && view.Line != null && view.PosedFrom == Game.TrainsReceivedAt)
                {
                    continue; // #4755: its line has another number now and the train list with it is not here yet: it stays drawn
                }

                view.Root.SetActive(spline != null);
                if (spline == null || WaitsForNewArc(view, spline))
                {
                    continue;
                }

                // #3444: the speed the server runs it at right now (it eases in and brakes into stops); an older server
                // sends none, and its running train is drawn at its setting's old fixed speed.
                float speed = TrainDrawArc.PredictSpeed(t.Velocity, t.Halted, t.Autopilot, t.Speed);
                float age = (float)System.Math.Max(0.0, now - Game.TrainsReceivedAt);

                // #2741: the wagons are posed by the train's fixed facing (an older server sends none: its direction), so a
                // reversal at a line end only turns the direction round — the drawing bounces there like the server does.
                int facing = RailRules.PoseFacing(t.Facing, t.Direction);
                if (view.HasArc && view.Facing != facing)
                {
                    view.HasArc = false; // #4507: turned round (head leading again): snap, never ease along the train
                }

                view.Facing = facing;
                float span = RailRules.TrainSpan(t.Wagons?.Length ?? 0);
                var (drawArc, drawDirection) = TrainDrawArc.Step(
                    view.HasArc, view.DrawArc, view.DrawDirection,
                    t.Arc, t.Direction, facing, speed, age,
                    Time.deltaTime, spline.TotalArc, span, spline.Closed);
                view.DrawArc = drawArc;
                view.DrawDirection = drawDirection;
                view.HasArc = true;

                for (int i = 0; i < view.Wagons.Count; i++)
                {
                    var root = view.Wagons[i].Root;
                    if (root == null)
                    {
                        continue;
                    }

                    float arc = spline.NormalizeArc(RailRules.WagonArc(view.DrawArc, i, facing));
                    var (pos, yaw) = spline.PoseAt(arc, facing);
                    root.transform.position = Game.ScenePos(pos.X, pos.Y, pos.Z);
                    root.transform.rotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)), Vector3.up);
                }
            }
        }

        /// <summary>#4755: a train whose line was built anew stays drawn where it is until the first train list after it (the
        /// server sends the lines first and the trains right behind; a line with a new number, which the old list does not
        /// name, is caught in <see cref="Pose"/>), then takes that list's arc without easing: the arc
        /// counts from another pylon now, the place in the world is the same.</summary>
        private bool WaitsForNewArc(Train view, RailSpline spline)
        {
            double list = Game.TrainsReceivedAt;
            if (!ReferenceEquals(view.Line, spline))
            {
                if (view.Line != null && view.HasArc && !TrainDrawArc.SamePlace(view.Line, spline, view.DrawArc))
                {
                    view.HasArc = false;
                    view.StaleList = view.PosedFrom;
                }

                view.Line = spline;
            }

            if (view.StaleList == list)
            {
                return true;
            }

            view.StaleList = -1.0;
            view.PosedFrom = list;
            return false;
        }

        // ------------------------------------------------------------------------------------------------
        // The wagon meshes
        // ------------------------------------------------------------------------------------------------

        // The grid and the furnishing are shared data (RailWagonLayout): the seats the server hands out sit on these cells.

        /// <summary>#4040: how far the wall skin's grid is spread across the wagon (x scale about the wagon's middle): 1.5 cm
        /// out on each side, so the skin's outer face never shares a plane with a berth's mattress, which reaches the wall.</summary>
        private const float WallSkinSpread = 1.01f;

        private void BuildWagonMesh(GameObject root, string item, bool cab)
        {
            if (Game.ChunkMaterial == null || Game.Atlas == null || Game.Content == null)
            {
                return;
            }

            var mats = Game.ChunkMaterialTransparent != null
                ? new[] { Game.ChunkMaterial, Game.ChunkMaterialTransparent }
                : new[] { Game.ChunkMaterial };
            // #4505: the Guardian train is dark all over (its red lamps glow on their own).
            var hull = GuardianTrainRules.IsGuardianWagon(item) ? new Color(0.22f, 0.22f, 0.26f)
                : cab ? new Color(0.55f, 0.72f, 0.92f) : new Color(0.82f, 0.85f, 0.9f);
            var paint = ShipMeshBuilder.HullPaint(Game.Content, hull);
            BuildGridMesh(root, "Hull", RailWagonLayout.Cells(item, cab), mats, paint, 1f, item);
            // #4040: the thin outer wall behind the benches and berths, which stand in the wall's own cells — a grid of its own
            // (one block per cell), so a bench and the wall behind it can share a cell.
            BuildGridMesh(root, "WallSkin", RailWagonLayout.WallSkin(item, cab), mats, paint, WallSkinSpread, item);
        }

        private void BuildGridMesh(GameObject root, string name, IReadOnlyList<RailWagonLayout.Cell> grid, Material[] mats,
            System.Func<BlockId, Color> paint, float spreadX, string item)
        {
            var cells = new Dictionary<Vector3i, (BlockId Block, int Shape)>();
            foreach (var c in grid)
            {
                var id = Id(c.Block);
                if (!id.IsAir)
                {
                    cells[new Vector3i(c.X, c.Y, c.Z)] = (id, c.Shape);
                }
            }

            if (cells.Count == 0)
            {
                return;
            }

            BlockId CellAt(int x, int y, int z) => cells.TryGetValue(new Vector3i(x, y, z), out var b) ? b.Block : BlockId.Air;
            // #3471: the benches and berths are shaped cells — the mesher must see their forms, or the floor under a bench
            // stays culled as if a full cube stood on it (the hole the seated eye looked through).
            int ShapeAt(int x, int y, int z) => cells.TryGetValue(new Vector3i(x, y, z), out var b) ? b.Shape : 0;
            var chunk = new ChunkData(new ChunkCoord(0, 0, 0));
            foreach (var kv in cells)
            {
                chunk.Set(kv.Key.X, kv.Key.Y, kv.Key.Z, kv.Value.Block);
                if (kv.Value.Shape != 0)
                {
                    chunk.SetShape(kv.Key.X, kv.Key.Y, kv.Key.Z, kv.Value.Shape);
                }
            }

            var (mesh, collider) = ChunkMesher.Build(chunk, Game.Content, CellAt, Game.Atlas, paintTint: paint, worldShape: ShapeAt);
            if (mesh.vertexCount == 0)
            {
                Destroy(mesh);
                if (collider != null)
                {
                    Destroy(collider);
                }

                return;
            }

            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            // Centre the grid on the wagon pose: the floor's top face is the frame's y = 0, the middle of the width its x = 0
            // (a spread grid scales about that middle).
            var origin = RailWagonLayout.GridOriginOf(item); // #4505: a Guardian wagon is 5 cells wide
            go.transform.localPosition = new Vector3(origin.X * spreadX, origin.Y, origin.Z);
            go.transform.localScale = new Vector3(spreadX, 1f, 1f);
            if (collider != null)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = collider;
            }

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            go.AddComponent<OwnedProceduralMesh>();
        }

        private BlockId Id(string key) => Game.Content.GetBlock(key)?.NumericId ?? BlockId.Air;
    }
}
