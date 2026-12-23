// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Threading;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// #4582: how much memory the per-column memos of a generator and all its siblings may hold together. The caps used to count
/// per generator, and a server runs four to seven of them (the template, one per loaded world, one per chunk worker), so a
/// hosted world grew past its memory limit. A memo asks here before it grows; when the budget is used up it keeps its size and
/// overwrites older columns. A memo only ever saves work, so a small budget changes the speed, never the terrain.
/// </summary>
internal sealed class ColumnMemoBudget
{
    /// <summary>The budget of a generator family nobody configured: the client's, and the in-browser server's.</summary>
    public const long DefaultBytes = 48L << 20;

    /// <summary>One generator may hold at most this part of the budget, so an idle one cannot keep it from the others.</summary>
    private const int Shares = 4;

    private readonly object _gate = new object();
    private readonly List<Share> _shares = new List<Share>();
    private long _limit = DefaultBytes;

    /// <summary>What one generator's memos hold. The budget knows it by a weak reference: a generator that is gone (an
    /// unloaded world's, a finished build worker's) stops counting.</summary>
    public sealed class Share
    {
        private readonly System.WeakReference<object> _owner;

        public Share(object owner) => _owner = new System.WeakReference<object>(owner);

        /// <summary>The bytes held now (guarded by the budget's lock).</summary>
        public long Held { get; set; }

        public bool Alive => _owner.TryGetTarget(out _);
    }

    public long Limit
    {
        get => Interlocked.Read(ref _limit);
        set => Interlocked.Exchange(ref _limit, value);
    }

    /// <summary>The bytes all memos of the family hold now.</summary>
    public long Used
    {
        get
        {
            lock (_gate)
            {
                return Total();
            }
        }
    }

    /// <summary>A new generator's share, empty at first.</summary>
    public Share Join(object owner)
    {
        var share = new Share(owner);
        lock (_gate)
        {
            _shares.RemoveAll(s => !s.Alive);
            _shares.Add(share);
        }

        return share;
    }

    /// <summary>Asks for more memory for a share; false = the table stays as large as it is.</summary>
    public bool TryTake(Share share, long bytes)
    {
        long limit = Limit;
        if (share.Held + bytes > limit / Shares)
        {
            return false;
        }

        lock (_gate)
        {
            if (Total() + bytes > limit)
            {
                return false;
            }

            share.Held += bytes;
            return true;
        }
    }

    /// <summary>Counts the smallest table of a memo, which every generator gets whatever the budget says — and, with a negative
    /// number, a table given back.</summary>
    public void Count(Share share, long bytes)
    {
        lock (_gate)
        {
            share.Held += bytes;
        }
    }

    public long HeldBy(Share share)
    {
        lock (_gate)
        {
            return share.Held;
        }
    }

    private long Total()
    {
        _shares.RemoveAll(s => !s.Alive);
        long total = 0;
        foreach (var share in _shares)
        {
            total += share.Held;
        }

        return total;
    }
}

