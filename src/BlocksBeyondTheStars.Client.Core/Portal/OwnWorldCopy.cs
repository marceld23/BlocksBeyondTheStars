// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Text;
using System.Text.Json;

namespace BlocksBeyondTheStars.Client.Portal
{
    /// <summary>Why an own world cannot go into an online world (<see cref="OwnWorldCopy"/>).</summary>
    public enum OwnWorldProblem
    {
        None,

        /// <summary>No world there, or not a save.</summary>
        Unreadable,

        /// <summary>A game or server has the world open right now.</summary>
        Open,

        /// <summary>The newest changes still sit beside the save: a crash, or (on Linux) a game that has it open.</summary>
        NotClosed,

        /// <summary>Over the online server's upload limit.</summary>
        TooLarge,

        /// <summary>Saved by a newer game than the online server's.</summary>
        TooNew,
    }

    /// <summary>
    /// Copies one of the player's own worlds into memory for an online world (#4746) and checks it first, so that no child
    /// waits for an upload the server has to refuse. The save is opened for reading only; nothing on the disk changes.
    /// <para>The client has no SQLite, so it cannot add the newest changes of a save that was not closed cleanly (they wait
    /// in a write-ahead file beside it). It says so instead of sending an older state: opening the world once and leaving
    /// it brings everything into the one file.</para>
    /// </summary>
    public static class OwnWorldCopy
    {
        /// <summary>The upload limit when the server names none (an older WorldHost).</summary>
        public const long DefaultMaxBytes = 50L * 1024 * 1024;

        private const long BytesPerMegabyte = 1024 * 1024;
        private const int SharingViolation = unchecked((int)0x80070020);
        private const int LockViolation = unchecked((int)0x80070021);

        private static readonly byte[] SqliteHeader = Encoding.ASCII.GetBytes("SQLite format 3\0");

        /// <summary>Checks a world without copying it.</summary>
        /// <param name="databaseFile">The world's <c>world.db</c>, or a downloaded backup.</param>
        /// <param name="server">The online server's world list, which names its limit and its save version.</param>
        public static OwnWorldCheck Check(string databaseFile, PortalWorldsResult server) => Open(databaseFile, server, copy: false);

        /// <summary>Checks a world and copies it; <see cref="OwnWorldCheck.Bytes"/> is the copy when nothing is wrong.</summary>
        public static OwnWorldCheck Copy(string databaseFile, PortalWorldsResult server) => Open(databaseFile, server, copy: true);

        /// <summary>The locale key of a problem's sentence; <c>{size}</c> and <c>{max}</c> are megabytes.</summary>
        public static string TextKey(OwnWorldProblem problem) => problem switch
        {
            OwnWorldProblem.Open => "ui.portal.own_open",
            OwnWorldProblem.NotClosed => "ui.portal.own_not_closed",
            OwnWorldProblem.TooLarge => "ui.portal.own_too_large",
            OwnWorldProblem.TooNew => "ui.portal.err_save_too_new",
            _ => "ui.portal.own_unreadable",
        };

        /// <summary>Whole megabytes, rounded up: a save just over the limit must not read as exactly the limit.</summary>
        public static long Megabytes(long bytes) => (bytes + BytesPerMegabyte - 1) / BytesPerMegabyte;

        private static OwnWorldCheck Open(string databaseFile, PortalWorldsResult server, bool copy)
        {
            var check = new OwnWorldCheck { MaxBytes = server.UploadMaxBytes > 0 ? server.UploadMaxBytes : DefaultMaxBytes };
            try
            {
                // "Nobody else may write": on Windows this fails while a server has the world open, and keeps one from
                // opening it in the middle of the copy. Linux knows no such lock; there the side files tell.
                using var file = new FileStream(databaseFile, FileMode.Open, FileAccess.Read, FileShare.Read);
                check.SizeBytes = file.Length;
                check.Problem = ProblemOf(databaseFile, file, check, server.SaveVersion);
                if (copy && check.Problem == OwnWorldProblem.None)
                {
                    check.Bytes = ReadAll(file);
                }
            }
            catch (IOException e) when (e.HResult == SharingViolation || e.HResult == LockViolation)
            {
                check.Problem = OwnWorldProblem.Open;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                check.Problem = OwnWorldProblem.Unreadable;
            }

            return check;
        }

        private static OwnWorldProblem ProblemOf(string databaseFile, FileStream file, OwnWorldCheck check, int serverSaveVersion)
        {
            // A save that was closed cleanly has neither file: the last one to close it folds them in and removes them.
            if (File.Exists(databaseFile + "-wal") || File.Exists(databaseFile + "-shm"))
            {
                return OwnWorldProblem.NotClosed;
            }

            if (!HasSqliteHeader(file))
            {
                return OwnWorldProblem.Unreadable;
            }

            if (check.SizeBytes > check.MaxBytes)
            {
                return OwnWorldProblem.TooLarge;
            }

            // Either side unknown (0): the server looks into the save itself and refuses it (save_too_new).
            return serverSaveVersion > 0 && ReadSaveVersion(databaseFile) > serverSaveVersion ? OwnWorldProblem.TooNew : OwnWorldProblem.None;
        }

        private static bool HasSqliteHeader(FileStream file)
        {
            var header = new byte[SqliteHeader.Length];
            int read = file.Read(header, 0, header.Length);
            file.Position = 0;
            return read == header.Length && header.AsSpan().SequenceEqual(SqliteHeader);
        }

        private static byte[] ReadAll(FileStream file)
        {
            var bytes = new byte[file.Length];
            int done = 0;
            while (done < bytes.Length)
            {
                int read = file.Read(bytes, done, bytes.Length - done);
                if (read == 0)
                {
                    throw new EndOfStreamException();
                }

                done += read;
            }

            return bytes;
        }

        /// <summary>The save version in the world's sidecar (<c>WorldSaveSummary.SaveVersion</c>); 0 when there is none: a
        /// downloaded backup, or a world last played before the game wrote it.</summary>
        public static int ReadSaveVersion(string databaseFile)
        {
            try
            {
                string sidecar = Path.Combine(Path.GetDirectoryName(databaseFile) ?? string.Empty, WorldListCache.SidecarFile);
                if (!File.Exists(sidecar))
                {
                    return 0;
                }

                using var doc = JsonDocument.Parse(File.ReadAllText(sidecar));
                return doc.RootElement.ValueKind == JsonValueKind.Object
                       && doc.RootElement.TryGetProperty("SaveVersion", out var version)
                       && version.ValueKind == JsonValueKind.Number
                       && version.TryGetInt32(out int value)
                    ? value
                    : 0;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
            {
                return 0;
            }
        }
    }

    /// <summary>What <see cref="OwnWorldCopy"/> found.</summary>
    public sealed class OwnWorldCheck
    {
        public OwnWorldProblem Problem { get; set; }

        public long SizeBytes { get; set; }

        /// <summary>The most the online server takes.</summary>
        public long MaxBytes { get; set; }

        /// <summary>The copy of the save; empty unless a copy was asked for and nothing is wrong.</summary>
        public byte[] Bytes { get; set; } = Array.Empty<byte>();
    }
}
