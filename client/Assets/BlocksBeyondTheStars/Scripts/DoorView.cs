// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Renders + collides the world's doors (<see cref="DoorList"/>). A doorway opening stays air in the
    /// voxel world; this fills it with a dynamic door whose <see cref="BoxCollider"/> blocks the player while
    /// closed and lifts while open. Two kinds: sci-fi <b>slide</b> doors (two panels swoosh apart) and
    /// <b>hinge</b> doors (a leaf swings ~90°). The server owns open/closed state — slide doors auto-open near
    /// players, hinge doors toggle on E (see <see cref="NearestHinge"/>). Mirrors <see cref="NpcView"/>.
    /// </summary>
    public sealed class DoorView : MonoBehaviour
    {
        public GameBootstrap Game;

        /// <summary>#4620: the locks of the doors players hung: names, hints, the press of E. Comes with every door view.</summary>
        public DoorLockFace Locks { get; private set; }

        private void Awake()
        {
            Locks = gameObject.AddComponent<DoorLockFace>();
            Locks.View = this;
        }

        private const float Height = DoorGeometry.Height;       // the shared door geometry (#1975): 2.8, covers the 3-tall doorway
        private const float Thickness = DoorGeometry.Thickness;
        private const float AnimSpeed = 6f;     // how fast a door visually slides/swings toward its state

        private sealed class Door
        {
            public GameObject Go;
            public Transform Pivot;        // rotates the whole door so the wall axis lines up
            public Transform PanelA, PanelB; // slide: the two panels; hinge: PanelA is the leaf
            public BoxCollider Collider;
            public string Kind;
            public Vector3 World;          // canonical world pos (gap centre, floor)
            public float Width;
            public bool AxisX;
            public bool Mirrored;          // hinge: the leaf hangs on the RIGHT jamb — the right half of a double door (#1729)
            public DoorPairs.Sides Partners; // hinge: the local sides sharing a jamb with a partner leaf — no post there (#1852)
            public bool Open;
            public int Mode;               // #2048: 0 normal, 1 locked (red), 2 held open (green) — the Crystal Net's say
            public GameObject ModeLamp;    // #2098: the small lamp above the doorway that shows Mode (null when normal)
            public bool Posed;             // its panels stand where Anim says — a resting door is not re-posed every frame
            public float Anim;             // 0 closed → 1 open, eased toward Open
            public Transform Field;        // energy door: the translucent blue field shown in the open doorway
            public Material FieldMat;      // its material (alpha fades in with Anim) — item 35
        }

        private readonly Dictionary<int, Door> _doors = new Dictionary<int, Door>();
        private bool _subscribed;
        private bool _listed;          // #4669: the server named this world's doors since the last reset

        /// <summary>#4669: the doors the last lists took away, and when: a ship that lifts off takes its doors with it, and the
        /// lift-off still has to show them shut.</summary>
        private readonly List<(Vector3 World, float At)> _gone = new List<(Vector3, float)>();
        private const float GoneSeconds = 5f;
        private int _eTarget;          // #2147: the hand door E works this frame, as the player controller chose it
        private int _eTargetFrame = -1;

        // #2817: the hatch of the player's own ship closing behind them — the airlock's pressure hiss follows the slide.
        private const float HatchHissDelay = 0.7f;   // the slide (1.3 s) has nearly settled
        private const float HatchHissVolume = 0.7f;
        private float _hatchHissAt = -1f;
        private Vector3 _hatchHissPos;

        private void Update()
        {
            if (!_subscribed && Game?.Network != null)
            {
                Game.Network.DoorsReceived += OnDoors;
                Game.Network.WorldResetReceived += OnWorldReset;
                _subscribed = true;
            }

            if (_hatchHissAt >= 0f && Time.time >= _hatchHissAt)
            {
                _hatchHissAt = -1f;
                var audio = ClientAudio.Instance;
                if (audio != null)
                {
                    audio.At("station_board", _hatchHissPos, 1f, HatchHissVolume); // the synthetic airlock (ProceduralAudio)
                }
            }

            foreach (var d in _doors.Values)
            {
                d.Go.transform.position = Game != null ? Game.ScenePos(d.World.x, d.World.y, d.World.z) : d.World;

                float target = d.Open ? 1f : 0f;
                float before = d.Anim;
                d.Anim = Mathf.MoveTowards(d.Anim, target, Time.deltaTime * AnimSpeed);
                // Only a MOVING door is posed (#1956): a city has hundreds of doors and nearly all of them rest.
                // The one exception is an open energy door, whose field shimmers every frame.
                if (!d.Posed || d.Anim != before || (d.FieldMat != null && d.Anim > 0f))
                {
                    Animate(d);
                    d.Posed = true;
                }

                // The collider blocks passage until the door is mostly open (so you can't slip through a crack).
                if (d.Collider != null)
                {
                    d.Collider.enabled = d.Anim < 0.5f;
                }
            }
        }

        /// <summary>Door kinds that swing on a single leaf and are opened by hand with E. The wooden door is the
        /// cheap early-game variant of the hinge door, so it looks and behaves the same way — only the material
        /// (and the recipe: wood instead of metal panels + a gear) differs.</summary>
        private static bool IsHinged(string kind) => DoorBlocks.IsHandOperated(kind); // the shared list (#1975)

        private void Animate(Door d)
        {
            float w = d.Width;
            if (IsHinged(d.Kind))
            {
                // Swing the leaf around its jamb edge by up to ~96°. A mirrored leaf (the right-hand half of a
                // double door, #1729) hangs on the opposite jamb and turns the other way round, so both halves
                // open to the same side of the wall and meet in the middle when shut.
                d.PanelA.localRotation = Quaternion.Euler(0f, DoorGeometry.HingeSwingDegreesFor(d.Anim, d.Mirrored), 0f);
            }
            else
            {
                // Retract the two panels sideways into the jambs.
                d.PanelA.localPosition = new Vector3(DoorGeometry.SlidePanelX(w, plusSide: false, d.Anim), Height * 0.5f, 0f);
                d.PanelB.localPosition = new Vector3(DoorGeometry.SlidePanelX(w, plusSide: true, d.Anim), Height * 0.5f, 0f);
            }

            // Energy field: fade it in as the door opens (invisible when closed) with a faint shimmer, so the
            // open doorway shows a passable blue membrane (item 35).
            if (d.FieldMat != null)
            {
                float shimmer = 0.85f + 0.15f * Mathf.Sin(Time.time * 6f);
                float alpha = 0.42f * d.Anim * shimmer;
                d.FieldMat.SetColor(FieldColorId, ShaderColor.Srgb(new Color(0.35f, 0.80f, 1f, alpha)));
            }
        }

        /// <summary>#3159: hides (or shows again) the doors standing inside <paramref name="box"/> — a transition cinematic flies
        /// a stand-in of the parked ship, which carries its own closed hatch; the real hatch door would stand alone on the
        /// pad meanwhile. Render-only: the door keeps its collider and its state.</summary>
        public void SetDoorsHiddenWithin(Bounds box, bool hidden)
        {
            foreach (var d in _doors.Values)
            {
                if (d.Go != null && box.Contains(d.Go.transform.position + Vector3.up * 0.5f))
                {
                    foreach (var r in d.Go.GetComponentsInChildren<Renderer>(true))
                    {
                        r.enabled = !hidden;
                    }
                }
            }
        }

        /// <summary>#3159: render-only copies of the doors standing inside <paramref name="box"/>, at their current pose, under
        /// <paramref name="parent"/> — the transition cinematics fly the parked ship with ITS doors (the hatch, the doors the
        /// owner built, the inner ones), whatever their kind. The meshes are copies the copy owns: a cinematic hull is torn
        /// down with <see cref="ShipCinematicFx.DestroyWithMeshes"/>, and the doors' cubes share Unity's built-in mesh. Null
        /// when no door stands there.</summary>
        public GameObject CloneDoorsWithin(Bounds box, Transform parent)
        {
            GameObject holder = null;
            foreach (var d in _doors.Values)
            {
                if (d.Go == null || !box.Contains(d.Go.transform.position + Vector3.up * 0.5f))
                {
                    continue;
                }

                if (holder == null)
                {
                    holder = new GameObject("Doors");
                    holder.transform.SetParent(parent, false);
                }

                foreach (var mf in d.Go.GetComponentsInChildren<MeshFilter>())
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mf.sharedMesh == null || mr == null)
                    {
                        continue;
                    }

                    var go = new GameObject(mf.gameObject.name);
                    go.transform.SetParent(holder.transform, false);
                    go.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                    go.transform.localScale = mf.transform.lossyScale; // the holder and the cinematic hulls are unscaled
                    go.AddComponent<MeshFilter>().sharedMesh = Instantiate(mf.sharedMesh);
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterials = mr.sharedMaterials;
                    r.enabled = mr.enabled;
                }
            }

            return holder;
        }

        /// <summary>The doors a hull flies with in a transition: copies of the ones standing in <paramref name="box"/>, or the
        /// hatch shut by the plan when they are not in yet, already gone with the ship, or the ship is a trader's, whose doors
        /// are no entities (<see cref="ShipHatch.ShowsPlannedDoor"/>). Null when the ship has none: its owner took the hatch
        /// out, or walled it up (#4669) — an open doorway must not lift off with a door in it.</summary>
        public static GameObject ShipDoorsFor(DoorView doors, Bounds box, Transform parent, LandedShipModel model)
        {
            var copies = doors != null ? doors.CloneDoorsWithin(box, parent) : null;
            if (copies != null || model == null
                || !ShipHatch.ShowsPlannedDoor(model.OwnerId, doors != null && doors._listed, doors != null && doors.WentAwayWithin(box)))
            {
                return copies;
            }

            return ShipHatchDoor.Build(parent, ShipHatchDoor.PlanFor(model), Vector3.zero);
        }

        private bool WentAwayWithin(Bounds box)
        {
            foreach (var (world, at) in _gone)
            {
                var pos = Game != null ? Game.ScenePos(world.x, world.y, world.z) : world;
                if (Time.time - at <= GoneSeconds && box.Contains(pos + Vector3.up * 0.5f))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Travelling wipes the world: door ids are per world and restart at 1 on the destination
        /// body, so every held door object is stale. Without this reset a recycled id pinned an old door at
        /// its old coordinates — the "floating door on the asteroid" while the landed ship went doorless
        /// (#1429). The server re-sends the destination's doors after every WorldReset.</summary>
        private void OnWorldReset(WorldReset m)
        {
            foreach (var d in _doors.Values)
            {
                if (d.Go != null)
                {
                    Destroy(d.Go);
                }
            }

            _doors.Clear();
            _gone.Clear();
            _listed = false;
            _hatchHissAt = -1f; // the hatch it was for is gone with the world
        }

        /// <summary>True when the incoming record still describes the door object we hold for its id —
        /// only then is it safe to mutate in place. A mismatch means the id was recycled for a different
        /// door (see <see cref="OnWorldReset"/>) and the object must be rebuilt, not reused (#1429).</summary>
        public static bool SameDoor(string kind, Vector3 world, float width, bool axisX, NetDoor nd)
            => kind == nd.Kind
               && axisX == nd.AxisX
               && Mathf.Approximately(width, Mathf.Max(1f, nd.Width))
               && (world - new Vector3(nd.X, nd.Y, nd.Z)).sqrMagnitude < 0.01f;

        private void OnDoors(DoorList m)
        {
            _listed = true;
            _gone.RemoveAll(g => Time.time - g.At > GoneSeconds);
            var seen = new HashSet<int>();
            foreach (var nd in m.Doors)
            {
                seen.Add(nd.Id);
                if (_doors.TryGetValue(nd.Id, out var d) && !SameDoor(d.Kind, d.World, d.Width, d.AxisX, nd))
                {
                    Destroy(d.Go);
                    _doors.Remove(nd.Id);
                    d = null;
                }

                if (d == null)
                {
                    d = Build(nd.Id, nd.Kind, new Vector3(nd.X, nd.Y, nd.Z), nd.Width, nd.AxisX, nd.Open, mirrored: false);
                    _doors[nd.Id] = d;
                }
                else if (d.Open != nd.Open)
                {
                    d.Open = nd.Open;
                    PlayDoorSfx(d);
                    if (!d.Open && SealsOwnShip(d))
                    {
                        _hatchHissAt = Time.time + HatchHissDelay;
                        _hatchHissPos = d.Go.transform.position + Vector3.up * 1f;
                    }
                }
            }

            // #2048: the Crystal Net's mode light — a locked door reads red, a held-open one green, a free one plain.
            foreach (var nd in m.Doors)
            {
                if (_doors.TryGetValue(nd.Id, out var dm) && dm.Mode != nd.Mode)
                {
                    dm.Mode = nd.Mode;
                    ShowModeLamp(dm);
                }
            }

            RemoveUnlisted(seen);
            RefreshPairs();
        }

        /// <summary>Drops the doors the new list no longer names.</summary>
        private void RemoveUnlisted(HashSet<int> seen)
        {
            if (_doors.Count <= seen.Count)
            {
                return;
            }

            var stale = new List<int>();
            foreach (var id in _doors.Keys)
            {
                if (!seen.Contains(id))
                {
                    stale.Add(id);
                }
            }

            foreach (var id in stale)
            {
                _gone.Add((_doors[id].World, Time.time));
                Destroy(_doors[id].Go);
                _doors.Remove(id);
            }
        }

        /// <summary>
        /// Double doors (#1729): two hand-operated doors of the same kind set side by side in one wall are a
        /// pair, and the right-hand leaf has to hang on the right jamb so the two swing apart from their shared
        /// edge — instead of both swinging the same way, with one half opening into the other. The server knows
        /// nothing of pairs (each placed door is its own one-block record), so the pairing is inferred here from
        /// the positions alone (<see cref="DoorPairs"/>) and re-checked on every door list: placing or removing
        /// a neighbour can flip a leaf, which rebuilds that door's geometry in place, keeping its swing state.
        /// The same neighbourhood decides which jamb is shared with a partner (#1852): that jamb gets no post,
        /// so a double door no longer shows a dark bar where its leaves meet. A door whose partner is removed
        /// is rebuilt too — it gets its post and its default swing back.
        /// </summary>
        private void RefreshPairs()
        {
            if (_doors.Count == 0)
            {
                return;
            }

            var all = new List<DoorPairs.Door>(_doors.Count);
            foreach (var d in _doors.Values)
            {
                all.Add(new DoorPairs.Door(d.Kind, IsHinged(d.Kind), d.World.x, d.World.y, d.World.z, d.AxisX));
            }

            List<KeyValuePair<int, DoorPairs.Sides>> changed = null;
            foreach (var kv in _doors)
            {
                var d = kv.Value;
                var partners = IsHinged(d.Kind)
                    ? DoorPairs.PartnerSides(new DoorPairs.Door(d.Kind, true, d.World.x, d.World.y, d.World.z, d.AxisX), all)
                    : DoorPairs.Sides.None;
                if (partners != d.Partners)
                {
                    (changed ??= new List<KeyValuePair<int, DoorPairs.Sides>>()).Add(new KeyValuePair<int, DoorPairs.Sides>(kv.Key, partners));
                }
            }

            if (changed == null)
            {
                return;
            }

            foreach (var kv in changed)
            {
                var old = _doors[kv.Key];
                var fresh = Build(kv.Key, old.Kind, old.World, old.Width, old.AxisX, old.Open, DoorPairs.MirrorsLeaf(kv.Value), kv.Value);
                fresh.Anim = old.Anim;
                Destroy(old.Go);
                _doors[kv.Key] = fresh;
            }
        }

        /// <summary>Whether the jamb post on one local side of a door is drawn (#1852): a jamb shared with a
        /// partner leaf gets none, since each door used to put its own post there and the two coincident
        /// posts read as a black bar splitting the double door.</summary>
        public static bool WantsJambPost(DoorPairs.Sides partners, bool plusSide)
            => DoorGeometry.WantsJambPost(partners, plusSide);

        private Door Build(int id, string kind, Vector3 world, float width, bool axisX, bool open, bool mirrored,
            DoorPairs.Sides partners = DoorPairs.Sides.None)
        {
            var go = new GameObject($"Door {kind} {id}");
            go.transform.SetParent(transform, true);

            // Build everything in an X-aligned frame (wall runs along local X); rotate 90° for a Z wall.
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(go.transform, false);
            pivot.localRotation = axisX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);

            float w = DoorGeometry.ClampWidth(width);
            bool hinge = IsHinged(kind);
            bool wood = kind == "wood";
            // The wooden door reads as lighter, warmer planks so it is telling apart from the metal hinge door.
            // Leaf and trim are texturable parts (#1956): without a texture under their key they keep the colour
            // they always had; with one (the player's pack, or the world's) every door of the kind shows it.
            var panelCol = wood ? PropTextures.DoorWoodPanel : hinge ? PropTextures.DoorHingePanel : PropTextures.DoorSlidePanel;
            var trimCol = wood ? PropTextures.DoorWoodTrim : hinge ? PropTextures.DoorHingeTrim : PropTextures.DoorSlideTrim;

            // The boxes are the shared DoorGeometry (#1975) — the same list the placement ghost and the build
            // editors draw, so a previewed door and a hung door cannot drift apart. A leaf hangs in a holder at
            // its jamb (the pivot Animate swings — the left jamb by default, the right one for the mirrored half
            // of a double door); each slide panel sits in a holder Animate slides; a seam rides in its panel's
            // holder; posts and the field stand still under the door pivot.
            Transform a = null, b = null;
            var holders = new Dictionary<DoorGeometry.Part, (Transform Holder, System.Numerics.Vector3 Origin)>();
            Transform field = null;
            Material fieldMat = null;
            foreach (var box in DoorGeometry.Closed(kind, w, mirrored, partners))
            {
                switch (box.Part)
                {
                    case DoorGeometry.Part.Leaf:
                    {
                        var origin = new System.Numerics.Vector3(DoorGeometry.HingePivotX(w, mirrored), 0f, 0f);
                        a = new GameObject("Leaf").transform;
                        a.SetParent(pivot, false);
                        a.localPosition = new Vector3(origin.X, origin.Y, origin.Z);
                        holders[box.Part] = (a, origin);
                        Cube(a, box.Centre - origin, box.Size, panelCol);
                        break;
                    }

                    case DoorGeometry.Part.PanelMinus:
                    case DoorGeometry.Part.PanelPlus:
                    {
                        // The holder is what Animate moves (it places it on the closed pose on the first frame);
                        // the panel sits at the holder's origin.
                        var holder = new GameObject("Panel").transform;
                        holder.SetParent(pivot, false);
                        holders[box.Part] = (holder, box.Centre);
                        Cube(holder, System.Numerics.Vector3.Zero, box.Size, panelCol);
                        if (box.Part == DoorGeometry.Part.PanelMinus)
                        {
                            a = holder;
                        }
                        else
                        {
                            b = holder;
                        }

                        break;
                    }

                    case DoorGeometry.Part.Seam:
                    {
                        var (holder, origin) = holders[box.Follows];
                        Cube(holder, box.Centre - origin, box.Size, trimCol);
                        break;
                    }

                    case DoorGeometry.Part.PostMinus:
                    case DoorGeometry.Part.PostPlus:
                        // Frame trim: a post on each jamb (sci-fi doors glow) so the opening reads as a real doorway —
                        // the geometry already leaves out a jamb shared with a partner leaf (#1852).
                        Cube(pivot, box.Centre, box.Size, trimCol);
                        break;

                    case DoorGeometry.Part.Field:
                    {
                        // Energy door (item 35): a translucent blue energy field filling the opening, shown only while
                        // open (the panels still slide apart). The field is purely visual + passable — no collider — so
                        // you walk through it; the door's own collider below handles blocking while closed.
                        var fieldGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        StripCollider(fieldGo);
                        fieldGo.transform.SetParent(pivot, false);
                        fieldGo.transform.localPosition = new Vector3(box.Centre.X, box.Centre.Y, box.Centre.Z);
                        fieldGo.transform.localScale = new Vector3(box.Size.X, box.Size.Y, box.Size.Z);
                        fieldMat = EnergyFieldMaterial();
                        fieldGo.GetComponent<Renderer>().sharedMaterial = fieldMat;
                        field = fieldGo.transform;
                        break;
                    }
                }
            }

            // A solid collider that blocks the player while closed (the player uses a CharacterController).
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, Height * 0.5f, 0f);
            col.size = axisX ? new Vector3(w, Height, Thickness * 2f) : new Vector3(Thickness * 2f, Height, w);

            return new Door
            {
                Go = go,
                Pivot = pivot,
                PanelA = a,
                PanelB = b,
                Collider = col,
                Kind = kind,
                World = world,
                Width = w,
                AxisX = axisX,
                Mirrored = mirrored,
                Partners = partners,
                Open = open,
                Anim = open ? 1f : 0f,
                Field = field,
                FieldMat = fieldMat,
            };
        }

        private static Material _lampLocked, _lampHeld;
        private static Mesh _lampMesh;

        /// <summary>#2098: the door's Crystal Net mode as a small lamp above the doorway — red while a conduit locks it,
        /// green while one holds it open, none for a normal door. A separate little object with two shared unlit
        /// materials: the door's own renderers keep their materials (a property-block tint broke SRP batching and turned
        /// untextured door parts white when the mode returned to normal).</summary>
        private static void ShowModeLamp(Door d)
        {
            if (d?.Go == null)
            {
                return;
            }

            if (d.Mode == 0)
            {
                if (d.ModeLamp != null)
                {
                    Destroy(d.ModeLamp);
                    d.ModeLamp = null;
                }

                return;
            }

            if (d.ModeLamp == null)
            {
                var go = new GameObject("CrystalModeLamp");
                go.transform.SetParent(d.Go.transform, false);
                go.transform.localPosition = new Vector3(0f, Height + 0.14f, 0f);
                go.transform.localScale = new Vector3(0.3f, 0.14f, 0.3f);
                go.AddComponent<MeshFilter>().sharedMesh = LampMesh();
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                d.ModeLamp = go;
            }

            d.ModeLamp.GetComponent<MeshRenderer>().sharedMaterial = LampMaterial(d.Mode == 1);
        }

        private static Material LampMaterial(bool locked)
        {
            var mat = locked ? _lampLocked : _lampHeld;
            if (mat != null)
            {
                return mat;
            }

            if (_fieldShader == null)
            {
                _fieldShader = Shader.Find("BlocksBeyondTheStars/Cloud") ?? Shader.Find("Unlit/Transparent");
            }

            mat = new Material(_fieldShader);
            mat.SetColor(FieldColorId, locked ? new Color(1f, 0.25f, 0.2f, 1f) : new Color(0.3f, 1f, 0.45f, 1f));
            if (locked)
            {
                _lampLocked = mat;
            }
            else
            {
                _lampHeld = mat;
            }

            return mat;
        }

        /// <summary>A unit cube centred on the origin (scaled by the lamp's transform).</summary>
        private static Mesh LampMesh()
        {
            if (_lampMesh != null)
            {
                return _lampMesh;
            }

            var v = new[]
            {
                new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f, -0.5f),
                new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f),
            };
            var t = new[]
            {
                0, 3, 2, 0, 2, 1, 5, 6, 7, 5, 7, 4, 4, 7, 3, 4, 3, 0,
                1, 2, 6, 1, 6, 5, 3, 7, 6, 3, 6, 2, 4, 0, 1, 4, 1, 5,
            };
            _lampMesh = new Mesh { name = "crystal_mode_lamp", vertices = v, triangles = t };
            _lampMesh.RecalculateBounds();
            return _lampMesh;
        }

        private static readonly int FieldColorId = Shader.PropertyToID("_Color");
        private static Shader _fieldShader;

        /// <summary>A translucent, glowing blue energy-field material (item 35). Reuses the always-included
        /// <c>BlocksBeyondTheStars/Cloud</c> alpha-blend shader (no texture → a solid tinted quad), so it can't get
        /// stripped from the build into pink. Alpha is driven per-frame in <see cref="Animate"/>.</summary>
        private static Material EnergyFieldMaterial()
        {
            if (_fieldShader == null)
            {
                _fieldShader = Shader.Find("BlocksBeyondTheStars/Cloud") ?? Shader.Find("Unlit/Transparent");
            }

            var mat = new Material(_fieldShader);
            mat.SetColor(FieldColorId, ShaderColor.Srgb(new Color(0.35f, 0.80f, 1f, 0f))); // alpha set each frame from the open amount
            mat.renderQueue = 3000; // transparent
            return mat;
        }

        /// <summary>One cube of the door under <paramref name="parent"/>: a local centre and a full size straight from a
        /// <see cref="DoorGeometry.Box"/>, painted with its part's ONE shared material.</summary>
        private static void Cube(Transform parent, System.Numerics.Vector3 centre, System.Numerics.Vector3 size, PropTextures.Part part)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            StripCollider(go);
            Paint(go, part);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(centre.X, centre.Y, centre.Z);
            go.transform.localScale = new Vector3(size.X, size.Y, size.Z);
        }

        private static void Paint(GameObject go, PropTextures.Part part)
        {
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                // ONE shared material per part key (a project shader, so nothing renders magenta in a player
                // build). It used to be a new material per cube per door, never destroyed with the door.
                r.sharedMaterial = PropTextures.MaterialFor(part);
            }
        }

        private static void StripCollider(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null)
            {
                Destroy(c);
            }
        }

        private void PlayDoorSfx(Door d)
        {
            var audio = ClientAudio.Instance;
            if (audio == null)
            {
                return;
            }

            var at = d.Go.transform.position + Vector3.up * 1f;
            bool hatch = !IsHinged(d.Kind) && audio.Has("door_open") && SealsOwnShip(d); // #3238: the own ship's airlock
            string id = IsHinged(d.Kind) ? "door_hinge" : hatch ? (d.Open ? "door_open" : "door_close") : (d.Open ? "door_slide_open" : "door_slide_close");
            audio.At(id, at, 1f, 0.85f);
        }

        /// <summary>#2817: the door that just closed is a sliding doorway of the player's OWN parked ship that leads outside
        /// (the hatch, or a side door built into the outer wall — <see cref="ShipHatch.OpensToOutside"/>), and the player is
        /// aboard: the outside stays outside. A door between two of the ship's rooms, a hand door and a friend's ship never
        /// hiss.</summary>
        private bool SealsOwnShip(Door d)
        {
            if (Game == null || !Game.Aboard || Game.InEva || IsHinged(d.Kind) || string.IsNullOrEmpty(Game.LocalPlayerId))
            {
                return false;
            }

            int x = Mathf.FloorToInt(d.World.x), y = Mathf.FloorToInt(d.World.y), z = Mathf.FloorToInt(d.World.z);
            foreach (var ship in Game.LandedShips.Values)
            {
                if (ship == null || ship.OwnerId != Game.LocalPlayerId)
                {
                    continue;
                }

                int lx = WorldConstants.WrapDeltaX(x - ship.Origin.X, Game.Circumference);
                int ly = y - ship.Origin.Y, lz = z - ship.Origin.Z;
                if (lx < -1 || lz < -1 || lx > ship.Width || lz > ship.Length || ly < -1 || ly > ship.Height)
                {
                    continue; // not a doorway of this hull
                }

                var hull = ship;
                // At the doorway's middle height (the door's floor cell is the bottom of a three-tall opening).
                return ShipHatch.OpensToOutside(
                    (cx, cy, cz) => !hull.Get(new BlocksBeyondTheStars.Shared.Geometry.Vector3i(cx, cy, cz)).IsAir,
                    lx, ly + 1, lz, d.AxisX, ship.Width, ship.Length);
            }

            return false;
        }

        /// <summary>#1746: the door the aim ray crosses first within <paramref name="reach"/> — as the base cell
        /// the server keys doors on (the floor of the doorway centre, the same formula <c>RemovePlayerDoorAt</c>
        /// matches with) plus its distance along the ray. Each door is tested as a slab the depth of its
        /// collider, in SCENE space like <see cref="NearestHinge"/>. Stamped station doors answer too: the
        /// server tells the player those are protected, instead of healing a "ghost block" at an air cell.</summary>
        public bool AimDoor(Vector3 origin, Vector3 dir, float reach, out Vector3Int cell, out float distance)
            => AimDoor(origin, dir, reach, out _, out cell, out distance);

        /// <summary>As <see cref="AimDoor(Vector3, Vector3, float, out Vector3Int, out float)"/>, also naming the
        /// door (#2147) — so a right-click or E can tell a hand door from an automatic one.</summary>
        public bool AimDoor(Vector3 origin, Vector3 dir, float reach, out int id, out Vector3Int cell, out float distance)
        {
            id = 0;
            cell = default;
            distance = float.PositiveInfinity;
            foreach (var kv in _doors)
            {
                var d = kv.Value;
                Vector3 c = Game != null ? Game.ScenePos(d.World.x, d.World.y, d.World.z) : d.World;
                float hx = d.AxisX ? d.Width * 0.5f : Thickness * 2f;
                float hz = d.AxisX ? Thickness * 2f : d.Width * 0.5f;
                float t = RayBox.Entry(origin.x, origin.y, origin.z, dir.x, dir.y, dir.z,
                    c.x - hx, c.y, c.z - hz, c.x + hx, c.y + Height, c.z + hz);
                if (t <= reach && t < distance)
                {
                    distance = t;
                    id = kv.Key;
                    cell = new Vector3Int(Mathf.FloorToInt(d.World.x), Mathf.FloorToInt(d.World.y), Mathf.FloorToInt(d.World.z));
                }
            }

            return distance <= reach;
        }

        /// <summary>#2147: whether the door swings by hand rather than opening by itself.</summary>
        public bool IsHandDoor(int id) => _doors.TryGetValue(id, out var d) && IsHinged(d.Kind);

        /// <summary>#4620: the Crystal Net's say about a door (0 normal, 1 locked, 2 held open).</summary>
        public int DoorMode(int id) => _doors.TryGetValue(id, out var d) ? d.Mode : 0;

        /// <summary>#4743: the nearest door within reach that opens by itself, and its doorway (scene position); false while a
        /// hand door is nearer, whose own line is shown then.</summary>
        public bool NearestAutomatic(Vector3 worldPos, float reach, out int id, out Vector3 doorway)
        {
            id = 0;
            doorway = default;
            bool found = false;
            float bestSq = reach * reach;
            foreach (var kv in _doors)
            {
                var d = kv.Value;
                Vector3 at = Game != null ? Game.ScenePos(d.World.x, d.World.y, d.World.z) : d.World;
                float sq = (at - worldPos).sqrMagnitude;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    id = kv.Key;
                    doorway = at;
                    found = !IsHinged(d.Kind);
                }
            }

            return found;
        }

        /// <summary>#2147: whether the door stands (or is swinging) open — the doorway behind it is free to build into.</summary>
        public bool IsDoorOpen(int id) => _doors.TryGetValue(id, out var d) && d.Open;

        /// <summary>#2147: whether the door is within <paramref name="reach"/> of a scene position — the same measure
        /// <see cref="NearestHinge"/> takes, and the server's own latch reach.</summary>
        public bool DoorWithin(int id, Vector3 worldPos, float reach)
        {
            if (!_doors.TryGetValue(id, out var d))
            {
                return false;
            }

            Vector3 doorScene = Game != null ? Game.ScenePos(d.World.x, d.World.y, d.World.z) : d.World;
            return (doorScene - worldPos).sqrMagnitude <= reach * reach;
        }

        /// <summary>#2147: the player controller names the door E works this frame (the aimed one before the nearest hand
        /// door), so the label hangs over the very door a press will work.</summary>
        public void SetInteractTarget(int id)
        {
            _eTarget = id;
            _eTargetFrame = Time.frameCount;
        }

        /// <summary>#2147: the key — or touch button — that works a door, as the player has it bound.</summary>
        public string InteractKeyName()
            => InputMap.ActiveDevice == InputDeviceKind.Touch
                ? (Game?.Localizer?.Get("ui.touch.use") ?? "USE")
                : InputMap.Glyph(InputAction.Interact);

        /// <summary>The nearest hand door within reach of a point (for the player's E-toggle), or 0 if none.</summary>
        public int NearestHinge(Vector3 worldPos, float reach)
        {
            int best = 0;
            float bestSq = reach * reach;
            foreach (var kv in _doors)
            {
                var d = kv.Value;
                if (!IsHinged(d.Kind))
                {
                    continue;
                }

                // Compare in SCENE space (seam-aware): the door's stored position is a raw world position, but
                // the caller's position is a scene position — on a longitude-wrapped world they differ by the
                // wrap offset, which made the door read as far away (so E never opened it). (B?)
                Vector3 doorScene = Game != null ? Game.ScenePos(d.World.x, d.World.y, d.World.z) : d.World;
                float sq = (doorScene - worldPos).sqrMagnitude;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    best = kv.Key;
                }
            }

            return best;
        }

        private void LateUpdate()
        {
            // Show the key hint over the door a press of E would work (#2147: the bound key, open or close).
            var cam = Camera.main;
            if (cam == null || Game == null)
            {
                return;
            }

            int near = _eTargetFrame == Time.frameCount ? _eTarget : NearestHinge(Game.PlayerPosition, 3f);
            if (near != 0 && _doors.TryGetValue(near, out var d))
            {
                string hint = Locks.HintFor(near, d.Open); // #4620: … or what the key in the hand does here
                if (IsHinged(d.Kind))
                {
                    ScreenLabelLayer.Instance.World(cam, d.Go.transform.position + Vector3.up * 2.2f, hint, UiKit.Cyan, occludeIn: Game); // #2531
                }
                else if (Game.Interaction == InteractKind.AimedDoor)
                {
                    Locks.DrawLine(cam, d.Go.transform.position, hint); // #4743: only while the press really goes to the door
                }
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && Game?.Network != null)
            {
                Game.Network.DoorsReceived -= OnDoors;
                Game.Network.WorldResetReceived -= OnWorldReset;
            }
        }
    }
}
