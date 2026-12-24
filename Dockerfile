# ── Etapa 1: build ────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore em camada própria (só refaz quando um .csproj muda)
COPY global.json ArkaPro.Financial.slnx ./
COPY ArkaPro.Financial.Domain/ArkaPro.Financial.Domain.csproj ArkaPro.Financial.Domain/
COPY ArkaPro.Financial.Application/ArkaPro.Financial.Application.csproj ArkaPro.Financial.Application/
COPY ArkaPro.Financial.Infrastructure/ArkaPro.Financial.Infrastructure.csproj ArkaPro.Financial.Infrastructure/
COPY ArkaPro.Financial.Api/ArkaPro.Financial.Api.csproj ArkaPro.Financial.Api/
RUN dotnet restore ArkaPro.Financial.Api/ArkaPro.Financial.Api.csproj

COPY . .
RUN dotnet publish ArkaPro.Financial.Api/ArkaPro.Financial.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ── Etapa 2: runtime ──────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
# A imagem oficial já escuta na 8080 (ASPNETCORE_HTTP_PORTS)
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

COPY --from=build /app/publish .

# Usuário sem privilégios (já existe na imagem oficial)
USER $APP_UID

ENTRYPOINT ["dotnet", "ArkaPro.Financial.Api.dll"]
