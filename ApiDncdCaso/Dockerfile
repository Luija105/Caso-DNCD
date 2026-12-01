# API DNCD (Grupo D) — imagen para Render u otro hosting con Docker
# Contexto de construcción: la carpeta ApiDncdCaso

# 1) Compilación
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ApiDncdCaso.csproj ./
RUN dotnet restore
COPY . .
RUN dotnet publish ApiDncdCaso.csproj -c Release -o /app --no-restore

# 2) Ejecución
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_ENVIRONMENT=Production
# Render indica el puerto en la variable PORT (por defecto 10000); la API la lee al arrancar.
EXPOSE 10000
ENTRYPOINT ["dotnet", "ApiDncdCaso.dll"]
