# Build and publish Hub.Api + Hub.McpServer (stdio MCP child process).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/DevHub.sln ./src/
COPY src/Hub.Api/ ./src/Hub.Api/
COPY src/Hub.McpServer/ ./src/Hub.McpServer/

RUN dotnet restore src/Hub.Api/Hub.Api.csproj
RUN dotnet publish src/Hub.Api/Hub.Api.csproj -c Release -o /app/publish --no-restore
RUN dotnet publish src/Hub.McpServer/Hub.McpServer.csproj -c Release -o /app/mcp --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends git \
    && rm -rf /var/lib/apt/lists/* \
    && groupadd -r hubapp \
    && useradd -r -g hubapp -d /app -s /usr/sbin/nologin hubapp

COPY --from=build /app/publish .
COPY --from=build /app/mcp ./mcp

ENV ASPNETCORE_URLS=http://+:8080
ENV Mcp__DllPath=/app/mcp/Hub.McpServer.dll
ENV DevHub__WorkspacesRoot=/workspaces
ENV DEV_HUB_STANDARDS_ROOT=/app/standards

RUN chown -R hubapp:hubapp /app

USER hubapp
EXPOSE 8080
ENTRYPOINT ["dotnet", "Hub.Api.dll"]