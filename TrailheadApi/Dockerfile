# Builds and runs TrailheadApi as a container — used for Render (and any other
# Docker-based host). Render doesn't have a native .NET buildpack, so this is
# the standard way to deploy an ASP.NET Core app there.

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY TrailheadApi.csproj .
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# Render (and most container hosts) inject the port to listen on via $PORT at
# runtime rather than a fixed value, so this needs shell-form CMD for the
# variable expansion. Falls back to 8080 for plain `docker run` locally.
EXPOSE 8080
ENV ASPNETCORE_ENVIRONMENT=Production
CMD ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-8080} dotnet TrailheadApi.dll"]
