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

using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using RaceHorologyLiveServer;

bool commandLine = Cli.IsCommandLine(args);
var builder = WebApplication.CreateBuilder(commandLine ? [] : args);

builder.Services.AddOptions<LiveServerOptions>().Bind(builder.Configuration.GetSection(LiveServerOptions.Section));

if (commandLine)
{
  var options = builder.Configuration.GetSection(LiveServerOptions.Section).Get<LiveServerOptions>() ?? new LiveServerOptions();
  var store = new EventStore(ResolveDataDir(options, builder.Environment));
  return Cli.Run(args, store, options.PublicUrl, Console.Out, Console.Error);
}

// Reachable from other computers by default (ASP.NET Core would only listen on localhost:5000); an explicit
// configuration (ASPNETCORE_URLS, --urls, ASPNETCORE_HTTP_PORTS as in the Docker image, Kestrel endpoints) wins
if (string.IsNullOrEmpty(builder.Configuration["urls"])
  && string.IsNullOrEmpty(builder.Configuration["http_ports"])
  && string.IsNullOrEmpty(builder.Configuration["https_ports"])
  && !builder.Configuration.GetSection("Kestrel:Endpoints").Exists())
  builder.WebHost.UseUrls("http://*:5000");

builder.Services.AddSingleton(sp => new EventStore(ResolveDataDir(sp.GetRequiredService<IOptions<LiveServerOptions>>().Value, sp.GetRequiredService<IWebHostEnvironment>())));
builder.Services.AddSingleton<EventHub>();
builder.Services.AddHostedService<ViewerStatsService>();

builder.Services.AddRazorPages(o =>
{
  o.Conventions.AuthorizeFolder("/Admin");
  o.Conventions.AllowAnonymousToPage("/Admin/Login");
});
builder.Services.Configure<RouteOptions>(o => o.LowercaseUrls = true);
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
  .AddCookie(o =>
  {
    o.LoginPath = "/admin/login";
    o.Cookie.Name = "rhlive_admin";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.ExpireTimeSpan = TimeSpan.FromHours(12);
    o.SlidingExpiration = true;
  });
builder.Services.AddAuthorization();

// Keeps the admin login valid across restarts
builder.Services.AddDataProtection().SetApplicationName("RaceHorologyLiveServer");
builder.Services.AddOptions<KeyManagementOptions>()
  .Configure<IOptions<LiveServerOptions>, IWebHostEnvironment, ILoggerFactory>((o, live, env, loggerFactory) =>
    o.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(Path.Combine(ResolveDataDir(live.Value, env), "keys")), loggerFactory));

// Behind a reverse proxy (Caddy) that terminates HTTPS; only used with TrustForwardedHeaders
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
  o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
  o.KnownIPNetworks.Clear();
  o.KnownProxies.Clear();
});

builder.Services.AddRateLimiter(o =>
{
  o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
  o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    HttpMethods.IsPost(context.Request.Method) && context.Request.Path.StartsWithSegments("/admin/login", StringComparison.OrdinalIgnoreCase)
      ? RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "",
          _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) })
      : RateLimitPartition.GetNoLimiter(""));
});

var app = builder.Build();

{
  var options = app.Services.GetRequiredService<IOptions<LiveServerOptions>>().Value;
  var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("RaceHorologyLiveServer");
  string viewerRoot = options.ViewerRootPath(app.Environment);

  // Like the data folder; without the web client the viewer pages answer 503 instead of failing
  Directory.CreateDirectory(viewerRoot);

  // Most problems after a restart are other folders than before (e.g. environment variables not set in a new shell)
  string dataDir = ResolveDataDir(options, app.Environment);
  logger.LogInformation("Data folder: {DataDir} ({Count} events)", dataDir, app.Services.GetRequiredService<EventStore>().List().Count);
  logger.LogInformation("Web client folder: {ViewerRoot}", viewerRoot);
  if (!File.Exists(Path.Combine(viewerRoot, "index.html")))
    logger.LogError("The web client is missing: {ViewerRoot} has no index.html (RHLive__ViewerRoot); the viewer pages answer 503", viewerRoot);
  if (string.IsNullOrEmpty(options.AdminPassword))
    logger.LogWarning("The admin area is disabled; set RHLive__AdminPassword to enable it");
}

// Without a proxy, everybody could send these headers, e.g. to get around the limit of login attempts
if (app.Services.GetRequiredService<IOptions<LiveServerOptions>>().Value.TrustForwardedHeaders)
  app.UseForwardedHeaders();
app.Use((context, next) =>
{
  // Names of the participants shall not show up in search engines
  context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
  return next(context);
});
// The timeout detects connections that were lost without being closed, e.g. a timing PC without network
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(15), KeepAliveTimeout = TimeSpan.FromSeconds(15) });
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();
app.MapLiveEndpoints();

app.Run();
return 0;


static string ResolveDataDir(LiveServerOptions options, IHostEnvironment env) =>
  Path.GetFullPath(Path.Combine(env.ContentRootPath, options.DataDir));


public partial class Program;
