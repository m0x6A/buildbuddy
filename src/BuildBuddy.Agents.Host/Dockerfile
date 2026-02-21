FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Copy solution and project files first for layer caching
COPY BuildBuddy.slnx .
COPY src/BuildBuddy.Agents.Core/BuildBuddy.Agents.Core.csproj src/BuildBuddy.Agents.Core/
COPY src/BuildBuddy.Agents.Manager/BuildBuddy.Agents.Manager.csproj src/BuildBuddy.Agents.Manager/
COPY src/BuildBuddy.Agents.Developer/BuildBuddy.Agents.Developer.csproj src/BuildBuddy.Agents.Developer/
COPY src/BuildBuddy.Agents.Host/BuildBuddy.Agents.Host.csproj src/BuildBuddy.Agents.Host/

RUN dotnet restore src/BuildBuddy.Agents.Host/BuildBuddy.Agents.Host.csproj

# Copy source
COPY src/ src/

RUN dotnet publish src/BuildBuddy.Agents.Host/BuildBuddy.Agents.Host.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Create non-root user
RUN adduser --disabled-password --gecos '' appuser
USER appuser

COPY --from=build /app/publish .

# Runtime data directory (heartbeat, processed-messages, feedback logs)
VOLUME /app/data

EXPOSE 8080

ENV ASPNETCORE_URLS=http://+:8080
ENV DOTNET_RUNNING_IN_CONTAINER=true

ENTRYPOINT ["dotnet", "BuildBuddy.Agents.Host.dll"]
