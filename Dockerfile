# ============================================================
# Nutrição Fácil API
# Build a partir da raiz do repositório (contexto = raiz):
#   docker build -t nutricaofacil-api .
# ============================================================

# ------------------------------------------------------------
# 1. IMAGEM BASE (runtime ASP.NET)
# ------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

# ------------------------------------------------------------
# 2. BUILD + PUBLISH
# ------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Copia só os .csproj primeiro, para o restore ficar em cache
COPY ["src/NutricaoFacil.Api/NutricaoFacil.Api.csproj", "src/NutricaoFacil.Api/"]
COPY ["src/NutricaoFacil.Application/NutricaoFacil.Application.csproj", "src/NutricaoFacil.Application/"]
COPY ["src/NutricaoFacil.Domain/NutricaoFacil.Domain.csproj", "src/NutricaoFacil.Domain/"]
COPY ["src/NutricaoFacil.Infrastructure/NutricaoFacil.Infrastructure.csproj", "src/NutricaoFacil.Infrastructure/"]
COPY ["src/NutricaoFacil.Shared/NutricaoFacil.Shared.csproj", "src/NutricaoFacil.Shared/"]
RUN dotnet restore "src/NutricaoFacil.Api/NutricaoFacil.Api.csproj"

COPY . .
WORKDIR "/src/src/NutricaoFacil.Api"
RUN dotnet publish "NutricaoFacil.Api.csproj" \
    -c $BUILD_CONFIGURATION \
    -o /app/publish \
    /p:UseAppHost=false \
    --no-restore

# ------------------------------------------------------------
# 3. IMAGEM FINAL
# ------------------------------------------------------------
FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "NutricaoFacil.Api.dll"]
