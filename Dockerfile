# NZBstreamer: Native AOT-server + gebouwde webclient + hulpprogramma's (7-Zip, par2, ffmpeg) in één image.
#   docker build -t nzbstreamer .
#   docker run -d -p 127.0.0.1:8100:8100 -e TrustLoopbackProxy=true -v nzbstreamer-data:/data nzbstreamer
#   → http://localhost:8100 (poort lokaal houden zolang aanmelden uitstaat)

FROM node:24-bookworm-slim AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
RUN apt-get update && apt-get install -y --no-install-recommends clang zlib1g-dev && rm -rf /var/lib/apt/lists/*
WORKDIR /src
COPY Directory.Build.props NZBstreamer.slnx ./
COPY src/ src/
RUN dotnet publish src/NZBstreamer.Server -c Release -o /app

# Niet "chiseled": de server roept 7z, par2 en ffmpeg aan als los proces.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble
RUN apt-get update && apt-get install -y --no-install-recommends 7zip par2 ffmpeg && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/ ./
COPY --from=web /web/dist ./wwwroot
ENV Data=/data
RUN mkdir -p /data && chown app:app /data
VOLUME /data
EXPOSE 8100
USER app
ENTRYPOINT ["/app/nzbstreamer", "--urls", "http://0.0.0.0:8100"]
