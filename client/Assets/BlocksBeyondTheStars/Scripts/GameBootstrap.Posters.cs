// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Photo posters on the client (#4143): the mirror of the server's posters (<see cref="Posters"/>, drawn by
    /// <see cref="PosterView"/>), the sounds when one goes up or comes off nearby, and the wall check the photo picker runs
    /// before it sends anything. The server owns every poster; nothing here decides whether one may hang.
    /// </summary>
    public sealed partial class GameBootstrap
    {
        /// <summary>Within this many blocks of the player a poster going up or coming off is heard — by everyone near it,
        /// not only the one who hung it.</summary>
        private const float PosterSoundRange = 12f;

        /// <summary>The ship frames whose landed ship this client has seen: when one of those ships leaves, its posters go
        /// too. A frame whose list came BEFORE its ship is kept until the ship arrives (the server's order is not fixed).</summary>
        private readonly HashSet<string> _posterShipsSeen = new HashSet<string>(System.StringComparer.Ordinal);
        private readonly List<string> _posterFrameScratch = new List<string>();

        /// <summary>The posters of the world and of the landed ships, per frame.</summary>
        public ClientPosters Posters { get; } = new ClientPosters();

        /// <summary>The poster subscriptions; called from <see cref="WireStructures"/>.</summary>
        private void WirePosters()
        {
            Network.PosterListReceived += m => Posters.Apply(m);
            Network.PosterAddedReceived += m =>
            {
                // #4249: a sign that got new text comes again under its id — no second "hang" sound for that.
                bool known = m.Poster != null && Posters.TryGet(m.Frame, m.Poster.Id, out _);
                Posters.Apply(m);
                if (!known)
                {
                    PlayPosterCue("poster_hang", m.Frame, m.Poster);
                }
            };
            Network.PosterRemovedReceived += m =>
            {
                var gone = Posters.Apply(m);
                if (gone != null)
                {
                    PlayPosterCue("poster_peel", m.Frame, gone);
                }
            };
            LandedShipsChanged += DropPostersOfDepartedShips;
        }

        /// <summary>A world change: every frame's posters go (the landed ships went with the old world too); the new world
        /// sends its own lists. Called from <see cref="OnWorldReset"/>.</summary>
        private void ResetPosters()
        {
            _posterShipsSeen.Clear();
            Posters.Clear();
        }

        /// <summary>A landed ship that left takes its posters along (a launch, a ship swap, the owner going offline).</summary>
        private void DropPostersOfDepartedShips()
        {
            _posterFrameScratch.Clear();
            _posterFrameScratch.AddRange(Posters.Frames);
            foreach (string frame in _posterFrameScratch)
            {
                if (frame.Length == 0)
                {
                    continue;
                }

                if (LandedShips.ContainsKey(frame))
                {
                    _posterShipsSeen.Add(frame);
                }
                else if (_posterShipsSeen.Remove(frame))
                {
                    Posters.ClearFrame(frame);
                }
            }
        }

        /// <summary>Plays a poster cue when the poster is near the player. A clip that is not bundled plays nothing
        /// (<see cref="ClientAudio.Cue"/> ignores an unknown id).</summary>
        private void PlayPosterCue(string cue, string frame, NetPoster poster)
        {
            if (poster == null || World == null)
            {
                return;
            }

            Vector3 at;
            if (string.IsNullOrEmpty(frame))
            {
                at = ScenePos(poster.X + 0.5f, poster.Y + 0.5f, poster.Z + 0.5f);
            }
            else if (LandedShips.TryGetValue(frame, out var ship))
            {
                at = ScenePos(ship.Origin.X + poster.X + 0.5f, ship.Origin.Y + poster.Y + 0.5f, ship.Origin.Z + poster.Z + 0.5f);
            }
            else
            {
                return;
            }

            if ((at - PlayerPosition).sqrMagnitude <= PosterSoundRange * PosterSoundRange)
            {
                ClientAudio.Instance?.Cue(cue);
            }
        }

        /// <summary>The anchor a <paramref name="w"/> × <paramref name="h"/> poster takes around the aimed face — the client's
        /// half of the wall check (solid full blocks behind, open air in front), so an obvious "no room" never costs a round
        /// trip. Null when it does not fit. <paramref name="frame"/> empty = the world (scene cells), else a landed ship's
        /// structure id (ship-local cells).</summary>
        public Vector3i? FitPoster(string frame, Vector3i aimedBacking, int face, int w, int h)
        {
            if (string.IsNullOrEmpty(frame))
            {
                return World == null ? null : PosterPlacement.Fit(aimedBacking, face, w, h, WorldPosterWall, WorldPosterFrontOpen);
            }

            if (!LandedShips.TryGetValue(frame, out var ship))
            {
                return null;
            }

            return PosterPlacement.Fit(aimedBacking, face, w, h,
                c => IsPosterWall(ship.Get(c), ship.Shapes.TryGetValue(c, out int shape) ? shape : 0),
                c => ship.Get(c).IsAir);
        }

        /// <summary>#4249: whether a sign fits on face <paramref name="face"/> of <paramref name="anchor"/> — a solid full block
        /// under it, open air in its cell (in front of the wall or above the block). The client's half of the check, so an
        /// obvious "no room" is said before the player writes anything. <paramref name="frame"/> as in <see cref="FitPoster"/>.</summary>
        public bool SignFits(string frame, Vector3i anchor, int face)
        {
            var front = BlocksBeyondTheStars.Shared.Posters.SignFormat.Front(anchor, face);
            if (string.IsNullOrEmpty(frame))
            {
                return World != null && WorldPosterWall(anchor) && WorldPosterFrontOpen(front);
            }

            return LandedShips.TryGetValue(frame, out var ship)
                   && IsPosterWall(ship.Get(anchor), ship.Shapes.TryGetValue(anchor, out int shape) ? shape : 0)
                   && ship.Get(front).IsAir;
        }

        private bool WorldPosterWall(Vector3i c) => IsPosterWall(World.GetBlock(c.X, c.Y, c.Z), World.GetShape(c.X, c.Y, c.Z));

        private bool WorldPosterFrontOpen(Vector3i c)
            => World.GetBlock(c.X, c.Y, c.Z).IsAir && LandedShipBlockAt(c.X, c.Y, c.Z, out _, out _).IsAir;

        /// <summary>A wall a poster may lie on: a solid block, not a fluid, in the plain cube form (a slab or a stair has no
        /// whole face to carry the paper).</summary>
        private bool IsPosterWall(BlockId id, int shapeDescriptor)
        {
            if (id.IsAir)
            {
                return false;
            }

            var def = Content?.BlockById(id);
            return def != null && def.Solid && !def.Liquid && ShapeCode.ShapeOf(shapeDescriptor) == (int)BlockShape.Cube;
        }
    }
}
