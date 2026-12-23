// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Draws the photo posters (#4143): one flat quad per poster, a hair in front of the wall, with its own point-filtered
    /// texture on the lit prop material the place signs use (<c>BlocksBeyondTheStars/LitColor</c>). Not part of the chunk
    /// mesh on purpose — a poster is no block, the mesher stays untouched, and a poster that comes off takes nothing but its
    /// own quad with it. The same code on every graphics tier and in the browser: no tier switch, no new shader.
    /// <para>
    /// World posters sit under this view and are re-placed every frame at the copy nearest the player (the torus wrap, as
    /// <see cref="NetFragmentView"/> does); only those within <see cref="BuildRange"/> hold a texture, so a gallery town
    /// across the world costs nothing. Ship posters are children of the landed ship's root (<see cref="LandedShipView"/>),
    /// in ship-local cells, and move with it.
    /// </para>
    /// <para>#4249: wooden signs come in the same lists and are drawn here too (<c>PosterView.Signs.cs</c>): a board with
    /// the text, on the wall or on a post. So are photo frames (#4584, <c>PosterView.PhotoFrames.cs</c>) and pinboards
    /// (#4585, <c>PosterView.Pinboards.cs</c>).</para>
    /// </summary>
    public sealed partial class PosterView : MonoBehaviour
    {
        public GameBootstrap Game;

        /// <summary>How far in front of the wall the picture floats — enough to win the depth test against the block face
        /// at a distance, little enough to read as paper on the wall.</summary>
        private const float Lift = 0.012f;

        /// <summary>World posters nearer than this are built; beyond <see cref="ReleaseRange"/> their texture is freed again.</summary>
        private const float BuildRange = 96f, ReleaseRange = 112f;

        private const float LookSeconds = 0.5f;

        private sealed class Hung
        {
            public string Frame = string.Empty;
            public NetPoster Poster;
            public GameObject Go;
            public Mesh Mesh;
            public Material Material;
            public Texture2D Texture;
            public Vector3 Corner; // the picture's bottom-left corner in its frame's cells (world or ship-local)
            public ChannelPicture Picture; // #4337: a channel screen's shared picture (not this entry's to free)
        }

        private static Shader _lit;
        private readonly Dictionary<(string Frame, int Id), Hung> _hung = new Dictionary<(string Frame, int Id), Hung>();
        private readonly HashSet<string> _dirtyFrames = new HashSet<string>(System.StringComparer.Ordinal);
        private readonly List<string> _frameScratch = new List<string>();
        private readonly List<(string Frame, int Id)> _keyScratch = new List<(string Frame, int Id)>();
        private Transform _worldRoot;
        private GameBootstrap _subscribedGame;
        private NetworkClient _subscribedNet;
        private float _lookAt;

        private void Update()
        {
            if (Game == null || Game.Posters == null)
            {
                return;
            }

            Subscribe();
            bool show = Game.World != null && !Game.SpaceViewActive;
            if (_worldRoot.gameObject.activeSelf != show)
            {
                _worldRoot.gameObject.SetActive(show);
            }

            if (Time.unscaledTime >= _lookAt)
            {
                // Twice a second: world posters come into or drop out of range, and a ship whose root was not built yet
                // when its list came gets its posters now.
                _lookAt = Time.unscaledTime + LookSeconds;
                foreach (string frame in Game.Posters.Frames)
                {
                    _dirtyFrames.Add(frame);
                }
            }

            RetryMissingIcons(); // #4338: a frame built before its icon was ready gets it now (cheap, throttled)
            if (_dirtyFrames.Count > 0)
            {
                _frameScratch.Clear();
                _frameScratch.AddRange(_dirtyFrames);
                _dirtyFrames.Clear();
                foreach (string frame in _frameScratch)
                {
                    Reconcile(frame);
                }
            }

            if (show)
            {
                PlaceWorldPosters();
            }

            TickScreens(); // #4337: the channels' shared pictures, at the tier's frame rate
        }

        private void Subscribe()
        {
            if (_worldRoot == null)
            {
                _worldRoot = new GameObject("Posters").transform;
                _worldRoot.SetParent(transform, false);
            }

            if (!ReferenceEquals(_subscribedGame, Game))
            {
                Unsubscribe();
                _subscribedGame = Game;
                Game.Posters.Changed += OnPostersChanged;
                Game.LandedShipsChanged += OnLandedShipsChanged;
            }

            if (_subscribedNet == null && Game.Network != null)
            {
                _subscribedNet = Game.Network;
                _subscribedNet.WorldResetReceived += OnWorldReset;
            }
        }

        private void Unsubscribe()
        {
            if (_subscribedGame != null)
            {
                _subscribedGame.Posters.Changed -= OnPostersChanged;
                _subscribedGame.LandedShipsChanged -= OnLandedShipsChanged;
                _subscribedGame = null;
            }

            if (_subscribedNet != null)
            {
                _subscribedNet.WorldResetReceived -= OnWorldReset;
                _subscribedNet = null;
            }
        }

        private void OnPostersChanged(string frame) => _dirtyFrames.Add(frame ?? ClientPosters.WorldFrame);

        /// <summary>A ship arrived, left or was rebuilt: its root may be new (or gone), so its posters are looked at again.</summary>
        private void OnLandedShipsChanged()
        {
            foreach (var key in _hung.Keys)
            {
                if (key.Frame.Length > 0)
                {
                    _dirtyFrames.Add(key.Frame);
                }
            }

            foreach (string frame in Game.Posters.Frames)
            {
                if (frame.Length > 0)
                {
                    _dirtyFrames.Add(frame);
                }
            }
        }

        /// <summary>Travelling wipes the world: every poster object and texture goes at once (the new world sends its lists).</summary>
        private void OnWorldReset(WorldReset m) => DestroyAll();

        /// <summary>Makes the objects of one frame match the store: removed or replaced posters go, new ones are built, world
        /// posters only within range, ship posters only once their ship's root exists.</summary>
        private void Reconcile(string frame)
        {
            Transform parent = ParentOf(frame);
            _keyScratch.Clear();
            foreach (var pair in _hung)
            {
                if (pair.Key.Frame != frame)
                {
                    continue;
                }

                bool current = Game.Posters.TryGet(frame, pair.Key.Id, out var poster) && ReferenceEquals(poster, pair.Value.Poster);
                bool alive = pair.Value.Go != null && parent != null && pair.Value.Go.transform.parent == parent; // gone with a rebuilt ship
                if (!current || !alive || !WithinRange(pair.Value, ReleaseRange))
                {
                    _keyScratch.Add(pair.Key);
                }
            }

            foreach (var key in _keyScratch)
            {
                Free(_hung[key]);
                _hung.Remove(key);
            }

            if (parent == null)
            {
                return; // the ship's root is not built yet — the next look tries again
            }

            foreach (var poster in Game.Posters.In(frame))
            {
                var key = (frame, poster.Id);
                if (_hung.ContainsKey(key))
                {
                    continue;
                }

                var hung = new Hung { Frame = frame, Poster = poster, Corner = CornerFor(poster) };
                if (WithinRange(hung, BuildRange) && Build(hung, parent))
                {
                    _hung[key] = hung;
                }
            }
        }

        /// <summary>The object a frame's posters hang under: this view's world root, or the landed ship's root (null while
        /// that ship is not built).</summary>
        private Transform ParentOf(string frame)
        {
            if (string.IsNullOrEmpty(frame))
            {
                return _worldRoot;
            }

            var root = Game.Views.LandedShips?.RootOf(frame);
            return root != null ? root.transform : null;
        }

        /// <summary>Ship posters are always in range (a ship is small and moves as one); world posters by their distance
        /// the short way round the seam.</summary>
        private bool WithinRange(Hung hung, float range)
        {
            if (hung.Frame.Length > 0)
            {
                return true;
            }

            var at = Game.ScenePos(hung.Corner.x, hung.Corner.y, hung.Corner.z);
            return (at - Game.PlayerPosition).sqrMagnitude <= range * range;
        }

        /// <summary>World posters follow the player round the torus: each frame at the copy nearest the player.</summary>
        private void PlaceWorldPosters()
        {
            foreach (var hung in _hung.Values)
            {
                if (hung.Frame.Length == 0 && hung.Go != null)
                {
                    hung.Go.transform.position = Game.ScenePos(hung.Corner.x, hung.Corner.y, hung.Corner.z);
                }
            }
        }

        /// <summary>The bottom-left corner of the picture as seen from the front, in its frame's cell coordinates: on the
        /// anchor cell's wall face, at the edge away from "right", lifted off the wall along the face normal.</summary>
        private static Vector3 CornerOf(NetPoster p)
        {
            var n = PosterGeometry.Normal(p.Face);
            var r = PosterGeometry.Right(p.Face);
            return new Vector3(
                p.X + 0.5f + (0.5f * n.X) - (0.5f * r.X) + (Lift * n.X),
                p.Y,
                p.Z + 0.5f + (0.5f * n.Z) - (0.5f * r.Z) + (Lift * n.Z));
        }

        /// <summary>Where an entry's object sits in its frame's cells: a picture's bottom-left corner, the bottom centre of the
        /// cell a sign, an item frame or a standing screen takes, the middle of a wall screen (#4337/#4338), a framed photo
        /// (#4584) or a pinboard (#4585).</summary>
        private static Vector3 CornerFor(NetPoster p)
        {
            if (PosterKinds.TakesOneCell(p.Kind, p.Face))
            {
                return SignCornerOf(p);
            }

            return p.Kind is PosterKinds.Screen or PosterKinds.Pinboard || IsFramedPhoto(p) ? ScreenCentreOf(p) : CornerOf(p);
        }

        private void OnDestroy()
        {
            Unsubscribe();
            DestroyAll();
            FreeScreenResources(); // #4337/#4338: the shared channel pictures and item icons
        }

        private void DestroyAll()
        {
            foreach (var hung in _hung.Values)
            {
                Free(hung);
            }

            _hung.Clear();
            _dirtyFrames.Clear();
            _iconRetry.Clear();
        }

        /// <summary>Frees one poster's object, mesh, material and texture — each poster owns all four.</summary>
        private static void Free(Hung hung)
        {
            if (hung.Go != null)
            {
                hung.Go.transform.SetParent(null, false); // out of a ship root at once: its teardown must not meet our quad
                Destroy(hung.Go);
            }

            if (hung.Mesh != null)
            {
                Destroy(hung.Mesh);
            }

            if (hung.Material != null)
            {
                Destroy(hung.Material);
            }

            if (hung.Texture != null)
            {
                Destroy(hung.Texture);
            }

            hung.Go = null;
            hung.Mesh = null;
            hung.Material = null;
            hung.Texture = null;
            hung.Picture = null;
        }

        /// <summary>Builds the quad and its texture (false when the picture does not decode — a poster the server would never
        /// have accepted).</summary>
        private bool Build(Hung hung, Transform parent)
        {
            var p = hung.Poster;
            if (p.Kind != PosterKinds.Picture)
            {
                return p.Kind switch
                {
                    PosterKinds.Sign => BuildSign(hung, parent), // #4249
                    PosterKinds.Screen => BuildScreen(hung, parent), // #4337
                    PosterKinds.ItemFrame => BuildItemFrame(hung, parent), // #4338
                    PosterKinds.Pinboard => BuildPinboard(hung, parent), // #4585
                    _ => false, // a kind this client does not know: nothing
                };
            }

            byte[] rgba = PosterDecoder.ToRgba32(p.Palette, p.Pixels, p.W, p.H);
            if (rgba == null)
            {
                return false;
            }

            hung.Texture = PosterTextures.Create(rgba, p.W * PosterFormat.CellPixels, p.H * PosterFormat.CellPixels, mipmaps: true);
            if (IsFramedPhoto(p))
            {
                BuildFramedPhoto(hung, parent); // #4584
                return true;
            }

            hung.Mesh = QuadMesh(p.Face, p.W, p.H);
            hung.Material = new Material(LitShader()) { mainTexture = hung.Texture };

            hung.Go = new GameObject("Poster " + p.Id);
            hung.Go.transform.SetParent(parent, false);
            if (hung.Frame.Length > 0)
            {
                hung.Go.transform.localPosition = hung.Corner; // ship-local cells under the ship's root
            }
            else
            {
                hung.Go.transform.position = Game.ScenePos(hung.Corner.x, hung.Corner.y, hung.Corner.z);
            }
            hung.Go.AddComponent<MeshFilter>().sharedMesh = hung.Mesh;
            var renderer = hung.Go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = hung.Material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // paper on a wall throws no shadow
            return true;
        }

        /// <summary>A <paramref name="w"/> × <paramref name="h"/> quad spanned by the face's "right" and up from the corner,
        /// facing out of the wall: clockwise as the viewer in front sees it (Unity's front face; LitColor culls the back),
        /// picture column 0 on the corner's side and row 0 at the top (the texture rows run bottom-up).</summary>
        private static Mesh QuadMesh(int face, int w, int h)
        {
            var n = PosterGeometry.Normal(face);
            var r = PosterGeometry.Right(face);
            var right = new Vector3(r.X * w, 0f, r.Z * w);
            var up = new Vector3(0f, h, 0f);
            var normal = new Vector3(n.X, 0f, n.Z);
            var mesh = new Mesh { name = "PosterQuad" };
            mesh.vertices = new[] { Vector3.zero, right, up, right + up };
            mesh.normals = new[] { normal, normal, normal, normal };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.triangles = new[] { 0, 2, 3, 0, 3, 1 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Shader LitShader()
        {
            if (_lit == null)
            {
                _lit = Shader.Find("BlocksBeyondTheStars/LitColor") ?? Shader.Find("Unlit/Texture");
            }

            return _lit;
        }
    }
}
