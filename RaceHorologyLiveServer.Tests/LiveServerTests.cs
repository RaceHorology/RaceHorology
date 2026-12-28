/*
 *  Copyright (C) 2019 - 2026 by Sven Flossmann & Co-Authors (CREDITS.TXT)
 *
 *  This file is part of Race Horology.
 *
 *  Race Horology is free software: you can redistribute it and/or modify
 *  it under the terms of the GNU Affero General Public License as published by
 *  the Free Software Foundation, either version 3 of the License, or
 *  any later version.
 *
 *  Race Horology is distributed in the hope that it will be useful,
 *  but WITHOUT ANY WARRANTY; without even the implied warranty of
 *  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 *  GNU Affero General Public License for more details.
 *
 *  You should have received a copy of the GNU Affero General Public License
 *  along with Race Horology.  If not, see <http://www.gnu.org/licenses/>.
 *
 *  Diese Datei ist Teil von Race Horology.
 *
 *  Race Horology ist Freie Software: Sie können es unter den Bedingungen
 *  der GNU Affero General Public License, wie von der Free Software Foundation,
 *  Version 3 der Lizenz oder (nach Ihrer Wahl) jeder neueren
 *  veröffentlichten Version, weiter verteilen und/oder modifizieren.
 *
 *  Race Horology wird in der Hoffnung, dass es nützlich sein wird, aber
 *  OHNE JEDE GEWÄHRLEISTUNG, bereitgestellt; sogar ohne die implizite
 *  Gewährleistung der MARKTFÄHIGKEIT oder EIGNUNG FÜR EINEN BESTIMMTEN ZWECK.
 *  Siehe die GNU Affero General Public License für weitere Details.
 *
 *  Sie sollten eine Kopie der GNU Affero General Public License zusammen mit diesem
 *  Programm erhalten haben. Wenn nicht, siehe <https://www.gnu.org/licenses/>.
 *
 */

using System.IO.Compression;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using RaceHorologyLiveServer;

namespace RaceHorologyLiveServer.Tests;

public sealed class LiveServerFactory(bool createViewer = true) : WebApplicationFactory<Program>
{
  public string DataDir { get; } = Path.Combine(Path.GetTempPath(), "rhlive-tests-" + Guid.NewGuid().ToString("N"));

  public string ViewerRoot => Path.Combine(DataDir, "viewer");

  protected override void ConfigureWebHost(IWebHostBuilder builder)
  {
    string viewerRoot = ViewerRoot;
    if (createViewer)
    {
      Directory.CreateDirectory(viewerRoot);
      File.WriteAllText(Path.Combine(viewerRoot, "index.html"), "<html>viewer</html>");
    }

    builder.UseSetting("RHLive:DataDir", DataDir);
    builder.UseSetting("RHLive:ViewerRoot", viewerRoot);
    builder.UseSetting("RHLive:AdminPassword", "secret");
    builder.UseSetting("RHLive:PublicUrl", "https://live.example.org");
    builder.UseSetting("RHLive:MinRefreshIntervalMilliseconds", "200");
    builder.UseSetting("RHLive:RequestTimeoutSeconds", "1");
  }

  public EventStore Store => Services.GetRequiredService<EventStore>();

  public EventChannel Channel(string slug) => Services.GetRequiredService<EventHub>().Get(slug);

  public async Task<WebSocket> ConnectAsync(string path, string? token = null)
  {
    var client = Server.CreateWebSocketClient();
    if (token != null)
      client.ConfigureRequest = r => r.Headers.Authorization = "Bearer " + token;
    return await client.ConnectAsync(new Uri(Server.BaseAddress, path), CancellationToken.None);
  }

  protected override void Dispose(bool disposing)
  {
    base.Dispose(disposing);
    try { Directory.Delete(DataDir, true); } catch (IOException) { }
  }
}


/// <summary>
/// Plays Race Horology (see LiveRelayClient in RaceHorologyLib)
/// </summary>
sealed class TestPublisher(WebSocket socket)
{
  public WebSocket Socket => socket;

