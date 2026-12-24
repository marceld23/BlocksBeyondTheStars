// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.State;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The player's side of door locks (#4620), next to <see cref="DoorView"/>: the names that float over the doors, the line
    /// that says what E does with the item in the hand, the press itself and the click of the lock. What a press means is
    /// decided in <see cref="DoorLockState"/>; the server checks it again.
    /// </summary>
    public sealed class DoorLockFace : MonoBehaviour
    {
        public DoorView View;

        private const float PlateHeight = 2.75f;    // in the top cell of the doorway: higher would be inside the lintel
        private const float PlateInFront = 0.65f;   // … and on the camera's side of the wall, so the wall does not hide it
        private const float PlateFadeStart = 18f, PlateFadeEnd = 28f; // like a trader's name
        private const float SelfOpeningReach = 3f;
        private const float LockPitch = 0.8f, UnlockPitch = 1.15f, ClickVolume = 0.9f;

        private readonly Dictionary<uint, bool> _lockedBefore = new Dictionary<uint, bool>();
        private GameBootstrap _heard; // the game whose door lists this listens to

        private GameBootstrap Game => View != null ? View.Game : null;

        private string HeldItem => Game.ItemInSlot(Game.SelectedHotbarSlot) ?? string.Empty;

        private DoorUse UseFor(int doorId)
            => Game?.Network == null ? DoorUse.Swing : Game.Network.DoorLocks.UseFor(doorId, View.DoorMode(doorId), HeldItem, Game.LocalPlayerId);

        /// <summary>E at a hand door: a blank key asks for the door's name first or takes a spare; everything else is the
        /// ordinary press, and the server looks at the hand itself.</summary>
        public void Use(int doorId)
        {
            var net = Game?.Network;
            if (net == null)
            {
                return;
            }

            switch (UseFor(doorId))
            {
                case DoorUse.LinkKey:
                    Game.Context.Panel<DoorKeyDialog>()?.OpenFor(doorId);
                    break;
                case DoorUse.SpareKey:
                    net.SendLinkDoorKey(doorId, string.Empty);
                    break;
                default:
                    net.SendDoorInteract(doorId);
                    break;
            }
        }

        /// <summary>The line over a hand door: what a press does right now.</summary>
        public string HintFor(int doorId, bool open)
        {
            var loc = Game?.Localizer;
            if (loc == null)
            {
                return string.Empty;
            }

            string text = loc.Get(DoorLockState.HintKey(UseFor(doorId), open)).Replace("{key}", View.InteractKeyName());
            return text.Replace("{name}", Game.Network?.DoorLocks.Of(doorId)?.Name ?? string.Empty); // last: a name stays as written
        }

        /// <summary>Whether the hand holds a blank key: a door that opens by itself then says that it takes none.</summary>
        public bool HoldsBlankKey => Game != null && DoorKeys.IsBlank(HeldItem);

        private void Update()
        {
            if (_heard == null && Game?.Network != null)
            {
                _heard = Game;
                _heard.Network.DoorsReceived += OnDoors;
            }
        }

        /// <summary>The click of a lock that turned: deeper when it shuts. A double door clicks once.</summary>
        private void OnDoors(DoorList list)
        {
            foreach (var door in list.Doors)
            {
                if (Game?.Network?.DoorLocks.Of(door.Id) is not { LockId: not 0 } entry)
                {
                    continue;
                }

                if (_lockedBefore.TryGetValue(entry.LockId, out bool before) && before != entry.Locked && ClientAudio.Instance != null)
                {
                    ClientAudio.Instance.At("crystal_switch", Game.ScenePos(door.X, door.Y, door.Z) + Vector3.up,
                        entry.Locked ? LockPitch : UnlockPitch, ClickVolume);
                }

                _lockedBefore[entry.LockId] = entry.Locked;
            }
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            var locks = Game?.Network?.DoorLocks;
            if (cam == null || locks == null || Game.SpaceViewActive) // out in space these doors are not in the picture
            {
                return;
            }

            for (int i = 0; i < locks.Plates.Count; i++)
            {
                var plate = locks.Plates[i];
                Vector3 at = Game.ScenePos(plate.X, plate.Y, plate.Z);
                float side = plate.AxisX ? cam.transform.position.z - at.z : cam.transform.position.x - at.x;
                float shift = side < 0f ? -PlateInFront : PlateInFront;
                at += new Vector3(plate.AxisX ? 0f : shift, PlateHeight, plate.AxisX ? shift : 0f);
                ScreenLabelLayer.Instance.World(cam, at, plate.Name, UiKit.Cyan, false, PlateFadeStart, PlateFadeEnd, occludeIn: Game);
            }

            if (HoldsBlankKey && View.NearestSelfOpening(Game.PlayerPosition, SelfOpeningReach, out var doorway))
            {
                ScreenLabelLayer.Instance.World(cam, doorway + Vector3.up * 2.2f, Game.Localizer?.Get("srv.door_key.opens_itself") ?? string.Empty,
                    UiKit.CyanDim, occludeIn: Game);
            }
        }

        private void OnDestroy()
        {
            if (_heard != null && _heard.Network != null)
            {
                _heard.Network.DoorsReceived -= OnDoors;
            }
        }
    }
}
