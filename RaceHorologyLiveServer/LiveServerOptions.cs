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

namespace RaceHorologyLiveServer;

/// <summary>
/// Configuration section "RHLive" (environment variables RHLive__DataDir, RHLive__AdminPassword, ...)
/// </summary>
public class LiveServerOptions
{
  public const string Section = "RHLive";

  /// <summary>Folder for events.json and the data protection keys; relative paths are relative to the content root</summary>
  public string DataDir { get; set; } = "data";

  /// <summary>Password for /admin; the admin area is disabled if empty</summary>
  public string? AdminPassword { get; set; }

  /// <summary>Public base URL, e.g. https://live.example.org; derived from the request if empty (required for the command line)</summary>
  public string? PublicUrl { get; set; }

  /// <summary>Folder with the built web client (RaceHorologyWeb/dist); relative paths are relative to the content root, created if missing</summary>
  public string ViewerRoot { get; set; } = "viewer";

  /// <summary>How long a viewer request waits for the answer of Race Horology</summary>
  public int RequestTimeoutSeconds { get; set; } = 10;

  /// <summary>Minimum interval between two requests of the same list to Race Horology</summary>
  public int MinRefreshIntervalMilliseconds { get; set; } = 1000;

  /// <summary>Maximum number of requests per second and event to Race Horology, for all lists and viewers together</summary>
  public int MaxRequestsPerSecond { get; set; } = 20;

  /// <summary>Trust the X-Forwarded-* headers; only enable it if the server is exclusively reachable through a reverse proxy</summary>
  public bool TrustForwardedHeaders { get; set; }

  public string ViewerRootPath(IHostEnvironment env) => Path.GetFullPath(Path.Combine(env.ContentRootPath, ViewerRoot));

  public string BaseUrl(HttpRequest request) =>
    !string.IsNullOrWhiteSpace(PublicUrl) ? PublicUrl.TrimEnd('/') : $"{request.Scheme}://{request.Host}{request.PathBase}";
}
