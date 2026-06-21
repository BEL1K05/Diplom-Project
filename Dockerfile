# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY EnergyMonitoring.sln .
COPY EnergyMonitoring.Domain/EnergyMonitoring.Domain.csproj EnergyMonitoring.Domain/
COPY EnergyMonitoring.Application/EnergyMonitoring.Application.csproj EnergyMonitoring.Application/
COPY EnergyMonitoring.Infrastructure/EnergyMonitoring.Infrastructure.csproj EnergyMonitoring.Infrastructure/
COPY EnergyMonitoring.Api/EnergyMonitoring.Api.csproj EnergyMonitoring.Api/

RUN dotnet restore

COPY . .
RUN dotnet publish EnergyMonitoring.Api/EnergyMonitoring.Api.csproj -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .

EXPOSE 5000

ENTRYPOINT ["dotnet", "EnergyMonitoring.Api.dll"]
