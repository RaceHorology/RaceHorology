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

using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Options;

namespace RaceHorologyLiveServer;

public record ApiResult(int Status, string Body)
{
  public static readonly ApiResult Offline = new(StatusCodes.Status503ServiceUnavailable, "Die Zeitnahme ist derzeit nicht verbunden.");
  public static readonly ApiResult Timeout = new(StatusCodes.Status504GatewayTimeout, "Die Zeitnahme hat nicht rechtzeitig geantwortet.");
  public static readonly ApiResult Busy = new(StatusCodes.Status503ServiceUnavailable, "Der Live-Server ist derzeit ausgelastet.");

  /// <summary>An older answer, because Race Horology could not be asked; not cached</summary>
  public bool Stale { get; init; }
}

/// <summary>
/// The live channels of all events
/// </summary>
public class EventHub(IOptions<LiveServerOptions> options, ILogger<EventHub> logger)
{
  readonly ConcurrentDictionary<string, EventChannel> _channels = new();

  public EventChannel Get(string slug) => _channels.GetOrAdd(slug, s => new EventChannel(s, options.Value, logger));

  public EventChannel? TryGet(string slug) => _channels.TryGetValue(slug, out var c) ? c : null;

  /// <summary>
  /// Disconnects Race Horology, e.g. after a new key was generated
  /// </summary>
  public Task DisconnectPublisherAsync(string slug) => TryGet(slug)?.DisconnectPublisherAsync() ?? Task.CompletedTask;

  /// <summary>
  /// Disconnects everybody, e.g. after the event was deleted
  /// </summary>
  public async Task RemoveAsync(string slug)
  {
    if (_channels.TryRemove(slug, out var channel))
      await channel.CloseAllAsync();
  }

  public async Task ReportViewersAsync()
  {
    foreach (var channel in _channels.Values)
      await channel.ReportViewersAsync();
  }
}


/// <summary>
/// One event: the connection of Race Horology (publisher), the viewers, the last live messages and the cached lists.
/// </summary>
/// <remarks>
/// The protocol with Race Horology is described at LiveRelayClient in RaceHorologyLib.
/// </remarks>
public class EventChannel(string slug, LiveServerOptions options, ILogger logger)
{
  public const int CloseStatusReplaced = 4000;
  public const int CloseStatusUnauthorized = 4001;

  const int MaxPublisherMessageSize = 8 * 1024 * 1024;
  const int MaxDecompressedSize = 32 * 1024 * 1024;
  const int MaxViewerMessageSize = 4 * 1024;
  const int MaxCacheEntries = 256;
  const int RecentParticipantEvents = 3;

  sealed class Publisher(WebSocket socket)
  {
    readonly SemaphoreSlim _sendLock = new(1, 1);
    public WebSocket Socket { get; } = socket;

    public async Task SendAsync(string text)
    {
      await _sendLock.WaitAsync();
      try
      {
        await Socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None);
      }
      finally
      {
        _sendLock.Release();
      }
    }

