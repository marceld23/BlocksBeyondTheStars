// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The posters this client knows (#4143), per frame: the empty frame is the world the client is in, any other is the
    /// structure id of a landed ship whose posters sit in ship-local cells. A mirror of the server's lists — fed by
    /// <c>PosterList</c> pages, <c>PosterAdded</c> and <c>PosterRemoved</c> — that the renderer draws from and the interact
    /// pick asks "is there a poster on the face I aim at?". Unity-free so the paging and the lookup are tested headless.
    /// #4249: wooden signs travel in the same lists (<see cref="NetPoster.Kind"/>); <see cref="TryFindAt"/> finds pictures
    /// only, <see cref="TryFindSign"/> the sign that takes a cell.
    /// </summary>
    public sealed class ClientPosters
    {
        /// <summary>The frame of the world the client is in.</summary>
        public const string WorldFrame = "";

        private static readonly IReadOnlyCollection<NetPoster> None = Array.Empty<NetPoster>();
        private readonly Dictionary<string, Dictionary<int, NetPoster>> _frames = new Dictionary<string, Dictionary<int, NetPoster>>(StringComparer.Ordinal);

        /// <summary>Raised with the frame whose posters changed (a page, an addition, a removal, a clear).</summary>
        public event Action<string>? Changed;

        /// <summary>The frames that hold posters right now.</summary>
        public IEnumerable<string> Frames => _frames.Keys;

        /// <summary>The posters of one frame (empty for an unknown frame).</summary>
        public IReadOnlyCollection<NetPoster> In(string frame)
            => _frames.TryGetValue(frame ?? WorldFrame, out var posters) ? posters.Values : None;

        /// <summary>Posters held in all frames together.</summary>
        public int Count
        {
            get
            {
                int n = 0;
                foreach (var frame in _frames.Values)
                {
                    n += frame.Count;
                }

                return n;
            }
        }

        /// <summary>One page of a frame's list. The first page of a full list (<c>Reset</c>) forgets what the frame held;
        /// later pages add to it, so a long list shows as it arrives instead of after its last page.</summary>
        public void Apply(PosterList list)
        {
            if (list == null)
            {
                return;
            }

            string frame = list.Frame ?? WorldFrame;
            if (list.Reset)
            {
                _frames.Remove(frame);
            }

            foreach (var poster in list.Posters ?? Array.Empty<NetPoster>())
            {
                Put(frame, poster);
            }

            Changed?.Invoke(frame);
        }

        /// <summary>A poster was hung (or replaced under its id).</summary>
        public void Apply(PosterAdded added)
        {
            if (added?.Poster == null)
            {
                return;
            }

            string frame = added.Frame ?? WorldFrame;
            Put(frame, added.Poster);
            Changed?.Invoke(frame);
        }

        /// <summary>A poster came off; returns it (null when this client did not know it).</summary>
        public NetPoster? Apply(PosterRemoved removed)
        {
            if (removed == null)
            {
                return null;
            }

            string frame = removed.Frame ?? WorldFrame;
            if (!_frames.TryGetValue(frame, out var posters) || !posters.TryGetValue(removed.Id, out var poster))
            {
                return null;
            }

            posters.Remove(removed.Id);
            if (posters.Count == 0)
            {
                _frames.Remove(frame);
            }

            Changed?.Invoke(frame);
            return poster;
        }

        /// <summary>The poster with this id in this frame.</summary>
        public bool TryGet(string frame, int id, out NetPoster poster)
        {
            if (_frames.TryGetValue(frame ?? WorldFrame, out var posters) && posters.TryGetValue(id, out var found))
            {
                poster = found;
                return true;
            }

            poster = null!;
            return false;
        }

        /// <summary>Signs held in all frames together — the aim test skips its march when there are none.</summary>
        public int SignCount
        {
            get
            {
                int n = 0;
                foreach (var frame in _frames.Values)
                {
                    foreach (var poster in frame.Values)
                    {
                        if (poster.Kind == PosterKinds.Sign)
                        {
                            n++;
                        }
                    }
                }

                return n;
            }
        }

        /// <summary>#4249: the sign that takes <paramref name="cell"/> in this frame (hung in front of a wall or standing on a
        /// post — <see cref="SignFormat.Front"/>). Wrap as in <see cref="TryFindAt"/>.</summary>
        public bool TryFindSign(string frame, Vector3i cell, int circumference, out NetPoster sign)
        {
            sign = null!;
            if (!_frames.TryGetValue(frame ?? WorldFrame, out var posters))
            {
                return false;
            }

            foreach (var candidate in posters.Values)
            {
                if (candidate.Kind != PosterKinds.Sign || !SignFormat.IsSignFace(candidate.Face))
                {
                    continue;
                }

                var front = SignFormat.Front(new Vector3i(candidate.X, candidate.Y, candidate.Z), candidate.Face);
                bool same = circumference > 0
                    ? WorldConstants.SameCell(front.X, front.Y, front.Z, cell.X, cell.Y, cell.Z, circumference)
                    : front == cell;
                if (same)
                {
                    sign = candidate;
                    return true;
                }
            }

            return false;
        }

        /// <summary>#4337/#4338: whether this player may change a screen or an item frame (or write on a sign): its owner, by
        /// the name it was put up under, or an admin. The server checks it again by player id; this only decides which
        /// dialog and which prompt the client offers.</summary>
        public static bool MayChange(NetPoster? entry, string? playerName, bool admin)
            => entry != null && (admin || (!string.IsNullOrEmpty(playerName) && string.Equals(entry.Owner, playerName, StringComparison.OrdinalIgnoreCase)));

        /// <summary>#4337/#4338: things that take one cell in front of their block — signs, item frames, standing holo
        /// screens — in all frames together; the aim test skips its march when there are none.</summary>
        public int CellTakerCount
        {
            get
            {
                int n = 0;
                foreach (var frame in _frames.Values)
                {
                    foreach (var poster in frame.Values)
                    {
                        if (PosterKinds.TakesOneCell(poster.Kind, poster.Face))
                        {
                            n++;
                        }
                    }
                }

                return n;
            }
        }

        /// <summary>#4337/#4338: whatever takes <paramref name="cell"/> in this frame — a sign, an item frame or a standing holo
        /// screen (<see cref="PosterKinds.TakesOneCell"/>). Wrap as in <see cref="TryFindAt"/>.</summary>
        public bool TryFindInCell(string frame, Vector3i cell, int circumference, out NetPoster found)
        {
            found = null!;
            if (!_frames.TryGetValue(frame ?? WorldFrame, out var posters))
            {
                return false;
            }

            foreach (var candidate in posters.Values)
            {
                if (!PosterKinds.TakesOneCell(candidate.Kind, candidate.Face) || !SignFormat.IsSignFace(candidate.Face))
                {
                    continue;
                }

                var front = SignFormat.Front(new Vector3i(candidate.X, candidate.Y, candidate.Z), candidate.Face);
                bool same = circumference > 0
                    ? WorldConstants.SameCell(front.X, front.Y, front.Z, cell.X, cell.Y, cell.Z, circumference)
                    : front == cell;
                if (same)
                {
                    found = candidate;
                    return true;
                }
            }

            return false;
        }

        /// <summary>#4337: the picture, the wall screen or the pinboard (#4585) that lies on face <paramref name="face"/> of
        /// <paramref name="backing"/> in this frame — what the poster aim finds. Wrap as in <see cref="TryFindAt"/>.</summary>
        public bool TryFindOnWall(string frame, Vector3i backing, int face, int circumference, out NetPoster poster)
        {
            poster = null!;
            if (!PosterFormat.IsWallFace(face) || !_frames.TryGetValue(frame ?? WorldFrame, out var posters))
            {
                return false;
            }

            foreach (var candidate in posters.Values)
            {
                bool flat = candidate.Kind is PosterKinds.Picture or PosterKinds.Pinboard || (candidate.Kind == PosterKinds.Screen && PosterFormat.IsWallFace(candidate.Face));
                if (flat && candidate.Face == face && Covers(candidate, backing, circumference))
                {
                    poster = candidate;
                    return true;
                }
            }

            return false;
        }

        /// <summary>The picture that lies on face <paramref name="face"/> of <paramref name="backing"/> in this frame. A world
        /// wraps in X (and Z): pass its <paramref name="circumference"/> and a scene cell matches the server's canonical
        /// one the short way round the seam. A ship's grid does not wrap: pass 0.</summary>
        public bool TryFindAt(string frame, Vector3i backing, int face, int circumference, out NetPoster poster)
        {
            poster = null!;
            if (!PosterFormat.IsWallFace(face) || !_frames.TryGetValue(frame ?? WorldFrame, out var posters))
            {
                return false;
            }

            foreach (var candidate in posters.Values)
            {
                if (candidate.Kind == PosterKinds.Picture && candidate.Face == face && Covers(candidate, backing, circumference))
                {
                    poster = candidate;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Forgets the world's posters (a world change; the new world sends its own list).</summary>
        public void ClearWorld() => ClearFrame(WorldFrame);

        /// <summary>Forgets one frame's posters (a landed ship that left).</summary>
        public void ClearFrame(string frame)
        {
            if (_frames.Remove(frame ?? WorldFrame))
            {
                Changed?.Invoke(frame ?? WorldFrame);
            }
        }

        /// <summary>Forgets every frame (a world change takes the landed ships with it too).</summary>
        public void Clear()
        {
            var frames = new List<string>(_frames.Keys);
            _frames.Clear();
            foreach (string frame in frames)
            {
                Changed?.Invoke(frame);
            }
        }

        private void Put(string frame, NetPoster poster)
        {
            if (poster == null)
            {
                return;
            }

            if (!_frames.TryGetValue(frame, out var posters))
            {
                posters = new Dictionary<int, NetPoster>();
                _frames[frame] = posters;
            }

            posters[poster.Id] = poster;
        }

        private static bool Covers(NetPoster poster, Vector3i backing, int circumference)
        {
            if (!PosterFormat.IsValidSize(poster.W, poster.H))
            {
                return false; // a size the server never sends; no loop over a malformed one
            }

            var anchor = new Vector3i(poster.X, poster.Y, poster.Z);
            for (int j = 0; j < poster.H; j++)
            {
                for (int i = 0; i < poster.W; i++)
                {
                    var cell = PosterGeometry.Backing(anchor, poster.Face, i, j);
                    bool same = circumference > 0
                        ? WorldConstants.SameCell(cell.X, cell.Y, cell.Z, backing.X, backing.Y, backing.Z, circumference)
                        : cell == backing;
                    if (same)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
