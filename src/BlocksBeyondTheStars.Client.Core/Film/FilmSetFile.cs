// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>Reads and writes a <see cref="FilmSet"/>: four letters and a version, the rest deflated.</summary>
public static class FilmSetFile
{
    public const byte Version = 1;

    private const int Cells = WorldConstants.ChunkSize * WorldConstants.ChunkSize * WorldConstants.ChunkSize;

    private static readonly byte[] Magic = { (byte)'B', (byte)'B', (byte)'F', (byte)'S' };

    public static byte[] Write(FilmSet set)
    {
        using var file = new MemoryStream();
        file.Write(Magic, 0, Magic.Length);
        file.WriteByte(Version);
        using (var packed = new DeflateStream(file, CompressionLevel.Optimal, leaveOpen: true))
        using (var w = new BinaryWriter(packed, Encoding.UTF8))
        {
            WriteWorld(w, set.World);
            w.Write(set.Keys.Count);
            foreach (string key in set.Keys)
            {
                w.Write(key);
            }

            w.Write(set.Chunks.Count);
            foreach (var chunk in set.Chunks)
            {
                WriteChunk(w, chunk);
            }

            w.Write(set.Town.Count);
            foreach (var cell in set.Town)
            {
                WriteTownCell(w, cell);
            }
        }

        return file.ToArray();
    }

    /// <summary>Reads a file. Throws <see cref="InvalidDataException"/> for anything that is not a film set of this version.</summary>
    public static FilmSet Read(byte[] bytes)
    {
        if (bytes == null || bytes.Length <= Magic.Length || !bytes.AsSpan(0, Magic.Length).SequenceEqual(Magic) || bytes[Magic.Length] != Version)
        {
            throw new InvalidDataException("This is no film set, or one of another version.");
        }

        using var packed = new DeflateStream(new MemoryStream(bytes, Magic.Length + 1, bytes.Length - Magic.Length - 1), CompressionMode.Decompress);
        using var plain = new MemoryStream();
        packed.CopyTo(plain); // a BinaryReader straight on the packed stream reads byte by byte
        plain.Position = 0;
        using var r = new BinaryReader(plain, Encoding.UTF8);
        try
        {
            return ReadSet(r);
        }
        catch (EndOfStreamException e)
        {
            throw new InvalidDataException("The film set is cut short.", e);
        }
    }

    private static FilmSet ReadSet(BinaryReader r)
    {
        var world = ReadWorld(r);
        var keys = new string[Count(r, 65535)];
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = r.ReadString();
        }

        var chunks = new FilmChunk[Count(r, 20000)];
        for (int i = 0; i < chunks.Length; i++)
        {
            chunks[i] = ReadChunk(r, keys.Length);
        }

        var town = new FilmTownCell[Count(r, 2000000)];
        for (int i = 0; i < town.Length; i++)
        {
            town[i] = ReadTownCell(r, keys.Length);
        }

