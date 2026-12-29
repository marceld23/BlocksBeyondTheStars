// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Builds the land of the body a ship flies at before the ship is there (#4792), and tells the server which one that is.</summary>
    public sealed class FarLandApproach : MonoBehaviour
    {
        public GameBootstrap Game;
        public Camera Camera;

        /// <summary>The flight view, read in <see cref="Start"/>: the rig adds it after this component.</summary>
        public SpaceView Space;

        /// <summary>The body whose land is being built, empty without one.</summary>
        public string BodyId => string.Empty;

        /// <summary>The land must reach far now.</summary>
        public bool AskedFor => false;

        /// <summary>The ship would arrive at this column of this body.</summary>
        public void Aim(NetBody body, float x, float z)
        {
        }

        /// <summary>The ship has turned away.</summary>
        public void Drop()
        {
        }

        /// <summary>How much of the wanted land around a column is finished, 0 to 1.</summary>
        public float ReadyShare(string locationId, float x, float z) => 0f;

        /// <summary>The setting of the far view changed.</summary>
        public void SetRange(int blocks)
        {
        }

        /// <summary>The scene moved by whole laps round the world.</summary>
        public void ShiftScene(Vector3 delta)
        {
        }

        /// <summary>The player is in another world: its land is the one built ahead, or it starts anew.</summary>
        internal void OnWorldReset(string locationId)
        {
            Game.FarView?.ResetWorld(); // #1820: the new world's info + tiles arrive after this reset
        }

        private void Start() => Space = GetComponent<SpaceView>();
    }
}
