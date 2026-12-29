// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Film;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The first-start film (#759, #4769), rendered live with the game's own parts so that it always shows today's look. What it shows is
    /// data in Client.Core (<see cref="IntroFilm"/>: shots with cuts, camera tracks, lenses, captions, sounds, all framed by
    /// calculation in <c>IntroFilmTests</c>); this class runs the clock and hands every moment to a set: <see cref="IntroFilmSet"/> for the
    /// four shots out in space, an <see cref="IFilmStage"/> for the way down to the ground. The choice between the long and the short
    /// ending falls in the fourth shot, before the cloud closes: a stage that is not ready by then, or not wanted on this device, is simply left out.
    /// Nothing that goes wrong here may keep a player from the menu: an error ends the film as a skip does.
    /// <para>It plays once per install (<see cref="ClientSettings.IntroSeen"/>) and again from the credits. On a computer it comes before
    /// the title, in the browser after it (<see cref="StartOrder"/>). It can be skipped at any time on every device: Esc, the pad's cancel
    /// button and the button on the screen at once, any key, pad button or tap after a grace period (<see cref="StartOrder.FilmSkipped"/>, #2461). "Camera motion" off holds
    /// the camera of every shot; nothing in it flashes. The menu's own music carries it. Driven from <see cref="AppShell"/>'s Update
    /// like the splashes; captions are localized every frame, so a localizer that arrives late heals itself.</para>
    /// </summary>
    public sealed class IntroCinematic
    {
        private const float OpenSeconds = 0.7f;

        /// <summary>A longer frame does not move the film on by more than this: a hitch holds the picture, it does not eat a cut.</summary>
        private const float LongestStep = 0.1f;

        /// <summary>The first picture waits in the black for a heavy piece of the landscape, but no longer than this.</summary>
        private const float LongestWait = 1f;

        private const float Near = 0.5f, Far = 8000f; // the star hangs at 6000, behind the ringed world

        private readonly AppShell _shell;
        private readonly System.Func<string, string> _localize; // the shell's L, cached for the per-frame skip label
        private bool _replay;

        private GameObject _root;
        private Camera _cam;
        private CinematicFrame _frame;
        private IntroFilmSet _set;
        private SafeFilmStage _stage;
        private FilmSetReading _reading; // the landscape's file: asked for under the studio logo
        private FilmCloud _cloud;
        private FilmSounds _sounds;
        private FilmTimeline _film;
        private float _elapsed; // the film's clock: stands until the set is built
        private float _open;    // since the film came up
        private float _seen;    // since its first picture: that one waits for the landscape's heaviest piece
        private bool _forked, _onGround;
        private float _readyAt, _longest, _longestAt; // for the log

        public IntroCinematic(AppShell shell)
        {
            _shell = shell;
            _localize = shell.L;
        }

        /// <summary>The film ran right before the title, which is now its last picture: the music goes on under it.</summary>
        public bool RanBeforeTitle { get; private set; }

        /// <summary>Arms the next run as a replay (Credits button): the seen flag is not stamped again.</summary>
        public void BeginReplay() => _replay = true;

        public void Update()
        {
            if (_shell.Phase != ShellPhase.Intro)
            {
                if (_root != null)
                {
                    DestroyRig();
                }

                ReadAhead();
                return;
            }

            if (_root != null)
            {
                _open += Mathf.Min(Time.deltaTime, LongestStep);
                if (SkipAsked())
                {
                    Finish(); // before anything else: whatever else happens in here, the way out stays open
                    return;
                }
            }

            try
            {
                Play();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Film] It ends here: {e}");
                Finish();
            }
        }

        /// <summary>One frame of the film.</summary>
        private void Play()
        {
            EnsureBuilt();
            if (_set == null)
            {
                _seen += Mathf.Min(Time.deltaTime, LongestStep);
                if (_shell.Content != null)
                {
                    BuildSet(); // the browser's data landed (#831): until then the stars wait under the clock's first second
                }
            }
            else if (_stage != null && _seen <= 0f && _open < LongestWait && _stage.NeedsDark)
            {
                // still black: a piece of the landscape that takes a tenth of a second is not seen here
            }
            else
            {
                _seen += Mathf.Min(Time.deltaTime, LongestStep);
                _elapsed += Mathf.Min(Time.deltaTime, LongestStep);
                NoteFrame();
            }

            Fork();
            Draw();
            if (_elapsed >= _film.Total || (_onGround && (_stage == null || _stage.Failed)))
            {
                Finish();
            }
        }

        /// <summary>Under the studio logo of a first start: the landscape's file is read while nothing else happens.</summary>
        private void ReadAhead()
        {
            if (_shell.Phase != ShellPhase.Studio)
            {
                _reading = null;
            }
            else if (_reading == null && _shell.FilmComes && FilmStages.Wanted(_shell))
            {
                _reading = new FilmSetReading(_shell);
            }
        }

        private void NoteFrame()
        {
            if (Time.unscaledDeltaTime > _longest)
            {
                (_longest, _longestAt) = (Time.unscaledDeltaTime, _elapsed);
            }

            if (_readyAt <= 0f && _stage != null && _stage.Ready)
            {
                _readyAt = _elapsed;
            }
        }

        /// <summary>Skippable on every device (#2461): a touch-only player used to have no way out but the full film.</summary>
        private bool SkipAsked()
        {
            bool button = Input.GetKeyDown(KeyCode.Escape) || CinematicFrame.SkipPressed() || (_frame != null && _frame.ConsumeSkipClick());
            return StartOrder.FilmSkipped(_open, button, Input.anyKeyDown || TouchBegan());
        }

        /// <summary>A finger came down this frame.</summary>
        private static bool TouchBegan()
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                if (Input.GetTouch(i).phase == TouchPhase.Began)
                {
                    return true;
                }
            }

            return false;
        }

        private void Finish()
        {
            bool replay = _replay;
            _replay = false;
            RanBeforeTitle = StartOrder.TitleAfterFilm(AppShell.InBrowser);
            Debug.Log($"[Film] {(_onGround ? "whole" : "space")} film, over at {_elapsed:0.0} s; landscape {(_readyAt > 0f ? $"ready at {_readyAt:0.0} s" : "not ready")}, longest frame {_longest * 1000f:0} ms at {_longestAt:0.0} s.");
            _frame?.SetFade(1f); // the rig is taken down in the next frame, and until then two scenes would show at once
            _shell.OnIntroFinished(replay); // stamps IntroSeen (first run) and goes on to the title or the menu
        }

        /// <summary>Gives the stage its slice while the film is in space, and decides once where the film goes from there.</summary>
        private void Fork()
        {
            if (_forked || _set == null)
            {
                return;
            }

            if (_elapsed < IntroFilm.Decision)
            {
                if (_stage != null && !_stage.Ready)
                {
                    _stage.Prepare(Time.deltaTime);
                }

                return;
            }

            _forked = true;
            if (_stage != null && _stage.Ready)
            {
                _film = IntroFilm.Whole;
                return;
            }

            _stage?.Leave();
            _stage = null;
        }

        private void Draw()
        {
            var (_, shot, time) = _film.At(_elapsed);
            var frame = shot.Frame(time, still: !FxKit.CameraMotion);
            _cam.transform.SetPositionAndRotation(IntroFilmSet.U(frame.Eye), Quaternion.LookRotation(IntroFilmSet.U(frame.Aim)));
            _cam.fieldOfView = FilmLens.Vertical(frame.Lens, _cam.aspect);

            float shown = Mathf.Clamp01(_seen / IntroFilm.FadeIn), cloud = 0f;
            if (shot.Place == FilmPlace.Surface && _stage != null)
            {
                if (!_onGround)
                {
                    _onGround = true;
                    _set?.Hide();
                }

                cloud = _stage.Draw(shot, time, frame);
            }
            else
            {
                _set?.Draw(shot, time, frame, Mathf.Clamp01(_elapsed / IntroFilm.FadeIn));
            }

            if (_film == IntroFilm.Whole)
            {
                cloud = Mathf.Max(cloud, IntroFilm.Cloud(_elapsed)); // it closes over space and clears over the land
            }

            _sounds.Follow(_film, _elapsed);
            DrawFrame(shown, cloud);
        }

        /// <summary>The picture's frame: black at both ends, the cloud in between, the bars, the caption and the way out.</summary>
        private void DrawFrame(float shown, float cloud)
        {
            float black = Mathf.Max(1f - shown, Mathf.Clamp01((_elapsed - (_film.Total - IntroFilm.FadeOut)) / IntroFilm.FadeOut));
            _cloud.Draw(cloud, IntroFilm.CloudShare(_elapsed));
            _frame.SetFade(black);
            _frame.SetLetterbox(CinematicTimeline.EaseOut(_open));
            var (key, alpha) = _film.Caption(_elapsed);
            _frame.SetCaption(alpha > 0f ? _shell.L(key) : string.Empty, alpha);
            _frame.SetHint(CinematicFrame.SkipLabel(_localize), CinematicTimeline.EaseInOut(_open - StartOrder.SkipGrace) * 0.6f * (1f - black));
        }

        private void EnsureBuilt()
        {
            if (_root != null)
            {
                return;
            }

            _elapsed = _open = _seen = _readyAt = _longest = _longestAt = 0f;
            _forked = _onGround = false;
            _film = IntroFilm.Short;
            _root = new GameObject("IntroCinematic");

            var camGo = new GameObject("IntroCamera") { tag = "MainCamera" }; // the engines' flames turn to the main camera
            camGo.transform.SetParent(_root.transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.01f, 0.02f, 0.05f);
            _cam.nearClipPlane = Near;
            _cam.farClipPlane = Far;
            _cam.depth = 5f; // above the (deactivated) menu backdrop camera, defensive

            var stars = _root.AddComponent<Starfield>();
            stars.Camera = _cam;
            stars.MenuBrightness = 1f;
            var nebula = _root.AddComponent<NebulaField>();
            nebula.Camera = _cam;
            nebula.MenuBrightness = 0.9f;
            nebula.MenuSeed = 271; // its own sky — the menu behind uses seed 142

            AddPost(_shell.Settings);
            _sounds = new FilmSounds(_root, _shell.Settings, IntroFilm.Space);
            _frame = CinematicFrame.Create("IntroFrame", 66);
            _frame.EnableSkipButton(); // tap or click to skip (#2461)
            _cloud = new FilmCloud(_frame.Root);
            GameBootstrap.Cutscenes.Begin(CutsceneGate.Intro); // the shared cutscene state (#2461) — ended in DestroyRig
            if (_shell.Content != null)
            {
                BuildSet();
            }
        }

        private void BuildSet()
        {
            _set = new IntroFilmSet(_shell, _root.transform, _cam);
            _stage = FilmStages.Create(_shell, _root.transform, _cam, _set, _reading);
            _reading = null;
        }

        /// <summary>Respect the player's preset (#1421): Medium+ keeps the full cinematic look (High post), but a device already
        /// downgraded to Low/Potato must not have the shell force it back up — the forced-High post stack + the default
        /// full-res-SSAO renderer made the intro the single heaviest scene on weak browsers. ApplyCameraLook picks the same
        /// renderer tier as in-game.</summary>
        private void AddPost(ClientSettings settings)
        {
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null || settings == null)
            {
                return;
            }

            var post = _root.AddComponent<UrpScenePost>();
            post.Preset = settings.Preset >= QualityPreset.Medium ? QualityPreset.High : settings.Preset;
            post.LensFlareEnabled = true;
            post.MotionBlurEnabled = false;
            post.ShellMode = true;

            var camData = _cam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                settings.ApplyCameraLook(camData);
            }
        }

        /// <summary>Takes everything down. The fields are empty before the first part goes, and no part keeps the others from going:
        /// this runs once, whatever happens.</summary>
        private void DestroyRig()
        {
            GameBootstrap.Cutscenes.End(CutsceneGate.Intro);
            var (root, frame, cloud, stage, set) = (_root, _frame, _cloud, _stage, _set);
            (_root, _cam, _frame, _cloud, _stage, _set, _sounds) = (null, null, null, null, null, null, null); // the sounds' sources hang on the root

            // Free the set's atlas lease, materials and textures (the #423 leak lesson from MenuBackground).
            Free(() => stage?.Leave());
            Free(() => set?.Dispose());
            Free(() => cloud?.Dispose());
            Object.Destroy(root);
            _shell.SweepAfterFilm(); // what the landscape leaves behind goes under the black cover
            if (frame != null)
            {
                frame.OpenAndLeave(OpenSeconds); // the title comes out of the black
            }
        }

        private static void Free(System.Action part)
        {
            try
            {
                part();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Film] Left behind: {e}");
            }
        }
    }
}
