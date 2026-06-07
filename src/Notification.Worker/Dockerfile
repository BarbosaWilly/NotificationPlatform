# syntax=docker/dockerfile:1.7

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY Directory.Build.props* ./
COPY src/Notification.Domain/Notification.Domain.csproj          src/Notification.Domain/
COPY src/Notification.Application/Notification.Application.csproj src/Notification.Application/
COPY src/Notification.Infrastructure/Notification.Infrastructure.csproj src/Notification.Infrastructure/
COPY src/Notification.Worker/Notification.Worker.csproj          src/Notification.Worker/
RUN dotnet restore src/Notification.Worker/Notification.Worker.csproj

COPY . .
RUN dotnet publish src/Notification.Worker/Notification.Worker.csproj \
    -c $BUILD_CONFIGURATION \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:8.0 AS runtime
WORKDIR /app

RUN groupadd --gid 10001 app && useradd --uid 10001 --gid app --shell /bin/bash --create-home app
USER app

ENV DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=true

COPY --from=build --chown=app:app /app/publish .

ENTRYPOINT ["dotnet", "Notification.Worker.dll"]
