// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Posters;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Screens (#4337). A flat screen is a thin dark bezel on the wall with a picture in front of it; a holo screen is the
    /// holo sign's look — a glowing <c>FxHolo</c> frame and a see-through picture — on the wall or, 1 × 1, floating over a
    /// projector on top of a block. The picture glows by itself (an unlit material) but lights nothing: no light source,
    /// nothing in the voxel light.
    /// <para>
    /// A photo screen owns its texture like a poster. A channel's picture is drawn on the CPU by
    /// <see cref="ScreenChannelArt"/> (Unity-free, tested headless) into ONE small texture per channel and picture size
    /// that every screen showing it shares, re-uploaded at the tier's rate: 4 frames a second on High and Medium, 2 on
    /// Low, 1 on Potato and in the browser, a still picture with "fewer effects". On every tier only a channel with a
    /// screen within <see cref="ScreenAnimRange"/> blocks moves; the others keep their frame and only take in new data
    /// (the clock, the weather) every <see cref="ScreenDataSeconds"/> seconds.
    /// </para>
    /// </summary>
    public sealed partial class PosterView
    {
        /// <summary>Only a channel with a screen this close to the player animates (all tiers).</summary>
        private const float ScreenAnimRange = 24f;

        /// <summary>How often a channel's data (time, weather, the system) is read again and its picture redrawn.</summary>
        private const float ScreenDataSeconds = 5f;

        /// <summary>A flat screen's bezel: its rim around the picture and its depth off the wall.</summary>
        private const float ScreenRim = 0.06f, ScreenDepth = 0.05f;

        /// <summary>The standing holo screen: its square picture (a 1 × 1 screen's), and how high its middle floats over the block.</summary>
        private const float StandScreenW = 0.7f, StandScreenH = 0.7f, StandScreenMid = 0.6f;

        private static readonly Color ScreenBezelColour = new Color(0.05f, 0.055f, 0.065f, 1f);

        /// <summary>The holo picture's tint (sRGB) and how much of the wall shows through it.</summary>
        private static readonly Color HoloScreenTint = new Color(0.7f, 0.96f, 1f, 1f);
        private const float HoloScreenAlpha = 0.72f;

        private static Shader _screenShader;

        /// <summary>One channel's shared picture of one size: its pixels, its texture, the two face materials.</summary>
        private sealed class ChannelPicture
        {
            public string Channel = string.Empty;
            public Texture2D Texture;
            public byte[] Rgba;
            public int W, H;
            public int Bucket;
            public Material Flat, Holo;
            public int Users;
            public bool Near;
        }

        private readonly Dictionary<(string Channel, int W, int H), ChannelPicture> _channelPictures
            = new Dictionary<(string Channel, int W, int H), ChannelPicture>();
        private readonly List<(string Channel, int W, int H)> _pictureScratch = new List<(string Channel, int W, int H)>();
        private readonly ScreenChannelInput _channelInput = new ScreenChannelInput();
        private StarMapData _systemFor;
        private string _systemAt;
        private bool _systemRead;
        private float _screenTickAt;
        private float _channelInputAt = float.NegativeInfinity;

        /// <summary>The middle of a wall screen on the wall face, lifted off it like a poster.</summary>
        private static Vector3 ScreenCentreOf(NetPoster p)
        {
            var corner = CornerOf(p);
            var r = PosterGeometry.Right(p.Face);
            return new Vector3(corner.x + (r.X * p.W * 0.5f), corner.y + (p.H * 0.5f), corner.z + (r.Z * p.W * 0.5f));
        }

        /// <summary>The object of an entry, placed at its corner and turned so its +Z points away from whoever reads it.</summary>
        private GameObject NewFurnishingRoot(Hung hung, Transform parent, string name, int facing)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (hung.Frame.Length > 0)
            {
                go.transform.localPosition = hung.Corner;
            }
            else
            {
                go.transform.position = Game.ScenePos(hung.Corner.x, hung.Corner.y, hung.Corner.z);
            }

            var n = PosterGeometry.Normal(facing);
            go.transform.localRotation = Quaternion.LookRotation(new Vector3(-n.X, 0f, -n.Z), Vector3.up);
            return go;
        }

        /// <summary>Builds one screen (false for a shape the server never sends, or a photo that does not decode).</summary>
        private bool BuildScreen(Hung hung, Transform parent)
        {
            var p = hung.Poster;
            int facing = SignFormat.Facing(p.Face, p.Dir);
            if (!BoardFurnishing.IsScreenShape(p.Style, p.Face, p.W, p.H, p.Dir) || !PosterFormat.IsWallFace(facing))
            {
                return false;
            }

            bool holo = p.Style == ScreenStyles.Holo;
            var face = ScreenFaceMaterial(hung, holo);
            if (face == null)
            {
                return false;
            }

            hung.Go = NewFurnishingRoot(hung, parent, "Screen " + p.Id, facing);
            var root = hung.Go.transform;
            if (SignFormat.IsStanding(p.Face))
            {
                BuildStandingScreen(root, face);
            }
            else if (holo)
            {
                BuildHoloWallScreen(root, face, p.W, p.H);
            }
            else
            {
                AddBox(root, "Bezel", new Vector3(0f, 0f, -ScreenDepth * 0.5f), new Vector3(p.W - 0.04f, p.H - 0.04f, ScreenDepth), ScreenBezelMaterial());
                AddScreenFace(root, new Vector3(0f, 0f, -ScreenDepth - 0.004f), new Vector2(p.W - 0.04f - (2f * ScreenRim), p.H - 0.04f - (2f * ScreenRim)), face);
            }

            return true;
        }

        /// <summary>A holo screen on a wall: the glowing frame a hair off the wall and the see-through picture inside it.</summary>
        private static void BuildHoloWallScreen(Transform root, Material face, int w, int h)
        {
            var colour = HoloColour(SignStyles.DefaultHolo);
            var frame = HoloFrameMaterial(SignStyles.DefaultHolo, colour);
            if (frame != null)
            {
                AddBox(root, "Glow", new Vector3(0f, 0f, -0.012f), new Vector3(w - 0.06f, h - 0.06f, 0.02f), frame);
            }

            AddScreenFace(root, new Vector3(0f, 0f, -0.026f), new Vector2(w - 0.14f, h - 0.14f), face);
        }

        /// <summary>A 1 × 1 holo screen on top of a block: the sign's projector and, over it, the picture in its frame.</summary>
        private static void BuildStandingScreen(Transform root, Material face)
        {
            var colour = HoloColour(SignStyles.DefaultHolo);
            AddBox(root, "Projector", new Vector3(0f, ProjectorH * 0.5f, 0f), new Vector3(ProjectorW, ProjectorH, ProjectorD), HoloPlateMaterial());
            AddBox(root, "Strip", new Vector3(0f, ProjectorH + (StripH * 0.5f), 0f), new Vector3(StripW, StripH, StripD),
                HoloSolidMaterial(SignStyles.DefaultHolo, colour));
            var frame = HoloFrameMaterial(SignStyles.DefaultHolo, colour);
            if (frame != null)
            {
                AddBox(root, "Glow", new Vector3(0f, StandScreenMid, 0f), new Vector3(StandScreenW + 0.06f, StandScreenH + 0.06f, 0.02f), frame);
            }

            AddScreenFace(root, new Vector3(0f, StandScreenMid, -0.012f), new Vector2(StandScreenW, StandScreenH), face);
        }

        /// <summary>The picture: a quad facing the reader (a quad's front is its −Z side), no collider, no shadow.</summary>
        private static void AddScreenFace(Transform root, Vector3 at, Vector2 size, Material material)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Face";
            if (quad.TryGetComponent<Collider>(out var col))
            {
                Destroy(col); // a screen is no block: the aim finds it by its cells
            }

            quad.transform.SetParent(root, false);
            quad.transform.localPosition = at;
            quad.transform.localScale = new Vector3(Mathf.Max(0.05f, size.x), Mathf.Max(0.05f, size.y), 1f);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>The face material: a photo's own (freed with the entry) or the channel's shared one.</summary>
        private Material ScreenFaceMaterial(Hung hung, bool holo)
        {
            var p = hung.Poster;
            if (string.IsNullOrEmpty(p.Text))
            {
                byte[] rgba = PosterDecoder.ToRgba32(p.Palette, p.Pixels, p.W, p.H);
                if (rgba == null)
                {
                    return null;
                }

                hung.Texture = PosterTextures.Create(rgba, p.W * PosterFormat.CellPixels, p.H * PosterFormat.CellPixels, mipmaps: true);
                hung.Material = NewScreenMaterial(hung.Texture, holo);
                return hung.Material;
            }

            var picture = ChannelPictureFor(p.Text, p.W, p.H);
            hung.Picture = picture;
            if (holo)
            {
                if (picture.Holo == null)
                {
                    picture.Holo = NewScreenMaterial(picture.Texture, holo: true);
                }

                return picture.Holo;
            }

            if (picture.Flat == null)
            {
                picture.Flat = NewScreenMaterial(picture.Texture, holo: false);
            }

            return picture.Flat;
        }

        /// <summary>An unlit picture material: glows by itself, lights nothing. A holo picture is tinted and see-through.</summary>
        private static Material NewScreenMaterial(Texture2D texture, bool holo)
        {
            if (_screenShader == null)
            {
                _screenShader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent");
            }

            var material = new Material(_screenShader) { mainTexture = texture, name = holo ? "HoloScreenFace" : "ScreenFace" };
            if (holo)
            {
                var tint = FxKit.Lin(HoloScreenTint);
                material.color = new Color(tint.r, tint.g, tint.b, HoloScreenAlpha);
            }

            return material;
        }

        private static Material ScreenBezelMaterial() => FxKit.Unlit(ScreenBezelColour) ?? HoloPlateMaterial();

        // ------------------------------------------------------------------------------------------------------
        // The shared channel pictures
        // ------------------------------------------------------------------------------------------------------

        /// <summary>The shared picture of a channel for a screen of <paramref name="cellsW"/> × <paramref name="cellsH"/>
        /// blocks, drawn at once when it is new.</summary>
        private ChannelPicture ChannelPictureFor(string channel, int cellsW, int cellsH)
        {
            var (w, h) = ScreenChannelArt.PixelSize(cellsW, cellsH);
            var key = (channel, w, h);
            if (_channelPictures.TryGetValue(key, out var picture) && picture.Texture != null)
            {
                return picture;
            }

            picture = new ChannelPicture
            {
                Channel = channel,
                W = w,
                H = h,
                Rgba = new byte[w * h * 4],
                Texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "ScreenChannel " + channel,
                },
            };
            _channelPictures[key] = picture;
            if (float.IsNegativeInfinity(_channelInputAt))
            {
                GatherChannelInput();
            }

            int fps = ScreenFramesPerSecond();
            picture.Bucket = fps > 0 ? (int)(Time.unscaledTime * fps) * (ScreenChannelArt.FramesPerSecond / fps) : 0;
            DrawChannel(picture);
            return picture;
        }

        /// <summary>The tier's channel frame rate; 0 is a still picture ("fewer effects").</summary>
        private static int ScreenFramesPerSecond()
        {
            if (FxKit.ReducedEffects)
            {
                return 0;
            }

            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                return 1;
            }

            return FxKit.Preset switch
            {
                QualityPreset.High or QualityPreset.Medium => 4,
                QualityPreset.Low => 2,
                _ => 1,
            };
        }

        /// <summary>Once per frame of the tier's rate: which channels have a screen near the player, which have none left
        /// (freed), and the new frame of each one that moves — or new data for all every few seconds.</summary>
        private void TickScreens()
        {
            float now = Time.unscaledTime;
            if (_channelPictures.Count == 0 || now < _screenTickAt)
            {
                return;
            }

            int fps = ScreenFramesPerSecond();
            _screenTickAt = now + (fps > 0 ? 1f / fps : 1f);
            CountChannelUsers();
            bool dataDue = now - _channelInputAt >= ScreenDataSeconds;
            if (dataDue)
            {
                GatherChannelInput();
            }

            foreach (var picture in _channelPictures.Values)
            {
                bool animate = fps > 0 && picture.Near && ScreenChannelArt.IsAnimated(picture.Channel);
                int bucket = animate ? (int)(now * fps) * (ScreenChannelArt.FramesPerSecond / fps) : picture.Bucket;
                if (bucket != picture.Bucket || dataDue)
                {
                    picture.Bucket = bucket;
                    DrawChannel(picture);
                }
            }
        }

        /// <summary>Counts the screens on each picture and whether one is near; a picture no screen shows any more is freed.</summary>
        private void CountChannelUsers()
        {
            foreach (var picture in _channelPictures.Values)
            {
                picture.Users = 0;
                picture.Near = false;
            }

            var player = Game.PlayerPosition;
            foreach (var hung in _hung.Values)
            {
                if (hung.Picture == null || hung.Go == null)
                {
                    continue;
                }

                hung.Picture.Users++;
                if ((hung.Go.transform.position - player).sqrMagnitude <= ScreenAnimRange * ScreenAnimRange)
                {
                    hung.Picture.Near = true;
                }
            }

            _pictureScratch.Clear();
            foreach (var pair in _channelPictures)
            {
                if (pair.Value.Users == 0)
                {
                    _pictureScratch.Add(pair.Key);
                }
            }

            foreach (var key in _pictureScratch)
            {
                FreePicture(_channelPictures[key]);
                _channelPictures.Remove(key);
            }
        }

        private void DrawChannel(ChannelPicture picture)
        {
            if (picture.Texture == null)
            {
                return;
            }

            ScreenChannelArt.Draw(picture.Channel, picture.Bucket, _channelInput, picture.Rgba, picture.W, picture.H);
            picture.Texture.LoadRawTextureData(picture.Rgba);
            picture.Texture.Apply(false);
        }

        /// <summary>What the channels draw from: the local clock, the weather and the system the ship is in.</summary>
        private void GatherChannelInput()
        {
            _channelInputAt = Time.unscaledTime;
            FillClockAndWeather(Game, _channelInput);
            var map = Game.StarMap;
            string at = map != null ? map.ActiveLocationId : null;
            if (_systemRead && ReferenceEquals(map, _systemFor) && at == _systemAt)
            {
                return; // the system map is only built again when the ship is somewhere else
            }

            _systemRead = true;
            _systemFor = map;
            _systemAt = at;
            FillSystem(Game, _channelInput);
        }

        /// <summary>A fresh channel input from what the client knows now (the screen dialog's preview).</summary>
        internal static ScreenChannelInput ReadChannelInput(GameBootstrap game)
        {
            var input = new ScreenChannelInput();
            if (game != null)
            {
                FillClockAndWeather(game, input);
                FillSystem(game, input);
            }

            return input;
        }

        private static void FillClockAndWeather(GameBootstrap game, ScreenChannelInput input)
        {
            var env = game.Environment;
            input.TimeOfDay = env != null ? game.LocalTimeOfDay : -1f;
            input.HasWeather = env != null;
            if (env != null)
            {
                input.WeatherFamily = env.WeatherFamily ?? "calm";
                input.Precipitation = env.Precipitation ?? "none";
                input.WindSpeed = env.WindSpeed;
                input.WindDirection = env.WindDirection;
                input.Season = env.Season ?? string.Empty;
                input.Temperature = env.Temperature;
            }
        }

        /// <summary>The system the ship is in, laid out like the station hologram, with each body's map colour.</summary>
        private static void FillSystem(GameBootstrap game, ScreenChannelInput input)
        {
            var map = game.StarMap;
            var system = HoloSystemMap.ActiveSystem(map);
            if (system == null)
            {
                input.System = null;
                input.BodyColours = System.Array.Empty<int>();
                return;
            }

            var bodies = system.Bodies ?? System.Array.Empty<NetBody>();
            var model = HoloSystemMap.Build(bodies, map.ActiveLocationId);
            var colours = new int[model.Bodies.Count];
            for (int k = 0; k < colours.Length; k++)
            {
                var body = bodies[model.Bodies[k].Index];
                colours[k] = body != null ? PackRgb(SystemMapWidget.PlanetColor(body.PlanetType, body.Kind)) : 0x9AB0C8;
            }

            input.System = model;
            input.BodyColours = colours;
            input.StarColour = system.StarColor != 0 ? system.StarColor & 0xFFFFFF : 0xFFE9A8;
        }

        private static int PackRgb(Color c)
        {
            var c32 = (Color32)c;
            return (c32.r << 16) | (c32.g << 8) | c32.b;
        }

        private static void FreePicture(ChannelPicture picture)
        {
            if (picture.Flat != null)
            {
                Destroy(picture.Flat);
            }

            if (picture.Holo != null)
            {
                Destroy(picture.Holo);
            }

            if (picture.Texture != null)
            {
                Destroy(picture.Texture);
            }

            picture.Flat = null;
            picture.Holo = null;
            picture.Texture = null;
        }

        /// <summary>The view goes: the shared channel pictures and the item frames' icon materials with it.</summary>
        private void FreeScreenResources()
        {
            foreach (var picture in _channelPictures.Values)
            {
                FreePicture(picture);
            }

            _channelPictures.Clear();
            FreeItemIcons();
        }
    }
}
