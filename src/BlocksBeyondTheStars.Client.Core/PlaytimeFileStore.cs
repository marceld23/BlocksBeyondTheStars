// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Text;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The desktop player's play-time records: <c>&lt;data root&gt;/playtime/session.json</c> and <c>pending.json</c>.
    /// Written atomically (temp file, then swap), so a crash mid-write leaves the old record or the new one, never half
    /// of one. Every operation is guarded — a locked or read-only folder only costs one session length. Not used in the
    /// browser (its files are only durable after an IndexedDB sync; it keeps the records in <c>localStorage</c>).
    /// </summary>
    public sealed class PlaytimeFileStore : IPlaytimeStore
    {
        public const string SessionFileName = "session.json";
        public const string PendingFileName = "pending.json";

        private readonly string _directory;

        /// <param name="directory">The <c>playtime</c> folder; empty keeps nothing.</param>
        public PlaytimeFileStore(string? directory) => _directory = directory ?? string.Empty;

        /// <summary>The file of <paramref name="slot"/> (empty without a folder).</summary>
        public string PathOf(PlaytimeSlot slot)
            => _directory.Length == 0
                ? string.Empty
                : Path.Combine(_directory, slot == PlaytimeSlot.Session ? SessionFileName : PendingFileName);

        public string? Read(PlaytimeSlot slot)
        {
            string path = PathOf(slot);
            try
            {
                return path.Length > 0 && File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
            }
            catch (Exception)
            {
                return null; // unreadable is no record
            }
        }

        public bool Write(PlaytimeSlot slot, string text)
        {
            string path = PathOf(slot);
            if (path.Length == 0 || text == null)
            {
                return false;
            }

            string temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(_directory);
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                Swap(temp, path);
                return true;
            }
            catch (Exception)
            {
                TryDelete(temp);
                return false; // the previous record stays as it was
            }
        }

        public void Delete(PlaytimeSlot slot)
        {
            string path = PathOf(slot);
            if (path.Length > 0)
            {
                TryDelete(path);
                TryDelete(path + ".tmp");
            }
        }

        /// <summary>Moves the finished temp file over the record: <c>File.Replace</c> where the target exists (one step),
        /// a plain move otherwise; a file system without replace falls back to delete + move.</summary>
        private static void Swap(string temp, string path)
        {
            if (!File.Exists(path))
            {
                File.Move(temp, path);
                return;
            }

            try
            {
                File.Replace(temp, path, null);
            }
            catch (PlatformNotSupportedException)
            {
                File.Delete(path);
                File.Move(temp, path);
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
                // a locked file stays; the next write replaces it
            }
        }
    }
}
