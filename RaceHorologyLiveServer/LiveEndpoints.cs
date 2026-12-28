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

using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

namespace RaceHorologyLiveServer;

/// <summary>
/// The endpoints for the viewers (web client of Race Horology below /&lt;event&gt;/) and for Race Horology (/&lt;event&gt;/api/publish)
/// </summary>
public static partial class LiveEndpoints
{
  [GeneratedRegex(@"^races/[0-9]{0,3}/((?:runs/[0-9]?/)?(startlist|nextstarters|resultlist|metadata))$", RegexOptions.CultureInvariant)]
  private static partial Regex ApiPathRegex();

  static readonly FileExtensionContentTypeProvider ContentTypes = new();

  public static void MapLiveEndpoints(this WebApplication app)
  {
    app.MapGet("/", () => Results.Content(
      "<!doctype html><html lang=\"de\"><head><meta charset=\"utf-8\"><title>Race Horology Live</title></head>" +
      "<body><h1>Race Horology Live</h1><p>Bitte den Link der Veranstaltung verwenden.</p></body></html>",
      "text/html; charset=utf-8"));
    app.MapGet("/robots.txt", () => Results.Text("User-agent: *\nDisallow: /\n"));
    app.MapGet("/healthz", () => Results.Text("ok"));

    app.Map("/{slug}/api/publish", PublishAsync);
    app.Map("/{slug}/api/LiveData", ViewerAsync);
    app.MapGet("/{slug}/api/v0.1/{**path}", ApiAsync);
    app.MapGet("/{slug}", (string slug, HttpContext context, EventStore store, IOptions<LiveServerOptions> options, IWebHostEnvironment env) =>
      // "/{slug}" also matches "/{slug}/"; the relative URLs of the web client require the trailing slash
      context.Request.Path.Value!.EndsWith('/')
        ? StaticFile(slug, null, context, store, options, env)
        : FindEvent(store, slug) == null
          ? EventNotFound(slug)
          : Results.Redirect(context.Request.PathBase + "/" + slug + "/" + context.Request.QueryString));
    app.MapGet("/{slug}/{**file}", StaticFile);
  }

  static IResult EventNotFound(string slug) =>
    Results.Text($"Die Veranstaltung \"{slug}\" gibt es auf diesem Server nicht.", "text/plain; charset=utf-8", Encoding.UTF8, StatusCodes.Status404NotFound);

  static LiveEvent? FindEvent(EventStore store, string slug)
  {
    slug = slug.ToLowerInvariant();
    return EventStore.IsValidSlug(slug) ? store.Find(slug) : null;
  }

  /// <summary>
  /// WebSocket of Race Horology, authorized with "Authorization: Bearer &lt;token&gt;"
  /// </summary>
  static async Task PublishAsync(string slug, HttpContext context, EventStore store, EventHub hub)
  {
    if (!context.WebSockets.IsWebSocketRequest)
    {
      context.Response.StatusCode = StatusCodes.Status400BadRequest;
      return;
    }

    var ev = FindEvent(store, slug);
    string auth = context.Request.Headers.Authorization.ToString();
    if (ev == null || !auth.StartsWith("Bearer ", StringComparison.Ordinal) || !EventTokens.Verify(auth["Bearer ".Length..].Trim(), ev.TokenHash))
    {
      // Unknown events are not distinguished from wrong keys
      context.Response.StatusCode = StatusCodes.Status401Unauthorized;
      return;
    }

    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    await hub.Get(ev.Slug).RunPublisherAsync(socket, context.RequestAborted);
  }

  static async Task ViewerAsync(string slug, HttpContext context, EventStore store, EventHub hub)
  {
    var ev = FindEvent(store, slug);
    if (ev == null)
    {
      context.Response.StatusCode = StatusCodes.Status404NotFound;
      return;
    }
    if (!context.WebSockets.IsWebSocketRequest)
    {
      context.Response.StatusCode = StatusCodes.Status400BadRequest;
      return;
    }

    using var socket = await context.WebSockets.AcceptWebSocketAsync(new WebSocketAcceptContext { DangerousEnableCompression = true });
    await hub.Get(ev.Slug).RunViewerAsync(socket, context.RequestAborted);
  }

  static async Task<IResult> ApiAsync(string slug, HttpContext context, EventStore store, EventHub hub)
  {
    // Taken from the raw path: the race number may be empty ("races//runs/...")
    const string prefix = "/api/v0.1/";
    string requestPath = context.Request.Path.Value ?? "";
    int start = requestPath.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
    string path = start >= 0 ? requestPath[(start + prefix.Length)..] : "";

    var ev = FindEvent(store, slug);
    string? normalized = NormalizeApiPath(path, context.Request.Query);
    if (ev == null || normalized == null)
      return Results.NotFound();

    var result = await hub.Get(ev.Slug).GetAsync(normalized);
    context.Response.Headers.CacheControl = "no-store";
    if (result.Status != StatusCodes.Status200OK)
      return Results.Text(result.Body, "text/plain; charset=utf-8", Encoding.UTF8, result.Status);
    return Results.Text(result.Body, "application/vnd.api+json; charset=utf-8", Encoding.UTF8);
  }

  /// <summary>
  /// Accepts only the requests of the web client, in a canonical form (the key of the cache)
  /// </summary>
  /// <returns>e.g. /api/v0.1/races//runs/0/startlist?groupby=class; null if the request is not supported</returns>
  public static string? NormalizeApiPath(string path, IQueryCollection query)
  {
    var match = ApiPathRegex().Match(path);
    if (!match.Success)
      return null;

    // Without the race number, which Race Horology ignores (one link per race); otherwise each number would be a list of its own
    var normalized = new StringBuilder("/api/v0.1/races//").Append(match.Groups[1].Value);
    var parameters = new List<string>();

    string groupBy = query["groupby"].ToString().ToLowerInvariant();
    if (groupBy is "class" or "group" or "sex")
      parameters.Add("groupby=" + groupBy);

    if (match.Groups[2].Value == "nextstarters" && int.TryParse(query["limit"], out int limit) && limit is 3 or 5 or 10 or 20)
      parameters.Add("limit=" + limit);

    if (parameters.Count > 0)
      normalized.Append('?').AppendJoin('&', parameters);
    return normalized.ToString();
  }

  static IResult StaticFile(string slug, string? file, HttpContext context, EventStore store, IOptions<LiveServerOptions> options, IWebHostEnvironment env)
  {
    if (FindEvent(store, slug) == null)
      return EventNotFound(slug);

    if (string.IsNullOrEmpty(file))
      file = "index.html";

    // PhysicalFileProvider does not leave the root folder
    using var provider = new PhysicalFileProvider(options.Value.ViewerRootPath(env));
    var info = provider.GetFileInfo(file);
    if (!info.Exists || info.IsDirectory || info.PhysicalPath == null)
    {
      // The folder is logged at startup; viewers only get a hint
      return file == "index.html"
        ? Results.Text("Der Web-Client fehlt auf dem Server (siehe Protokoll des Servers).", "text/plain; charset=utf-8", Encoding.UTF8, StatusCodes.Status503ServiceUnavailable)
        : Results.NotFound();
    }

    // The assets have content hashes in their names
    context.Response.Headers.CacheControl = file.StartsWith("assets/", StringComparison.Ordinal)
      ? "public, max-age=31536000, immutable"
      : "no-cache";

    if (!ContentTypes.TryGetContentType(info.PhysicalPath, out var contentType))
      contentType = "application/octet-stream";
    return Results.File(info.PhysicalPath, contentType, enableRangeProcessing: false);
  }
}
