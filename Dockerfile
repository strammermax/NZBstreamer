# NZBstreamer: Native AOT-build, klein runtime-image (geen .NET-runtime nodig)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
RUN apt-get update && apt-get install -y --no-install-recommends clang zlib1g-dev && rm -rf /var/lib/apt/lists/*
WORKDIR /src
COPY Directory.Build.props NZBstreamer.slnx ./
COPY src/ src/
RUN dotnet publish src/NZBstreamer.Server -c Release -o /app

FROM mcr.microsoft.com/dotnet/runtime-deps:10.0-noble-chiseled
WORKDIR /app
COPY --from=build /app/nzbstreamer /app/appsettings.json ./
ENV Data=/data
VOLUME /data
EXPOSE 8100
USER app
ENTRYPOINT ["/app/nzbstreamer"]
