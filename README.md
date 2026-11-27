# Sistema de Consulta Integrada – Grupo D (Casos DNCD)

Trabajo final de **Lenguaje de Programación**: aplicación web en **C# y Blazor** que, a partir de un
número de cédula ficticio, consulta de forma simultánea las API REST de los otros tres grupos y
presenta los resultados de forma organizada. Es un proyecto académico; no es un buró de crédito real
y solo se usan datos ficticios.

## Contenido de la solución (`CasoDNCD.sln`)

| Proyecto | Tipo | Descripción |
|---|---|---|
| `ConsultaIntegradaDncd` | Blazor Web App (Interactive Server, .NET 10) | **Entregable del trabajo final.** Consume las API de los grupos A, B y C. |
| `ApiDncdCaso` | ASP.NET Core Web API (.NET 10) | API del Grupo D (segundo parcial): casos y expedientes DNCD. Los otros grupos la consumen. |
| `MiAplicacionWinForms` | WinForms | Cliente de escritorio del segundo parcial (no forma parte del trabajo final). |

## Arquitectura de la aplicación Blazor

Se usa **Blazor Server**: todo el código C# se ejecuta en el servidor, así que las API Keys nunca
llegan al navegador (requisito de seguridad, sección 4 del documento).

```
Navegador ──SignalR──► Blazor Server (ConsultaIntegradaDncd)
                         │
                         ├─ Components/Pages/Home.razor          ← interfaz (RF-01, RF-04, RF-05, RF-07)
                         ├─ Components/Shared/ResumenPanel.razor ← resumen general
                         ├─ Components/Shared/ResultadoFuenteCard.razor ← resultados por fuente
                         │
                         ├─ Services/ConsultaIntegradaService.cs ← Task.WhenAll sobre las 3 API
                         ├─ Services/ApiExternaService.cs        ← HttpClient, X-API-Key, errores, JSON
                         ├─ Services/CedulaValidator.cs          ← validación de cédula
                         ├─ Models/RespuestaApi.cs               ← contrato JSON acordado
                         ├─ Models/ResultadoFuente.cs            ← resultado procesado + resumen
                         └─ Configuration/ApiExternaOptions.cs   ← URL, endpoint, clave, timeout
                                     │
              ┌──────────────────────┼──────────────────────┐
              ▼                      ▼                      ▼
     API Grupo A (bancaria)  API Grupo B (policial)  API Grupo C (judicial)
```

La lógica de consumo de API está separada de los componentes de la interfaz: los `.razor` solo llaman
a `ConsultaIntegradaService`.

### Flujo de una consulta

1. El usuario escribe la cédula. `CedulaValidator` exige 11 dígitos (con o sin guiones); si está vacía
   o no es válida, se muestra el mensaje y **no se llama a ninguna API**.
2. `ConsultaIntegradaService` inicia las tres consultas al mismo tiempo y espera con `Task.WhenAll`.
3. `ApiExternaService`, para cada fuente:
   - arma `GET {BaseUrl}{Endpoint}?cedula=00100000001`;
   - agrega el encabezado `X-API-Key` con la clave de esa fuente;
   - usa un `HttpClient` con nombre (`IHttpClientFactory`) con tiempo de espera propio;
   - reintenta una vez ante fallos transitorios (error de conexión, 502, 503, 504);
   - deserializa el JSON en `RespuestaApi` y lo convierte en `ResultadoFuente`.
4. Cada fuente captura sus propios errores, así que si una API falla las otras siguen mostrando sus
   resultados.
5. La pantalla muestra el resumen (API consultadas, con resultados, sin registros, con errores, tiempo
   total) y una tarjeta por fuente con su tabla de registros.

### Manejo de errores (RF-06)

| Situación | Qué muestra la aplicación |
|---|---|
| Cédula vacía o con formato inválido | Mensaje de validación, no se consulta |
| API no configurada / sin API Key | Error en esa fuente |
| HTTP 400 | "Solicitud inválida" + mensaje de la API |
| HTTP 401 / 403 | "API Key incorrecta o ausente" / "sin permiso" |
| HTTP 404 con JSON | Sin registros (la API confirmó que la cédula no existe) |
| HTTP 404 sin JSON | Error: endpoint incorrecto |
| HTTP 5xx | Error interno del servidor de la API |
| Tiempo de espera agotado | Error de timeout |
| Sin conexión / DNS / servidor caído | Error de conexión |
| JSON inválido o `success: false` | Error de contrato |

Una fuente con error **nunca** se cuenta como "sin registros".

## API consumidas

> Completar con los datos reales que entregue cada grupo (fase 2: intercambio de información).

| Clave | Grupo | Dominio | URL base | Endpoint | Parámetro |
|---|---|---|---|---|---|
| `Bancaria` | A | Datos bancarios | `https://URL-PUBLICA-GRUPO-A` | `/api/clientes` | `cedula` |
| `Policial` | B | Fichas policiales | `https://URL-PUBLICA-GRUPO-B` | `/api/fichas` | `cedula` |
| `Judicial` | C | Registros judiciales | `https://URL-PUBLICA-GRUPO-C` | `/api/casos` | `cedula` |

