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
    /// Renders every hover speeder on the current world as its blocks, meshed on the path of the ships: a standard vehicle from
    /// <see cref="VehicleVoxels"/> (#4771), one built at a vehicle workshop from the player's design. It positions each vehicle (a parked speeder at its authoritative spot,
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
            public bool Solid;                   // whether that collider is on; a new vehicle starts without (VehicleHull.IsSolidFor)
            public int HullColor = int.MinValue; // forces the first build
            public Vector3 LastPos;
            public float DustTimer;
            public bool HasPos;
            public bool Boat;                    // a boat: wake instead of dust, no engine glow (#1215)
            public string Design;                // the owner's own design the mesh was built from (#4260); null forces the first build
            public HullDetailLevel Level;        // the level the mesh was built for: another preset builds it again (#4771)
            public VehicleCells Cells;           // the blocks of a standard vehicle; null for a built design (#4771)
            public float Height = VehicleHull.Height; // the hull box's height: one layer more for a built design (#4260)
        }

        private readonly Dictionary<string, Obj> _objs = new();
        private WeaponFx _fx;
        private Material _glowMat;

        // From the root (the driver's feet) to the low corner of the hull box: the driver stands in the middle of the seat's cell.
        private static readonly Vector3 MeshOffset = new Vector3(VehicleHull.OffsetX, VehicleHull.SpeederOffsetY, VehicleHull.OffsetZ);
        private static readonly Vector3 BoatMeshOffset = new Vector3(VehicleHull.OffsetX, VehicleHull.BoatOffsetY, VehicleHull.OffsetZ);

        /// <summary>The speeder's mesh offset from its root, for the held miniature (#2534).</summary>
        internal static Vector3 SpeederMeshOffset => MeshOffset;

        /// <summary>The two engine glows of a speeder built at a workshop, root-local on the stern faces of its two rear corner blocks.</summary>
        internal static readonly Vector3[] EngineGlows = { new Vector3(-1f, 0.45f, -2.45f), new Vector3(1f, 0.45f, -2.45f) };

        /// <summary>The same two of a standard speeder, in the bells of its engine blocks (#4771); the held miniature puts its own at the
        /// same spots.</summary>
        internal static readonly Vector3[] BellGlows = { new Vector3(-1f, 1.3f, -2.6f), new Vector3(1f, 1.3f, -2.6f) };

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

                if (LooksDifferent(s, obj))
                {
                    BuildMesh(s, obj);
                }

                PositionAndAnimate(s, obj);
            }
        }

        /// <summary>Whether the vehicle no longer looks like its mesh: another hull colour, a design built or reset at a vehicle workshop
        /// (#4260), or another preset. Notes the new look.</summary>
        private static bool LooksDifferent(NetSpeeder s, Obj obj)
        {
            string design = s.Design ?? string.Empty;
            var level = HullDetails.LevelNow;
            if (obj.HullColor == s.HullColor && obj.Design == design && obj.Level == level)
            {
                return false;
            }

            obj.HullColor = s.HullColor;
            obj.Design = design;
            obj.Level = level;
            return true;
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
            // It turns solid only once the player is clear of it: a speeder unfolds with its stern where they stand (#4771).
            if (obj.Collider != null)
            {
                bool driven = !string.IsNullOrEmpty(s.DriverId);
                Vector3 local = t.InverseTransformPoint(Game.PlayerPosition);
                Vector3 off = obj.Boat ? BoatMeshOffset : MeshOffset;
                obj.Solid = !driven && VehicleHull.IsSolidFor(obj.Solid, obj.Cells, local.x, local.y, local.z, off.x, off.y, off.z, obj.Height);
                if (obj.Collider.enabled != obj.Solid)
                {
                    obj.Collider.enabled = obj.Solid;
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
                    _fx.Sparks(t.position + Vector3.down * 0.35f - t.forward * 2.4f, new Color(0.78f, 0.9f, 1f), 3);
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

        /// <summary>Builds the vehicle from its blocks, mesh and collider in one: a standard one like a ship, with its forms, the hull colour,
        /// bells and plates (#4771), and two engine-glow cubes at the rear. A design the owner built at a vehicle workshop (#4260) keeps
        /// its blocks' own look and dye (no hull paint), in a box one layer higher.</summary>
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
            bool own = VehicleVoxels.HasOwnLook(s.Kind); // #4504: no design ever replaces the Guardian speeder
            bool built = VehicleVoxels.TryDesignCells(s.Design, Block, out var cells, out var dyes) && !own;
            var vehicle = built ? new VehicleCells(cells, dyes) : VehicleVoxels.Cells(s.Kind, Block);
            obj.Height = built ? VehicleHull.DesignHeight : VehicleHull.Height;
            obj.Cells = built ? null : vehicle; // a built design is judged by its box alone
            if (vehicle.Blocks.Count == 0)
            {
                return;
            }

            var mats = Game.ChunkMaterialTransparent != null
                ? new[] { Game.ChunkMaterial, Game.ChunkMaterialTransparent }
                : new[] { Game.ChunkMaterial };

            // A built design is drawn as the player laid it: no hull paint, no bells, no plates. Unpainted default of the others: the
            // speeder's silver-blue, the boat's warm wood.
            var (mesh, collider) = built
                ? ShipMeshBuilder.BuildGrid(Game.Content, Game.Atlas, vehicle, null, null, collider: true)
                : ShipMeshBuilder.BuildVehicle(Game.Content, Game.Atlas, s.Kind, vehicle,
                    s.HullColor != 0 ? s.HullColor : DefaultHullColor(obj.Boat), collider: true);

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
                    mc.enabled = obj.Solid; // as it was before a rebuild
                    obj.Collider = mc;
                }

                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                go.AddComponent<OwnedProceduralMesh>(); // frees both meshes with the child: a recolor, a rebuild, the vehicle gone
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

            // Engine glow at the rear. On a built design each glow sits on its stern corner block of the floor only when the player put
            // a block there (#4260).
            var glows = built ? EngineGlows : BellGlows;
            if (!built || vehicle.Blocks.ContainsKey(new Vector3i(0, 0, 0)))
            {
                obj.Glow0 = MakeGlow(root.transform, glows[0], own);
            }

            if (!built || vehicle.Blocks.ContainsKey(new Vector3i(2, 0, 0)))
            {
                obj.Glow1 = MakeGlow(root.transform, glows[1], own);
            }

            if (own)
            {
                GuardianSpeederLook.Attach(root.transform); // #4504: the beam of its headlights
            }
        }

        private Transform MakeGlow(Transform parent, Vector3 localPos, bool blue)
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
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = _glowMat;
            if (blue)
            {
                var tint = new MaterialPropertyBlock(); // the Guardian speeder's engines burn in its own blue
                tint.SetColor("_Color", ShaderColor.Srgb(GuardianSpeederLook.Blue));
                renderer.SetPropertyBlock(tint);
            }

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

        /// <summary>The unpainted hull colour (0xRRGGBB): the speeder's silver-blue, the boat's warm wood.</summary>
        public static int DefaultHullColor(bool boat) => boat ? 0xB07A46 : 0x9FB6D6;
    }
}
