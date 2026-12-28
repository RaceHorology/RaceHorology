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
/// Command line for the event management, e.g. "docker compose exec relay rhlive event create km2027 Kreismeisterschaft"
/// </summary>
public static class Cli
{
  const string Usage = """
    Verwendung:
      rhlive event list
      rhlive event create <kurzbezeichnung> <name>
      rhlive event regenerate-key <kurzbezeichnung>
      rhlive event delete <kurzbezeichnung>

    Optionen:
      --url <url>   Öffentliche Adresse des Servers, z. B. https://live.example.org (Standard: RHLive__PublicUrl)
    """;

  public static bool IsCommandLine(string[] args) => args.Length > 0 && args[0] == "event";

  public static int Run(string[] args, EventStore store, string? publicUrl, TextWriter output, TextWriter error)
  {
    var rest = new List<string>();
    for (int i = 1; i < args.Length; i++)
    {
      if (args[i] == "--url" && i + 1 < args.Length)
        publicUrl = args[++i];
      else
        rest.Add(args[i]);
    }

    try
    {
      switch (rest.FirstOrDefault())
      {
        case "list" when rest.Count == 1:
          foreach (var ev in store.List())
            output.WriteLine($"{ev.Slug}\t{ev.Name}\t{ev.CreatedAt.LocalDateTime:g}");
          return 0;

        case "create" when rest.Count >= 3:
        {
          if (!CheckUrl(publicUrl, error))
            return 1;
          string slug = rest[1];
          string token = store.Create(slug, string.Join(' ', rest.Skip(2)));
          PrintKey(output, publicUrl!, slug, token);
          return 0;
        }

        case "regenerate-key" when rest.Count == 2:
        {
          if (!CheckUrl(publicUrl, error))
            return 1;
          string? token = store.RegenerateToken(rest[1]);
          if (token == null)
          {
            error.WriteLine($"Die Veranstaltung \"{rest[1]}\" gibt es nicht.");
            return 1;
          }
          PrintKey(output, publicUrl!, rest[1], token);
          output.WriteLine("Eine bestehende Verbindung bleibt bis zum nächsten Verbindungsaufbau bestehen.");
          return 0;
        }

        case "delete" when rest.Count == 2:
          if (!store.Delete(rest[1]))
          {
            error.WriteLine($"Die Veranstaltung \"{rest[1]}\" gibt es nicht.");
            return 1;
          }
          output.WriteLine($"Veranstaltung \"{rest[1]}\" gelöscht.");
          return 0;

        default:
          error.WriteLine(Usage);
          return 2;
      }
    }
    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
    {
      error.WriteLine(ex.Message);
      return 1;
    }
  }

  static bool CheckUrl(string? publicUrl, TextWriter error)
  {
    if (Uri.TryCreate(publicUrl, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
      return true;

    error.WriteLine("Die öffentliche Adresse ist nicht gesetzt: RHLive__PublicUrl setzen oder --url angeben.");
    return false;
  }

  static void PrintKey(TextWriter output, string publicUrl, string slug, string token)
  {
    var eventUrl = EventTokens.EventUrl(publicUrl, slug);
    output.WriteLine($"Zuschauer-Link:     {eventUrl}");
    output.WriteLine($"Verbindungsschlüssel (wird nur jetzt angezeigt):");
    output.WriteLine(EventTokens.CreateConnectionKey(eventUrl, token));
  }
}
