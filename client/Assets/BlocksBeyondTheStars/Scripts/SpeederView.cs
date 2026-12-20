// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Renders every hover speeder on the current world as a small voxel OBJECT (the same chunk-meshed look the
    /// ships use, painted in the owner's hull colour), positions it (a parked speeder at its authoritative spot,
    /// a driven one following its driver), and adds the hover dust + engine glow plus the deploy/destruction
    /// bursts. Render-only — the speeders are server-authoritative; the client just shows what the
    /// <see cref="GameBootstrap.Speeders"/> snapshot describes. A PARKED vehicle is solid (#1662: you used to walk
    /// straight through a 3×5 hull and stand in the middle of it); the collider is switched off while the vehicle
    /// is driven, so it never fights the driver's character controller, and while the local player is inside
    /// its bounds, so a body that is somehow in there can step out instead of being held.
    /// </summary>
    public sealed class SpeederView : MonoBehaviour
    {
        public GameBootstrap Game;

        private sealed class Obj
        {
            public GameObject Root;
            public Transform Glow0;
            public Transform Glow1;
            public MeshCollider Collider;        // the parked hull's collider (off while driven / while the local player is inside)
            public int HullColor = int.MinValue; // forces the first build
            public Vector3 LastPos;
            public float DustTimer;
            public bool HasPos;
            public bool Boat;                    // built from the boat's HullCells(): wake instead of dust, no engine glow (#1215)
            public string Design;                // the owner's own design the mesh was built from (#4260); null forces the first build
            public float Height = VehicleHull.Height; // the hull box's height: one layer more for a built design (#4260)
        }

        private readonly Dictionary<string, Obj> _objs = new();
        private WeaponFx _fx;
        private Material _glowMat;

        // The centred mesh offset (the design spans x:0..2, z:0..4) so the seat sits on the root (the driver).
        private static readonly Vector3 MeshOffset = new Vector3(-1f, -0.2f, -2f);
        private static readonly Vector3 BoatMeshOffset = new Vector3(-1f, -0.8f, -2f);

        /// <summary>The speeder's mesh offset from its root, for the held miniature (#2534).</summary>
        internal static Vector3 SpeederMeshOffset => MeshOffset;

        /// <summary>The speeder's two engine glows at the rear, root-local (design z=0 → root-local z = -2 after
        /// centring); the held miniature (#2534) puts its own at the same spots.</summary>
        internal static readonly Vector3[] EngineGlows = { new Vector3(-0.7f, 0.45f, -1.95f), new Vector3(0.7f, 0.45f, -1.95f) };

        private void Update()
        {
            if (Game == null)
            {
                return;
            }

            if (_fx == null)
            {
                _fx = Object.FindAnyObjectByType<WeaponFx>();
            }

            Reconcile();
            DrainFx();
        }

        // Reused across frames — Reconcile runs every Update; fresh sets/lists there are steady GC churn.
        private readonly HashSet<string> _liveScratch = new HashSet<string>();
        private readonly List<string> _staleScratch = new List<string>();

        private void Reconcile()
        {
            // Build the set of ids the server currently reports.
            var live = _liveScratch;
            live.Clear();
            foreach (var s in Game.Speeders)
            {
                if (s != null && !string.IsNullOrEmpty(s.Id))
                {
                    live.Add(s.Id);
                }
            }

            // Drop speeders that are gone (packed up, destroyed, owner left, world switch).
            var stale = _staleScratch;
            stale.Clear();
            foreach (var kv in _objs)
            {
                if (!live.Contains(kv.Key))
                {
                    stale.Add(kv.Key);
                }
            }

            foreach (var id in stale)
            {
                if (_objs[id].Root != null)
                {
                    Destroy(_objs[id].Root);
                }

                _objs.Remove(id);
            }

            // (Re)build + position the rest.
            foreach (var s in Game.Speeders)
            {
                if (s == null || string.IsNullOrEmpty(s.Id))
                {
                    continue;
                }

                if (!_objs.TryGetValue(s.Id, out var obj) || obj.Root == null)
                {
                    obj = new Obj { Root = new GameObject($"Speeder {s.OwnerId}") };
                    obj.Root.transform.SetParent(transform, false);
                    _objs[s.Id] = obj;
                }

                string design = s.Design ?? string.Empty;
                if (obj.HullColor != s.HullColor || obj.Design != design)
                {
                    obj.HullColor = s.HullColor;
                    obj.Design = design; // #4260: a design built or reset at a vehicle workshop re-meshes the hull
                    BuildMesh(s, obj);
                }

                PositionAndAnimate(s, obj);
            }
        }

        /// <summary>Places the speeder: the local player's driven speeder rides on the player pose (smooth, local);
        /// every other speeder eases toward its authoritative pose (parked, or a remote driver's broadcast pose).</summary>
        private void PositionAndAnimate(NetSpeeder s, Obj obj)
        {
            bool localDriven = !string.IsNullOrEmpty(s.DriverId) && s.DriverId == Game.LocalPlayerId;

            Vector3 target;
            float yaw;
            if (localDriven)
            {
                target = Game.PlayerPosition;
                yaw = Game.PlayerYaw;
            }
            else
            {
                target = Game.ScenePos(s.X, s.Y, s.Z);
                yaw = s.Yaw;
            }

            var t = obj.Root.transform;
            if (!obj.HasPos)
            {
                t.position = target;
                obj.LastPos = target;
                obj.HasPos = true;
            }
            else
            {
                // Local pose is exact; remote/parked poses lerp so the ~2.5 Hz broadcast looks smooth.
                t.position = localDriven ? target : Vector3.Lerp(t.position, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
            }

            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.Euler(0f, yaw, 0f), 1f - Mathf.Exp(-12f * Time.deltaTime));

            // Solid only while parked (#1662). A driven hull would collide with its own driver's capsule (and a
            // remote driver's body), and a local player standing inside the bounds — dismounted before the
            // server stepped them off, or walked in while it was disabled — must be able to walk out. "Inside"
            // is the hull box itself shrunk by the capsule radius (VehicleHull, #1669): the old root-centred
            // box overhung the hull on two sides (walk-through) and counted the hull's roof as inside (fall-through).
            if (obj.Collider != null)
            {
                bool driven = !string.IsNullOrEmpty(s.DriverId);
                Vector3 local = t.InverseTransformPoint(Game.PlayerPosition);
                Vector3 off = obj.Boat ? BoatMeshOffset : MeshOffset;
                bool localInside = !driven && VehicleHull.Encloses(local.x, local.y, local.z, off.x, off.y, off.z, height: obj.Height);
                bool solid = !driven && !localInside;
                if (obj.Collider.enabled != solid)
                {
                    obj.Collider.enabled = solid;
                }
            }

            // Hover dust while moving, scaled by ground speed — a boat throws a white wake off the stern instead.
            float speed = (t.position - obj.LastPos).magnitude / Mathf.Max(1e-4f, Time.deltaTime);
            obj.LastPos = t.position;
            obj.DustTimer -= Time.deltaTime;
            if (_fx != null && obj.DustTimer <= 0f)
            {
                if (obj.Boat && speed > 1.5f)
                {
                    obj.DustTimer = 0.12f;
                    _fx.Sparks(t.position + Vector3.down * 0.35f - t.forward * 1.4f, new Color(0.78f, 0.9f, 1f), 3);
                }
                else if (!obj.Boat && speed > 2.5f)
                {
                    obj.DustTimer = 0.09f;
                    _fx.Dust(t.position + Vector3.down * 0.15f - t.forward * 0.6f, 2);
                }
            }

            // Engine glow pulses with movement (idle dim, cruising bright).
            float glow = Mathf.Clamp01(0.25f + speed * 0.06f);
            float s0 = 0.12f + 0.10f * glow + 0.03f * Mathf.Sin(Time.time * 18f);
            if (obj.Glow0 != null) obj.Glow0.localScale = Vector3.one * s0;
            if (obj.Glow1 != null) obj.Glow1.localScale = Vector3.one * s0;
        }

        /// <summary>Meshes the speeder hull (one small voxel grid → one ChunkMesher pass) painted in the hull
        /// colour, plus two cyan engine-glow cubes at the rear. A design the owner built at a vehicle workshop (#4260)
        /// replaces the standard cells: its blocks keep their own look and dye (no hull paint), in a box one layer higher.</summary>
        private void BuildMesh(NetSpeeder s, Obj obj)
        {
            var root = obj.Root;
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                Destroy(root.transform.GetChild(i).gameObject);
            }

            obj.Glow0 = obj.Glow1 = null;
            obj.Collider = null;

            if (Game.ChunkMaterial == null || Game.Atlas == null || Game.Content == null)
            {
                return;
            }

            obj.Boat = s.Kind == "boat";
            BlockId? Block(string key) => Game.Content.GetBlock(key) is { } def ? def.NumericId : (BlockId?)null;
            // #4504: a vehicle with an authored look of its own (the Guardian speeder) is drawn like a built design — its
            // cells keep their own dyes, no hull paint — but in the standard box, and no design ever replaces it.
            bool own = VehicleVoxels.HasOwnLook(s.Kind);
            Dictionary<Vector3i, BlockId> cells;
            Dictionary<Vector3i, (int Tint, int Glow)> dyes;
            bool custom;
            if (own)
            {
                cells = VehicleVoxels.GuardianSpeederCells(Block, out dyes);
                custom = true;
            }
            else
            {
                custom = VehicleVoxels.TryDesignCells(s.Design, Block, out cells, out dyes);
                if (!custom)
                {
                    cells = HullCells(Game.Content, obj.Boat);
                }
            }

            obj.Height = custom && !own ? VehicleHull.DesignHeight : VehicleHull.Height;
            if (cells.Count == 0)
            {
                return;
            }

            var mats = Game.ChunkMaterialTransparent != null
                ? new[] { Game.ChunkMaterial, Game.ChunkMaterialTransparent }
                : new[] { Game.ChunkMaterial };

            // Unpainted default: the speeder's silver-blue, the boat's warm wood. A built design is not painted at all.
            int hull = s.HullColor != 0 ? s.HullColor : DefaultHullColor(obj.Boat);
            var paint = custom
                ? null
                : ShipMeshBuilder.HullPaint(Game.Content,
                    new Color(((hull >> 16) & 0xFF) / 255f, ((hull >> 8) & 0xFF) / 255f, (hull & 0xFF) / 255f));

            BlockId CellAt(int x, int y, int z) => cells.TryGetValue(new Vector3i(x, y, z), out var b) ? b : BlockId.Air;

            var coord = new ChunkCoord(0, 0, 0);
            var chunk = new ChunkData(coord);
            foreach (var kv in cells)
            {
                chunk.Set(kv.Key.X, kv.Key.Y, kv.Key.Z, kv.Value);
                if (custom && dyes.TryGetValue(kv.Key, out var dye))
                {
                    chunk.SetModifier(kv.Key.X, kv.Key.Y, kv.Key.Z, dye.Tint, dye.Glow); // a dyed block keeps its dye (#4260)
                }
            }

            // No worldShape delegate (unlike the ship paths in #420 M12): the hull is a grid of whole cubes — the
            // standard designs of HullCells() and a built design alike (the workshop refuses shaped blocks) — so no
            // cube face can border a shaped neighbour and there are no see-through holes to rescue.
            var (mesh, collider) = ChunkMesher.Build(chunk, Game.Content, CellAt, Game.Atlas, paintTint: paint);

            if (mesh.vertexCount > 0)
            {
                var go = new GameObject(obj.Boat ? "BoatHull" : "SpeederHull");
                go.transform.SetParent(root.transform, false);
                // The boat hull hangs lower so it sits IN the water (the driver floats 0.35 above the waterline,
                // the hull bottom ~0.45 below it) instead of perching on top like a hovering sled.
                go.transform.localPosition = obj.Boat ? BoatMeshOffset : MeshOffset;
                if (collider != null)
                {
                    // The collider FIRST (same order as the landed ship, #1528): a MeshCollider added after the
                    // MeshFilter adopts the non-readable render mesh and logs a cook error. Parked = solid (#1662);
                    // PositionAndAnimate switches it off while driven.
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = collider;
                    mc.enabled = string.IsNullOrEmpty(s.DriverId);
                    obj.Collider = mc;
                }

                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                go.AddComponent<OwnedProceduralMesh>(); // freed by the child teardown on the next recolor/rebuild
            }
            else
            {
                Destroy(mesh); // empty grid — free the mesh instead of orphaning it
                if (collider != null)
                {
                    Destroy(collider);
                }
            }

            if (obj.Boat)
            {
                return; // no engine glow on a boat — the wake is its motion cue
            }

            // Engine glow at the rear (design z=0 → root-local z = -2 after centring). On a built design each glow sits on
            // its stern corner block of the floor only when the player put a block there (#4260).
            if (!custom || cells.ContainsKey(new Vector3i(0, 0, 0)))
            {
                obj.Glow0 = MakeGlow(root.transform, EngineGlows[0]);
            }

            if (!custom || cells.ContainsKey(new Vector3i(2, 0, 0)))
            {
                obj.Glow1 = MakeGlow(root.transform, EngineGlows[1]);
            }

            if (own)
            {
                GuardianSpeederLook.Attach(root.transform); // #4504: the laser barrel, the headlight glows and beam
            }
        }

        private Transform MakeGlow(Transform parent, Vector3 localPos)
        {
            if (_glowMat == null)
            {
                var shader = Shader.Find("Unlit/Color") ?? Shader.Find("BlocksBeyondTheStars/VertexColorOpaque");
                _glowMat = new Material(shader) { color = ShaderColor.Srgb(new Color(0.35f, 0.85f, 1f)) };
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "EngineGlow";
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * 0.16f;
            go.GetComponent<Renderer>().sharedMaterial = _glowMat;
            return go.transform;
        }

        /// <summary>Plays the queued one-shot speeder effects (deploy shimmer / destruction burst) at their spot.</summary>
        private void DrainFx()
        {
            if (Game.PendingSpeederFx.Count == 0 || _fx == null)
            {
                return;
            }

            foreach (var fx in Game.PendingSpeederFx)
            {
                var at = Game.ScenePos(fx.X, fx.Y, fx.Z) + Vector3.up * 0.5f;
                if (fx.Kind == "explode")
                {
                    _fx.Flash(at, new Color(1f, 0.6f, 0.2f), 1.4f);
                    _fx.Sparks(at, new Color(1f, 0.55f, 0.18f), 22);
                    _fx.Sparks(at, new Color(0.3f, 0.3f, 0.3f), 14);
                    FxDecals.Crater(at, 2.5f, FxDecals.CraterKind.Wreck); // #3058: a scorched patch with embers (High only)
                }
                else if (fx.Kind == "splash") // a boat set onto the water (#1215)
                {
                    _fx.Sparks(at, new Color(0.72f, 0.88f, 1f), 18);
                    _fx.Pulse(at, new Color(0.5f, 0.8f, 1f));
                }
                else // "deploy"
                {
                    _fx.Pulse(at, new Color(0.4f, 0.9f, 1f));
                    _fx.Flash(at, new Color(0.5f, 0.95f, 1f), 0.7f);
                }
            }

            Game.PendingSpeederFx.Clear();
        }

        /// <summary>The voxel design of a speeder or (<paramref name="boat"/>) a boat — chassis, rails, backrest and glass
        /// windscreen; or the wooden hull with its bow, gunwales, transom and outboard motor (#1215). The designs live in
        /// <see cref="VehicleVoxels"/>, shared with the miniature held in the hand (#2534). Built from blocks that always
        /// exist; a missing key falls back along its chain.</summary>
        public static Dictionary<Vector3i, BlockId> HullCells(GameContent content, bool boat)
        {
            BlockId? Block(string key) => content?.GetBlock(key) is { } def ? def.NumericId : (BlockId?)null;
            return boat ? VehicleVoxels.BoatCells(Block) : VehicleVoxels.SpeederCells(Block);
        }

        /// <summary>The unpainted hull colour (0xRRGGBB): the speeder's silver-blue, the boat's warm wood.</summary>
        public static int DefaultHullColor(bool boat) => boat ? 0xB07A46 : 0x9FB6D6;
    }
}
