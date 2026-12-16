# Koken: Koken.Server serving the Blazor WebAssembly app (Koken.Viewer) and the recipes API. Built in CI and
# pushed to ghcr.io/garanas/koken; the server that runs it is configured in github.com/Garanas/jipwijnia-vps.
#
#   docker build -f src/Koken/Dockerfile -t koken .   # from the repository root
#   docker run --rm -p 8080:8080 -v koken-data:/data koken      # http://localhost:8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, from the project files only, so the layer is reused while only code changes.
COPY global.json Directory.Packages.props Directory.Build.props ./
COPY src/Shared/Sites.Api/Sites.Api.csproj src/Shared/Sites.Api/
COPY src/Shared/Sites.Server/Sites.Server.csproj src/Shared/Sites.Server/
COPY src/Koken/Koken.Recipes/Koken.Recipes.csproj src/Koken/Koken.Recipes/
COPY src/Koken/Koken.Viewer/Koken.Viewer.csproj src/Koken/Koken.Viewer/
COPY src/Koken/Koken.Server/Koken.Server.csproj src/Koken/Koken.Server/
RUN dotnet restore src/Koken/Koken.Server/Koken.Server.csproj

# The committed wwwroot/css/app.css is used: the Tailwind CLI is not in the build context.
COPY src/Shared/ src/Shared/
COPY src/Koken/ src/Koken/
RUN dotnet publish src/Koken/Koken.Server/Koken.Server.csproj -c Release -o /app --no-restore

# The data folder (SQLite and the cookie keys), owned by the app user: a new named volume takes this
# owner, and the chiseled image has no shell to create it later.
RUN mkdir /data && chown 1654:1654 /data

# Chiseled: no shell or package manager, runs as the non-root "app" user (1654), listens on 8080.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled AS runtime
WORKDIR /app
COPY --from=build /app .
COPY --from=build --chown=1654:1654 /data /data

# Workstation GC: server GC reserves far more memory than this small site needs.
ENV DOTNET_gcServer=0
ENV Data__Path=/data
VOLUME /data
EXPOSE 8080
ENTRYPOINT ["dotnet", "Koken.Server.dll"]
