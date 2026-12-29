// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The far land of a world the player is not in yet (#4792). A second view stands by: hidden, without shader globals, it builds the
    /// land around the place the ship flies at from what the star map knows of the body. When the player arrives the two change
    /// places (<see cref="FarLandApproach"/>), and the server's own description only repairs what differs (<see cref="Adopt"/>).
    /// </summary>
    public sealed partial class FarTerrainView
    {
        /// <summary>Where the land is built, and what names its plants' colours: <see cref="LocationName"/> is null once the world's own
        /// data counts.</summary>
        private struct FarPlace
        {
            public Vector3 Centre;
            public string LocationName;
            public WorldHarmony Harmony;
        }

        private bool _standby;   // builds out of sight, owns no shader global and hears no server
        private bool _aimed;     // builds around _place even while the space view hides the land
        private bool _prebuilt;  // the server has not described this world yet
        private FarPlace _place;
        private Vector3 _sceneOffset; // whole laps between the land's own frame, in which the patches are keyed, and the scene

        /// <summary>Whether the last world was made without plant life — an option of the whole save.</summary>
        internal bool NoPlants => _info is { NoPlants: true };

        /// <summary>Whether <see cref="NoPlants"/> means anything yet: a station has no land and no word on plants.</summary>
        internal bool KnowsSave => _info is { Void: false };

        /// <summary>What the far land is drawn with, so that the map laid out under it gets the same air and the same mask.</summary>
        internal Material SharedMaterial => _material;

        private bool CoarseNow => ClientSettings.FarViewLightDevice && LandAsked;

        private bool LandAsked => _standby || (Game != null && Game.FarLandAsked);

        private bool PlannedCoarse => _desired.Count > 0 && IsCoarse(_desired[0]);

        private static bool IsCoarse(FarPatchKey key) => key.Level == FarTerrainLayout.CoarseLevel;

        /// <summary>Right after AddComponent: this view waits for a body to build.</summary>
        internal void MakeStandby() => _standby = true;

        /// <summary>Builds the land of a body around a place. The same land keeps what stands and repairs the ground that changed.</summary>
        internal void Prebuild(FarTerrainWorldInfo info, Vector3 centre, string locationName, WorldHarmony harmony)
        {
            if (!_prebuilt || !FarLandMatch.SameLand(_info, info))
            {
                ResetWorld();
            }

            _prebuilt = true;
            _aimed = true;
            _place = new FarPlace { Centre = centre, LocationName = locationName ?? string.Empty, Harmony = harmony };
            TakeInfo(info);
        }

        /// <summary>The ship flies at another place of the same body.</summary>
        internal void Aim(Vector3 centre)
        {
            _aimed = true;
            _place.Centre = centre;
        }

        /// <summary>From now on the land follows the player again.</summary>
        internal void ForgetAim() => _aimed = false;

        /// <summary>Whether the land of this body stands or grows here ahead of the player.</summary>
        internal bool Holds(string locationId)
            => (_prebuilt || _aimed) && _root != null && _source != null && _info != null && _info.LocationId == locationId;

        /// <summary>Whether the last description this view got is of this body.</summary>
        internal bool Describes(string locationId) => _info != null && _info.LocationId == locationId;

        /// <summary>Whether the server has yet to describe the world this view builds.</summary>
        internal bool Ahead => _prebuilt;

        /// <summary>The player arrives in the world this land was built for, and nothing of it may go: tiles wait for the server's
        /// description, which follows.</summary>
        internal void AwaitWorldInfo() => _prebuilt = true;

        /// <summary>Takes the place of the view the player has seen so far.</summary>
        internal void Promote(FarTerrainView before)
        {
            _standby = false;
            RangeSetting = before.RangeSetting;
            _originalFarClip = before._originalFarClip;
            before._originalFarClip = -1f; // the camera's own value moves along
            Shader.SetGlobalTexture(MaskTexId, _mask);
            PublishSeaKind();
            _maskOriginCx = int.MinValue;
            Subscribe(); // now, not in the next frame: the world's description can come in the same batch
        }

        /// <summary>Steps back behind the other view and forgets its world.</summary>
        internal void Demote()
        {
            _standby = true;
            Unsubscribe();
            ResetWorld();
            if (_root != null)
            {
                _root.gameObject.SetActive(false);
            }
        }

        /// <summary>The scene moved by whole laps round the world: the land goes along and keeps its patches.</summary>
        public void ShiftScene(Vector3 delta)
        {
            _sceneOffset += delta;
            _maskOriginCx = int.MinValue;
            if (_root != null)
            {
                _root.position += delta;
            }
        }

        /// <summary>How far around a place the land is finished without a gap: up to the nearest wanted patch that is missing.</summary>
        internal float ReadyRadius(Vector3 p)
        {
            if (ActiveRange == 0 || _source == null || _desired.Count == 0)
            {
                return 0f;
            }

            var land = p - _sceneOffset;
            float x = _plannedAt.x + (float)WorldConstants.WrapDeltaX((double)(land.x - _plannedAt.x), _source.Circumference);
            float z = _plannedAt.z + (float)WorldConstants.WrapDeltaZ((double)(land.z - _plannedAt.z), _source.Circumference);
            float away = Mathf.Sqrt(((x - _plannedAt.x) * (x - _plannedAt.x)) + ((z - _plannedAt.z) * (z - _plannedAt.z)));
            float ready = ActiveRange - Mathf.Max(0f, away - PlanMoveBlocks); // land is wanted around the planned place only
            foreach (var key in _desired)
            {
                if (Shown(key))
                {
                    continue;
                }

                int size = FarTerrainLayout.PatchSize(key.Level);
                float dx = Mathf.Max(0f, Mathf.Max(key.OriginX - x, x - key.OriginX - size));
                float dz = Mathf.Max(0f, Mathf.Max(key.OriginZ - z, z - key.OriginZ - size));
                float gap = Mathf.Sqrt((dx * dx) + (dz * dz));
                ready = Mathf.Min(ready, Mathf.Max(gap, FarTerrainLayout.InnerRadius(key.Level, ActiveRange)));
            }

            return Mathf.Max(0f, ready);
        }

        /// <summary>Whether land is drawn where a patch belongs: the patch itself, even while it waits for a rebuild, or during a change of
        /// the layout what the other one drew there (the far and the coarse level share one grid, four near patches fill a square).</summary>
        private bool Shown(FarPatchKey key)
        {
            const int near = 0, far = 1, coarse = FarTerrainLayout.CoarseLevel;
            int x = key.Px, z = key.Pz;
            if (_patches.ContainsKey(key))
            {
                return true;
            }

            if (key.Level != coarse)
            {
                return _patches.ContainsKey(key.Level == near ? new FarPatchKey(coarse, x >> 1, z >> 1) : new FarPatchKey(coarse, x, z));
            }

            return _patches.ContainsKey(new FarPatchKey(far, x, z))
                || (_patches.ContainsKey(new FarPatchKey(near, 2 * x, 2 * z)) && _patches.ContainsKey(new FarPatchKey(near, (2 * x) + 1, 2 * z))
                    && _patches.ContainsKey(new FarPatchKey(near, 2 * x, (2 * z) + 1)) && _patches.ContainsKey(new FarPatchKey(near, (2 * x) + 1, (2 * z) + 1)));
        }

        /// <summary>The range the settings, the flight and the world allow now.</summary>
        private int WantedRange()
        {
            int range = FarViewRange.Effective(AirSight.FarView(RangeSetting, LandAsked), HighDetails.Active); // #3059: 2048 on desktop High only
            return _source == null ? 0 : FarViewRange.ClampToWorld(range, _source.Circumference, _source.LatitudePeriod);
        }

        /// <summary>A flight begins or ends: the land may have to reach farther than the setting says.</summary>
        private void FollowRange()
        {
            if (_source != null && WantedRange() != ActiveRange)
            {
                ApplyInfo();
            }
        }

        private void PublishSeaKind() => Shader.SetGlobalFloat(SeaWaterId, _source != null && _source.SeaIsWater ? 1f : 0f);

        private void Unsubscribe()
        {
            if (_subscribed && Game?.Network != null)
            {
                Game.Network.FarTerrainWorldInfoReceived -= OnWorldInfo;
                Game.Network.FarTerrainTileReceived -= OnTile;
            }

            _subscribed = false;
        }

        /// <summary>One frame's work around the aimed place: no tiles, no mask, no globals, no camera.</summary>
        private void BuildAhead()
        {
            if (ActiveRange <= 0 || _source == null)
            {
                return;
            }

            FollowPreset();
            StayInLap(_place.Centre);
            Plan(_place.Centre - _sceneOffset);
            Build();
        }

        /// <summary>A place more than half a world from the last plan is the same land on another lap: shifting it keeps the patches.</summary>
        private void StayInLap(Vector3 p)
        {
            if (_desired.Count == 0 || _source == null)
            {
                return;
            }

            var land = p - _sceneOffset;
            float lapsX = Mathf.Round((land.x - _plannedAt.x) / _source.Circumference);
            float lapsZ = Mathf.Round((land.z - _plannedAt.z) / _source.LatitudePeriod);
            if (lapsX != 0f || lapsZ != 0f)
            {
                ShiftScene(new Vector3(lapsX * _source.Circumference, 0f, lapsZ * _source.LatitudePeriod));
            }
        }

        /// <summary>The server describes the land that stands here: only what it levelled for pads and settlements is built again, and
        /// the old patches stay until the new ones are ready.</summary>
        private void Adopt(FarTerrainWorldInfo info)
        {
            var changed = FarLandMatch.ChangedGround(_info, info);
            bool sameWorld = _info.WorldId == info.WorldId;
            if (!sameWorld || _info.MaxTileRangeBlocks != info.MaxTileRangeBlocks)
            {
                _overlay.Reset(info.Circumference, info.MaxTileRangeBlocks);
            }

            _info = info;
            if (sameWorld && changed.Count == 0)
            {
                return;
            }

            _epoch++;
            DropJobs();
            foreach (var kv in _patches)
            {
                if (FarLandMatch.Touches(kv.Key, changed, info.Circumference, WorldConstants.LatitudePeriodFor(info.Circumference)))
                {
                    kv.Value.Dirty = true;
                }
            }

            _source = null; // new generators that know the levelled ground
            ApplyInfo();
        }

        /// <summary>The fine and the coarse layout never share a patch: after a change between them the old one goes when the new one
        /// stands.</summary>
        private void DropOldLayout()
        {
            if (_patches.Count <= _desired.Count || _desired.Count == 0 || PendingPatchCount() > 0)
            {
                return;
            }

            bool coarse = PlannedCoarse;
            _dropScratch.Clear();
            foreach (var key in _patches.Keys)
            {
                if (IsCoarse(key) != coarse)
                {
                    _dropScratch.Add(key);
                }
            }

            DropScratch();
        }
    }
}
