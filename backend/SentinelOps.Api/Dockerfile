# Build
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY SentinelOps.Api.csproj ./
RUN dotnet restore SentinelOps.Api.csproj

COPY . .
RUN dotnet publish SentinelOps.Api.csproj -c Release -o /app --no-restore

# Run
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# The .NET 8 base image listens on 8080 via ASPNETCORE_HTTP_PORTS; this makes it explicit.
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "SentinelOps.Api.dll"]
