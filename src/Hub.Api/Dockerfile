# Build and publish Hub.Api + Hub.McpServer into /app so the API can spawn the MCP stdio server.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/DevHub.sln ./src/
COPY src/Hub.Api/Hub.Api.csproj ./src/Hub.Api/
COPY src/Hub.McpServer/Hub.McpServer.csproj ./src/Hub.McpServer/
RUN dotnet restore src/DevHub.sln

COPY src/Hub.Api/ ./src/Hub.Api/
COPY src/Hub.McpServer/ ./src/Hub.McpServer/
RUN dotnet publish src/Hub.Api/Hub.Api.csproj -c Release -o /app --no-restore
RUN dotnet publish src/Hub.McpServer/Hub.McpServer.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends git \
    && rm -rf /var/lib/apt/lists/* \
    && git config --system --add safe.directory '*'

COPY --from=build /app .

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_HTTP_PORTS=8080
ENV Mcp__DllPath=/app/Hub.McpServer.dll
ENV DevHub__WorkspacesRoot=/workspaces
ENV DEV_HUB_STANDARDS_ROOT=/app/standards

RUN mkdir -p /workspaces /app/standards \
    && chown -R app:app /app /workspaces

USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Hub.Api.dll"]