  public Task SendAsync(string json)
  {
    using var ms = new MemoryStream();
    using (var gzip = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true))
      gzip.Write(Encoding.UTF8.GetBytes(json));
    return socket.SendAsync(ms.ToArray(), WebSocketMessageType.Binary, true, CancellationToken.None);
  }

  public Task SendLiveAsync(string data) => SendAsync("{\"op\":\"live\",\"data\":" + data + "}");

  public Task RespondAsync(int id, string body) => SendAsync(JsonSerializer.Serialize(new { op = "response", id, body }));

  /// <summary>
  /// Waits for the next message with the given op (e.g. "get"), skipping others (e.g. "stats")
  /// </summary>
  public async Task<JsonElement> ReceiveAsync(string op, int timeoutMs = 5000)
  {
    using var cts = new CancellationTokenSource(timeoutMs);
    while (true)
    {
      var message = await LiveServerTests.ReceiveTextAsync(socket, cts.Token);
      var json = JsonDocument.Parse(message!).RootElement;
      if (json.GetProperty("op").GetString() == op)
        return json;
    }
  }
}


public class LiveServerTests
{
  const string Slug = "km2027";

  internal static async Task<string?> ReceiveTextAsync(WebSocket socket, CancellationToken ct)
  {
    var buffer = new byte[64 * 1024];
    using var ms = new MemoryStream();
    WebSocketReceiveResult result;
    do
    {
      result = await socket.ReceiveAsync(buffer, ct);
      if (result.MessageType == WebSocketMessageType.Close)
        return null;
      ms.Write(buffer, 0, result.Count);
    } while (!result.EndOfMessage);
    return Encoding.UTF8.GetString(ms.ToArray());
  }

