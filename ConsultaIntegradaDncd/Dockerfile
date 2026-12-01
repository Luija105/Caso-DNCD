# Consulta Integrada (Blazor Server, Grupo D) — imagen para Render u otro hosting con Docker
# Contexto de construcción: la carpeta ConsultaIntegradaDncd

# 1) Compilación
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ConsultaIntegradaDncd.csproj ./
RUN dotnet restore
COPY . .
RUN dotnet publish ConsultaIntegradaDncd.csproj -c Release -o /app --no-restore

# 2) Ejecución
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_ENVIRONMENT=Production
# Carpeta con permiso de escritura para la configuración de APIs (el usuario del contenedor
# no puede escribir en /app). En Render gratis se borra al reiniciar: por eso existe la copia
# en Supabase (variable Supabase__SecretKey).
ENV Datos__Directorio=/tmp/consulta-dncd
EXPOSE 10000
ENTRYPOINT ["dotnet", "ConsultaIntegradaDncd.dll"]
