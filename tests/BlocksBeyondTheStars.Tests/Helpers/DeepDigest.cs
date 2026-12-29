// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>One hash over every field of an object and of everything it holds, private fields included: two results are the same bit
/// for bit when their digests are. Dictionaries are read in key order; planet types, content and delegates are left out.</summary>
internal static class DeepDigest
{
    public static string Of(object? value)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Walk(value, hash, new HashSet<object>(ReferenceEqualityComparer.Instance));
        return Convert.ToHexString(hash.GetHashAndReset())[..16];
    }

    private static void Text(IncrementalHash hash, string text) => hash.AppendData(Encoding.UTF8.GetBytes(text + "|"));

    private static void Walk(object? value, IncrementalHash hash, HashSet<object> seen)
    {
        switch (value)
        {
            case null:
                Text(hash, "null");
                return;
            case int[] ints:
                hash.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes<int>(ints));
                return;
            case double d:
                Text(hash, BitConverter.DoubleToInt64Bits(d).ToString(CultureInfo.InvariantCulture));
                return;
            case double[] doubles:
                hash.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes<double>(doubles));
                return;
            case string or Enum:
                Text(hash, value.ToString()!);
                return;
            case PlanetType or Delegate or Lock:
                return;
        }

        var type = value.GetType();
        if (type.IsPrimitive)
        {
            Text(hash, Convert.ToString(value, CultureInfo.InvariantCulture)!);
            return;
        }

        if (!type.IsValueType && !seen.Add(value))
        {
            return;
        }

        Text(hash, type.Name);
        if (value is IDictionary map)
        {
            foreach (var key in map.Keys.Cast<object>().OrderBy(k => k.ToString(), StringComparer.Ordinal))
            {
                Text(hash, key.ToString()!);
                Walk(map[key], hash, seen);
            }

            return;
        }

        if (value is IEnumerable many)
        {
            foreach (var one in type.Name.StartsWith("HashSet", StringComparison.Ordinal)
                ? many.Cast<object>().OrderBy(o => o.ToString(), StringComparer.Ordinal)
                : many.Cast<object?>())
            {
                Walk(one, hash, seen);
            }

            return;
        }

        for (var t = type; t is not null && t != typeof(object); t = t.BaseType)
        {
            foreach (var field in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                Text(hash, field.Name);
                Walk(field.GetValue(value), hash, seen);
            }
        }
    }
}