  static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 5000)
  {
    var end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
    while (!condition())
    {
      Assert.True(DateTime.UtcNow < end, "condition not met in time");
      await Task.Delay(10);
    }
  }

  static async Task<TestPublisher> ConnectPublisherAsync(LiveServerFactory factory, string token)
  {
    var publisher = new TestPublisher(await factory.ConnectAsync($"{Slug}/api/publish", token));
    await WaitUntilAsync(() => factory.Channel(Slug).PublisherConnected);
    return publisher;
  }


  [Fact]
  public async Task Publisher_WithWrongToken_IsRejected()
  {
    using var factory = new LiveServerFactory();
    factory.Store.Create(Slug, "Kreismeisterschaft");

    await Assert.ThrowsAnyAsync<Exception>(() => factory.ConnectAsync($"{Slug}/api/publish", "wrong"));
    await Assert.ThrowsAnyAsync<Exception>(() => factory.ConnectAsync("unknown/api/publish", "wrong"));
    Assert.False(factory.Channel(Slug).PublisherConnected);
  }

  [Fact]
  public async Task ConcurrentRequests_AreForwardedOnce_AndCachedUntilLiveData()
  {
    using var factory = new LiveServerFactory();
    var publisher = await ConnectPublisherAsync(factory, factory.Store.Create(Slug, "Kreismeisterschaft"));
    var client = factory.CreateClient();
    const string url = $"{Slug}/api/v0.1/races//runs/0/startlist?groupby=Class";

    var requests = Enumerable.Range(0, 20).Select(_ => client.GetAsync(url)).ToList();
    var get = await publisher.ReceiveAsync("get");
    Assert.Equal("/api/v0.1/races//runs/0/startlist?groupby=class", get.GetProperty("path").GetString());
    await publisher.RespondAsync(get.GetProperty("id").GetInt32(), """{"type":"startlist","v":1}""");

    foreach (var response in await Task.WhenAll(requests))
    {
      Assert.Equal(HttpStatusCode.OK, response.StatusCode);
      Assert.Equal("""{"type":"startlist","v":1}""", await response.Content.ReadAsStringAsync());
    }
    Assert.Equal(1, factory.Channel(Slug).ForwardedRequests);

    // Cached until the next live message
    Assert.Equal("""{"type":"startlist","v":1}""", await client.GetStringAsync(url));
    Assert.Equal(1, factory.Channel(Slug).ForwardedRequests);

    await publisher.SendLiveAsync("""{"type":"ontrack","data":[]}""");
    await WaitUntilAsync(() => factory.Channel(Slug).LiveMessagesReceived == 1);

    var reload = client.GetStringAsync(url);
    get = await publisher.ReceiveAsync("get");
    await publisher.RespondAsync(get.GetProperty("id").GetInt32(), """{"type":"startlist","v":2}""");
    Assert.Equal("""{"type":"startlist","v":2}""", await reload);
    Assert.Equal(2, factory.Channel(Slug).ForwardedRequests);
  }

  [Fact]
  public async Task RequestsDuringManyLiveMessages_AreCombined()
  {
    using var factory = new LiveServerFactory();
    var publisher = await ConnectPublisherAsync(factory, factory.Store.Create(Slug, "Kreismeisterschaft"));
    var channel = factory.Channel(Slug);
    const string path = "/api/v0.1/races//resultlist";

    var first = channel.GetAsync(path);
    var get = await publisher.ReceiveAsync("get");
    await publisher.RespondAsync(get.GetProperty("id").GetInt32(), "1");
    await first;

    var requests = new List<Task<ApiResult>>();
    for (int i = 1; i <= 10; i++)
    {
      await publisher.SendLiveAsync("""{"type":"raceresult","data":{}}""");
      await WaitUntilAsync(() => channel.LiveMessagesReceived == i);
      requests.Add(channel.GetAsync(path));
    }

    // Answers until all are done; one request per message would need 10
    var all = Task.WhenAll(requests);
    while (!all.IsCompleted)
    {
      get = await publisher.ReceiveAsync("get");
      await publisher.RespondAsync(get.GetProperty("id").GetInt32(), "2");
      await Task.WhenAny(all, Task.Delay(100));
    }
    Assert.All(await all, r => Assert.Equal("2", r.Body));
    Assert.InRange(channel.ForwardedRequests, 2, 4);
  }

  [Theory]
  [InlineData("races/0/resultlist", "", "/api/v0.1/races//resultlist")]
  [InlineData("races/999/runs/1/resultlist", "?groupby=Sex", "/api/v0.1/races//runs/1/resultlist?groupby=sex")]
  [InlineData("races//runs//nextstarters", "?limit=3", "/api/v0.1/races//runs//nextstarters?limit=3")]
  [InlineData("races//runs//nextstarters", "?limit=77", "/api/v0.1/races//runs//nextstarters")]
  [InlineData("races//runs/42/startlist", "", null)]
  public void ApiPath_IsNormalized(string path, string query, string? expected)
  {
    var parsed = new Microsoft.AspNetCore.Http.QueryCollection(Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(query));
    Assert.Equal(expected, LiveEndpoints.NormalizeApiPath(path, parsed));
  }

  [Fact]
  public async Task RequestsPerSecond_AreLimited()
  {
    using var factory = new LiveServerFactory();
    await ConnectPublisherAsync(factory, factory.Store.Create(Slug, "Kreismeisterschaft"));
    var channel = factory.Channel(Slug);

    var requests = Enumerable.Range(0, 100).Select(i => channel.GetAsync("/list" + i)).ToList();
    Assert.InRange(channel.ForwardedRequests, 1, 40);
    Assert.Contains(requests, r => r.IsCompletedSuccessfully && r.Result == ApiResult.Busy);
  }

  [Fact]
  public async Task SilentPublisher_LastAnswerIsReturned_ButNotCached()
  {
    using var factory = new LiveServerFactory();
    var publisher = await ConnectPublisherAsync(factory, factory.Store.Create(Slug, "Kreismeisterschaft"));
    var channel = factory.Channel(Slug);
    const string path = "/api/v0.1/races//resultlist";

    var request = channel.GetAsync(path);
    var get = await publisher.ReceiveAsync("get");
    await publisher.RespondAsync(get.GetProperty("id").GetInt32(), "1");
    await request;

    await publisher.SendLiveAsync("""{"type":"raceresult","data":{}}""");
    await WaitUntilAsync(() => channel.LiveMessagesReceived == 1);

    // No answer (timeout: 1 s)
    var result = await channel.GetAsync(path);
    Assert.Equal(StatusCodes.Status200OK, result.Status);
    Assert.Equal("1", result.Body);

    await publisher.ReceiveAsync("get");
    request = channel.GetAsync(path);
    get = await publisher.ReceiveAsync("get");
    await publisher.RespondAsync(get.GetProperty("id").GetInt32(), "2");
    Assert.Equal("2", (await request).Body);
  }

  [Theory]
  [InlineData(false, HttpStatusCode.TooManyRequests)]
  [InlineData(true, HttpStatusCode.BadRequest)]
  public async Task LoginLimit_IgnoresForwardedForByDefault(bool trust, HttpStatusCode expected)
  {
    using var factory = new LiveServerFactory();
    using var app = factory.WithWebHostBuilder(b => b.UseSetting("RHLive:TrustForwardedHeaders", trust.ToString()));
    var client = app.CreateClient();

    HttpResponseMessage response = null!;
    for (int i = 1; i <= 6; i++)
    {
      var request = new HttpRequestMessage(HttpMethod.Post, "admin/login");
      request.Headers.Add("X-Forwarded-For", "10.0.0." + i);
      response = await client.SendAsync(request);
    }
    // 400: passed the limit, but without an antiforgery token
    Assert.Equal(expected, response.StatusCode);
  }

  [Fact]
  public async Task Viewer_Init_ReplaysCurrentState()
  {
    using var factory = new LiveServerFactory();
    var publisher = await ConnectPublisherAsync(factory, factory.Store.Create(Slug, "Kreismeisterschaft"));

    await publisher.SendLiveAsync("""{"type":"onstart","data":[]}""");
    await publisher.SendLiveAsync("""{"type":"currentracerun","data":{"type":"GiantSlalom","run":"1"}}""");
    for (int i = 1; i <= 4; i++)
      await publisher.SendLiveAsync("""{"type":"event_participant","data":{"EventType":"Finished","n":""" + i + "}}");
    await WaitUntilAsync(() => factory.Channel(Slug).LiveMessagesReceived == 6);

    var viewer = await factory.ConnectAsync($"{Slug}/api/LiveData");
    await viewer.SendAsync("init"u8.ToArray(), WebSocketMessageType.Text, true, CancellationToken.None);

    using var cts = new CancellationTokenSource(5000);
    var types = new List<string>();
    while (types.Count < 6)
    {
      var json = JsonDocument.Parse((await ReceiveTextAsync(viewer, cts.Token))!).RootElement;
      string type = json.GetProperty("type").GetString()!;
      types.Add(type == "event_participant" ? "event" + json.GetProperty("data").GetProperty("n").GetInt32() : type);
    }

    // The current run first (it resets the list of finished participants in the web client), only the last 3 events
    Assert.Equal(["upstream", "currentracerun", "onstart", "event2", "event3", "event4"], types);
  }

  [Fact]
  public async Task Api_WithoutPublisher_ReturnsLastAnswerOrServiceUnavailable()
  {
    using var factory = new LiveServerFactory();
    string token = factory.Store.Create(Slug, "Kreismeisterschaft");
    var client = factory.CreateClient();

    var response = await client.GetAsync($"{Slug}/api/v0.1/races//resultlist");
    Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);

    Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"unknown/api/v0.1/races//resultlist")).StatusCode);
    Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Slug}/api/v0.1/races//something")).StatusCode);

    var publisher = await ConnectPublisherAsync(factory, token);
    var request = client.GetStringAsync($"{Slug}/api/v0.1/races//resultlist");
    var get = await publisher.ReceiveAsync("get");
    await publisher.RespondAsync(get.GetProperty("id").GetInt32(), """{"type":"raceresult"}""");
    await request;

    await publisher.Socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
    await WaitUntilAsync(() => !factory.Channel(Slug).PublisherConnected);

    // The last answer is better than nothing while the timing PC is offline
    Assert.Equal("""{"type":"raceresult"}""", await client.GetStringAsync($"{Slug}/api/v0.1/races//resultlist"));
  }

  [Fact]
  public async Task SecondPublisher_ReplacesFirst()
  {
    using var factory = new LiveServerFactory();
    string token = factory.Store.Create(Slug, "Kreismeisterschaft");
    var first = await ConnectPublisherAsync(factory, token);
    var second = await ConnectPublisherAsync(factory, token);

    using var cts = new CancellationTokenSource(5000);
    Assert.Null(await ReceiveTextAsync(first.Socket, cts.Token));
    Assert.Equal(EventChannel.CloseStatusReplaced, (int?)first.Socket.CloseStatus);
    Assert.True(factory.Channel(Slug).PublisherConnected);
  }

  [Fact]
  public async Task StaticFiles_OnlyForExistingEvents()
  {
    using var factory = new LiveServerFactory();
    factory.Store.Create(Slug, "Kreismeisterschaft");
    var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    var response = await client.GetAsync($"{Slug}/");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal("<html>viewer</html>", await response.Content.ReadAsStringAsync());
    Assert.Equal("noindex, nofollow", response.Headers.GetValues("X-Robots-Tag").Single());

    // Relative URLs of the web client require the trailing slash
    response = await client.GetAsync(Slug);
    Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    Assert.Equal($"/{Slug}/", response.Headers.Location!.OriginalString);

    Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("unknown/")).StatusCode);
    Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Slug}/../events.json")).StatusCode);
  }

  [Fact]
  public async Task MissingViewerFolder_IsCreated()
  {
    using var factory = new LiveServerFactory(createViewer: false);
    factory.Store.Create(Slug, "Kreismeisterschaft");

    Assert.True(Directory.Exists(factory.ViewerRoot));
    var response = await factory.CreateClient().GetAsync($"{Slug}/");
    Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    Assert.Contains("Web-Client fehlt", await response.Content.ReadAsStringAsync());
  }

  /// <summary>
  /// E.g. a restart with another data folder; the viewer shall see that the event is unknown, not just "404"
  /// </summary>
  [Fact]
  public async Task UnknownEvent_IsExplained()
  {
    using var factory = new LiveServerFactory();
    var response = await factory.CreateClient().GetAsync($"{Slug}/");
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    Assert.Contains($"\"{Slug}\" gibt es auf diesem Server nicht", await response.Content.ReadAsStringAsync());
  }

  [Fact]
  public async Task Admin_RequiresLogin()
  {
    using var factory = new LiveServerFactory();
    var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    var response = await client.GetAsync("admin");
    Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    Assert.StartsWith("http://localhost/admin/login", response.Headers.Location!.AbsoluteUri);

    Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("admin/login")).StatusCode);
  }

  [Fact]
  public async Task Admin_QrCodeAsPng()
  {
    using var factory = new LiveServerFactory();
    factory.Store.Create(Slug, "Kreismeisterschaft");
    var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    string url = $"admin/event/{Slug}?handler=QrPng";

    Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync(url)).StatusCode);

    string loginPage = await client.GetStringAsync("admin/login");
    string token = System.Text.RegularExpressions.Regex.Match(loginPage, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
    var login = await client.PostAsync("admin/login", new FormUrlEncodedContent(new Dictionary<string, string>
    {
      ["Password"] = "secret",
      ["__RequestVerificationToken"] = token
    }));
    Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);

    var response = await client.GetAsync(url);
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal("image/png", response.Content.Headers.ContentType!.MediaType);
    Assert.Contains($"QR-Code {Slug}.png", response.Content.Headers.ContentDisposition!.ToString());
    byte[] png = await response.Content.ReadAsByteArrayAsync();
    Assert.Equal(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }, png[..4]);
  }

  [Fact]
  public void CommandLine_ManagesEvents()
  {
    string dir = Path.Combine(Path.GetTempPath(), "rhlive-cli-" + Guid.NewGuid().ToString("N"));
    try
    {
      var store = new EventStore(dir);
      var output = new StringWriter();
      var error = new StringWriter();

      Assert.Equal(1, Cli.Run(["event", "create", Slug, "Kreismeisterschaft"], store, null, output, error));
      Assert.Contains("RHLive__PublicUrl", error.ToString());

      Assert.Equal(0, Cli.Run(["event", "create", Slug, "Kreis", "meisterschaft", "--url", "https://live.example.org/"], store, null, output, error));
      string key = output.ToString().Split('\n').Select(l => l.Trim()).Single(l => l.StartsWith("rhl1_"));

      var payload = JsonDocument.Parse(Convert.FromBase64String(Pad(key["rhl1_".Length..].Replace('-', '+').Replace('_', '/')))).RootElement;
      Assert.Equal("https://live.example.org/km2027/", payload.GetProperty("url").GetString());
      Assert.True(store.VerifyToken(Slug, payload.GetProperty("token").GetString()!));
      Assert.Equal("Kreis meisterschaft", store.Find(Slug)!.Name);

      Assert.Equal(1, Cli.Run(["event", "create", "Admin", "x", "--url", "https://live.example.org"], store, null, output, error));
      Assert.Equal(0, Cli.Run(["event", "delete", Slug], store, null, output, error));
      Assert.Null(new EventStore(dir).Find(Slug));
    }
    finally
    {
      Directory.Delete(dir, true);
    }

    static string Pad(string b64) => b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
  }
}
