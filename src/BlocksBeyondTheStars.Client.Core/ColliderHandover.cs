// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a rebuilt chunk does about its collision (<see cref="ColliderHandover{T}.Rebuilt"/>).</summary>
    public enum ColliderRebuild
    {
        /// <summary>The geometry is new: make a collision mesh and bake it.</summary>
        Build,

        /// <summary>The chunk carries exactly this collision already.</summary>
        Carried,

        /// <summary>Exactly this collision is on its way (a bake is running, or it waits un-baked): leave it alone — the chunk
        /// does not carry it yet.</summary>
        OnItsWay,
    }

    /// <summary>What to do with a bake that has finished (<see cref="ColliderHandover{T}.Finished"/>).</summary>
    public enum ColliderBakeUse
    {
        /// <summary>It is the collision the chunk wants: give it to the chunk.</summary>
        Take,

        /// <summary>A newer one is on its way, but the chunk carries none at all: better this one until then than a hole.</summary>
        TakeForNow,

        /// <summary>Superseded: throw it away.</summary>
        Drop,
    }

    /// <summary>
    /// One chunk's collision bake across rebuilds (#4911). A chunk is rebuilt again and again while its neighbours arrive, and
    /// its collision is baked beside the main thread. Each rebuild used to start a new bake and drop the running one, so a
    /// chunk in the middle of arriving land got its floor only after the last rebuild; and where it already carried an older
    /// collision, a rebuild during the bake marked that older one as right and the finished bake was dropped for good. Now a
    /// bake of the same geometry goes on. Unity-free; <typeparamref name="T"/> is the client's mesh, compared by identity.
    /// </summary>
    public sealed class ColliderHandover<T>
        where T : class
    {
        /// <summary>The bake the chunk waits for; null when none runs.</summary>
        public T? Running { get; private set; }

        /// <summary>A bake of <paramref name="bake"/> has started; one before it is superseded.</summary>
        public void Started(T bake) => Running = bake;

        /// <summary>The running bake is not wanted any more: the chunk has no collision now, or the new one waits un-baked.</summary>
        public void Superseded() => Running = null;

        /// <summary>The chunk was rebuilt. <paramref name="sameGeometry"/>: its collision is the one it last asked for;
        /// <paramref name="waits"/>: that one waits un-baked; <paramref name="carries"/>: the chunk has a collision.</summary>
        public ColliderRebuild Rebuilt(bool sameGeometry, bool waits, bool carries)
        {
            if (!sameGeometry)
            {
                return ColliderRebuild.Build;
            }

            return waits || Running != null ? ColliderRebuild.OnItsWay
                : carries ? ColliderRebuild.Carried
                : ColliderRebuild.Build;
        }

        /// <summary>A bake has finished; see <see cref="Rebuilt"/> for <paramref name="waits"/> and <paramref name="carries"/>.</summary>
        public ColliderBakeUse Finished(T bake, bool waits, bool carries)
        {
            if (ReferenceEquals(bake, Running))
            {
                Running = null;
                return ColliderBakeUse.Take;
            }

            return !carries && (waits || Running != null) ? ColliderBakeUse.TakeForNow : ColliderBakeUse.Drop;
        }
    }
}