        return new FilmSet(world, keys, chunks, town);
    }

    private static int Count(BinaryReader r, int most)
    {
        int n = r.ReadInt32();
        return n >= 0 && n <= most ? n : throw new InvalidDataException("The film set is damaged.");
    }

    private static ushort Key(BinaryReader r, int keys)
    {
        ushort key = r.ReadUInt16();
        return key < keys ? key : throw new InvalidDataException("The film set names a block it does not list.");
    }

    private static void WriteChunk(BinaryWriter w, FilmChunk chunk)
    {
        w.Write(chunk.Coord.X);
        w.Write(chunk.Coord.Y);
        w.Write(chunk.Coord.Z);
        w.Write((byte)chunk.Use);

        // The low bytes first, then the high ones: nearly all of the second half is zero and packs away.
        var bytes = new byte[Cells * 2];
        for (int i = 0; i < Cells; i++)
        {
            bytes[i] = (byte)chunk.Cells[i];
            bytes[Cells + i] = (byte)(chunk.Cells[i] >> 8);
        }

        w.Write(bytes);
        w.Write(chunk.Looks.Count);
        foreach (var (index, look) in chunk.Looks)
        {
            w.Write((ushort)index);
            WriteLook(w, look);
        }
    }

    private static FilmChunk ReadChunk(BinaryReader r, int keys)
    {
        var coord = new ChunkCoord(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
        var use = (FilmChunkUse)r.ReadByte();
        var bytes = r.ReadBytes(Cells * 2);
        if (bytes.Length != Cells * 2)
        {
            throw new InvalidDataException("The film set is cut short.");
        }

        var cells = new ushort[Cells];
        for (int i = 0; i < Cells; i++)
        {
            cells[i] = (ushort)(bytes[i] | (bytes[Cells + i] << 8));
            if (cells[i] >= keys)
            {
                throw new InvalidDataException("The film set names a block it does not list.");
            }
        }

        var looks = new SortedDictionary<int, FilmCellLook>();
        for (int n = Count(r, Cells); n > 0; n--)
        {
            int index = r.ReadUInt16();
            looks[index < Cells ? index : throw new InvalidDataException("The film set is damaged.")] = ReadLook(r);
        }

        return new FilmChunk(coord, use, cells, looks);
    }

    private static void WriteTownCell(BinaryWriter w, FilmTownCell cell)
    {
        w.Write(cell.At.X);
        w.Write(cell.At.Y);
        w.Write(cell.At.Z);
        w.Write(cell.Key);
        w.Write(cell.Dark);
        w.Write(cell.Step);
        WriteLook(w, cell.Look);
    }

    private static FilmTownCell ReadTownCell(BinaryReader r, int keys)
    {
        var at = new Vector3i(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
        ushort key = Key(r, keys), dark = Key(r, keys);
        byte step = r.ReadByte();
        return new FilmTownCell(at, key, dark, step, ReadLook(r));
    }

    private static void WriteLook(BinaryWriter w, FilmCellLook look)
    {
        w.Write(look.Shape);
        w.Write(look.Tint);
        w.Write(look.Glow);
    }

    private static FilmCellLook ReadLook(BinaryReader r) => new FilmCellLook(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());

    private static void WriteWorld(BinaryWriter w, FilmWorld world)
    {
        w.Write(world.TerrainGeneration);
        w.Write(world.Seed);
        w.Write(world.PlanetType);
        w.Write(world.BodyId);
        w.Write(world.FloraKey);
        w.Write(world.Circumference);
        w.Write(world.SeaLevel);
        w.Write(world.SkyRgb);
        w.Write(world.CloudRgb);
        w.Write(world.FloraRgb);
        w.Write(world.WaterRgb);
        w.Write(world.WaterMode);
        w.Write(world.MistRgb);
        w.Write(world.CloudDensity);
        w.Write(world.AirDensity);
        w.Write(world.MistAmount);
        w.Write(world.MistWispiness);
        w.Write(world.CloudBaseY);
        w.Write(world.CloudTopY);
    }

    /// <summary>The values in the order <see cref="WriteWorld"/> writes them (an initializer runs from top to bottom).</summary>
    private static FilmWorld ReadWorld(BinaryReader r) => new FilmWorld
    {
        TerrainGeneration = r.ReadInt32(),
        Seed = r.ReadInt64(),
        PlanetType = r.ReadString(),
        BodyId = r.ReadString(),
        FloraKey = r.ReadString(),
        Circumference = r.ReadInt32(),
        SeaLevel = r.ReadInt32(),
        SkyRgb = r.ReadInt32(),
        CloudRgb = r.ReadInt32(),
        FloraRgb = r.ReadInt32(),
        WaterRgb = r.ReadInt32(),
        WaterMode = r.ReadInt32(),
        MistRgb = r.ReadInt32(),
        CloudDensity = r.ReadSingle(),
        AirDensity = r.ReadSingle(),
        MistAmount = r.ReadSingle(),
        MistWispiness = r.ReadSingle(),
        CloudBaseY = r.ReadSingle(),
        CloudTopY = r.ReadSingle(),
    };
}
