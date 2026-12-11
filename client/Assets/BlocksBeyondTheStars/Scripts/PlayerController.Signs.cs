// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Wooden signs on foot (#4249): Place with a sign in hand on a wall hangs one there, on top of a block stands one there
    /// (its text toward the player) — the sign screen opens to write it first (<see cref="SignDialog"/>). E at a sign opens
    /// the screen for it (<see cref="InteractKind.AimedSign"/>). Place and E are the touch buttons and the pad's buttons too,
    /// so all three ways of playing reach it. The client only finds the face, the frame and the sign under the crosshair; the
    /// server checks the rule, the place and the text again.
    /// </summary>
    public sealed partial class PlayerController
    {
        /// <summary>The sign's item key.</summary>
        private const string SignItem = "sign";

        /// <summary>#4258: the holo sign's item key — the same sign in light, its colour picked on the sign screen.</summary>
        private const string HoloSignItem = "holo_sign";

        private Func<Vector3i, SignAimStep> _signAimStep;
        private NetPoster _signUnderAim;
        private string _signUnderAimFrame = string.Empty;

        /// <summary>True for an item that puts up a sign: the wooden sign or the holo sign (#4258).</summary>
        private static bool IsSignItem(string item) => item == SignItem || item == HoloSignItem;

        /// <summary>Place with a sign in hand (<paramref name="held"/>: a wooden or a holo sign): on a wall face or the top of a
        /// block the player may build on, the sign screen opens — for a holo sign starting cyan; anywhere else one line says
        /// why not.</summary>
        private void UseSign(string held)
        {
            if (!AimTarget(out var hit, out var place, out var ship))
            {
                return; // nothing in reach: the click is a no-op, like a block place into the air
            }

            int face = ShapeCode.FaceFromDirection(place.x - hit.x, place.y - hit.y, place.z - hit.z);
            if (!SignFormat.IsSignFace(face))
            {
                PosterToast("ui.sign.no_ceiling");
                return;
            }

            if (SignRefusalKey() is { } refusal)
            {
                PosterToast(refusal);
                return;
            }

            if (!PosterFrameOf(hit, ship, ownShipOnly: true, out string frame, out var anchor, out _))
            {
                PosterToast("ui.sign.own_ship_only");
                return;
            }

            if (!Game.SignFits(frame, anchor, face))
            {
                PosterToast("ui.sign.no_room");
                return;
            }

            // A standing sign looks at whoever put it up, along the longer axis between them.
            var feet = transform.position;
            int dir = SignFormat.IsStanding(face) ? SignFormat.DirToward(feet.x - (hit.x + 0.5f), feet.z - (hit.z + 0.5f)) : 0;
            int style = held == HoloSignItem ? SignStyles.DefaultHolo : SignStyles.Wood;
            Game.Context.Panel<SignDialog>()?.OpenNew(frame, anchor, face, dir, style);
        }

        /// <summary>Why the rule stops this player from putting up a sign here, or null.</summary>
        private string SignRefusalKey()
        {
            var rules = Game.Rules;
            if (rules == null || string.IsNullOrEmpty(rules.Signs))
            {
                return "ui.sign.unsupported"; // a server from before signs would drop the intent
            }

            return rules.SignsAllowed ? null : "ui.sign.not_allowed";
        }

        /// <summary>#4249: a sign whose cell lies on the aim ray, in reach, before anything solid — E opens its screen. A
        /// march of its own (<see cref="SignAim"/>): a standing sign is in open air, which the block aim walks through.</summary>
        private void GatherAimedSignFact()
        {
            var posters = Game.Posters;
            if (posters == null || Camera == null || Game.World == null || posters.CellTakerCount == 0)
            {
                return;
            }

            _signAimStep ??= SignAimStepAt;
            _signUnderAim = null;
            Vector3 o = Camera.transform.position;
            Vector3 d = Camera.transform.forward;
            if (!SignAim.FirstCell(o.x, o.y, o.z, d.x, d.y, d.z, AimRayLength, _signAimStep, out var cell)
                || _signUnderAim == null || !AimCellInReach(cell.X, cell.Y, cell.Z))
            {
                return;
            }

            if (_signUnderAim.Kind != PosterKinds.Sign)
            {
                NoteAimedFurnishing(_signUnderAim, _signUnderAimFrame); // #4337/#4338: an item frame or a standing screen
                return;
            }

            _aim.SignAimed = true;
            _aim.SignId = _signUnderAim.Id;
            _aim.SignFrame = _signUnderAimFrame;
            _facts.AimedSign = true;
        }

        /// <summary>One cell of the sign march: a sign of the world or of a landed ship takes it (hit) — or, since #4337/#4338,
        /// an item frame or a standing holo screen — a solid block or ship cell ends the ray, anything else lets it through.</summary>
        private SignAimStep SignAimStepAt(Vector3i c)
        {
            var posters = Game.Posters;
            if (posters.TryFindInCell(ClientPosters.WorldFrame, c, Game.Circumference, out var sign))
            {
                _signUnderAim = sign;
                _signUnderAimFrame = ClientPosters.WorldFrame;
                return SignAimStep.Hit;
            }

            foreach (var ship in Game.LandedShips.Values)
            {
                var local = ShipLocal(ship, new Vector3Int(c.X, c.Y, c.Z));
                if (posters.TryFindInCell(ship.StructureId, new Vector3i(local.x, local.y, local.z), 0, out sign))
                {
                    _signUnderAim = sign;
                    _signUnderAimFrame = ship.StructureId;
                    return SignAimStep.Hit;
                }
            }

            var id = Game.World.GetBlock(c.X, c.Y, c.Z);
            bool solid = !id.IsAir && FluidKindOf(id) == FluidAim.None;
            return solid || !Game.LandedShipBlockAt(c.X, c.Y, c.Z, out _, out _).IsAir ? SignAimStep.Stop : SignAimStep.Pass;
        }

        /// <summary>E at a sign: its screen — read it, write on it, take it down.</summary>
        private void OpenAimedSign()
        {
            if (_aim.SignAimed && Game.Posters != null && Game.Posters.TryGet(_aim.SignFrame, _aim.SignId, out var sign))
            {
                Game.Context.Panel<SignDialog>()?.OpenExisting(_aim.SignFrame, sign);
            }
        }
    }
}