Todas las fuentes deben responder con el contrato acordado:

```json
{
  "success": true,
  "cedula": "00100000001",
  "totalRegistros": 1,
  "data": [ { "id": 1, "descripcion": "Registro de ejemplo", "fecha": "2026-10-15", "estado": "Activo" } ]
}
```

Los campos dentro de `data` pueden variar; la aplicación genera las columnas de la tabla
automáticamente a partir de ellos.

## Configuración (sin publicar las API Keys)

Las URL y endpoints están en `ConsultaIntegradaDncd/appsettings.json` (sección `ApisExternas`).
Las **API Keys no están en el repositorio**: se guardan con *user-secrets* en desarrollo o con
variables de entorno en el servidor.

### 1. Ajustar URL y endpoints

Editar `ConsultaIntegradaDncd/appsettings.json` con la URL pública (HTTPS) y el endpoint de cada grupo.
Si una API espera la cédula con guiones, poner `"FormatoCedula": "ConGuiones"`.

### 2. Guardar las claves (desarrollo)

Desde la carpeta `ConsultaIntegradaDncd`:

```powershell
dotnet user-secrets set "ApisExternas:Bancaria:ApiKey" "CLAVE_DEL_GRUPO_A"
dotnet user-secrets set "ApisExternas:Policial:ApiKey" "CLAVE_DEL_GRUPO_B"
dotnet user-secrets set "ApisExternas:Judicial:ApiKey" "CLAVE_DEL_GRUPO_C"
```

En Visual Studio también se puede usar clic derecho sobre el proyecto → **Administrar secretos de
usuario**.

### 3. En un servidor (variables de entorno)

```
ApisExternas__Bancaria__ApiKey=CLAVE_DEL_GRUPO_A
ApisExternas__Policial__ApiKey=CLAVE_DEL_GRUPO_B
ApisExternas__Judicial__ApiKey=CLAVE_DEL_GRUPO_C
```

## Ejecución

### Visual Studio

1. Abrir `CasoDNCD.sln`.
2. Clic derecho en `ConsultaIntegradaDncd` → **Establecer como proyecto de inicio**.
3. Configurar las claves (paso 2) y presionar **F5**. Se abre `https://localhost:7030`.

### Línea de comandos

```powershell
dotnet run --project ConsultaIntegradaDncd --launch-profile https
```

### VS Code

Usar la configuración **"Blazor Consulta Integrada"** de `.vscode/launch.json`.

## API del Grupo D (`ApiDncdCaso`)

Endpoint que consumen los otros grupos:

```
GET /api/casos?cedula=00100000001
X-API-Key: <clave entregada por el Grupo D>
```

- Acepta la cédula con o sin guiones (y también números de expediente `EXP-AAAA-NNN`).
- Sin parámetro o con formato inválido → `400` con `success: false`.
- Sin clave o con clave incorrecta → `401`.
- Sin registros → `200` con `totalRegistros: 0` y `data: []`.
- Documentación interactiva en `/swagger`.

Las claves de la API también se configuran fuera del repositorio:

```powershell
cd ApiDncdCaso
dotnet user-secrets set "ApiKey" "CLAVE_QUE_SE_ENTREGA_A_LOS_GRUPOS"
dotnet user-secrets set "Supabase:Key" "CLAVE_DE_SUPABASE"
```

En el servidor de despliegue: variables de entorno `ApiKey` y `Supabase__Key`. Si `ApiKey` no está
configurada, la API responde `503` a todas las consultas (falla cerrada).

## Pruebas mínimas (sección 11)

| # | Prueba | Cómo reproducirla | Resultado esperado |
|---|---|---|---|
| 1 | Cédula con registros en las tres API | Cédula de prueba acordada entre los grupos | Tres tarjetas con registros |
| 2 | Cédula con registros en una sola API | Cédula que solo existe en una fuente | Una con registros, dos "Sin registros" |
| 3 | Cédula sin registros en ninguna API | Cédula ficticia inexistente | Tres "Sin registros" |
| 4 | API no disponible | Cambiar `BaseUrl` de una fuente a `https://localhost:1` | Esa fuente con error de conexión; las demás funcionan |
| 5 | API Key incorrecta | `dotnet user-secrets set "ApisExternas:Policial:ApiKey" "mala"` | Error HTTP 401 en esa fuente |
| 6 | Cédula vacía o inválida | Dejar vacío o escribir `abc` | Mensaje de validación, no se consulta |

Agregar en la carpeta `docs/` las capturas de pantalla de cada prueba como evidencia.

## Mejoras opcionales incluidas

- Historial de consultas de la sesión (con botón para volver a ver un resultado).
- Medición del tiempo de respuesta de cada API y del tiempo total.
- Reintento controlado cuando una API no está disponible.
- Indicadores visuales y color distinto por fuente.
