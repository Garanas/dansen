# jipwijnia.nl: Cv.Server, the cv (Content/cv.yaml is in the image) and the tools. Built in CI and pushed to
# ghcr.io/garanas/cv; the server that runs it is configured in github.com/Garanas/jipwijnia-vps.
#
#   docker build -f src/Cv/Dockerfile -t cv:local .   # from the repository root
#   docker run --rm -p 8080:8080 cv:local             # http://localhost:8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, from the project files only, so the layer is reused while only code changes.
COPY global.json Directory.Packages.props Directory.Build.props ./
COPY src/Shared/Sites.Api/Sites.Api.csproj src/Shared/Sites.Api/
COPY src/Shared/Sites.Server/Sites.Server.csproj src/Shared/Sites.Server/
COPY src/Shared/Sites.Ui/Sites.Ui.csproj src/Shared/Sites.Ui/
COPY src/Cv/Cv.Server/Cv.Server.csproj src/Cv/Cv.Server/
RUN dotnet restore src/Cv/Cv.Server/Cv.Server.csproj

COPY src/Shared/ src/Shared/
COPY src/Cv/Cv.Server/ src/Cv/Cv.Server/
# The commit shown in the footer (there is no .git in the build context); cv.yml passes it.
ARG GIT_COMMIT=""
RUN dotnet publish src/Cv/Cv.Server/Cv.Server.csproj -c Release -o /app --no-restore -p:BuildCommit=$GIT_COMMIT

# Chiseled: no shell or package manager, runs as the non-root "app" user (1654), listens on 8080.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled AS runtime
WORKDIR /app
COPY --from=build /app .

# Workstation GC: server GC reserves far more memory than this small site needs.
ENV DOTNET_gcServer=0
EXPOSE 8080
ENTRYPOINT ["dotnet", "Cv.Server.dll"]
