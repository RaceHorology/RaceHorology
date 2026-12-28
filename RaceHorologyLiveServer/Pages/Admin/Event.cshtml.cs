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

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using QRCoder;

namespace RaceHorologyLiveServer.Pages.Admin;

public class EventModel(EventStore store, EventHub hub, IOptions<LiveServerOptions> options) : PageModel
{
  public const string NewTokenKey = "NewToken";

  public LiveEvent Event { get; private set; } = null!;
  public Uri ViewerUrl { get; private set; } = null!;
  public string QrCodeSvg { get; private set; } = "";
  public bool Online { get; private set; }
  public int Viewers { get; private set; }
  public DateTimeOffset? LastDataAt { get; private set; }

  /// <summary>Only set right after the key was generated</summary>
  public string? ConnectionKey { get; private set; }

  /// <summary>The address in the key is only reachable on the server itself (e.g. localhost)</summary>
  public bool AddressIsLocal => ViewerUrl.IsLoopback;

  public IActionResult OnGet(string slug)
  {
    var ev = store.Find(slug);
    if (ev == null)
      return NotFound();

    Event = ev;
    ViewerUrl = EventTokens.EventUrl(options.Value.BaseUrl(Request), ev.Slug);
    if (TempData[NewTokenKey] is string token)
      ConnectionKey = EventTokens.CreateConnectionKey(ViewerUrl, token);

    using var generator = new QRCodeGenerator();
    using var data = generator.CreateQrCode(ViewerUrl.AbsoluteUri, QRCodeGenerator.ECCLevel.Q);
    QrCodeSvg = new SvgQRCode(data).GetGraphic(4);

    var channel = hub.TryGet(ev.Slug);
    Online = channel?.PublisherConnected ?? false;
    Viewers = channel?.ViewerCount ?? 0;
    LastDataAt = channel?.LastDataAt;
    return Page();
  }

  /// <summary>
  /// The QR code of the viewer link as PNG download, e.g. for printing it on notices
  /// </summary>
  public IActionResult OnGetQrPng(string slug)
  {
    var ev = store.Find(slug);
    if (ev == null)
      return NotFound();

    var viewerUrl = EventTokens.EventUrl(options.Value.BaseUrl(Request), ev.Slug);
    using var generator = new QRCodeGenerator();
    using var data = generator.CreateQrCode(viewerUrl.AbsoluteUri, QRCodeGenerator.ECCLevel.Q);
    return File(new PngByteQRCode(data).GetGraphic(20), "image/png", $"QR-Code {ev.Slug}.png");
  }

  public async Task<IActionResult> OnPostRegenerateKeyAsync(string slug)
  {
    string? token = store.RegenerateToken(slug);
    if (token == null)
      return NotFound();

    await hub.DisconnectPublisherAsync(slug);
    TempData[NewTokenKey] = token;
    return RedirectToPage(new { slug });
  }

  public async Task<IActionResult> OnPostDeleteAsync(string slug)
  {
    if (!store.Delete(slug))
      return NotFound();

    await hub.RemoveAsync(slug);
    return RedirectToPage("/Admin/Index");
  }
}
