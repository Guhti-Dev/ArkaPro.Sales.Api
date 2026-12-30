# ── Etapa 1: build ────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore em camada própria (só refaz quando um .csproj muda)
COPY global.json ArkaPro.Sales.slnx ./
COPY ArkaPro.Sales.Domain/ArkaPro.Sales.Domain.csproj ArkaPro.Sales.Domain/
COPY ArkaPro.Sales.Application/ArkaPro.Sales.Application.csproj ArkaPro.Sales.Application/
COPY ArkaPro.Sales.Infrastructure/ArkaPro.Sales.Infrastructure.csproj ArkaPro.Sales.Infrastructure/
COPY ArkaPro.Sales.Api/ArkaPro.Sales.Api.csproj ArkaPro.Sales.Api/
RUN dotnet restore ArkaPro.Sales.Api/ArkaPro.Sales.Api.csproj

COPY . .
RUN dotnet publish ArkaPro.Sales.Api/ArkaPro.Sales.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ── Etapa 2: runtime ──────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
# A imagem oficial já escuta na 8080 (ASPNETCORE_HTTP_PORTS)
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

COPY --from=build /app/publish .

# Usuário sem privilégios (já existe na imagem oficial)
USER $APP_UID

ENTRYPOINT ["dotnet", "ArkaPro.Sales.Api.dll"]
