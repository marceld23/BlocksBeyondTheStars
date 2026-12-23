// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;

namespace BlocksBeyondTheStars.Shared.Content;

public static partial class ContentLoader
{
    private static ReadOnlySpan<byte> Utf8Bom => new byte[] { 0xEF, 0xBB, 0xBF };

    /// <summary>#4577: parses one data file from its BYTES. Reading it as text first costs the text (two bytes per character),
    /// the builder behind it and a work buffer of three times its length — for a 9 MB file about 80 MB that are garbage a
    /// moment later, in a load the browser runs in one frame, where nothing is collected in between.
    /// <para>What loaded as text still loads: a UTF-8 byte order mark is skipped, and a file the byte parser refuses —
    /// saved by hand in another encoding on a self-hosted server — is read as text after all. A file that is really broken
    /// fails there with the same message as before.</para></summary>
    private static T? ReadJson<T>(string path)
    {
        ReadOnlySpan<byte> json = File.ReadAllBytes(path);
        if (json.StartsWith(Utf8Bom))
        {
            json = json.Slice(Utf8Bom.Length);
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonOptions);
        }
    }
}
