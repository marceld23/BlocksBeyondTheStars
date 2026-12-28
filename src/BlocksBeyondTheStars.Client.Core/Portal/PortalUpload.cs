// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace BlocksBeyondTheStars.Client.Portal
{
    /// <summary>
    /// One save on its way to an online world (#4746): how far it is, and the way to stop it. Safe from any thread — the
    /// menu reads it every frame while a background task sends.
    /// <para>A stop is only granted while a part of the save is still here. The server puts nothing in place before it has
    /// the whole save, so a granted stop always leaves the online world as it was.</para>
    /// </summary>
    public sealed class PortalUpload : IDisposable
    {
        private readonly object _gate = new object();
        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();
        private long _sent;
        private long _total;
        private bool _stopped;

        /// <summary>The time an upload may take: two minutes, plus what a slow line (32 KB a second) needs for the save.</summary>
        public static TimeSpan TimeLimit(long bytes) => TimeSpan.FromSeconds(120 + (Math.Max(0L, bytes) / (32 * 1024)));

        /// <summary>True once the server is reached and the first part goes out.</summary>
        public bool Started
        {
            get
            {
                lock (_gate)
                {
                    return _total > 0;
                }
            }
        }

        /// <summary>0..100.</summary>
        public int Percent
        {
            get
            {
                lock (_gate)
                {
                    return _total == 0 ? 0 : (int)(_sent * 100 / _total);
                }
            }
        }

        /// <summary>The whole save is on its way: the server checks it now, and it is too late to stop.</summary>
        public bool AllSent
        {
            get
            {
                lock (_gate)
                {
                    return _total > 0 && _sent >= _total;
                }
            }
        }

        /// <summary>True once a stop was granted.</summary>
        public bool Stopped
        {
            get
            {
                lock (_gate)
                {
                    return _stopped;
                }
            }
        }

        internal CancellationToken Token => _cancel.Token;

        /// <summary>Stops the upload; false (and nothing happens) when the last part is already out.</summary>
        public bool TryStop()
        {
            lock (_gate)
            {
                if (_total > 0 && _sent >= _total)
                {
                    return false;
                }

                _stopped = true;
            }

            _cancel.Cancel();
            return true;
        }

        public void Dispose() => _cancel.Dispose();

        internal void Begin(long total)
        {
            lock (_gate)
            {
                _total = total;
                _sent = 0;
            }
        }

        /// <summary>Books the next part BEFORE it goes out, so a stop is never granted for a save that is already gone.</summary>
        internal void Advance(int count)
        {
            lock (_gate)
            {
                if (_stopped)
                {
                    throw new OperationCanceledException();
                }

                _sent += count;
            }
        }
    }

    /// <summary>The body of a save upload: sends the bytes in small parts and tells <see cref="PortalUpload"/> about each.</summary>
    internal sealed class SaveUploadContent : HttpContent
    {
        private const int PartBytes = 32 * 1024;

        private readonly byte[] _save;
        private readonly PortalUpload _upload;
        private readonly CancellationToken _cancel;

        public SaveUploadContent(byte[] save, PortalUpload upload, CancellationToken cancel)
        {
            _save = save;
            _upload = upload;
            _cancel = cancel;
            Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        }

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            _upload.Begin(_save.Length);
            for (int at = 0; at < _save.Length; at += PartBytes)
            {
                int count = Math.Min(PartBytes, _save.Length - at);
                _upload.Advance(count);
                await stream.WriteAsync(_save, at, count, _cancel).ConfigureAwait(false);
            }
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _save.Length;
            return true;
        }
    }
}
