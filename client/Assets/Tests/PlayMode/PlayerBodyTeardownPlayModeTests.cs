// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections;
using System.Reflection;
using BlocksBeyondTheStars.Client;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BlocksBeyondTheStars.Client.Tests.PlayMode
{
    /// <summary>
    /// #4756 — no player body outlives its world. A ride parents the body to the wagon; leaving it used to hand the body to
    /// the scene root, so the way back to the menu destroyed the rig without it and the next world showed a second figure.
    /// PlayMode, because Awake and OnDestroy do not run in edit mode.
    /// </summary>
    public sealed class PlayerBodyTeardownPlayModeTests
    {
        private GameObject _root;
        private GameObject _wagon;
        private PlayerController _player;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Game");
            _wagon = new GameObject("Wagon"); // outside the rig: the worst case
            var body = new GameObject("Player");
            body.transform.SetParent(_root.transform, true); // the rig parents first, then adds the controller
            body.AddComponent<CharacterController>();
            _player = body.AddComponent<PlayerController>();
            _player.enabled = false; // no world here; only the parenting and the teardown are under test
            // The Editor fills unset public references with an object that only compares equal to null, and the controller's
            // "?." would call into it: give it the real null the player build has.
            _player.Game = null;
            _player.Camera = null;
            _player.Avatar = null;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in new[] { _root, _wagon, _player != null ? _player.gameObject : null })
            {
                if (go != null)
                {
                    Object.Destroy(go);
                }
            }
        }

        [UnityTest]
        public IEnumerator BoardAndLeave_ThenTheWorldGoes_TakesTheBodyAlong()
        {
            _player.transform.SetParent(_wagon.transform, true); // aboard
            var rider = _player.GetComponent<PlayerTrainRider>();
            Assert.IsNotNull(rider, "the controller brings its train rider");
            var leave = typeof(PlayerTrainRider).GetMethod("LeaveTrainFrame", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(leave, "PlayerTrainRider.LeaveTrainFrame() releases the body");
            leave.Invoke(rider, null);
            Assert.AreSame(_root.transform, _player.transform.parent, "after the ride the body hangs on the rig again");

            Object.Destroy(_root);
            yield return null;
            yield return null;

            Assert.IsEmpty(Bodies(), "no player body is left once the world is gone");
        }

        [UnityTest]
        public IEnumerator BackToTheMenuFromAWagon_TakesTheBodyAlong()
        {
            _player.transform.SetParent(_wagon.transform, true);

            WorldRig.TearDown(_root);
            yield return null;
            yield return null;

            Assert.IsEmpty(Bodies(), "the teardown takes the body wherever it hangs");
            Assert.IsTrue(_root == null, "and the rig with it");
        }

        private static PlayerController[] Bodies()
            => Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include);
    }
}
