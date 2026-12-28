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

using System.Text.Json;
using System.Text.RegularExpressions;

namespace RaceHorologyLiveServer;

public record LiveEvent(string Slug, string Name, string TokenHash, DateTimeOffset CreatedAt);

/// <summary>
/// The events, stored in &lt;DataDir&gt;/events.json. Changes by another process (the command line) are picked up
/// on the next access.
/// </summary>
public partial class EventStore
{
  static readonly HashSet<string> ReservedSlugs = ["admin", "api", "assets", "healthz", "static"];
  static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

  readonly string _file;
  readonly Lock _lock = new();
  List<LiveEvent> _events = [];
  DateTime _loadedWriteTime = DateTime.MinValue;

  public EventStore(string dataDir)
  {
    Directory.CreateDirectory(dataDir);
    _file = Path.Combine(dataDir, "events.json");
  }

  [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{0,38}[a-z0-9])?$")]
  private static partial Regex SlugRegex();

  /// <summary>
  /// Lower case letters, digits and hyphens, at most 40 characters
  /// </summary>
  public static bool IsValidSlug(string slug) => SlugRegex().IsMatch(slug) && !ReservedSlugs.Contains(slug);

  public IReadOnlyList<LiveEvent> List()
  {
    lock (_lock)
    {
      Reload();
      return _events.OrderBy(e => e.Slug, StringComparer.Ordinal).ToList();
    }
  }

  public LiveEvent? Find(string slug)
  {
    lock (_lock)
    {
      Reload();
      return _events.FirstOrDefault(e => e.Slug == slug);
    }
  }

  /// <returns>The token (only known now, just the hash is stored)</returns>
  public string Create(string slug, string name)
  {
    if (!IsValidSlug(slug))
      throw new ArgumentException($"Ungültige Kurzbezeichnung \"{slug}\": nur Kleinbuchstaben, Ziffern und Bindestriche (höchstens 40 Zeichen).");
    if (string.IsNullOrWhiteSpace(name))
      throw new ArgumentException("Der Name darf nicht leer sein.");

    lock (_lock)
    {
      Reload();
      if (_events.Any(e => e.Slug == slug))
        throw new InvalidOperationException($"Die Veranstaltung \"{slug}\" gibt es bereits.");

      string token = EventTokens.NewToken();
      _events.Add(new LiveEvent(slug, name.Trim(), EventTokens.Hash(token), DateTimeOffset.UtcNow));
      Save();
      return token;
    }
  }

  /// <returns>The new token; null if the event does not exist</returns>
  public string? RegenerateToken(string slug)
  {
    lock (_lock)
    {
      Reload();
      int i = _events.FindIndex(e => e.Slug == slug);
      if (i < 0)
        return null;

      string token = EventTokens.NewToken();
      _events[i] = _events[i] with { TokenHash = EventTokens.Hash(token) };
      Save();
      return token;
    }
  }

  public bool Delete(string slug)
  {
    lock (_lock)
    {
      Reload();
      if (_events.RemoveAll(e => e.Slug == slug) == 0)
        return false;
      Save();
      return true;
    }
  }

  public bool VerifyToken(string slug, string token)
  {
    var ev = Find(slug);
    return ev != null && EventTokens.Verify(token, ev.TokenHash);
  }

  void Reload()
  {
    var writeTime = File.Exists(_file) ? File.GetLastWriteTimeUtc(_file) : DateTime.MinValue;
    if (writeTime == _loadedWriteTime)
      return;

    _events = writeTime == DateTime.MinValue
      ? []
      : JsonSerializer.Deserialize<List<LiveEvent>>(File.ReadAllText(_file), JsonOptions) ?? [];
    _loadedWriteTime = writeTime;
  }

  void Save()
  {
    string tmp = _file + ".tmp";
    File.WriteAllText(tmp, JsonSerializer.Serialize(_events, JsonOptions));
    File.Move(tmp, _file, overwrite: true);
    _loadedWriteTime = File.GetLastWriteTimeUtc(_file);
  }
}
