# API DNCD (Grupo D) — imagen para Render u otro hosting con Docker
# Contexto de construcción: la carpeta ApiDncdCaso
# Versiones fijadas a las de la PC de desarrollo (SDK 10.0.403 / ASP.NET Core 10.0.14).

# 1) Compilación
FROM mcr.microsoft.com/dotnet/sdk:10.0.403 AS build
WORKDIR /src
COPY . .
RUN dotnet publish ApiDncdCaso.csproj -c Release -o /app

# 2) Ejecución
FROM mcr.microsoft.com/dotnet/aspnet:10.0.14
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_ENVIRONMENT=Production
# Render indica el puerto en la variable PORT (por defecto 10000); la API la lee al arrancar.
EXPOSE 10000
ENTRYPOINT ["dotnet", "ApiDncdCaso.dll"]
