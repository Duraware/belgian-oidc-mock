# syntax=docker/dockerfile:1
# belgian-oidc-mock image. Build context: the repository root.
#   docker build -t belgian-oidc-mock:dev .
#   docker run --rm -p 8080:8080 belgian-oidc-mock:dev

# ---------- Build stage ----------
# Runs on the build machine's own platform and cross-compiles for the target, so a multi-arch build
# (linux/amd64 + linux/arm64) needs no emulation.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG TARGETARCH
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
ENV DOTNET_CLI_TELEMETRY_OPTOUT=true DOTNET_NOLOGO=true

# Project files first, so the restore layer is reused until a package reference changes.
# .editorconfig is needed at build time: it turns off the StyleCop rules this repository does not use, which
# would otherwise fail the build (warnings are errors).
# sharing=locked: a multi-arch build runs this stage once per architecture at the same time, and two
# restores writing to one NuGet cache break each other.
COPY ["global.json", "Directory.Build.props", ".editorconfig", "./"]
COPY ["src/BelgianOidcMock.Constants/BelgianOidcMock.Constants.csproj", "src/BelgianOidcMock.Constants/"]
COPY ["src/BelgianOidcMock/BelgianOidcMock.csproj", "src/BelgianOidcMock/"]
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages,sharing=locked \
    dotnet restore "src/BelgianOidcMock/BelgianOidcMock.csproj" -a $TARGETARCH

# No --no-restore: the packages live in the cache mount, which is not part of the layer cache. When the
# restore layer comes from a cache (CI keeps layers, not mounts), the mount can be empty, and publish must
# restore again. With the packages present that restore does nothing.
COPY ["src/", "src/"]
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages,sharing=locked \
    dotnet publish "src/BelgianOidcMock/BelgianOidcMock.csproj" \
      -c $BUILD_CONFIGURATION \
      -a $TARGETARCH \
      -o /app/publish \
      -p:UseAppHost=false

# ---------- Final stage ----------
# Chiseled: no shell, no package manager. The app files stay owned by root, so the app user can read
# them but not change them.
FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

# Never run as root: the non-root user (UID 1654) that the .NET images provide.
USER $APP_UID
ENTRYPOINT ["dotnet", "BelgianOidcMock.dll"]
