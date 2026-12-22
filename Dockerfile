# syntax=docker/dockerfile:1
ARG DOTNET_VERSION=11.0
ARG READY_TO_RUN=false

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
ARG READY_TO_RUN
ARG TARGETARCH
WORKDIR /src
COPY dpOnDotnet.csproj ./
RUN dotnet restore dpOnDotnet.csproj -a $TARGETARCH -p:PublishReadyToRun=$READY_TO_RUN
COPY . .
RUN dotnet publish dpOnDotnet.csproj -c Release -a $TARGETARCH --no-restore --self-contained false -p:PublishReadyToRun=$READY_TO_RUN -o /app

FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS final
RUN apt-get update \
    && apt-get install -y --no-install-recommends ffmpeg \
    && rm -rf /var/lib/apt/lists/* \
    && ffprobe -version \
    && ffmpeg -hide_banner -encoders | grep -q libx264 \
    && ffmpeg -hide_banner -encoders | grep -q libx265 \
    && ffmpeg -hide_banner -filters | grep -q " zscale " \
    && ffmpeg -hide_banner -filters | grep -q " tonemap "
WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /app/data /app/storage && chown -R app:app /app/data /app/storage
ENV ASPNETCORE_HTTP_PORTS=8080 \
    Database__Path=/app/data/dp.db \
    DataProtection__KeysPath=/app/data/keys \
    Storage__Root=/app/storage \
    Storage__WorkDirectory=/app/data/work
USER app
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=10s --start-period=20s --retries=3 CMD ["dotnet", "dpOnDotnet.dll", "healthcheck"]
ENTRYPOINT ["dotnet", "dpOnDotnet.dll"]
