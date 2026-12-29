# Contexto: la raíz del repositorio. docker build -f src/Services/Ms13.Notificaciones/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props global.json nuget.config version.json .editorconfig ./
COPY src/ src/
RUN dotnet publish src/Services/Ms13.Notificaciones/July.Services.Notificaciones.Api -c Release -o /app -p:UseAppHost=false

# La variante "extra" trae ICU, necesario porque la globalización no es invariante.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "July.Services.Notificaciones.Api.dll"]
