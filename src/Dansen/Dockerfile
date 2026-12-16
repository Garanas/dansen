# Dansen: DanceVisualiser.Server serving the Blazor WebAssembly app (DanceVisualiser.Viewer), the
# figures from content/ and the lessons API. Built in CI and pushed to ghcr.io/garanas/dansen;
# the server that runs it is configured in github.com/Garanas/jipwijnia-vps.
#
#   docker build -f src/Dansen/Dockerfile -t dansen .   # from the repository root
#   docker run --rm -p 8080:8080 -v dansen-data:/data dansen      # http://localhost:8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, from the project files only, so the layer is reused while only code changes.
COPY global.json Directory.Packages.props Directory.Build.props ./
COPY src/Shared/Sites.Api/Sites.Api.csproj src/Shared/Sites.Api/
COPY src/Shared/Sites.Server/Sites.Server.csproj src/Shared/Sites.Server/
COPY src/Shared/Sites.Ui/Sites.Ui.csproj src/Shared/Sites.Ui/
COPY src/Dansen/DanceVisualiser.Choreography/DanceVisualiser.Choreography.csproj src/Dansen/DanceVisualiser.Choreography/
COPY src/Dansen/DanceVisualiser.Viewer/DanceVisualiser.Viewer.csproj src/Dansen/DanceVisualiser.Viewer/
COPY src/Dansen/DanceVisualiser.Server/DanceVisualiser.Server.csproj src/Dansen/DanceVisualiser.Server/
RUN dotnet restore src/Dansen/DanceVisualiser.Server/DanceVisualiser.Server.csproj

# The committed wwwroot/css/app.css is used: the Tailwind CLI is not in the build context.
COPY src/Shared/ src/Shared/
COPY src/Dansen/DanceVisualiser.Choreography/ src/Dansen/DanceVisualiser.Choreography/
COPY src/Dansen/DanceVisualiser.Viewer/ src/Dansen/DanceVisualiser.Viewer/
COPY src/Dansen/DanceVisualiser.Server/ src/Dansen/DanceVisualiser.Server/
# The commit shown in the footer (there is no .git in the build context); docker.yml passes it.
ARG GIT_COMMIT=""
RUN dotnet publish src/Dansen/DanceVisualiser.Server/DanceVisualiser.Server.csproj -c Release -o /app --no-restore -p:BuildCommit=$GIT_COMMIT

# The figures: read and checked when the server starts; a broken figure stops it with the problems listed.
COPY src/Dansen/content/ /app/content/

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
ENV Content__Path=/app/content
ENV Data__Path=/data
VOLUME /data
EXPOSE 8080
ENTRYPOINT ["dotnet", "DanceVisualiser.Server.dll"]
