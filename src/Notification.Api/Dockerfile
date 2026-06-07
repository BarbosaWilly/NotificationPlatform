# syntax=docker/dockerfile:1.7

# ---- Build stage ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Restore (cache-friendly: copy only csproj first)
COPY Directory.Build.props* ./
COPY src/Notification.Domain/Notification.Domain.csproj        src/Notification.Domain/
COPY src/Notification.Application/Notification.Application.csproj src/Notification.Application/
COPY src/Notification.Infrastructure/Notification.Infrastructure.csproj src/Notification.Infrastructure/
COPY src/Notification.Api/Notification.Api.csproj             src/Notification.Api/
RUN dotnet restore src/Notification.Api/Notification.Api.csproj

# Build
COPY . .
RUN dotnet publish src/Notification.Api/Notification.Api.csproj \
    -c $BUILD_CONFIGURATION \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

# ---- Runtime stage ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# Non-root for least privilege
RUN groupadd --gid 10001 app && useradd --uid 10001 --gid app --shell /bin/bash --create-home app
USER app

ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=true

COPY --from=build --chown=app:app /app/publish .

EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=3s --retries=3 \
    CMD wget -qO- http://localhost:8080/health/live || exit 1

ENTRYPOINT ["dotnet", "Notification.Api.dll"]