    public async Task CloseAsync(int status, string description)
    {
      await _sendLock.WaitAsync();
      try
      {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await Socket.CloseOutputAsync((WebSocketCloseStatus)status, description, timeout.Token);
      }
      catch (Exception)
      {
        Socket.Abort();
      }
      finally
      {
        _sendLock.Release();
      }
    }
  }

  sealed class Viewer(WebSocket socket)
  {
    // A slow viewer misses old messages instead of slowing down everybody
    readonly Channel<string> _outbox = Channel.CreateBounded<string>(new BoundedChannelOptions(64) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
    public WebSocket Socket { get; } = socket;

    public void Post(string message) => _outbox.Writer.TryWrite(message);

    public void Complete() => _outbox.Writer.TryComplete();

    public async Task SendLoopAsync(CancellationToken ct)
    {
      await foreach (var message in _outbox.Reader.ReadAllAsync(ct))
        await Socket.SendAsync(Encoding.UTF8.GetBytes(message), WebSocketMessageType.Text, true, ct);
    }
  }

  sealed record CacheEntry(long Generation, DateTimeOffset StartedAt, Task<ApiResult> Result);

  readonly Lock _lock = new();
  Publisher? _publisher;
  readonly HashSet<Viewer> _viewers = [];
  readonly Dictionary<string, string> _state = [];
  readonly List<string> _recentEvents = [];
  readonly Dictionary<string, CacheEntry> _cache = [];
  readonly Dictionary<string, ApiResult> _lastGood = [];
  readonly ConcurrentDictionary<int, TaskCompletionSource<ApiResult>> _pending = new();
  long _generation;
  int _nextRequestId;
  long _requestWindowStart;
  int _requestsInWindow;
  int _liveMessages;
  int _reportedViewers = -1;

  public string Slug => slug;

  public bool PublisherConnected { get { lock (_lock) return _publisher != null; } }

  public int ViewerCount { get { lock (_lock) return _viewers.Count; } }

  public DateTimeOffset? LastDataAt { get; private set; }

  /// <summary>
  /// Number of requests forwarded to Race Horology (for monitoring and tests)
  /// </summary>
  public int ForwardedRequests => Volatile.Read(ref _nextRequestId);

  /// <summary>
  /// Number of live messages received from Race Horology (for monitoring and tests)
  /// </summary>
  public int LiveMessagesReceived => Volatile.Read(ref _liveMessages);


  public async Task RunPublisherAsync(WebSocket socket, CancellationToken ct)
  {
    var publisher = new Publisher(socket);
    Publisher? previous;
    lock (_lock)
    {
      previous = _publisher;
      _publisher = publisher;
      // Race Horology sends the current state right after connecting, possibly of another file
      _state.Clear();
      _recentEvents.Clear();
      _cache.Clear();
      _lastGood.Clear();
      _generation++;
      _reportedViewers = -1;
    }

    if (previous != null)
    {
      logger.LogInformation("{Slug}: publisher replaced by a new connection", slug);
      await previous.CloseAsync(CloseStatusReplaced, "replaced");
    }
    logger.LogInformation("{Slug}: publisher connected", slug);
    Broadcast(UpstreamMessage(true));

    try
    {
      await ReceivePublisherAsync(publisher, ct);
    }
    catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or InvalidDataException)
    {
      logger.LogInformation("{Slug}: publisher connection lost: {Message}", slug, ex.Message);
    }
    finally
    {
      bool wasCurrent;
      lock (_lock)
      {
        wasCurrent = _publisher == publisher;
        if (wasCurrent)
          _publisher = null;
      }

      if (wasCurrent)
      {
        FailPendingRequests();
        Broadcast(UpstreamMessage(false));
        logger.LogInformation("{Slug}: publisher disconnected", slug);
      }
    }
  }

  async Task ReceivePublisherAsync(Publisher publisher, CancellationToken ct)
  {
    var socket = publisher.Socket;
    var buffer = new byte[64 * 1024];
    using var message = new MemoryStream();

    while (socket.State == WebSocketState.Open)
    {
      message.SetLength(0);
      ValueWebSocketReceiveResult result;
      do
      {
        result = await socket.ReceiveAsync(buffer.AsMemory(), ct);
        if (result.MessageType == WebSocketMessageType.Close)
        {
          if (socket.State == WebSocketState.CloseReceived)
            await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
          return;
        }
        message.Write(buffer, 0, result.Count);
        if (message.Length > MaxPublisherMessageSize)
          throw new InvalidDataException("message too large");
      } while (!result.EndOfMessage);

      byte[] json = result.MessageType == WebSocketMessageType.Binary
        ? Decompress(message.GetBuffer().AsSpan(0, (int)message.Length))
        : message.ToArray();

      HandlePublisherMessage(json);
    }
  }

  static byte[] Decompress(ReadOnlySpan<byte> data)
  {
    using var gzip = new GZipStream(new MemoryStream(data.ToArray()), CompressionMode.Decompress);
    using var output = new MemoryStream();
    var buffer = new byte[64 * 1024];
    int read;
    while ((read = gzip.Read(buffer)) > 0)
    {
      output.Write(buffer, 0, read);
      if (output.Length > MaxDecompressedSize)
        throw new InvalidDataException("message too large");
    }
    return output.ToArray();
  }

  void HandlePublisherMessage(byte[] json)
  {
    JsonDocument doc;
    try
    {
      doc = JsonDocument.Parse(json);
    }
    catch (JsonException)
    {
      logger.LogWarning("{Slug}: invalid message from publisher", slug);
      return;
    }

    using (doc)
    {
      var root = doc.RootElement;
      if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("op", out var op))
        return;

      switch (op.GetString())
      {
        case "live":
          if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
          {
            string type = data.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString()! : "";
            OnLiveMessage(type, data.GetRawText());
          }
          break;

        case "response":
          if (root.TryGetProperty("id", out var id) && id.TryGetInt32(out int requestId) && _pending.TryRemove(requestId, out var tcs))
          {
            if (root.TryGetProperty("body", out var body) && body.ValueKind == JsonValueKind.String)
              tcs.TrySetResult(new ApiResult(StatusCodes.Status200OK, body.GetString()!));
            else
              tcs.TrySetResult(new ApiResult(StatusCodes.Status502BadGateway, "Die Zeitnahme konnte die Liste nicht erstellen."));
          }
          break;
      }
    }
  }

  void OnLiveMessage(string type, string json)
  {
    lock (_lock)
    {
      if (type == "event_participant")
      {
        _recentEvents.Add(json);
        if (_recentEvents.Count > RecentParticipantEvents)
          _recentEvents.RemoveAt(0);
      }
      else
      {
        // A new run resets the list of participants who just finished (as in the web client)
        if (type == "currentracerun")
          _recentEvents.Clear();
        _state[type] = json;
      }

      // Any change may affect the lists; they are requested again on demand
      _generation++;
      _liveMessages++;
      LastDataAt = DateTimeOffset.UtcNow;
    }

    Broadcast(json);
  }

  /// <summary>
  /// The messages a viewer needs to show the current state (sent on "init")
  /// </summary>
  List<string> Snapshot()
  {
    lock (_lock)
    {
      var messages = new List<string> { UpstreamMessage(_publisher != null) };
      if (_state.TryGetValue("currentracerun", out var current))
        messages.Add(current);
      messages.AddRange(_state.Where(kv => kv.Key != "currentracerun").OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Value));
      messages.AddRange(_recentEvents);
      return messages;
    }
  }

  static string UpstreamMessage(bool connected) => connected ? """{"type":"upstream","connected":true}""" : """{"type":"upstream","connected":false}""";

  void Broadcast(string message)
  {
    Viewer[] viewers;
    lock (_lock)
      viewers = [.. _viewers];
    foreach (var viewer in viewers)
      viewer.Post(message);
  }


  public async Task RunViewerAsync(WebSocket socket, CancellationToken ct)
  {
    var viewer = new Viewer(socket);
    lock (_lock)
      _viewers.Add(viewer);

    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    var sendTask = viewer.SendLoopAsync(cts.Token);
    try
    {
      var buffer = new byte[MaxViewerMessageSize];
      while (socket.State == WebSocketState.Open)
      {
        var result = await socket.ReceiveAsync(buffer.AsMemory(), ct);
        if (result.MessageType == WebSocketMessageType.Close)
          break;

        // Like the built-in server of Race Horology: any message requests the current state
        if (result.EndOfMessage)
          foreach (var message in Snapshot())
            viewer.Post(message);
      }
    }
    catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
    {
    }
    finally
    {
      lock (_lock)
        _viewers.Remove(viewer);
      viewer.Complete();
      cts.Cancel();
      try { await sendTask; } catch (Exception) { }
      if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
      {
        try { await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None); } catch (Exception) { }
      }
    }
  }


  /// <summary>
  /// Answers a REST request of a viewer. Requests of the same list are combined and answered from the cache until
  /// the next live message arrives; the same list is requested from Race Horology at most once per interval.
  /// </summary>
  /// <param name="path">The normalized path including query, e.g. /api/v0.1/races//runs/0/startlist?groupby=class</param>
  public Task<ApiResult> GetAsync(string path)
  {
    lock (_lock)
    {
      if (_publisher == null)
        return Task.FromResult(_lastGood.GetValueOrDefault(path) ?? ApiResult.Offline);

      _cache.TryGetValue(path, out var entry);
      if (entry != null && entry.Generation == _generation && !(entry.Result.IsCompleted && (entry.Result.Result.Status != StatusCodes.Status200OK || entry.Result.Result.Stale)))
        return entry.Result;

      var now = DateTimeOffset.UtcNow;
      if (entry != null && entry.StartedAt > now)
      {
        // Not requested yet, so its answer will include the latest changes
        _cache[path] = entry with { Generation = _generation };
        return entry.Result;
      }

      var delay = TimeSpan.Zero;
      if (entry != null)
      {
        var next = entry.StartedAt + TimeSpan.FromMilliseconds(options.MinRefreshIntervalMilliseconds);
        if (next > now)
          delay = next - now;
      }

      if (_cache.Count >= MaxCacheEntries)
        _cache.Clear();

      var result = FetchAsync(path, delay);
      _cache[path] = new CacheEntry(_generation, now + delay, result);
      return result;
    }
  }

  async Task<ApiResult> FetchAsync(string path, TimeSpan delay)
  {
    if (delay > TimeSpan.Zero)
      await Task.Delay(delay);

    Publisher? publisher;
    int id;
    lock (_lock)
    {
      publisher = _publisher;
      if (publisher == null)
        return LastGoodOr(path, ApiResult.Offline);
      if (!TryCountRequest())
        return LastGoodOr(path, ApiResult.Busy);
      id = Interlocked.Increment(ref _nextRequestId);
    }

    var tcs = new TaskCompletionSource<ApiResult>(TaskCreationOptions.RunContinuationsAsynchronously);
    _pending[id] = tcs;
    try
    {
      await publisher.SendAsync(JsonSerializer.Serialize(new { op = "get", id, path }));
      var result = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(options.RequestTimeoutSeconds));
      if (result.Status == StatusCodes.Status200OK)
      {
        lock (_lock)
          _lastGood[path] = result;
      }
      // Disconnected while waiting
      return result == ApiResult.Offline ? LastGoodOr(path, result) : result;
    }
    catch (TimeoutException)
    {
      return LastGoodOr(path, ApiResult.Timeout);
    }
    catch (Exception ex) when (IsSendFailure(ex))
    {
      return LastGoodOr(path, ApiResult.Offline);
    }
    finally
    {
      _pending.TryRemove(id, out _);
    }
  }

  ApiResult LastGoodOr(string path, ApiResult error)
  {
    lock (_lock)
      return _lastGood.TryGetValue(path, out var result) ? result with { Stale = true } : error;
  }

  /// <summary>
  /// Limits the requests to Race Horology, whatever the viewers ask for; call within the lock
  /// </summary>
  bool TryCountRequest()
  {
    long now = Environment.TickCount64;
    if (now - _requestWindowStart >= 1000)
    {
      _requestWindowStart = now;
      _requestsInWindow = 0;
    }
    return ++_requestsInWindow <= options.MaxRequestsPerSecond;
  }

  // An aborted socket may also end a pending SendAsync() with an OperationCanceledException
  static bool IsSendFailure(Exception ex) =>
    ex is WebSocketException or ObjectDisposedException or InvalidOperationException or OperationCanceledException or IOException;

  void FailPendingRequests()
  {
    foreach (var id in _pending.Keys)
      if (_pending.TryRemove(id, out var tcs))
        tcs.TrySetResult(ApiResult.Offline);
  }


  public async Task ReportViewersAsync()
  {
    Publisher? publisher;
    int viewers;
    lock (_lock)
    {
      publisher = _publisher;
      viewers = _viewers.Count;
      if (publisher == null || viewers == _reportedViewers)
        return;
      _reportedViewers = viewers;
    }

    try
    {
      await publisher.SendAsync(JsonSerializer.Serialize(new { op = "stats", viewers }));
    }
    catch (Exception ex) when (IsSendFailure(ex))
    {
    }
  }

  public async Task DisconnectPublisherAsync()
  {
    Publisher? publisher;
    lock (_lock)
      publisher = _publisher;
    if (publisher != null)
      await publisher.CloseAsync(CloseStatusUnauthorized, "key revoked");
  }

  public async Task CloseAllAsync()
  {
    await DisconnectPublisherAsync();
    Viewer[] viewers;
    lock (_lock)
      viewers = [.. _viewers];
    foreach (var viewer in viewers)
      viewer.Socket.Abort();
  }
}


/// <summary>
/// Tells Race Horology how many viewers are connected
/// </summary>
public class ViewerStatsService(EventHub hub, ILogger<ViewerStatsService> logger) : BackgroundService
{
  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
    while (await timer.WaitForNextTickAsync(stoppingToken))
    {
      try
      {
        await hub.ReportViewersAsync();
      }
      catch (Exception ex)
      {
        // An unhandled exception would stop the whole server
        logger.LogWarning(ex, "Reporting the number of viewers failed");
      }
    }
  }
}
