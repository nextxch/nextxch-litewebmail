# Multi-stage build for nextxch-litewebmail (.NET 11 Minimal API, non-root)
FROM mcr.microsoft.com/dotnet/sdk:11.0-alpine AS build
WORKDIR /src

COPY global.json LICENSE THIRD_PARTY_NOTICES.md ./
COPY src/Nextxch.LiteWebmail/Nextxch.LiteWebmail.csproj src/Nextxch.LiteWebmail/
RUN dotnet restore src/Nextxch.LiteWebmail/Nextxch.LiteWebmail.csproj

COPY src/Nextxch.LiteWebmail/ src/Nextxch.LiteWebmail/
RUN dotnet publish src/Nextxch.LiteWebmail/Nextxch.LiteWebmail.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0-alpine AS runtime
WORKDIR /app

LABEL org.opencontainers.image.title="nextxch-litewebmail" \
      org.opencontainers.image.description="Lightweight, zero-database, open-source IMAP/SMTP webmail built with .NET 11 Minimal API, MailKit, and SignalR." \
      org.opencontainers.image.url="https://nextxch.com/litewebmail/" \
      org.opencontainers.image.source="https://github.com/nextxch/nextxch-litewebmail" \
      org.opencontainers.image.licenses="AGPL-3.0-only" \
      org.opencontainers.image.vendor="iqmeta GmbH"

# Globalization support for international charsets/dates (ICU)
RUN apk add --no-cache icu-libs tzdata
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true

COPY --from=build /app/publish .

# Run strictly as unprivileged built-in app user (UID 1654)
USER $APP_UID
EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
    CMD wget -q -O /dev/null http://127.0.0.1:8080/health || exit 1

ENTRYPOINT ["dotnet", "Nextxch.LiteWebmail.dll"]
