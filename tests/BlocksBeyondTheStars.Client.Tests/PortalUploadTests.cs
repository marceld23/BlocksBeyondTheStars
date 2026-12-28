// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using BlocksBeyondTheStars.Client.Portal;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4746: the upload of a save by the real <see cref="PortalClient"/> against a small HTTP server on a loopback socket:
/// what arrives, the progress, and the promise behind Cancel — a granted stop never reaches the server as a whole save.
/// </summary>
[Collection(RealTimeSensitiveCollection.Name)] // loopback round trips
public sealed class PortalUploadTests : IDisposable
{
    private const string World = "aabbccddee11";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly TcpListener _server = new(IPAddress.Loopback, 0);

    public PortalUploadTests() => _server.Start();

    public void Dispose() => _server.Dispose();

    private PortalClient Client => new($"http://127.0.0.1:{((IPEndPoint)_server.LocalEndpoint).Port}");

    [Fact]
    public async Task ASave_ArrivesWhole_AndTheProgressEndsAtAHundredAsync()
    {
        byte[] save = Save(300_000);
        using var upload = new PortalUpload();
        Assert.Equal((0, false, false), (upload.Percent, upload.Started, upload.AllSent));
        var serving = Task.Run(() => ServeAsync("200 OK", string.Empty));

        var result = await Task.Run(() => Client.UploadSave("tok", World, save, upload));

        var (head, body) = await serving.WaitAsync(Patience);
        Assert.True(result.Ok, result.Error);
        Assert.StartsWith($"POST /api/worlds/{World}/save HTTP/1.1", head, StringComparison.Ordinal);
        Assert.Contains("Authorization: Bearer tok", head, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(save, body);
        Assert.Equal((100, true, true), (upload.Percent, upload.Started, upload.AllSent));
        Assert.False(upload.TryStop()); // too late: the server has everything
        Assert.False(upload.Stopped);
    }

    [Fact]
    public async Task ARefusal_KeepsTheServersCodeAsync()
    {
        var serving = Task.Run(() => ServeAsync("400 Bad Request", "{\"error\":\"Stop the world before uploading a save.\",\"code\":\"stop_first\"}"));
        using var upload = new PortalUpload();

        var result = await Task.Run(() => Client.UploadSave("tok", World, Save(1000), upload));

        await serving.WaitAsync(Patience);
        Assert.Equal((false, "stop_first"), (result.Ok, result.Code));
    }

    /// <summary>The server takes the head and reads nothing on, so the line fills up with the save half way. The stop comes back
    /// at once, and what the server finds on the line afterwards is less than the save it was promised.</summary>
    [Fact]
    public async Task AStopHalfWay_EndsTheUpload_AndTheServerNeverHasTheWholeSaveAsync()
    {
        byte[] save = Save(40 * 1024 * 1024);
        using var upload = new PortalUpload();
        var sending = Task.Run(() => Client.UploadSave("tok", World, save, upload));
        using var line = await _server.AcceptTcpClientAsync().WaitAsync(Patience);
        await WaitUntilAsync(() => upload.Started);
        Assert.False(upload.AllSent);

        Assert.True(upload.TryStop());

        var result = await sending.WaitAsync(Patience);
        Assert.Equal((false, "upload_stopped"), (result.Ok, result.Code));
        Assert.InRange(upload.Percent, 0, 99);
        Assert.True(await CountAsync(line) < save.Length, "the whole save reached the server");
    }

    [Fact]
    public async Task ABrokenLine_AndNoServer_AreToldApartAsync()
    {
        using var broken = new PortalUpload();
        var sending = Task.Run(() => Client.UploadSave("tok", World, Save(40 * 1024 * 1024), broken));
        using (var line = await _server.AcceptTcpClientAsync().WaitAsync(Patience))
        {
            await WaitUntilAsync(() => broken.Started);
            line.LingerState = new LingerOption(true, 0); // the line is cut, not closed
        }

        Assert.Equal("upload_broken", (await sending.WaitAsync(Patience)).Code);

        var nobody = Client;
        _server.Stop();
        using var offline = new PortalUpload();
        Assert.Equal("offline", (await Task.Run(() => nobody.UploadSave("tok", World, Save(1000), offline))).Code);
    }

    /// <summary>50 MB need more than two minutes on every line under 3.5 Mbit/s; the old limit of two minutes cut them off.</summary>
    [Fact]
    public void TheTimeLimit_GrowsWithTheSave()
    {
        Assert.Equal(TimeSpan.FromSeconds(120), PortalUpload.TimeLimit(0));
        Assert.Equal(TimeSpan.FromSeconds(120 + 1600), PortalUpload.TimeLimit(OwnWorldCopy.DefaultMaxBytes));
    }

    [Fact]
    public void TheWorldList_SaysWhatAnUploadMayBe_AndAnOlderServerSaysNothing()
    {
        var named = PortalClient.ParseWorlds(200, "{\"worlds\":[],\"saveVersion\":31,\"uploadMaxBytes\":52428800}");
        Assert.Equal((31, 52428800L), (named.SaveVersion, named.UploadMaxBytes));
        Assert.Equal(string.Empty, named.UploadRefused);
        Assert.Equal("rate_limited", PortalClient.ParseWorlds(200, "{\"worlds\":[],\"uploadRefused\":\"rate_limited\"}").UploadRefused);
        var silent = PortalClient.ParseWorlds(200, "{\"worlds\":[]}");
        Assert.Equal((true, 0, 0L, string.Empty), (silent.Ok, silent.SaveVersion, silent.UploadMaxBytes, silent.UploadRefused));
    }

    /// <summary>The way through the dialogs, read from the client's source: the list of own worlds, a check with the server's
    /// fresh list, and an upload that only starts from the question — which carries the note for a listed world.</summary>
    [Fact]
    public void TheDialogs_AskBeforeTheyReplace_AndBeforeAWorldIsListed()
    {
        string tab = ClientTestPaths.ScriptPartsText("UiOfficialWorlds");
        Assert.Contains("UiSaveSelect.WorldListView.Attach(", tab, StringComparison.Ordinal);
        Assert.Contains("if (!Application.isMobilePlatform)", tab, StringComparison.Ordinal);
        Assert.Equal(2, Count(tab, "OwnWorldUpload(this, world)") + Count(tab, " Upload(file, server)")); // Manage → picker, question → upload
        Assert.Contains("_shell.L(\"ui.portal.own_replace\"), () => Upload(file, server)", tab, StringComparison.Ordinal);
        Assert.Contains("OwnWorldCopy.Copy(file, server)", tab, StringComparison.Ordinal);
        Assert.Contains("else { AskListPublicly(world); }", tab, StringComparison.Ordinal);
        Assert.Equal(2, Count(tab, "\"ui.portal.public_note\""));
    }

    private static int Count(string text, string part) => text.Split(part).Length - 1;

    private static byte[] Save(int length)
    {
        var bytes = new byte[length];
        new Random(4746).NextBytes(bytes);
        return bytes;
    }

    private static async Task WaitUntilAsync(Func<bool> done)
    {
        var deadline = DateTime.UtcNow + Patience;
        while (!done())
        {
            Assert.True(DateTime.UtcNow < deadline, "timed out");
            await Task.Delay(10);
        }
    }

    /// <summary>Everything left on the line until its end, head included.</summary>
    private static async Task<long> CountAsync(TcpClient line)
    {
        var buffer = new byte[256 * 1024];
        long total = 0;
        try
        {
            int read;
            while ((read = await line.GetStream().ReadAsync(buffer)) > 0)
            {
                total += read;
            }
        }
        catch (IOException)
        {
            // the client cut the line
        }

        return total;
    }

    /// <summary>Takes one request, reads it whole and answers.</summary>
    private async Task<(string Head, byte[] Body)> ServeAsync(string status, string json)
    {
        using var line = await _server.AcceptTcpClientAsync();
        var stream = line.GetStream();
        var head = new StringBuilder();
        var one = new byte[1];
        while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal) && await stream.ReadAsync(one) == 1)
        {
            head.Append((char)one[0]);
        }

        string length = head.ToString().Split("\r\n").First(l => l.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
        var body = new byte[int.Parse(length.Split(':')[1], CultureInfo.InvariantCulture)];
        await stream.ReadExactlyAsync(body);
        await stream.WriteAsync(Encoding.UTF8.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: application/json\r\nContent-Length: {json.Length}\r\nConnection: close\r\n\r\n{json}"));
        return (head.ToString(), body);
    }
}
