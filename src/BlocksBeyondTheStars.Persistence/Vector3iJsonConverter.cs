// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;
using System.Text.Json.Serialization;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>
/// Writes a <see cref="Vector3i"/> as <c>{"X":1,"Y":2,"Z":3}</c> (#4306). The vector is three public fields, and
/// System.Text.Json skips fields by default, so without this a position inside a JSON-stored record was written
/// as an empty object and read back as (0, 0, 0). An empty object — the form every save written before this
/// holds — still reads as zero, and names other than X, Y and Z are skipped.
/// </summary>
internal sealed class Vector3iJsonConverter : JsonConverter<Vector3i>
{
    public override Vector3i Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("A block position must be a JSON object.");
        }

        int x = 0, y = 0, z = 0;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("A block position holds only named numbers.");
            }

            string? name = reader.GetString();
            reader.Read();
            switch (name)
            {
                case "X":
                    x = reader.GetInt32();
                    break;
                case "Y":
                    y = reader.GetInt32();
                    break;
                case "Z":
                    z = reader.GetInt32();
                    break;
                default:
                    reader.Skip();
                    break;
            }
        }

        return new Vector3i(x, y, z);
    }

    public override void Write(Utf8JsonWriter writer, Vector3i value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber("X", value.X);
        writer.WriteNumber("Y", value.Y);
        writer.WriteNumber("Z", value.Z);
        writer.WriteEndObject();
    }
}
