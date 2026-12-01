# Consulta Integrada (Blazor Server, Grupo D) — imagen para Render u otro hosting con Docker
# Contexto de construcción: la carpeta ConsultaIntegradaDncd
#
# Las versiones están fijadas a las mismas que funcionan en la PC de desarrollo
# (SDK 10.0.403 / ASP.NET Core 10.0.14). Con la etiqueta genérica "10.0", la imagen
# publicada no incluía _framework/blazor.web.js y la página no se volvía interactiva.

# 1) Compilación
FROM mcr.microsoft.com/dotnet/sdk:10.0.403 AS build
WORKDIR /src
COPY . .
RUN dotnet publish ConsultaIntegradaDncd.csproj -c Release -o /app
# Verificación: sin este archivo Blazor no conecta y los botones no funcionan.
RUN test -f /app/wwwroot/_framework/blazor.web.js \
    || (echo "ERROR: falta _framework/blazor.web.js en la publicación" && ls -R /app/wwwroot && exit 1)

# 2) Ejecución
FROM mcr.microsoft.com/dotnet/aspnet:10.0.14
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_ENVIRONMENT=Production
# Carpeta con permiso de escritura para la configuración de APIs (el usuario del contenedor
# no puede escribir en /app). En Render gratis se borra al reiniciar: por eso existe la copia
# en Supabase (variable Supabase__SecretKey).
ENV Datos__Directorio=/tmp/consulta-dncd
EXPOSE 10000
ENTRYPOINT ["dotnet", "ConsultaIntegradaDncd.dll"]
