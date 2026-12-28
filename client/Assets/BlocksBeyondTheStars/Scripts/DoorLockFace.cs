// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Localization;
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
        private const float AutomaticReach = 3f, LineHeight = 1.7f; // the line of a door that opens by itself: at eye height
        private const float LockPitch = 0.8f, UnlockPitch = 1.15f, ClickVolume = 0.9f;

        private readonly Dictionary<uint, bool> _lockedBefore = new Dictionary<uint, bool>();
        private readonly Dictionary<int, HintLine> _lines = new Dictionary<int, HintLine>();
        private GameBootstrap _heard; // the game whose door lists this listens to

        private GameBootstrap Game => View != null ? View.Game : null;

        private string HeldItem => Game.ItemInSlot(Game.SelectedHotbarSlot) ?? string.Empty;

        private DoorUse UseFor(int doorId)
            => Game?.Network == null ? DoorUse.Swing : Game.Network.DoorLocks.UseFor(doorId, View.DoorMode(doorId), HeldItem, Game.LocalPlayerId);

        /// <summary>E at a door: a blank key asks for the door's name first or takes a spare; everything else is the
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

        /// <summary>A finished line and what it was made of. The label layer lays a text out again whenever it gets a new string,
        /// so the same line stays the same string.</summary>
        private sealed class HintLine
        {
            public (Localizer Loc, string Line, string Key, string Owner, string Name) From;
            public string Text;
        }

        /// <summary>The line at a door: what a press does right now, or why it stays shut. Asked every frame.</summary>
        public string HintFor(int doorId, bool open)
        {
            var loc = Game?.Localizer;
            if (loc == null)
            {
                return string.Empty;
            }

            if (Game.Network == null)
            {
                return string.Empty;
            }

            var locks = Game.Network.DoorLocks;
            string line = locks.LineKey(doorId, View.DoorMode(doorId), HeldItem, Game.LocalPlayerId, View.IsHandDoor(doorId), open);
            var entry = locks.Of(doorId);
            var from = (loc, line, View.InteractKeyName(), entry?.Owner ?? string.Empty, entry?.Name ?? string.Empty);
            if (!_lines.TryGetValue(doorId, out var hint))
            {
                _lines[doorId] = hint = new HintLine();
            }

            if (hint.Text == null || !hint.From.Equals(from))
            {
                hint.From = from;
                // The names last: they stay as written.
                hint.Text = loc.Get(line).Replace("{key}", from.Item3).Replace("{owner}", from.Item4).Replace("{name}", from.Item5);
            }

            return hint.Text;
        }

        /// <summary>#4743: whether E works this door: a hand door always, one that opens by itself only with a blank for it or its
        /// key in the hand.</summary>
        public bool TakesPress(int doorId) => View.IsHandDoor(doorId) || DoorLockState.WorksAutomaticDoor(UseFor(doorId));

        /// <summary>#4743: whether E goes to the aimed door before the things behind it.</summary>
        public bool GoesFirst(int doorId) => DoorLockState.GoesFirst(UseFor(doorId), View.IsDoorOpen(doorId));

        /// <summary>#4743: a line at a door that opens by itself: light text on a dark plate, because the doorway behind it is
        /// often bright (an energy door).</summary>
        public void DrawLine(Camera cam, Vector3 doorway, string line)
            => ScreenLabelLayer.Instance.Bubble(cam, doorway + Vector3.up * LineHeight, line, UiKit.TextCol, occludeIn: Game);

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

            // #4743: a door that opens by itself says why it stays shut, or that it takes no key.
            if (View.NearestAutomatic(Game.PlayerPosition, AutomaticReach, out int near, out var doorway)
                && locks.ExplainsItself(near, View.DoorMode(near), HeldItem, Game.LocalPlayerId))
            {
                DrawLine(cam, doorway, HintFor(near, open: false));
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
