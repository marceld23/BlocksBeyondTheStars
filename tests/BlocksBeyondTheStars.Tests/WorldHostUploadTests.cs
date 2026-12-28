// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.WorldHost;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4746, the online side of "put my own world in here": whatever goes wrong with an upload, the online world stays as it
/// was, byte for byte. Over real HTTP against the app the container runs, like <see cref="WorldHostHttpTests"/>.
/// </summary>
[Collection(RealTimeSensitiveCollection.Name)] // loopback HTTP round trips starve in the parallel queue (#1362)
public sealed class WorldHostUploadTests : IClassFixture<WorldHostHttpFixture>, IDisposable
{
    private readonly WorldHostHttpFixture _host;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_whu_" + Guid.NewGuid().ToString("N"));

    public WorldHostUploadTests(WorldHostHttpFixture host)
    {
        _host = host;
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort
        }
    }

    [Fact]
    public async Task AFailedUpload_LeavesTheOnlineWorldAsItWasAsync()
    {
        var (token, id) = await NewWorldAsync("UploadKeeper");
        string live = SavePaths.WorldDbPath(_host.Config, id);
        byte[] first = Save("first", WorldMetadata.CurrentSaveVersion);
        using (var ok = await UploadAsync(token, id, new ByteArrayContent(first)))
        {
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        Assert.Equal(first, File.ReadAllBytes(live));

        // The line breaks half way (or the player stops it): the server has a part of the save on its disk by then.
        using (var broken = new HalfBody(Save("broken off", WorldMetadata.CurrentSaveVersion), () => WaitForUpload(id)))
        {
            await Assert.ThrowsAnyAsync<HttpRequestException>(() => UploadAsync(token, id, broken));
            Assert.True(broken.SeenOnTheServer, "the server never had a part of the upload");
        }

        // Damaged, and saved by a newer game.
        await RefusedAsync(token, id, Encoding.ASCII.GetBytes("this is no save at all"), "save_invalid");
        await RefusedAsync(token, id, Save("tomorrow", WorldMetadata.CurrentSaveVersion + 1), "save_too_new");

        Assert.Equal(first, File.ReadAllBytes(live));
        Assert.False(File.Exists(live + ".bak"), "a refused upload took the place of the kept save");
        await NothingLeftAsync();
    }

    /// <summary>A refusal that comes before the save is wanted keeps its reason. With the body left unread
    /// Kestrel cuts the line — at once for a save over its own 30 MB — and the game can only say "the connection broke".</summary>
    [Fact]
    public async Task AnEarlyRefusal_ReachesTheSenderOfABigSaveAsync()
    {
        var (token, id) = await NewWorldAsync("UploadRefused");
        byte[] big = new byte[40 * 1024 * 1024];
        string owner = _host.Registry.GetWorld(id)!.OwnerAccountId;

        _host.Registry.SetWorldStatus(id, WorldStatus.Running, "container");
        await RefusedAsync(token, id, big, "stop_first");
        _host.Registry.SetWorldStatus(id, WorldStatus.Stopped, string.Empty);

        while (_host.Services.UploadLimit.TryPass(owner))
        {
            // use up the hour
        }

        // On a slow line too: Kestrel waits five seconds for the rest of a body nobody reads, then it cuts the line.
        using (var slow = await UploadAsync(token, id, new SlowBody(big, TimeSpan.FromSeconds(8))))
        {
            Assert.Equal(HttpStatusCode.TooManyRequests, slow.StatusCode);
            Assert.Contains("\"code\":\"rate_limited\"", await slow.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        Assert.Equal("rate_limited", await UploadRefusedAsync(token));

        _host.Registry.AcceptTerms(owner, _host.Config.TermsVersion - 1);
        await RefusedAsync(token, id, big, "terms_outdated", HttpStatusCode.Forbidden);
        Assert.Equal("terms_outdated", await UploadRefusedAsync(token));
        Assert.False(File.Exists(SavePaths.WorldDbPath(_host.Config, id)));
    }

    /// <summary>A WorldHost that was killed during an upload leaves a part of a player's world; the next start removes it.</summary>
    [Fact]
    public void WhatAKilledWorldHostLeft_GoesAtTheNextStart()
    {
        var config = new WorldHostConfig { WorldsDir = _root };
        SavePaths.ClearUploads(config); // nothing there yet
        string left = SavePaths.NewUploadFile(config, "aabbccddee11");
        File.WriteAllText(left, "half a world");
        string world = SavePaths.WorldDbPath(config, "aabbccddee11");
        Directory.CreateDirectory(Path.GetDirectoryName(world)!);
        File.WriteAllText(world, "a world");

        SavePaths.ClearUploads(config);

        Assert.False(File.Exists(left));
        Assert.True(File.Exists(world));
    }

    /// <summary>The incoming file waits on the drive of the worlds. Beside the container's own temp folder the last step was a
    /// copy between two drives, and a full disk would have left half a save as the world.</summary>
    [Fact]
    public void AnIncomingSave_WaitsBesideTheWorlds()
    {
        string file = SavePaths.NewUploadFile(_host.Config, "aabbccddee11");
        Assert.StartsWith(Path.GetFullPath(_host.Config.WorldsDir), file, StringComparison.OrdinalIgnoreCase);
        Assert.False(HostRegistry.IsValidWorldId(Path.GetFileName(Path.GetDirectoryName(file))!));
        Assert.NotEqual(file, SavePaths.NewUploadFile(_host.Config, "aabbccddee11"));
    }

    [Fact]
    public async Task TheWorldList_SaysWhatAnUploadMayBeAsync()
    {
        var (token, _) = await NewWorldAsync("UploadAsker");
        using var json = await ListAsync(token);
        Assert.Equal(WorldMetadata.CurrentSaveVersion, json.RootElement.GetProperty("saveVersion").GetInt32());
        Assert.Equal(_host.Config.UploadMaxBytes, json.RootElement.GetProperty("uploadMaxBytes").GetInt64());
        Assert.Equal(string.Empty, json.RootElement.GetProperty("uploadRefused").GetString());
    }

    private async Task<JsonDocument> ListAsync(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/worlds");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await _host.Client.SendAsync(request);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private async Task<string?> UploadRefusedAsync(string token)
    {
        using var json = await ListAsync(token);
        return json.RootElement.GetProperty("uploadRefused").GetString();
    }

    private async Task RefusedAsync(string token, string id, byte[] save, string code, HttpStatusCode status = HttpStatusCode.BadRequest)
    {
        using var response = await UploadAsync(token, id, new ByteArrayContent(save));
        Assert.Equal(status, response.StatusCode);
        Assert.Contains($"\"code\":\"{code}\"", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    /// <summary>#4750: somebody wakes the world while its owner still downloads it. The owner gets the save as it was.</summary>
    [Fact]
    public async Task ADownload_DoesNotChangeWhenTheWorldIsPlayedMeanwhileAsync()
    {
        var (token, id) = await NewWorldAsync("DownloadKeeper");
        string live = SavePaths.WorldDbPath(_host.Config, id);
        Directory.CreateDirectory(Path.GetDirectoryName(live)!);
        byte[] save = new byte[24 * 1024 * 1024]; // far more than the line holds back
        new Random(4750).NextBytes(save);
        await File.WriteAllBytesAsync(live, save);

        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/worlds/{id}/save");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using (var answer = await _host.Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead))
        {
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            await File.WriteAllBytesAsync(live, new byte[save.Length]); // the woken instance writes into its file
            byte[] got = await answer.Content.ReadAsByteArrayAsync();
            Assert.True(save.SequenceEqual(got), "the download changed on its way");
        }

        await NothingLeftAsync();
    }

    private async Task<HttpResponseMessage> UploadAsync(string token, string id, HttpContent save)
    {
        using var client = new HttpClient { BaseAddress = _host.Client.BaseAddress };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/worlds/{id}/save") { Content = save };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private string UploadsDir => Path.Combine(_host.Config.WorldsDir, "_uploads");

    private bool WaitForUpload(string id)
        => SpinWait.SpinUntil(() => Directory.Exists(UploadsDir) && Directory.GetFiles(UploadsDir, id + "-*").Length > 0, TimeSpan.FromSeconds(20));

    /// <summary>The server notices a broken line a moment after the client; then it throws its part away.</summary>
    private async Task NothingLeftAsync()
    {
        for (int i = 0; i < 200 && Directory.GetFiles(UploadsDir).Length > 0; i++)
        {
            await Task.Delay(100);
        }

        Assert.Empty(Directory.GetFiles(UploadsDir));
    }

    private byte[] Save(string name, int saveVersion)
    {
        var paths = new SaveGamePaths(_root, name);
        using (var repo = new SqliteWorldRepository(paths))
        {
            repo.Initialize();
            repo.SaveMetadata(new WorldMetadata { WorldName = name, Seed = 7, SaveVersion = saveVersion });
        }

        return File.ReadAllBytes(paths.DatabaseFile);
    }

    private async Task<(string Token, string World)> NewWorldAsync(string account)
    {
        string signup = $$"""{"name":"{{account}}","password":"longenough1","acceptedTermsVersion":{{_host.Config.TermsVersion}}}""";
        using var signed = await _host.Client.PostAsync("/api/signup", new StringContent(signup, Encoding.UTF8, "application/json"));
        using var session = JsonDocument.Parse(await signed.Content.ReadAsStringAsync());
        string token = session.RootElement.GetProperty("sessionToken").GetString()!;
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/worlds") { Content = new StringContent("""{"name":"Online"}""", Encoding.UTF8, "application/json") };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var created = await _host.Client.SendAsync(request);
        using var world = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        return (token, world.RootElement.GetProperty("id").GetString()!);
    }

    /// <summary>Sends half of a save, pauses, and sends the rest.</summary>
    private sealed class SlowBody : HttpContent
    {
        private readonly byte[] _save;
        private readonly TimeSpan _pause;

        public SlowBody(byte[] save, TimeSpan pause)
        {
            _save = save;
            _pause = pause;
        }

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            await stream.WriteAsync(_save.AsMemory(0, _save.Length / 2));
            await stream.FlushAsync();
            await Task.Delay(_pause);
            await stream.WriteAsync(_save.AsMemory(_save.Length / 2));
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _save.Length;
            return true;
        }
    }

    /// <summary>Promises a whole save, sends half of it, waits until the server writes it down, and breaks off.</summary>
    private sealed class HalfBody : HttpContent
    {
        private readonly byte[] _save;
        private readonly Func<bool> _seen;

        public HalfBody(byte[] save, Func<bool> seen)
        {
            _save = save;
            _seen = seen;
        }

        public bool SeenOnTheServer { get; private set; }

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            await stream.WriteAsync(_save.AsMemory(0, _save.Length / 2));
            await stream.FlushAsync();
            SeenOnTheServer = await Task.Run(_seen);
            throw new IOException("the line broke");
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _save.Length;
            return true;
        }
    }
}
