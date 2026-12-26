// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Shared.Geometry;
using UnityEngine;
using Vec = System.Numerics.Vector3;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Hands the shaders the lamps of the cabin the eye is in or looks into (<c>_Sc_CabinLamp*</c>, CabinLamps.hlsl): up to eight of the parked
    /// ship <see cref="RoomReflections"/> publishes the box of, and the height of its deck for the light line at the foot of the walls.
    /// Which lights count is <see cref="CabinLampRules"/>. Desktop on Medium and High; everywhere else the globals stay zero.
    /// </summary>
    public sealed class CabinLamps : MonoBehaviour
    {
        /// <summary>Set by <see cref="WorldRig"/>.</summary>
        public GameBootstrap Game;

        /// <summary>The cabin lit by its baked light alone, as before: <c>cabinlamps=off</c>.</summary>
        public static bool LampsOff;

        /// <summary>No light line at the foot of the cabin's walls: <c>cabinstrips=off</c>.</summary>
        public static bool StripsOff;

        /// <summary>The light of a full white lamp right at its lens; a metre under it half of that is left (CabinLamps.hlsl). More
        /// than this burns out the tops of the stations, which stand right under the lamps.</summary>
        private const float Strength = 2.25f;

        /// <summary>The share of the baked light that stays beside the lamps: what the walls throw back.</summary>
        private const float Bounce = 0.30f;

        /// <summary>The light line on the walls.</summary>
        private const float Line = 1f;

        private static readonly int LampsId = Shader.PropertyToID("_Sc_CabinLamps");
        private static readonly int PosId = Shader.PropertyToID("_Sc_CabinLampPos");
        private static readonly int ColId = Shader.PropertyToID("_Sc_CabinLampCol");
        private static readonly int CabinMinId = Shader.PropertyToID("_Sc_CabinMin");

        // Always all eight: the first call fixes the size of a shader array.
        private readonly Vector4[] _pos = new Vector4[CabinLampRules.Most];
        private readonly Vector4[] _col = new Vector4[CabinLampRules.Most];
        private readonly CabinLamp[] _picked = new CabinLamp[CabinLampRules.Most];
        private readonly Dictionary<int, int> _decks = new Dictionary<int, int>(); // the deck under each height of the eye
        private LandedShipModel _ship; // the ship _lamps and _decks are of
        private List<CabinLamp> _lamps;
        private bool _subscribed;
        private bool _shown;

        private void OnDestroy()
        {
            if (_subscribed && Game != null)
            {
                Game.LandedShipsChanged -= Forget;
            }

            Shader.SetGlobalVector(LampsId, Vector4.zero);
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            LandedShipModel ship = null;
            Vector3 origin = Vector3.zero;
            if (GameLook.FineLight && !(LampsOff && StripsOff) && cam != null && Game != null && Game.Content != null)
            {
                ship = Published(out origin);
            }

            if (ship == null)
            {
                Hide();
                return;
            }

            if (!_subscribed)
            {
                Game.LandedShipsChanged += Forget;
                _subscribed = true;
            }

            Publish(ship, origin, cam.transform.position - origin);
        }

        /// <summary>The ship whose box the shaders have (<see cref="RoomReflections"/>), and where it is drawn: one choice for both, so that no
        /// cabin has the box of one ship and the lamps of another.</summary>
        private LandedShipModel Published(out Vector3 origin)
        {
            Vector4 box = Shader.GetGlobalVector(CabinMinId);
            origin = box;
            if (box.w <= 0f)
            {
                return null;
            }

            foreach (var ship in Game.LandedShips.Values)
            {
                if (ship != null && origin == new Vector3(Game.SceneX(ship.Origin.X), ship.Origin.Y, Game.SceneZ(ship.Origin.Z)))
                {
                    return ship;
                }
            }

            return null;
        }

        private void Publish(LandedShipModel ship, Vector3 origin, Vector3 eye)
        {
            if (ship != _ship || _lamps == null)
            {
                Read(ship);
            }

            int count = LampsOff ? 0 : CabinLampRules.Nearest(_lamps, new Vec(eye.x, eye.y, eye.z), _picked);
            for (int k = 0; k < _pos.Length; k++)
            {
                CabinLamp lamp = k < count ? _picked[k] : default;
                _pos[k] = new Vector4(origin.x + lamp.Lens.X, origin.y + lamp.Lens.Y, origin.z + lamp.Lens.Z, lamp.Level);
                _col[k] = new Vector4(lamp.Color.X * Strength, lamp.Color.Y * Strength, lamp.Color.Z * Strength, CabinLampRules.LensRadius);
            }

            int deck = StripsOff ? -1 : DeckUnder(ship, eye.y);
            Shader.SetGlobalVectorArray(PosId, _pos);
            Shader.SetGlobalVectorArray(ColId, _col);
            Shader.SetGlobalVector(LampsId, new Vector4(count, Bounce, deck > 0 ? Line : 0f, origin.y + deck));
            _shown = true;
        }

        private int DeckUnder(LandedShipModel ship, float height)
        {
            int cell = Mathf.Clamp(Mathf.FloorToInt(height), 0, ship.Height);
            return _decks.TryGetValue(cell, out int deck) ? deck : ReadDeck(ship, cell);
        }

        // The two readings are methods of their own: their lambdas would cost garbage in every frame.
        private void Read(LandedShipModel ship)
        {
            _ship = ship;
            _decks.Clear();
            _lamps = CabinLampRules.Find(Game.Content, ShipMeshBuilder.LightSources(Game.Content, ship.Cells, ship.Mods), Size(ship), ship.Get,
                cell => ship.Mods.TryGetValue(cell, out var mod) && mod.Glow != 0);
        }

        private int ReadDeck(LandedShipModel ship, int height)
            => _decks[height] = CabinLampRules.Deck(Size(ship), cell => !ship.Get(cell).IsAir, height);

        private static Vector3i Size(LandedShipModel ship) => new Vector3i(ship.Width, ship.Height, ship.Length);

        /// <summary>A hull was changed, came or went: its lamps are read again.</summary>
        private void Forget()
        {
            _ship = null;
            _lamps = null;
        }

        private void Hide()
        {
            Forget();
            if (_shown)
            {
                Shader.SetGlobalVector(LampsId, Vector4.zero);
                _shown = false;
            }
        }
    }
}
