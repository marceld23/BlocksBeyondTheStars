// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using BlocksBeyondTheStars.Shared.Content;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The game content of <c>data/</c> for tests (#4295). Loading it parses about 18 MB of JSON (0.5–1 s, ~170 MB
/// allocated); the suite used to do that about 5,000 times per run.
/// <list type="bullet">
/// <item><see cref="Shared"/> — one copy per test process, for every test that only READS the content.</item>
/// <item><see cref="Fresh"/> — an own copy, for a test that changes the content: it calls a <c>GameContent</c> setter
/// (<c>Set…</c>, <c>Register…</c>) or writes a property of a definition object.</item>
/// </list>
/// <para>A tripwire guards the shared copy: every access compares the table sizes with the ones at load, every
/// <see cref="DeepCheckEvery"/>-th access (and <c>TestContentTripwireTests</c> at the end of the run) compares a checksum
/// over every definition table. A mismatch fails the test that noticed it, names the tables that changed and the test
/// classes that took the shared copy last, and swaps in a clean copy for the rest of the run. Not checked, because they
/// change at run time by design: the planet maps decoded on demand, the lazy category, market-value and item-source caches and the
/// locale tables.</para>
/// <para>The twin of the server suite's helper (<c>tests/BlocksBeyondTheStars.Tests/Helpers/TestContent.cs</c>, which
/// carries the measurements): the two test projects do not reference each other. Keep the two files alike.</para>
/// </summary>
public static class TestContent
{
    /// <summary>How often an access runs the deep checksum. Measured on a developer PC (Release, 2026-12): the checksum
    /// takes 80–120 ms warm (up to 300 ms in its first runs), a load about 480 ms, the cheap check of an access about
    /// 0.1 ms. With some 5,000 accesses per full run, every 20th access adds roughly 40 s to more than 20,000 test
    /// seconds — about 0.2 %.</summary>
    public const int DeepCheckEvery = 20;

    private const int RecentAccessorCount = 48;

    /// <summary>The <c>GameContent</c> fields that change while tests read the content, so the tripwire skips them.</summary>
    private static readonly HashSet<string> RuntimeFields = new(StringComparer.Ordinal)
    {
        "_categories", "_marketValues", "_sources", "_pathPlanner",
        "_locales", "_lazyLocales", "_localeCoverageManifest", "_localeGate",
        "_planetMaps", "_planetMapLock", "_planetMapSource",
    };

    private static readonly Lock LoadGate = new();
    private static readonly Lock DeepGate = new();
    private static readonly Lock RecentGate = new();
    private static readonly string[] Recent = new string[RecentAccessorCount];
    private static volatile GameContent? _shared;
    private static ContentSnapshot? _baseline;
    private static long _accesses;
    private static int _recentNext;
    private static string? _firstFailure;

    /// <summary>The content of <c>data/</c>, loaded once per test process. Read it, never change it.</summary>
    public static GameContent Shared
    {
        get
        {
            var content = EnsureLoaded();
            RecordAccessor();
            long access = Interlocked.Increment(ref _accesses);
            var baseline = _baseline!;
            string? changed = baseline.CompareCounts(content);
            if (changed is null && access % DeepCheckEvery == 0)
            {
                changed = DeepCompare(content, baseline);
            }

            if (changed is not null)
            {
                Fail(content, changed, access);
            }

            return content;
        }
    }

