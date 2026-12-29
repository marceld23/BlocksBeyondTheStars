// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The pilot in the open cockpit of a ship (#4785): the game's own player figure in the space suit, seated in the cell that
    /// <see cref="OpenSeat"/> finds in the hull. It hangs on the hull object, so it flies, leans and sinks with it, and whoever
    /// flies a hull says whether somebody sits in it (<see cref="Show"/>; <see cref="OpenPilotRules"/>). A hull with a closed
    /// cockpit gets none. The figure is built the first time it is seen. The own pilot wears the player's look and gear, another
    /// one the colours of the pose the server sends and the face and paintings that player sent before.
    /// <para>
    /// The seat is the camera's place in first person too (#4786, <see cref="PlaceEye"/>).
    /// </para>
    /// </summary>
    internal sealed class OpenCockpitPilot : MonoBehaviour
    {
        /// <summary>How often look, gear and distance are looked at again.</summary>
        private const float RefreshSeconds = 0.5f;

        /// <summary>A part whose second longest side is below this (metres) is one of the small ones a far figure goes without.</summary>
        private const float SmallPart = 0.13f;

        /// <summary>How far a line of sight is followed over the own hull, and in what steps (cells).</summary>
        private const float SightCells = 14f, SightStep = 0.35f;

        /// <summary>How far in front of a wing tip a shot appears (cells).</summary>
        private const float MuzzleGap = 0.3f;

        /// <summary>The suit the server gives every new player, for a pose that carries no colours.</summary>
        private const int DefaultSkin = 0xD9AE8C, DefaultSuit = 0x3372CC, DefaultLegs = 0x40404F;

        private readonly List<MeshRenderer> _parts = new List<MeshRenderer>();
        private readonly List<MeshRenderer> _small = new List<MeshRenderer>();
        private readonly string[] _paint = new string[BodyPaintKit.PartCount];

        private OpenSeat _seat;
        private Vector3 _centre;
        private IReadOnlyDictionary<Vector3i, BlockId> _cells;
        private GameContent _content;

        private GameBootstrap _game;          // the own pilot: look and gear come from here
        private Func<string, bool> _wears;
        private string _playerId;             // another pilot
        private bool _hidesStanding;          // ... whose figure on the ground stays out of the picture meanwhile
        private int _skin = DefaultSkin, _torso = DefaultSuit, _arms = DefaultSuit, _legs = DefaultLegs;

        private PlayerAvatar _figure;
        private PilotDetail _detail = PilotDetail.None;
        private string _face;
        private int _suit;                    // the own suit colours it was last painted in
        private bool _shown;
        private float _next, _since;

        /// <summary>Where the small laser's two shots leave the hull (<see cref="WingMuzzles"/>), in the hull object's space.</summary>
        private Vector3 _leftMuzzle, _rightMuzzle;

        /// <summary>The seat this pilot sits in.</summary>
        internal OpenSeat Seat => _seat;

        // ---------------------------------------------------------------- on and off a hull

        /// <summary>The pilot of a hull object, or null when its cockpit is closed.</summary>
        internal static OpenCockpitPilot On(GameObject hull) => hull != null && hull.TryGetComponent<OpenCockpitPilot>(out var pilot) ? pilot : null;

        /// <summary>Puts a pilot on a hull of <paramref name="cells"/> whose pivot is <paramref name="centre"/>, or takes the one it has
        /// off again when its seat is gone; a second call after the hull was changed keeps the figure. Null without an open seat.</summary>
        internal static OpenCockpitPilot Attach(GameObject hull, GameContent content, IReadOnlyDictionary<Vector3i, BlockId> cells,
            IReadOnlyDictionary<Vector3i, int> shapes, Vector3 centre)
        {
            var pilot = On(hull);
            if (hull == null || !OpenSeat.TryFind(cells, shapes, content, out var seat))
            {
                if (pilot != null)
                {
                    Leave(hull);
                }

                return null;
            }

            if (pilot == null)
            {
                pilot = hull.AddComponent<OpenCockpitPilot>();
            }

            pilot._seat = seat;
            pilot._centre = centre;
            pilot._cells = cells;
            pilot._content = content;
            if (WingMuzzles.TryFind(cells, out var left, out var right))
            {
                pilot._leftMuzzle = new Vector3(left.X, left.Y, left.Z + MuzzleGap) - centre;
                pilot._rightMuzzle = new Vector3(right.X, right.Y, right.Z + MuzzleGap) - centre;
            }

            pilot.PlaceFigure();
            return pilot;
        }

        /// <summary>The same for a hull that arrived as a design message.</summary>
        internal static OpenCockpitPilot Attach(GameObject hull, GameContent content, SpaceShipDesign design)
            => ShipMeshBuilder.HasDesign(design)
                ? Attach(hull, content, SpaceView.CellsFromDesign(design, out var centre), ShipMeshBuilder.ShapesOf(design), centre)
                : null;

        /// <summary>Takes the pilot off a hull at once. Whoever destroys a hull together with the meshes under it calls this first: the
        /// meshes of the figure belong to every figure in the game.</summary>
        internal static void Leave(GameObject hull)
        {
            var pilot = On(hull);
            if (pilot != null)
            {
                pilot.DropFigure();
                pilot.enabled = false;
                Destroy(pilot);
            }
        }

        /// <summary>The player's own pilot.</summary>
        internal OpenCockpitPilot Own(GameBootstrap game)
        {
            if (_game != game)
            {
                _game = game;
                _wears = game != null ? game.Wears : null;
                _next = 0f;
            }

            return this;
        }

        /// <summary>Another player's pilot, in the colours of a pose (all 0 = the default suit).</summary>
        internal OpenCockpitPilot Other(string playerId, int skin, int torso, int arms, int legs)
        {
            bool unset = (skin | torso | arms | legs) == 0;
            skin = unset ? DefaultSkin : skin;
            torso = unset ? DefaultSuit : torso;
            arms = unset ? DefaultSuit : arms;
            legs = unset ? DefaultLegs : legs;
            _playerId = playerId;
            if (skin != _skin || torso != _torso || arms != _arms || legs != _legs)
            {
                _skin = skin;
                _torso = torso;
                _arms = arms;
                _legs = legs;
                if (_figure != null)
                {
                    _figure.ApplyColors(Rgb(skin), Rgb(torso), Rgb(arms), Rgb(legs));
                }
            }

            return this;
        }

        /// <summary>Another player's pilot over a world where that player also has a standing figure: it takes its colours from that
        /// one and keeps it out of the picture while the ship flies.</summary>
        internal OpenCockpitPilot OtherOnTheGround(string playerId)
        {
            _hidesStanding = true;
            var players = RemotePlayers.Current;
            return players != null && players.TryPilotColours(playerId, out int skin, out int torso, out int arms, out int legs)
                ? Other(playerId, skin, torso, arms, legs)
                : Other(playerId, 0, 0, 0, 0);
        }

        // ---------------------------------------------------------------- shown

        /// <summary>Somebody sits in the seat, or nobody.</summary>
        internal void Show(bool shown)
        {
            if (shown == _shown)
            {
                return;
            }

            _shown = shown;
            if (shown)
            {
                _next = 0f;
                Refresh();
            }
            else
            {
                SetDetail(PilotDetail.None);
                StandingFigure(true);
            }
        }

        private void LateUpdate()
        {
            if (!_shown)
            {
                return;
            }

            StandingFigure(false);
            if (Time.unscaledTime >= _next)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            _next = Time.unscaledTime + RefreshSeconds;
            SetDetail(DetailNow());
            if (_detail != PilotDetail.None)
            {
                RefreshLook();
            }
        }

        private PilotDetail DetailNow()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                return PilotDetail.Full;
            }

            float metres = Vector3.Distance(cam.transform.position, transform.TransformPoint(SeatFloor()));
            bool weak = FxKit.Preset <= QualityPreset.Low || !HighDetails.DesktopClass;
            return OpenPilotRules.DetailAt(metres / Mathf.Max(0.01f, transform.lossyScale.y), weak, _detail);
        }

        private void SetDetail(PilotDetail detail)
        {
            if (detail != PilotDetail.None && _figure == null)
            {
                Build();
            }

            if (_figure == null)
            {
                return;
            }

            bool on = detail != PilotDetail.None;
            if (_figure.gameObject.activeSelf != on)
            {
                _figure.gameObject.SetActive(on);
                _since = Time.unscaledTime;
            }

            if (detail != _detail)
            {
                _detail = detail;
                DropSmallParts(detail == PilotDetail.Simple);
            }

            // Far away nobody sees it breathe. It moves for its first second, until it sits.
            _figure.enabled = detail == PilotDetail.Full || Time.unscaledTime - _since < 1f;
        }

        /// <summary>Hides the small parts (or shows them again) without touching what the figure itself shows and hides.</summary>
        private void DropSmallParts(bool drop)
        {
            foreach (var part in _small)
            {
                if (part != null)
                {
                    part.forceRenderingOff = false;
                }
            }

            _small.Clear();
            if (!drop)
            {
                return;
            }

            float size = 1f / Mathf.Max(0.01f, _figure.transform.lossyScale.y);
            _figure.GetComponentsInChildren(true, _parts);
            foreach (var part in _parts)
            {
                if (part.TryGetComponent<MeshFilter>(out var shape) && shape.sharedMesh != null
                    && SecondLongest(Vector3.Scale(shape.sharedMesh.bounds.size, part.transform.lossyScale) * size) < SmallPart)
                {
                    part.forceRenderingOff = true;
                    _small.Add(part);
                }
            }

            _parts.Clear();
        }

        private static float SecondLongest(Vector3 v)
        {
            float x = Mathf.Abs(v.x), y = Mathf.Abs(v.y), z = Mathf.Abs(v.z);
            return x + y + z - Mathf.Max(x, y, z) - Mathf.Min(x, y, z);
        }

        // ---------------------------------------------------------------- the figure

        private void Build()
        {
            var go = new GameObject("Pilot");
            go.transform.SetParent(transform, false);
            _figure = go.AddComponent<PlayerAvatar>();
            _figure.NeverAirborne = true;
            _figure.RideIn(transform); // the ship's speed is not its own
            var settings = _game != null ? _game.Settings : null;
            if (settings != null)
            {
                _figure.Build(settings);
            }
            else
            {
                _figure.Build(Rgb(_skin), Rgb(_torso), Rgb(_arms), Rgb(_legs), spacesuit: true);
            }

            _figure.SetVisible(true);
            _figure.SetSeated(true);
            if (go.TryGetComponent<BlobShadow>(out var blob))
            {
                blob.enabled = false; // that shadow is for a figure on the ground
            }

            _face = null;
            _suit = SuitOf(settings);
            Array.Clear(_paint, 0, _paint.Length);
            _since = Time.unscaledTime;
            PlaceFigure();
        }

        private Vector3 SeatFloor() => new Vector3(_seat.X + 0.5f, _seat.Y, _seat.Z + 0.5f) - _centre;

        private void PlaceFigure()
        {
            if (_figure != null)
            {
                _figure.transform.localPosition = SeatFloor() + (Vector3.down * PlayerAvatar.SeatDrop);
                _figure.transform.localRotation = Quaternion.Euler(0f, _seat.YawDegrees, 0f);
            }
        }

        /// <summary>Face, paintings and gear, each only when it is another one than before.</summary>
        private void RefreshLook()
        {
            var settings = _game != null ? _game.Settings : null;
            var others = _game == null ? RemotePlayers.Current : null;
            if (settings != null && _suit != SuitOf(settings))
            {
                _suit = SuitOf(settings);
                _figure.ApplyColors(settings);
            }

            string face = settings != null ? settings.FacePixels : others != null ? others.PilotFace(_playerId) : null;
            if (!string.Equals(face ?? string.Empty, _face ?? string.Empty, StringComparison.Ordinal))
            {
                _face = face;
                _figure.SetFace(face ?? string.Empty);
            }

            for (int part = 0; part < _paint.Length; part++)
            {
                string paint = settings != null ? settings.GetBodyPaint(part) : others != null ? others.PilotPaint(_playerId, part) : null;
                if (!string.Equals(paint ?? string.Empty, _paint[part] ?? string.Empty, StringComparison.Ordinal))
                {
                    _paint[part] = paint;
                    _figure.SetBodyPaint(part, paint ?? string.Empty);
                }
            }

            _figure.SetGear(_wears != null ? GearLook.Mask(_wears) : others != null ? others.PilotGear(_playerId) : 0);
            if (_detail == PilotDetail.Simple)
            {
                DropSmallParts(true); // new gear has small parts of its own
            }
        }

        private static int SuitOf(ClientSettings s)
            => s == null ? 0 : (s.SkinColor.GetHashCode() * 31) ^ (s.TorsoColor.GetHashCode() * 17) ^ (s.ArmColor.GetHashCode() * 7) ^ s.LegColor.GetHashCode();

        private void DropFigure()
        {
            StandingFigure(true);
            _small.Clear();
            _detail = PilotDetail.None;
            if (_figure != null)
            {
                _figure.gameObject.SetActive(false);
                _figure.transform.SetParent(null, false);
                Destroy(_figure.gameObject);
                _figure = null;
            }
        }

        private void StandingFigure(bool shown)
        {
            if (_hidesStanding && RemotePlayers.Current != null)
            {
                RemotePlayers.Current.SetAtTheHelm(_playerId, !shown);
            }
        }

        private void OnDestroy()
        {
            if (_shown)
            {
                StandingFigure(true);
            }
        }

        /// <summary>The place in the world where a small laser shot leaves this ship, at the left (-1) or the right (1) wing tip. The own
        /// hull is in the picture in first person too, so a shot from beside it would come out of thin air.</summary>
        internal Vector3 WingMuzzle(float side) => transform.TransformPoint(side < 0f ? _leftMuzzle : _rightMuzzle);

        // ---------------------------------------------------------------- the view from the seat

        /// <summary>Puts the camera into the pilot's head and turns the hull with the view (#4786). In first person the own hull stays in
        /// the picture, so it may lean only as much as the view does: a ship that rolls round the lens would put the nose over the
        /// whole window.</summary>
        internal void PlaceEye(Transform camera, Quaternion view)
        {
            var (x, y, z) = _seat.Eye;
            transform.localRotation = view;
            camera.localPosition = transform.localPosition + (view * Vector3.Scale(new Vector3(x, y, z) - _centre, transform.localScale));
            camera.localRotation = view;
        }

        /// <summary>Whether the way from the eye through a point of the screen leaves the ship without meeting a part of it. Glass lets the
        /// light through.</summary>
        internal bool SeesPast(Camera camera, Vector2 screen)
        {
            var ray = camera.ScreenPointToRay(screen);
            var from = transform.InverseTransformPoint(ray.origin) + _centre;
            var way = transform.InverseTransformDirection(ray.direction);
            for (float along = SightStep; along < SightCells; along += SightStep)
            {
                var p = from + (way * along);
                var cell = new Vector3i(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z));
                if (_cells.TryGetValue(cell, out var block) && !block.IsAir && !IsGlass(block))
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsGlass(BlockId block) => _content.BlockById(block)?.Key.StartsWith("glass", StringComparison.Ordinal) == true;

        private static Color Rgb(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}
