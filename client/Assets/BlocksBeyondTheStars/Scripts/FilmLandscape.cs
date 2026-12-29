// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Threading.Tasks;
using BlocksBeyondTheStars.Client.Film;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The landscape set of the first-start film (docs/developer/INTRO_FILM_SET.md): the baked piece of the showcase planet
    /// (<see cref="FilmSet"/>) with the sky, the clouds, the haze, the far land, the ring, the grass and the crowns of a real world, built
    /// in small slices behind the film's space shots and shown on demand. It knows no shot. Use: <see cref="Step"/> once per frame until
    /// <see cref="Ready"/>, then <see cref="Draw"/> once per frame of a shot after the camera stands, <see cref="Leave"/> at the end or
    /// on a skip, whatever the state. High and Medium get the full set, Low a smaller one; the browser and Potato never come here.
    /// </summary>
    internal sealed class FilmLandscape
    {
        /// <summary>No town in the picture (for <see cref="Draw"/>); 0 is the town with its lights off, 1 and up are the steps they go on in.</summary>
        public const int NoTown = -1;

        /// <summary>How far the far land reaches, blocks.</summary>
        private const int FarRange = 1024, SmallFarRange = 512;

        /// <summary>The frames after the first <see cref="Draw"/> in which the views start: the picture is not finished then.</summary>
        private const int StartFrames = 2;

        /// <summary>A camera that jumps further than this between two frames has cut.</summary>
        private const float CutBlocks = 8f;

        private readonly AppShell _shell;
        private readonly Transform _root;
        private readonly Camera _camera;
        private readonly bool _small;
        private readonly ShaderGlobalsKeeper _keep;
        private readonly Dictionary<MonoBehaviour, float> _spaceSky = new Dictionary<MonoBehaviour, float>();
        private readonly GameObject _land, _air, _horizon;
        private readonly FilmSetReading _reading;
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private IEnumerator<float> _work;
        private GameBootstrap.FilmGame _game;
        private FarTerrainView _far;
        private FilmDaylight _light;
        private Vector3 _eye;
        private float _slice, _opening, _longest, _longestAt;
        private int _shown;
        private bool _entered;
        private List<(MonoBehaviour View, System.Action Update)> _updates;

        /// <param name="shell">Content and settings.</param>
        /// <param name="root">The film's root: the set hangs below it, and the stars and gas of its space shots sit on it.</param>
        /// <param name="camera">The film's camera, tagged as the main camera: grass, plants and crowns follow that one.</param>
        /// <param name="reading">The set's file, if reading it has begun already.</param>
        public FilmLandscape(AppShell shell, Transform root, Camera camera, FilmSetReading reading)
        {
            (_shell, _root, _camera) = (shell, root, camera);
            _small = shell.Settings.Preset < QualityPreset.Medium;
            _keep = new ShaderGlobalsKeeper(camera);
            _land = Child("FilmLand", true);
            _air = Child("FilmAir", false);
            _horizon = Child("FilmHorizon", true);
            _reading = reading != null && reading.Small == _small ? reading : new FilmSetReading(shell);
            _work = Work();
        }

        /// <summary>Everything stands: from now on <see cref="Draw"/> may be called.</summary>
        public bool Ready { get; private set; }

        /// <summary>It will not come: the file or a shader is missing, or a chunk could not be built. The log says why.</summary>
        public bool Failed { get; private set; }

        /// <summary>The block pictures have still to be painted in the world's colours: one step that takes a tenth of a second.</summary>
        public bool NeedsDark => !_entered && !Failed;

        /// <summary>How much of the work is done, 0 to 1.</summary>
        public float Progress { get; private set; }

        /// <summary>False in the first frames after the set was opened: keep the picture white until it is true.</summary>
        public bool Settled => _shown > StartFrames;

        /// <summary>The world the set is, for what stands in it; null before the work has begun. It has no server, no player and no colliders.</summary>
        public GameBootstrap Game => _game?.Game;

        /// <summary>The colour of the dust of the ground at or below a block.</summary>
        public Color GroundColor(Shared.Geometry.Vector3i cell) => ShipCinematicFx.GroundColor(Game, cell);

        /// <summary>A planet type of the content, for an animal's coat.</summary>
        public Shared.Definitions.PlanetType Planet(string key) => _shell.Content?.GetPlanet(key);

        /// <summary>The ground below a place, for the feet of an animal (<see cref="CreatureFeet.GroundProbe"/>): the top of the first solid
        /// block, at most <paramref name="maxDrop"/> below it.</summary>
        public bool Ground(Vector3 at, float maxDrop, out float groundY)
        {
            int x = Mathf.FloorToInt(at.x), z = Mathf.FloorToInt(at.z), low = Mathf.FloorToInt(at.y - Mathf.Max(0.5f, maxDrop)) - 1;
            for (int y = Mathf.FloorToInt(at.y + 1.1f); y >= low; y--)
            {
                if (_game != null && _shell.Content.BlockById(_game.Game.World.GetBlock(x, y, z)) is { Solid: true })
                {
                    groundY = y + 1;
                    return true;
                }
            }

            groundY = at.y;
            return false;
        }

        /// <summary>Does a piece of the work: a quarter of the last frame's time, 4 to 10 ms, so that a machine that draws slowly still gets
        /// ready before the choice.</summary>
        /// <param name="frame">How long the last frame took, seconds.</param>
        public void Step(float frame)
        {
            if (_work == null)
            {
                return;
            }

            _slice = Mathf.Clamp(frame * 250f, 4f, 10f);
            double before = _clock.Elapsed.TotalMilliseconds;
            bool opening = !_entered;
            try
            {
                bool more = _work.MoveNext();
                float took = (float)(_clock.Elapsed.TotalMilliseconds - before);
                if (opening)
                {
                    _opening = Mathf.Max(_opening, took); // under the black before the film
                }
                else if (took > _longest)
                {
                    (_longest, _longestAt) = (took, Progress);
                }

                if (more)
                {
                    Progress = _work.Current;
                    return;
                }

                (Ready, Progress, _work) = (true, 1f, null);
                Debug.Log($"[FilmSet] ready: {_game.Chunks} chunks, {_game.Triangles / 1000} k triangles, {(_small ? "small" : "full")} set, after {_clock.Elapsed.TotalSeconds:0.0} s, opening step {_opening:0} ms, longest later {_longest:0} ms at {_longestAt:P0}.");
            }
            catch (System.Exception e)
            {
                (Failed, _work) = (true, null);
                Debug.LogWarning($"[FilmSet] The film stays in space: {e}");
            }
        }

        /// <summary>One frame of the landscape. The camera already stands.</summary>
        /// <param name="light">The hour and the weather. A new one, or a camera that jumps, is a cut: nothing eases in from the last picture.</param>
        /// <param name="share">How far into the shot, 0 to 1: the hour moves with it.</param>
        /// <param name="town"><see cref="NoTown"/>, or how many steps of its lights are on.</param>
        public void Draw(FilmDaylight light, float share, int town = NoTown)
        {
            if (!Ready)
            {
                return;
            }

            Vector3 eye = _camera.transform.position;
            bool opens = _shown == 0;
            bool cut = opens || light != _light || (eye - _eye).sqrMagnitude > CutBlocks * CutBlocks;
            (_light, _eye) = (light, eye);
            if (opens)
            {
                Open();
            }

            _game.Show(town + 1);
            _game.Light(light, share, eye, cut || !Settled);
            if (cut && !opens)
            {
                // The sky's own Update may have run before this one, with the light of the last shot: once more, so no frame shows it.
                UpdateAir();
            }

            _game.Tick(Time.deltaTime);
            _shown++;
        }

        /// <summary>Takes the picture away and puts back what it changed; the set stays built.</summary>
        public void Hide()
        {
            if (_shown == 0)
            {
                return;
            }

            _shown = 0;
            CopyPicture(false);
            _air.SetActive(false);
            _far.Veil(true);
            _game.Show(-1);
            foreach (var (view, brightness) in _spaceSky)
            {
                Shine(view, brightness);
            }

            _keep.Restore();
        }

        /// <summary>The end, also in the middle of the work: frees everything and leaves the scene as it was.</summary>
        public void Leave()
        {
            _work = null;
            Ready = false;
            Hide();
            _game?.Leave();
            _game = null;
            Object.DestroyImmediate(_air); // at once: what the views do on their way out has to come before the last word
            Object.DestroyImmediate(_horizon);
            Object.Destroy(_land);
            _keep.Restore();
        }

        private GameObject Child(string name, bool on)
        {
            var child = new GameObject(name);
            child.transform.SetParent(_root, false);
            child.SetActive(on);
            return child;
        }

        /// <summary>The whole work, one slice per step; each step tells the share that is done.</summary>
        private IEnumerator<float> Work()
        {
            while (!_reading.Blocks.IsCompleted)
            {
                yield return 0f;
            }

            var blocks = _reading.Blocks.GetAwaiter().GetResult();
            EnterLand(blocks);
            yield return 0.05f;

            var filling = Task.Run(_game.Fill);
            while (!filling.IsCompleted)
            {
                yield return 0.06f;
            }

            filling.GetAwaiter().GetResult();
            for (int part = 0; part < AirParts; part++)
            {
                while (part == AirParts - 1 && !Clouds.PaintedAhead)
                {
                    yield return 0.09f;
                }

                AddAir(part);
                yield return 0.07f + (0.01f * part); // the log names the longest step by this number
            }

            _far = WorldRig.AddFarTerrain(_shell, _horizon, _game.Game, _camera);
            _far.RangeSetting = _small ? SmallFarRange : FarRange;
            _far.Veil(true);
            yield return 0.1f;
            yield return 0.1f; // its Start has run
            _far.Veil(true);
            bool far = false;
            while (!_game.Built || !far)
            {
                if (!far && _reading.Measures.IsCompleted) // what it asks the world for first is known: it plans at once
                {
                    _reading.Measures.GetAwaiter().GetResult();
                    _far.ShowWorld(FilmSetReading.WorldInfo(blocks.Set.World));
                    far = true;
                }

                _game.Build(_slice);
                if (_game.Error != null)
                {
                    throw new System.InvalidOperationException(_game.Error);
                }

                yield return 0.1f + (0.8f * _game.Progress);
            }

            while (!_far.AllBuilt)
            {
                yield return 0.9f;
            }
        }

        /// <summary>The one step that must not show: it paints the blocks' pictures and changes the globals for a moment.</summary>
        private void EnterLand(FilmSetBlocks blocks)
        {
            _game = new GameBootstrap.FilmGame(blocks, _land.transform, _shell.Settings, _shell.Content);
            _game.Enter();
            var first = FilmViews.All[0].Pose.Eye;
            _game.Light(FilmDaylight.Descent, 0f, new Vector3(first.X, first.Y, first.Z), cut: false); // the far land is laid out round this place
            _keep.Restore();
            _entered = true;
        }

        private const int AirParts = 4;

        private AtmosphereProbe _probe;
        private Sky _sky;

        /// <summary>Adds a part of the views a real world has. They wake up now, a part per frame, and rest until the set is opened.</summary>
        private void AddAir(int part)
        {
            var game = _game.Game;
            switch (part)
            {
                case 0:
                    (_probe, _sky) = WorldRig.AddProbeAndSky(_shell, _air, game, _camera);
                    _sky.ViewChunks = game.ViewDistanceChunks; // the haze closes where the set ends, whatever view the player chose
                    break;
                case 1:
                    WorldRig.AddLightAndMist(_shell, _air, game, _camera, _probe, _sky);
                    break;
                case 2:
                    WorldRig.AddAirFx(_shell, _air, game, _camera);
                    break;
                default:
                    WorldRig.AddSkyBackdropsAndClouds(_shell, _air, game, _camera, _probe, _sky);
                    break;
            }

            _air.SetActive(true);
            _air.SetActive(false);
            _keep.Restore();
        }

        /// <summary>The views' own Update once more, of those that are switched on.</summary>
        private void UpdateAir()
        {
            _updates ??= FindUpdates();
            foreach (var (view, update) in _updates)
            {
                if (view != null && view.isActiveAndEnabled)
                {
                    update();
                }
            }
        }

        private List<(MonoBehaviour View, System.Action Update)> FindUpdates()
        {
            const System.Reflection.BindingFlags own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var found = new List<(MonoBehaviour, System.Action)>();
            foreach (var view in _air.GetComponents<MonoBehaviour>())
            {
                var update = view.GetType().GetMethod("Update", own, null, System.Type.EmptyTypes, null);
                if (update != null)
                {
                    found.Add((view, (System.Action)System.Delegate.CreateDelegate(typeof(System.Action), view, update)));
                }
            }

            return found;
        }

        private void Open()
        {
            foreach (var stars in _root.GetComponents<Starfield>())
            {
                _spaceSky[stars] = stars.MenuBrightness;
                Shine(stars, 0f);
            }

            foreach (var gas in _root.GetComponents<NebulaField>())
            {
                _spaceSky[gas] = gas.MenuBrightness;
                Shine(gas, 0f);
            }

            CopyPicture(ClientSettings.ScreenSpaceFxAllowed);
            _far.Veil(false);
            _air.SetActive(true);
        }

        /// <summary>The water shows its bed and mirrors the shore from a copy of the drawn picture, which each camera has to ask for:
        /// without it both are black. Space has no water and does without.</summary>
        private void CopyPicture(bool on)
        {
            var data = _camera != null ? _camera.GetUniversalAdditionalCameraData() : null;
            if (data != null)
            {
                data.requiresColorOption = on ? CameraOverrideOption.On : CameraOverrideOption.Off;
            }
        }

        private static void Shine(MonoBehaviour view, float brightness)
        {
            if (view is Starfield stars)
            {
                stars.MenuBrightness = brightness;
            }
            else if (view is NebulaField gas)
            {
                gas.MenuBrightness = brightness;
            }
        }
    }
}