    /// <summary>A new copy of the content of <c>data/</c>, for a test that changes it.</summary>
    public static GameContent Fresh() => ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());

    /// <summary>The checksum over every definition table, the way the tripwire computes it — exposed for the tripwire's
    /// own tests.</summary>
    public static IReadOnlyDictionary<string, int> Fingerprint(GameContent content) => ContentSnapshot.Take(content).Hashes;

    /// <summary>The first mismatch the tripwire found in this process, or null. When the shared copy was never loaded,
    /// or is unchanged, this runs one deep check now and returns null.</summary>
    public static string? VerifyNow()
    {
        var content = _shared;
        if (content is not null && _baseline is { } baseline)
        {
            string? changed = baseline.CompareCounts(content) ?? DeepCompare(content, baseline);
            if (changed is not null)
            {
                RecordFailure(changed, Interlocked.Read(ref _accesses));
            }
        }

        return Volatile.Read(ref _firstFailure);
    }

    private static GameContent EnsureLoaded()
    {
        var content = _shared;
        if (content is not null)
        {
            return content;
        }

        lock (LoadGate)
        {
            if (_shared is null)
            {
                var loaded = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());
                _baseline = ContentSnapshot.Take(loaded);
                _shared = loaded;
            }

            return _shared;
        }
    }

    /// <summary>The deep comparison, one at a time: an access that finds another one running skips its turn.</summary>
    private static string? DeepCompare(GameContent content, ContentSnapshot baseline)
    {
        if (!DeepGate.TryEnter())
        {
            return null;
        }

        try
        {
            return baseline.CompareHashes(ContentSnapshot.Take(content));
        }
        catch (InvalidOperationException ex)
        {
            // A collection changed while the checksum walked it: that, too, is a test changing the shared copy.
            return "a table changed while the checksum read it (" + ex.Message + ")";
        }
        finally
        {
            DeepGate.Exit();
        }
    }

    private static void Fail(GameContent content, string changed, long access)
    {
        string message = RecordFailure(changed, access);
        lock (LoadGate)
        {
            if (ReferenceEquals(_shared, content))
            {
                // A clean copy for every test that starts from here on; classes holding the changed one keep it.
                var loaded = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());
                _baseline = ContentSnapshot.Take(loaded);
                _shared = loaded;
            }
        }

        throw new InvalidOperationException(message);
    }

    private static string RecordFailure(string changed, long access)
    {
        string message =
            $"A test changed TestContent.Shared (noticed at access #{access}): {changed}. A test that changes the content "
            + "(a GameContent Set…/Register… call, a write to a definition's property or list) must take its own copy with "
            + "TestContent.Fresh() instead. The test classes that took the shared copy last, newest first:\n  "
            + string.Join("\n  ", RecentAccessors());
        Interlocked.CompareExchange(ref _firstFailure, message, null);
        return message;
    }

    private static void RecordAccessor()
    {
        string accessor = CallingClass();
        lock (RecentGate)
        {
            int last = (_recentNext + RecentAccessorCount - 1) % RecentAccessorCount;
            if (!string.Equals(Recent[last], accessor, StringComparison.Ordinal))
            {
                Recent[_recentNext] = accessor;
                _recentNext = (_recentNext + 1) % RecentAccessorCount;
            }
        }
    }

    private static List<string> RecentAccessors()
    {
        var names = new List<string>();
        lock (RecentGate)
        {
            for (int i = 1; i <= RecentAccessorCount; i++)
            {
                string? name = Recent[(_recentNext + RecentAccessorCount - i) % RecentAccessorCount];
                if (name is not null && !names.Contains(name, StringComparer.Ordinal))
                {
                    names.Add(name);
                }
            }
        }

        return names;
    }

    /// <summary>The test class that asked for <see cref="Shared"/>: the outermost type of the first frame outside this
    /// class and the framework (a property getter cannot take a <c>[CallerFilePath]</c>).</summary>
    private static string CallingClass()
    {
        foreach (var frame in new StackTrace(2, false).GetFrames())
        {
            var type = frame.GetMethod()?.DeclaringType;
            while (type?.DeclaringType is not null)
            {
                type = type.DeclaringType;
            }

            if (type is not null && type != typeof(TestContent) && type.Namespace?.StartsWith("System", StringComparison.Ordinal) != true)
            {
                return type.FullName ?? type.Name;
            }
        }

        return "(unknown)";
    }

    /// <summary>The size and checksum of every definition table of one content.</summary>
    private sealed class ContentSnapshot
    {
        private static readonly FieldInfo[] Tables = typeof(GameContent)
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(f => !RuntimeFields.Contains(f.Name))
            .OrderBy(f => f.Name, StringComparer.Ordinal)
            .ToArray();

        private readonly Dictionary<string, int> _counts;

        private ContentSnapshot(Dictionary<string, int> counts, Dictionary<string, int> hashes)
        {
            _counts = counts;
            Hashes = hashes;
        }

        public Dictionary<string, int> Hashes { get; }

        public static ContentSnapshot Take(GameContent content)
        {
            var hashes = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var field in Tables)
            {
                hashes[field.Name] = ContentFingerprint.Of(field.GetValue(content));
            }

            return new ContentSnapshot(Counts(content), hashes);
        }

        public string? CompareCounts(GameContent content)
        {
            var now = Counts(content);
            var changed = _counts
                .Where(c => !now.TryGetValue(c.Key, out int count) || count != c.Value)
                .Select(c => $"{c.Key} {c.Value} → {(now.TryGetValue(c.Key, out int count) ? count : -1)} entries")
                .ToList();
            return changed.Count == 0 ? null : "table size changed: " + string.Join(", ", changed);
        }

        public string? CompareHashes(ContentSnapshot now)
        {
            var changed = Hashes.Where(h => now.Hashes[h.Key] != h.Value).Select(h => h.Key).ToList();
            return changed.Count == 0 ? null : "content changed in " + string.Join(", ", changed);
        }

        private static Dictionary<string, int> Counts(GameContent content)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var field in Tables)
            {
                if (field.GetValue(content) is ICollection collection)
                {
                    counts[field.Name] = collection.Count;
                }
            }

            return counts;
        }
    }

    /// <summary>A checksum over an object graph: primitives, strings, arrays, lists and dictionaries, and every field of
    /// the game's own types, each object once. Framework objects that are no collection (comparers, delegates, locks)
    /// count by their type only.</summary>
    private sealed class ContentFingerprint
    {
        private static readonly ConcurrentDictionary<Type, FieldInfo[]?> FieldsOf = new();
        private readonly HashSet<object> _seen = new(ReferenceEqualityComparer.Instance);
        private HashCode _hash;

        public static int Of(object? value)
        {
            var fingerprint = new ContentFingerprint();
            fingerprint.Walk(value);
            return fingerprint._hash.ToHashCode();
        }

        private void Walk(object? value)
        {
            switch (value)
            {
                case null:
                    _hash.Add(0);
                    return;
                case string text:
                    _hash.Add(text);
                    return;
                case Delegate or Type:
                    return;
            }

            var type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || value is decimal or DateTime or TimeSpan or Guid)
            {
                _hash.Add(value);
                return;
            }

            if (!type.IsValueType && !_seen.Add(value))
            {
                _hash.Add(-1);
                return;
            }

            if (!AddPrimitiveArray(value) && !WalkCollection(value))
            {
                WalkFields(value, type);
            }
        }

        private bool AddPrimitiveArray(object value)
        {
            switch (value)
            {
                case byte[] a: _hash.AddBytes(a); return true;
                case bool[] a: _hash.AddBytes(MemoryMarshal.AsBytes(a.AsSpan())); return true;
                case char[] a: _hash.AddBytes(MemoryMarshal.AsBytes(a.AsSpan())); return true;
                case short[] a: _hash.AddBytes(MemoryMarshal.AsBytes(a.AsSpan())); return true;
                case ushort[] a: _hash.AddBytes(MemoryMarshal.AsBytes(a.AsSpan())); return true;
                case int[] a: _hash.AddBytes(MemoryMarshal.AsBytes(a.AsSpan())); return true;
                case uint[] a: _hash.AddBytes(MemoryMarshal.AsBytes(a.AsSpan())); return true;
                case long[] a: _hash.AddBytes(MemoryMarshal.AsBytes(a.AsSpan())); return true;
                case float[] a: _hash.AddBytes(MemoryMarshal.AsBytes(a.AsSpan())); return true;
                case double[] a: _hash.AddBytes(MemoryMarshal.AsBytes(a.AsSpan())); return true;
                default: return false;
            }
        }

        private bool WalkCollection(object value)
        {
            if (value is IDictionary dictionary)
            {
                _hash.Add(dictionary.Count);
                foreach (DictionaryEntry entry in dictionary)
                {
                    Walk(entry.Key);
                    Walk(entry.Value);
                }

                return true;
            }

            if (value is IEnumerable sequence)
            {
                int count = 0;
                foreach (object? item in sequence)
                {
                    Walk(item);
                    count++;
                }

                _hash.Add(count);
                return true;
            }

            return false;
        }

        private void WalkFields(object value, Type type)
        {
            var fields = FieldsOf.GetOrAdd(type, AllInstanceFields);
            if (fields is null)
            {
                _hash.Add(type.FullName);
                return;
            }

            foreach (var field in fields)
            {
                Walk(field.GetValue(value));
            }
        }

        /// <summary>Every instance field of one of the game's own types, base classes included; null for a framework type.</summary>
        private static FieldInfo[]? AllInstanceFields(Type type)
        {
            if (type.Assembly.GetName().Name?.StartsWith("BlocksBeyondTheStars", StringComparison.Ordinal) != true)
            {
                return null;
            }

            var fields = new List<FieldInfo>();
            for (var t = type; t is not null && t != typeof(object); t = t.BaseType)
            {
                fields.AddRange(t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
            }

            return fields.ToArray();
        }
    }
}
