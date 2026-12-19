// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Security;

/// <summary>
/// The per-install name token's stored form. A client claims its player name on a world with a random per-install token
/// (the join's <c>Token</c>); the server keeps only this hash in the player record (<c>PlayerState.NameTokenHash</c>) and
/// refuses a later join under the name with another token. The world picker computes the same hash to tell which of a
/// saved world's players this install may continue (#4495), so server and client must share this one function.
/// </summary>
public static class NameTokens
{
    /// <summary>Uppercase SHA-256 hex of a join token; an empty or missing token hashes to empty (the name stays
    /// unclaimed). Instance-based SHA256 and manual hex: works on net10 AND the netstandard2.1 (Unity/WebGL) flavor,
    /// where the static <c>HashData</c>/<c>Convert.ToHexString</c> helpers don't exist.</summary>
    public static string Hash(string? token)
    {
        if (string.IsNullOrEmpty(token))
        {
            return string.Empty;
        }

        using var sha = System.Security.Cryptography.SHA256.Create();
        byte[] hash = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(token));
        var sb = new System.Text.StringBuilder(hash.Length * 2);
        foreach (byte b in hash)
        {
            sb.Append(b.ToString("X2"));
        }

        return sb.ToString();
    }
}