/// <summary>
/// #1526/#4582: the per-column memos of one <see cref="WorldGenerator"/> — surface height, staged height, forest mask, pond
/// level and column profile. Every value is a pure function of (world mode, planet, column); the generator drops them all when
/// its mode changes. Locked, because the client's minimap bakes on its own thread while a generator may be shared.
/// </summary>
internal sealed class ColumnMemos<TProfile>
    where TProfile : class
{
    /// <summary>What a column profile costs on the heap, with its small arrays (a generous estimate).</summary>
    private const int ProfileBytes = 256;

    private readonly object _gate = new object();
    private readonly ColumnMemoBudget _budget;
    private readonly Dictionary<string, int> _planets = new Dictionary<string, int>(System.StringComparer.Ordinal);
    private string? _lastPlanet;
    private int _lastIndex;
    private readonly ColumnMemoBudget.Share _share;

    public ColumnMemos(ColumnMemoBudget budget)
    {
        _budget = budget;
        _share = budget.Join(this);
        Surface = new Table<int>(this, minBits: 12, maxBits: 19, entryBytes: 4, window: false);
        Staged = new Table<int>(this, minBits: 12, maxBits: 19, entryBytes: 4, window: false);
        Forest = new Table<double>(this, minBits: 12, maxBits: 19, entryBytes: 8, window: false);
        Ponds = new Table<int>(this, minBits: 14, maxBits: 19, entryBytes: 4, window: false);
        Profiles = new Table<TProfile>(this, minBits: 12, maxBits: 17, entryBytes: 8 + ProfileBytes, window: true);
    }

    /// <summary>The natural surface heights.</summary>
    public Table<int> Surface { get; }

    /// <summary>Generation 40 (#3556): the heights with the valley and site-grade stages over them.</summary>
    public Table<int> Staged { get; }

    /// <summary>The forest mask (#1527).</summary>
    public Table<double> Forest { get; }

    /// <summary>The level of the pond a column belongs to (#2516).</summary>
    public Table<int> Ponds { get; }

    /// <summary>The column phase of <c>Generate</c> (#1526), shared by the stacked chunks of a column.</summary>
    public Table<TProfile> Profiles { get; }

    /// <summary>The bytes this generator's memos hold now (tests).</summary>
    public long Held => _budget.HeldBy(_share);

    /// <summary>Forgets every column and gives grown tables back.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            Surface.Drop();
            Staged.Drop();
            Forest.Drop();
            Ponds.Drop();
            Profiles.Drop();
        }
    }

    /// <summary>A planet's small number inside this generator — a memo key holds it instead of the planet's name.</summary>
    private int IndexOf(string planet)
    {
        if (!ReferenceEquals(planet, _lastPlanet))
        {
            if (!_planets.TryGetValue(planet, out int index))
            {
                index = _planets.Count;
                _planets[planet] = index;
            }

            _lastPlanet = planet;
            _lastIndex = index;
        }

        return _lastIndex;
    }

    /// <summary>
    /// One memo: a table of 2^n slots that overwrites instead of growing without end. A height table spreads its keys by a
    /// hash (its callers also ask in wide steps); the profile table is a window over the ground — two columns share a slot only
    /// when they lie a whole window apart, so the chunks being built around a player never push each other out.
    /// </summary>
    internal sealed class Table<T>
    {
        private const int CoordBits = 28;
        private const long CoordMask = (1L << CoordBits) - 1;
        private const int MaxPlanets = 255;

        /// <summary>No key: an empty slot, and a column too far out to pack (it is computed every time).</summary>
        private const long None = -1;

        private readonly ColumnMemos<TProfile> _owner;
        private readonly int _minBits;
        private readonly int _maxBits;
        private readonly int _slotBytes;
        private readonly bool _window;
        private long[]? _keys;
        private T[] _values = System.Array.Empty<T>();
        private int _bits;
        private int _count;
        private int _overwritten;

        /// <summary>After a refused request: this many more columns until the budget is asked again.</summary>
        private int _askAgainIn;

        public Table(ColumnMemos<TProfile> owner, int minBits, int maxBits, int entryBytes, bool window)
        {
            _owner = owner;
            _minBits = minBits;
            _maxBits = maxBits;
            _slotBytes = 8 + entryBytes;
            _window = window;
        }

        /// <summary>How many columns are memoised right now.</summary>
        public int Count
        {
            get
            {
                lock (_owner._gate)
                {
                    return _count;
                }
            }
        }

        /// <summary>The memoised value of a column (<c>WorldGenerator.ColumnKey</c>) on a planet.</summary>
        public bool TryGet(string planet, long column, out T value)
        {
            lock (_owner._gate)
            {
                if (_keys is { } keys)
                {
                    long key = Pack(planet, column);
                    int slot = SlotOf(key);
                    if (keys[slot] != key && !_window)
                    {
                        slot ^= 1;
                    }

                    if (keys[slot] == key && key != None)
                    {
                        value = _values[slot];
                        return true;
                    }
                }
            }

            value = default!;
            return false;
        }

        public void Set(string planet, long column, T value)
        {
            lock (_owner._gate)
            {
                long key = Pack(planet, column);
                if (key == None)
                {
                    return;
                }

                if (_keys is null)
                {
                    Allocate(_minBits);
                    _owner._budget.Count(_owner._share, Bytes(_minBits));
                }
                else if (_window ? _overwritten > _keys.Length / 8 : _count > _keys.Length / 2)
                {
                    TryGrow();
                }

                Put(key, value);
            }
        }

        /// <summary>Forgets everything; a grown table is given back, the smallest one stays for the next world. The caller
        /// holds the lock.</summary>
        public void Drop()
        {
            if (_keys is null)
            {
                return;
            }

            if (_bits > _minBits)
            {
                _owner._budget.Count(_owner._share, -Bytes(_bits));
                _keys = null;
                _values = System.Array.Empty<T>();
            }
            else
            {
                System.Array.Fill(_keys, None);
                System.Array.Clear(_values, 0, _values.Length);
            }

            _count = 0;
            _overwritten = 0;
            _askAgainIn = 0;
        }

        private long Bytes(int bits) => (long)_slotBytes << bits;

        private void Allocate(int bits)
        {
            _bits = bits;
            _keys = new long[1 << bits];
            System.Array.Fill(_keys, None);
            _values = new T[1 << bits];
            _count = 0;
            _overwritten = 0;
        }

        private void TryGrow()
        {
            if (_bits >= _maxBits || _askAgainIn-- > 0)
            {
                return;
            }

            if (!_owner._budget.TryTake(_owner._share, Bytes(_bits + 1) - Bytes(_bits)))
            {
                _askAgainIn = _keys!.Length / 8;
                return;
            }

            var keys = _keys!;
            var values = _values;
            Allocate(_bits + 1);
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i] != None)
                {
                    Put(keys[i], values[i]);
                }
            }

            _overwritten = 0;
        }

        private void Put(long key, T value)
        {
            var keys = _keys!;
            int slot = SlotOf(key);
            if (!_window && keys[slot] != key && keys[slot] != None && (keys[slot ^ 1] == key || keys[slot ^ 1] == None))
            {
                slot ^= 1;
            }

            if (keys[slot] == None)
            {
                _count++;
            }
            else if (keys[slot] != key)
            {
                _overwritten++;
            }

            keys[slot] = key;
            _values[slot] = value;
        }

        private int SlotOf(long key)
        {
            if (!_window)
            {
                return (int)(((ulong)key * 0x9E3779B97F4A7C15UL) >> (64 - _bits));
            }

            int xBits = (_bits + 1) / 2;
            int x = (int)(key >> CoordBits) & ((1 << xBits) - 1);
            int z = (int)key & ((1 << (_bits - xBits)) - 1);
            return x | (z << xBits);
        }

        /// <summary>Planet number, x and z in one value — exact, never a hash: two columns can never answer for each other.</summary>
        private long Pack(string planet, long column)
        {
            const int Far = 1 << (CoordBits - 1);
            int x = (int)(column >> 32);
            int z = (int)column;
            int index = _owner.IndexOf(planet);
            if (index >= MaxPlanets || x < -Far || x >= Far || z < -Far || z >= Far)
            {
                return None;
            }

            return ((long)index << (2 * CoordBits)) | ((x & CoordMask) << CoordBits) | (z & CoordMask);
        }
    }
}
