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

namespace RaceHorologyLiveServer.Pages.Admin;

public class IndexModel(EventStore store, EventHub hub) : PageModel
{
  public record Row(LiveEvent Event, bool Online, int Viewers, DateTimeOffset? LastDataAt);

  public List<Row> Events { get; private set; } = [];

  [BindProperty]
  public string Slug { get; set; } = "";

  [BindProperty]
  public string Name { get; set; } = "";

  public string? Error { get; private set; }

  public void OnGet() => Load();

  public IActionResult OnPost()
  {
    string slug = Slug.Trim().ToLowerInvariant();
    try
    {
      string token = store.Create(slug, Name);
      TempData[EventModel.NewTokenKey] = token;
      return RedirectToPage("/Admin/Event", new { slug });
    }
    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
    {
      Error = ex.Message;
      Load();
      return Page();
    }
  }

  void Load()
  {
    Events = store.List().Select(e =>
    {
      var channel = hub.TryGet(e.Slug);
      return new Row(e, channel?.PublisherConnected ?? false, channel?.ViewerCount ?? 0, channel?.LastDataAt);
    }).ToList();
  }
}
