# ── Prism Pipeline — Multi-stage Dockerfile ────────────────────────────────────
#
# Build context: Prism/   (the repo root)
#
# Build:
#   docker build -t prism.azurecr.io/prism-runner:latest \
#                -f CuPipeline/Dockerfile .
#
# Run locally:
#   docker run --rm -p 8080:8080 \
#     -e ConnectionStrings__PipelineDb="..." \
#     -e BlobStorage__ConnectionString="..." \
#     -e Kafka__BootstrapServers="kafka:9092" \
#     prism.azurecr.io/prism-runner:latest
# ────────────────────────────────────────────────────────────────────────────────

# ── Stage 1: Build ───────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Use the Docker-safe NuGet config — strips Windows absolute paths (local-cache,
# vs-offline) that don't exist on Linux and adds the in-repo nuget-packages/ source.
COPY CuPipeline/NuGet.Docker.Config NuGet.Config

# Flatten the pre-packed first-party NuGet packages into /nuget-local/.
# NuGet folder sources require .nupkg files at the directory root (flat layout).
# The on-disk nuget-packages/ tree uses the {id}/{version}/ hierarchical layout
# (global-packages cache format), so we copy all .nupkg files into a flat dir.
COPY nuget-packages/ /nuget-packages-src/
RUN mkdir -p /nuget-local && \
    find /nuget-packages-src -name "*.nupkg" -exec cp {} /nuget-local/ \;

# Copy project files only first — lets Docker cache the restore layer separately
# from the source layer so a code change doesn't re-download all packages.
COPY src/Prism.Pipeline.Core/Prism.Pipeline.Core.csproj                       src/Prism.Pipeline.Core/
COPY src/Prism.Pipeline.CreditUnionJson/Prism.Pipeline.CreditUnionJson.csproj src/Prism.Pipeline.CreditUnionJson/
COPY src/Prism.Pipeline.Kafka/Prism.Pipeline.Kafka.csproj                     src/Prism.Pipeline.Kafka/
COPY src/Prism.Pipeline.Listeners/Prism.Pipeline.Listeners.csproj             src/Prism.Pipeline.Listeners/
COPY src/Prism.Pipeline.Messaging/Prism.Pipeline.Messaging.csproj             src/Prism.Pipeline.Messaging/
COPY src/Prism.Pipeline.Persistence/Prism.Pipeline.Persistence.csproj         src/Prism.Pipeline.Persistence/
COPY src/Prism.Pipeline.Runner/Prism.Pipeline.Runner.csproj                   src/Prism.Pipeline.Runner/

# Restore dependencies for the Runner and all its transitive project references.
# --locked-mode would be ideal here but requires a packages.lock.json; omitted
# until lock files are generated.
RUN dotnet restore src/Prism.Pipeline.Runner/Prism.Pipeline.Runner.csproj

# Copy the full source now that packages are cached.
COPY src/ src/

# Publish a self-contained-friendly Release build to /app/publish.
# --no-restore skips a redundant restore pass — packages are already in the cache.
RUN dotnet publish src/Prism.Pipeline.Runner/Prism.Pipeline.Runner.csproj \
    --configuration Release \
    --output /app/publish \
    --no-restore

# ── Stage 2: Runtime ─────────────────────────────────────────────────────────────
# aspnet image is smaller than sdk — ships the ASP.NET Core runtime but not the
# compiler toolchain.
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

# Copy only the published output — no SDK, no source, no intermediate files.
COPY --from=build /app/publish .

# Non-root user — avoids running as root inside the container (security best practice).
RUN adduser --disabled-password --gecos "" appuser && chown -R appuser /app
USER appuser

# Kestrel listens on 8080; matches ASPNETCORE_URLS in the ConfigMap and the
# Service's targetPort in kafka-ui.yaml.
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

ENTRYPOINT ["dotnet", "Prism.Pipeline.Runner.dll"]
