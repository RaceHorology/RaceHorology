# Build from the repository root (the image also contains the web client RaceHorologyWeb):
#   docker build -f RaceHorologyLiveServer/Dockerfile -t racehorology-liveserver .

FROM node:24-alpine AS web
WORKDIR /src/RaceHorologyWeb
COPY RaceHorologyWeb/package.json RaceHorologyWeb/package-lock.json ./
RUN npm ci
COPY RaceHorologyWeb/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY RaceHorologyLiveServer/RaceHorologyLiveServer.csproj RaceHorologyLiveServer/
RUN dotnet restore RaceHorologyLiveServer/RaceHorologyLiveServer.csproj
COPY RaceHorologyLiveServer/ RaceHorologyLiveServer/
RUN dotnet publish RaceHorologyLiveServer/RaceHorologyLiveServer.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
COPY --from=web /src/RaceHorologyWeb/dist ./viewer

# "rhlive event ..." manages the events, e.g. docker compose exec relay rhlive event list
RUN printf '#!/bin/sh\nexec dotnet /app/RaceHorologyLiveServer.dll "$@"\n' > /usr/local/bin/rhlive \
 && chmod +x /usr/local/bin/rhlive \
 && mkdir /data && chown $APP_UID /data

ENV ASPNETCORE_HTTP_PORTS=8080 \
    RHLive__DataDir=/data \
    RHLive__ViewerRoot=/app/viewer
VOLUME /data
EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "RaceHorologyLiveServer.dll"]
