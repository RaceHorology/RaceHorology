# Race Horology Live – externer Live-Server

Der externe Live-Server nimmt dem Zeitnahme-PC die Last durch die Zuschauer ab. Race Horology baut **eine**
ausgehende Verbindung zum Server auf und sendet die Live-Daten der Veranstaltung. Beliebig viele Zuschauer rufen den
gewohnten Web-Client dann unter `https://<server>/<veranstaltung>/` vom Server ab. Listenanfragen der Zuschauer
beantwortet der Server aus seinem Zwischenspeicher und fragt Race Horology nur, wenn sich seit der letzten Antwort
etwas geändert hat (höchstens einmal je Liste und Sekunde).

## Betrieb mit Docker Compose

Voraussetzungen: ein Server mit Docker, eine Domain (z. B. `live.example.org`), deren DNS-Eintrag auf den Server
zeigt, und die Ports 80 und 443. [Caddy](https://caddyserver.com) holt das HTTPS-Zertifikat automatisch.

1. Den Ordner [`deploy/`](deploy) auf den Server kopieren.
2. Daneben eine Datei `.env` anlegen:

   ```ini
   RHLIVE_DOMAIN=live.example.org
   RHLIVE_ADMIN_PASSWORD=ein-langes-passwort
   ```

3. Starten: `docker compose up -d`

Aktualisieren: `docker compose pull && docker compose up -d`.

Die Veranstaltungen liegen im Volume `relay-data` (`/data/events.json`). Die Live-Daten selbst hält der Server nur im
Speicher; nach einem Neustart sendet Race Horology beim Neuverbinden automatisch alles neu.

## Veranstaltung anlegen

Jedes Rennen einer Veranstaltungsdatei (z. B. Riesenslalom und Slalom) wird als eigene Veranstaltung auf dem Server
angelegt und bekommt damit einen eigenen Zuschauer-Link und einen eigenen Verbindungsschlüssel.

**Admin-Oberfläche:** `https://<server>/admin` öffnen, mit `RHLIVE_ADMIN_PASSWORD` anmelden, Kurzbezeichnung
(Teil des Links, z. B. `km2027-rs`) und Namen eingeben. Die Seite zeigt den Zuschauer-Link mit QR-Code (auch als PNG
herunterladbar) und **einmalig** den Verbindungsschlüssel. Dort lassen sich auch neue Schlüssel erzeugen (der alte
wird ungültig) und Veranstaltungen löschen.

**Kommandozeile:**

```sh
docker compose exec relay rhlive event create km2027 Kreismeisterschaft 2027
docker compose exec relay rhlive event list
docker compose exec relay rhlive event regenerate-key km2027
docker compose exec relay rhlive event delete km2027
```

## In Race Horology

Veranstaltungsdatei öffnen, im Reiter des Rennens **Live Timing → Externer Live-Server** den Verbindungsschlüssel
einfügen, „Live-Daten senden“ anhaken und „Übernehmen“ klicken. Race Horology verbindet sich ab dann bei jedem
Öffnen dieser Datei automatisch. Der Status steht im Reiter und – für das ausgewählte Rennen – in der Statusleiste.
Im Reiter lässt sich auch der QR-Code des Zuschauer-Links als PNG speichern. Der Schlüssel wird verschlüsselt für den
Windows-Benutzer in der Datei gespeichert und muss auf einem anderen PC erneut eingefügt werden.

Die Live-Listen („Am Start“, „Im Lauf“, „Im Ziel“) zeigen den aktuellen Durchgang, solange das Rennen in Race Horology
ausgewählt ist, sonst den zuletzt aktiven Durchgang dieses Rennens.

Der eingebaute Webserver (Port 8081) bleibt für Geräte im lokalen Netz unverändert verfügbar.

## Adresse und Port

Der Verbindungsschlüssel enthält die Adresse, unter der Race Horology den Server erreicht; dieselbe Adresse ist der
Zuschauer-Link. Der Server nimmt dafür:

1. `RHLive__PublicUrl`, falls gesetzt (empfohlen),
2. sonst die Adresse, unter der die Admin-Oberfläche aufgerufen wurde. Wer `/admin` über `http://localhost:5000`
   öffnet, erzeugt also Schlüssel mit `localhost`, mit denen sich von anderen Rechnern niemand verbinden kann; die
   Admin-Seite weist darauf hin. Dann `RHLive__PublicUrl` setzen (oder `/admin` über die richtige Adresse aufrufen)
   und einen neuen Schlüssel erzeugen.

Der Server lauscht standardmäßig auf **allen Netzwerkschnittstellen an Port 5000** (`http://*:5000`), ist also auch
von anderen Rechnern erreichbar (unter Windows muss die Firewall den Port freigeben). Eine eigene Angabe hat Vorrang:
`--urls`, `ASPNETCORE_URLS` oder `ASPNETCORE_HTTP_PORTS` (das Docker-Image verwendet Port 8080).

- **Docker Compose:** `RHLIVE_DOMAIN` setzt die öffentliche Adresse (siehe oben).
- **Ohne Docker, z. B. auf einem Rechner im Vereinsnetz:**

  ```sh
  RHLive__AdminPassword=... RHLive__PublicUrl=http://192.168.1.10:5000 dotnet RaceHorologyLiveServer.dll
  ```

## Konfiguration

| Umgebungsvariable | Bedeutung | Standard |
|---|---|---|
| `RHLive__AdminPassword` | Passwort für `/admin`; ohne Passwort ist die Admin-Oberfläche deaktiviert | – |
| `RHLive__PublicUrl` | Öffentliche Adresse, z. B. `https://live.example.org`; wird in die Schlüssel geschrieben und von der Kommandozeile benötigt | Adresse, unter der `/admin` aufgerufen wurde (siehe „Adresse und Port“) |
| `RHLive__DataDir` | Datenverzeichnis | `/data` (Image) |
| `RHLive__ViewerRoot` | Verzeichnis des Web-Clients; wird angelegt, falls es fehlt (die Zuschauerseiten antworten dann mit 503) | `/app/viewer` (Image) |
| `RHLive__RequestTimeoutSeconds` | Wartezeit auf eine Antwort von Race Horology | `10` |
| `RHLive__MinRefreshIntervalMilliseconds` | Mindestabstand zweier Anfragen derselben Liste | `1000` |
| `RHLive__MaxRequestsPerSecond` | Höchstzahl der Anfragen pro Sekunde und Veranstaltung an Race Horology | `20` |
| `RHLive__TrustForwardedHeaders` | `true`, wenn der Server nur über einen Reverse-Proxy erreichbar ist (wertet `X-Forwarded-*` aus) | `false` (`true` in `deploy/docker-compose.yml`) |

Ohne Caddy: Der Container lauscht auf Port 8080 (HTTP). Ein anderer Reverse-Proxy muss WebSockets weiterleiten und
`X-Forwarded-For`/`-Proto`/`-Host` setzen; dazu `RHLive__TrustForwardedHeaders=true` setzen. Der Server vertraut diesen
Headern dann und darf nicht direkt erreichbar sein.

## Datenschutz

Die Zuschauerseiten sind ohne Anmeldung erreichbar, werden aber nirgends aufgelistet und sind für Suchmaschinen
gesperrt (`noindex`, `robots.txt`). Sie enthalten die Teilnehmerdaten der Listen (Name, Jahrgang, Verein, …).
Veranstaltungen nach dem Rennen löschen.

## Entwicklung

```sh
cd RaceHorologyWeb && npm ci && npm run build      # Web-Client nach RaceHorologyWeb/dist
cd RaceHorologyLiveServer
RHLive__AdminPassword=dev dotnet run                # http://localhost:5092/admin (launchSettings.json)
dotnet test ../RaceHorologyLiveServer.Tests
docker build -f RaceHorologyLiveServer/Dockerfile -t racehorology-liveserver .   # im Repository-Wurzelverzeichnis
```

Das Projekt gehört nicht zur x86-Solution `RaceHorology.sln`; die CI testet und baut es in einem eigenen Job.
