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

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RaceHorologyLiveServer;

public static class EventTokens
{
  public static string NewToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

  public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

  public static bool Verify(string token, string hash) =>
    CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash(token)), Encoding.ASCII.GetBytes(hash));

  public static Uri EventUrl(string publicBaseUrl, string slug) => new(publicBaseUrl.TrimEnd('/') + "/" + slug + "/");

  /// <summary>
  /// The key the user pastes into Race Horology; same format as LiveRelayConnectionKey in RaceHorologyLib:
  /// "rhl1_" + base64url(JSON {"url": "&lt;viewer URL of the event&gt;", "token": "&lt;secret&gt;"})
  /// </summary>
  public static string CreateConnectionKey(Uri eventUrl, string token)
  {
    var json = JsonSerializer.SerializeToUtf8Bytes(new { url = eventUrl.AbsoluteUri, token });
    return "rhl1_" + Base64Url.EncodeToString(json);
  }

  /// <summary>
  /// Compares two secrets in constant time
  /// </summary>
  public static bool SecretEquals(string expected, string actual) =>
    CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(expected)), SHA256.HashData(Encoding.UTF8.GetBytes(actual)));
}
