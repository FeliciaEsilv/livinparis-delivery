# syntax=docker/dockerfile:1.7

# Images de base : tags par défaut pour que le build fonctionne tout de suite.
# Pour les ÉPINGLER par digest (exigence du cours) : bash scripts/pin-images.sh
# (écrit les digests dans versions.env, repris par la CI et par course-env.sh).
ARG DOTNET_SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:8.0-bookworm-slim
ARG DOTNET_RUNTIME_IMAGE=mcr.microsoft.com/dotnet/aspnet:8.0-bookworm-slim

# ---------- Étape 1 : build (SDK) ----------
FROM ${DOTNET_SDK_IMAGE} AS builder
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
WORKDIR /build

# Les dépendances d'abord : cette couche reste en cache tant que le .csproj ne change pas.
COPY src/LivinParis.Api/LivinParis.Api.csproj src/LivinParis.Api/
RUN dotnet restore src/LivinParis.Api/LivinParis.Api.csproj

COPY src/LivinParis.Api/ src/LivinParis.Api/
RUN dotnet publish src/LivinParis.Api/LivinParis.Api.csproj \
      --configuration Release --no-restore --output /out /p:UseAppHost=false

# ---------- Étape 2 : runtime minimal ----------
FROM ${DOTNET_RUNTIME_IMAGE} AS runtime

ARG APP_VERSION=0.0.0-dev
ARG GIT_SHA=local
ARG SOURCE_URL=

LABEL org.opencontainers.image.title="delivery-api" \
      org.opencontainers.image.version="${APP_VERSION}" \
      org.opencontainers.image.revision="${GIT_SHA}" \
      org.opencontainers.image.source="${SOURCE_URL}"

# Utilisateur non-root UID/GID 10001 (exigence TD2/TD5).
RUN groupadd --gid 10001 api_group \
 && useradd --uid 10001 --gid 10001 --no-create-home --shell /usr/sbin/nologin api_user

WORKDIR /app
COPY --from=builder /out ./

ENV APP_VERSION=${APP_VERSION} \
    GIT_SHA=${GIT_SHA} \
    API_PORT=8000 \
    ASPNETCORE_URLS=http://0.0.0.0:8000 \
    DOTNET_EnableDiagnostics=0 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1

USER 10001:10001
EXPOSE 8000

# Arrêt propre : .NET gère SIGTERM (arrêt gracieux de Kestrel) ; docker stop attend avant SIGKILL.
STOPSIGNAL SIGTERM

# L'image n'a ni curl ni wget : la sonde est l'application elle-même (voir HealthProbe.cs).
HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
  CMD ["dotnet", "LivinParis.Api.dll", "--healthcheck"]

# Forme exec : l'application est le PID 1 et reçoit directement les signaux.
ENTRYPOINT ["dotnet", "LivinParis.Api.dll"]
