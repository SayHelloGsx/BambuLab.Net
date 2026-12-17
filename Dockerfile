# syntax=docker/dockerfile:1

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG TARGETARCH
ARG VERSION=0.2.0

ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
    DOTNET_ROLL_FORWARD=Major

RUN apt-get update \
    && apt-get install -y --no-install-recommends nodejs npm ca-certificates \
    && npm install -g yarn \
    && rm -rf /var/lib/apt/lists/*

RUN printf '<?xml version="1.0" encoding="utf-8"?>\n<configuration>\n  <packageSources>\n    <clear />\n    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />\n  </packageSources>\n</configuration>\n' > /tmp/nuget.org.config \
    && dotnet tool install -g Volo.Abp.Cli --configfile /tmp/nuget.org.config

ENV PATH="${PATH}:/root/.dotnet/tools"

WORKDIR /src
COPY . .

# Override internal NuGet/Yarn feeds with official public registries inside the ephemeral build container
RUN cp /tmp/nuget.org.config /src/NuGet.Config \
    && sed -i 's|https://[^/]*/[^"]*/npm/registry/|https://registry.npmjs.org/|g' \
         BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Web.Unified/yarn.lock \
    && abp install-libs -wd /src/BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Web.Unified

RUN case "${TARGETARCH}" in \
      "amd64") RID="linux-x64" ;; \
      "arm64") RID="linux-arm64" ;; \
      *) echo "Unsupported TARGETARCH: ${TARGETARCH}" >&2; exit 1 ;; \
    esac \
    && dotnet publish BambuLab.Net/abp/modules/Gsx.Setup/cli/Gsx.Setup.Cli/Gsx.Setup.Cli.csproj \
         -c Release -r "${RID}" --self-contained false -p:Version="${VERSION}" -o /tmp/publish-cli \
    && dotnet publish BambuLab.Net/abp/modules/Gsx.BambuLabPrinter/host/Gsx.BambuLabPrinter.Web.Unified/Gsx.BambuLabPrinter.Web.Unified.csproj \
         -c Release -r "${RID}" --self-contained false -p:Version="${VERSION}" -o /tmp/publish-web \
    && mkdir -p /app/publish \
    && cp -a /tmp/publish-cli/. /app/publish/ \
    && cp -a /tmp/publish-web/. /app/publish/ \
    && chmod +x /app/publish/Gsx.BambuLabPrinter.Web.Unified /app/publish/gsx-setup

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_CLI_TELEMETRY_OPTOUT=1

COPY --from=build /app/publish ./

RUN mkdir -p /app/App_Data /app/Logs \
    && printf '#!/bin/sh\ncd /app && exec /app/gsx-setup "$@"\n' > /usr/local/bin/gsx-setup \
    && chmod +x /usr/local/bin/gsx-setup

EXPOSE 8080
VOLUME ["/app/App_Data", "/app/Logs"]

ENTRYPOINT ["./Gsx.BambuLabPrinter.Web.Unified"]
