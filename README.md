# Sistema de Consulta Integrada – Grupo D (Casos DNCD)

Trabajo final de **Lenguaje de Programación**: aplicación web en **C# y Blazor** que recibe un número
de cédula ficticio, consulta al mismo tiempo las API REST de los otros tres grupos y presenta los
resultados organizados por fuente.

> Proyecto académico. No es un buró de crédito real y solo se usan datos ficticios.

## Índice

1. [Qué hay en este repositorio](#1-qué-hay-en-este-repositorio)
2. [Requisitos previos](#2-requisitos-previos)
3. [Puesta en marcha paso a paso](#3-puesta-en-marcha-paso-a-paso)
4. [Configurar las API de los otros grupos](#4-configurar-las-api-de-los-otros-grupos)
5. [Ejecutar la aplicación](#5-ejecutar-la-aplicación)
6. [Cómo funciona por dentro](#6-cómo-funciona-por-dentro)
7. [Nuestra API (Grupo D)](#7-nuestra-api-grupo-d)
8. [Pruebas mínimas y evidencias](#8-pruebas-mínimas-y-evidencias)
9. [Guía para la defensa individual](#9-guía-para-la-defensa-individual)
10. [Problemas comunes](#10-problemas-comunes)
11. [Reglas del equipo](#11-reglas-del-equipo)

---

## 1. Qué hay en este repositorio

La solución `CasoDNCD.sln` contiene tres proyectos:

| Proyecto | Tipo | Para qué sirve |
|---|---|---|
| `ConsultaIntegradaDncd` | Blazor Web App (Interactive Server, .NET 10) | **Entregable del trabajo final.** Consume las API de los grupos A, B y C. |
| `ApiDncdCaso` | ASP.NET Core Web API (.NET 10) | Nuestra API del segundo parcial (casos y expedientes DNCD). Los otros grupos la consumen. |
| `MiAplicacionWinForms` | WinForms | Cliente de escritorio del segundo parcial. **No forma parte del trabajo final** y no funciona con la API actual. |

Reparto de fuentes según el documento:

| Grupo | API | Información |
|---|---|---|
| A | Datos bancarios | Clientes ficticios, cuentas, tarjetas y consultas bancarias |
| B | Fichas policiales | Fichas simuladas y consultas por documento o número de ficha |
| C | Registros judiciales | Casos judiciales simulados asociados a ciudadanos |
| **D (nosotros)** | Casos DNCD | Registros simulados de casos y expedientes |

Nuestra aplicación consume **solo** las API de A, B y C.

---

## 2. Requisitos previos

- **.NET 10 SDK**. Para comprobarlo:
  ```powershell
  dotnet --list-sdks
  ```
  Debe aparecer una versión `10.x`. Si no aparece, descárgalo de https://dotnet.microsoft.com/download.
- **Visual Studio 2026** con la carga de trabajo *ASP.NET y desarrollo web*, o **VS Code** con la
  extensión *C# Dev Kit*.
- **Git**.
- Las **URL, endpoints y API Keys** de los grupos A, B y C. Pídanlas al equipo; nunca van en el
  repositorio (ver [Reglas del equipo](#11-reglas-del-equipo)).

---

## 3. Puesta en marcha paso a paso

### 3.1 Clonar el repositorio

```powershell
git clone https://github.com/Luija105/Caso-DNCD.git
```
```powershell
cd Caso-DNCD
```

El trabajo final está en la rama `trabajo-final-blazor` (hasta que se una a `main`):

```powershell
git switch trabajo-final-blazor
```

### 3.2 Restaurar y compilar

```powershell
dotnet build CasoDNCD.sln
```

Debe terminar con `0 Error(s)`. Los avisos `CS8618` vienen del proyecto WinForms y se pueden ignorar.

### 3.3 Configurar las claves

Sigan la [sección 4](#4-configurar-las-api-de-los-otros-grupos): lo más fácil es la página
**"Configuración de APIs"** de la propia app. Sin las claves, la aplicación arranca pero las tres
fuentes aparecen con error: *"No se ha configurado la API Key de esta fuente"*.

Al consultar una cédula, la app muestra **los expedientes y registros que cada grupo tenga para
esa cédula**, en una tarjeta por grupo (con "Ver detalle" en cada registro). Para que aparezcan
datos, la cédula tiene que existir también en las bases de los otros grupos: acuerden con ellos
cédulas de prueba comunes (sección 8).

Además de los grupos A, B y C, la consulta muestra una **cuarta tarjeta, "Casos DNCD (nuestra
API)" – Grupo D**, con nuestros propios expedientes de esa cédula, para compararlos con los de los
demás. Usa la misma conexión que "Gestión de casos" (`ApiDncd:BaseUrl` y `ApiDncd:ApiKey`), así que
no requiere configuración extra. Se puede ocultar con `ApiDncd:MostrarEnConsulta = false`
(variable `ApiDncd__MostrarEnConsulta=false`).

---

## 4. Configurar las API de los otros grupos

### 4.0 Desde la aplicación: página "Configuración de APIs" (recomendado)

La forma más fácil es escribir los datos de cada grupo **directamente en la app**, sin tocar
archivos ni reiniciar.

**Paso 1 · Crear los usuarios en Supabase (una sola vez).** La página muestra y cambia las API Keys
de los otros grupos, así que solo pueden entrar **usuarios registrados en nuestro Supabase**. Cada
integrante entra con su propio correo y contraseña.

En Supabase: **Authentication → Users → Add user → Create new user**. Escribir el correo y una
contraseña, y marcar **Auto Confirm User**. Repetir por cada integrante. Con eso ya pueden entrar.

> No permitan que cualquiera se registre: en *Authentication → Sign In / Providers* dejen
> desactivado **"Allow new users to sign up"**, para que solo existan los usuarios que ustedes creen.

#### Opcional: exigir además un rol

Por defecto basta con estar registrado (`"RolAdmin": ""` en `appsettings.json`). Si quieren que
solo entren algunos usuarios, pongan `"RolAdmin": "admin"` y asígnenles el rol:

1. En **SQL Editor**, ejecutar (cambiando los correos):

   ```sql
   update auth.users
   set raw_app_meta_data = coalesce(raw_app_meta_data, '{}'::jsonb) || '{"rol": "admin"}'
   where email in ('integrante1@correo.com', 'integrante2@correo.com');
   ```

2. Para comprobar quién es administrador:

   ```sql
   select email, raw_app_meta_data ->> 'rol' as rol from auth.users;
   ```

3. Para quitarle el rol a alguien:

   ```sql
   update auth.users set raw_app_meta_data = raw_app_meta_data - 'rol'
   where email = 'integrante@correo.com';
   ```

**¿Por qué `app_metadata` y no `user_metadata`?** `app_metadata` (`raw_app_meta_data`) solo lo
puede cambiar el dueño del proyecto desde el panel o con SQL. `user_metadata` lo puede editar
**cada usuario sobre sí mismo**, así que cualquiera podría darse el rol de admin.

La app se conecta a Supabase Auth con la URL y la clave **publishable** que están en
`ConsultaIntegradaDncd/appsettings.json` (sección `Supabase`). La clave publishable está pensada
para ser pública; **nunca** pongan la clave secret en la app Blazor.

**Paso 2 · Configurar.** En el menú del encabezado, **"Configuración de APIs"** → iniciar sesión
con el correo y la contraseña de Supabase → para cada grupo completar:

| Campo | Ejemplo |
|---|---|
| Activa | Desactívela para que esa fuente no se consulte (útil en pruebas) |
| Nombre visible / Grupo | Datos bancarios / A |
| URL base | `https://api-grupo-a.onrender.com` |
| Endpoint / Parámetro | `/api/clientes` / `cedula` |
| Formato de cédula | **Automático** (recomendado: prueba sin guiones y, si no hay registros, con guiones), Sin guiones (`00112345678`) o Con guiones (`001-1234567-8`) |
| API Key | La que entregó ese grupo. Se muestra oculta (solo los últimos 4 caracteres); para cambiarla, escriba otra. "Borrar la clave guardada" la elimina. |
| Encabezado | `X-API-Key` |
| Espera (s) / Reintentos | 10 / 1 |

**Paso 3 · Probar.** Arriba hay una *"Cédula para probar"* (por ejemplo `001-1234567-8`). El botón
**Probar** de cada grupo hace una consulta real con los datos del formulario **antes de guardar** y
muestra *"Conexión correcta"* o el error (401 clave incorrecta, conexión, tiempo agotado…). Debajo
del botón se ve la URL exacta que se va a llamar.

**Paso 4 · Guardar configuración.** Se aplica **al instante** en la consulta integrada.

#### Dónde se guarda y por qué se mantiene al hospedar

Lo guardado se escribe en el servidor, en `ConsultaIntegradaDncd/App_Data/apis-externas.json`.
Ese archivo:

- tiene **prioridad** sobre `appsettings.json`, user-secrets y variables de entorno;
- se mantiene al reiniciar la aplicación;
- **no se sube a GitHub** (está en `.gitignore`), porque contiene las API Keys.

Algunos hostings gratuitos (Render, Railway, contenedores de Azure…) **borran los archivos en
cada despliegue o reinicio**. Para eso la app guarda además **una copia en Supabase** (tabla
`configuracion_app`) y la recupera al arrancar. Se activa definiendo la clave secret de Supabase
en la app:

- En el servidor: variable de entorno `Supabase__SecretKey`.
- En la PC (opcional): `dotnet user-secrets set "Supabase:SecretKey" "sb_secret_…"` en `ConsultaIntegradaDncd`.

La tabla se crea una sola vez (ver "Desplegar en Render", paso 1). La página indica si la copia
está activa (*"✔ Copia en Supabase activa"*). Otra opción es un disco persistente con
`Datos__Directorio=/ruta/del/disco`.

---

Las secciones 4.1 a 4.3 explican la **alternativa manual** (archivos y variables de entorno). Lo
guardado desde la página tiene prioridad sobre ellas.

La configuración manual está dividida en dos partes:

| Qué | Dónde | ¿Se sube a GitHub? |
|---|---|---|
| URL, endpoint, parámetro, timeout | `ConsultaIntegradaDncd/appsettings.json` | Sí |
| **API Keys** | *user-secrets* (en cada computadora) o variables de entorno (en el servidor) | **No, nunca** |

### 4.1 URL y endpoints (`appsettings.json`)

Abran `ConsultaIntegradaDncd/appsettings.json` y reemplacen los valores de ejemplo
(`https://URL-PUBLICA-GRUPO-X`) con los datos reales que entregue cada grupo:

```json
"Bancaria": {
  "Nombre": "Datos bancarios",
  "Grupo": "A",
  "BaseUrl": "https://url-real-del-grupo-a",
  "Endpoint": "/api/clientes",
  "ParametroCedula": "cedula",
  "FormatoCedula": "Automatico",
  "HeaderApiKey": "X-API-Key",
  "ApiKey": "",
  "TimeoutSegundos": 10,
  "Reintentos": 1
}
```

Qué significa cada campo:

| Campo | Descripción |
|---|---|
| `BaseUrl` | URL pública del servidor del grupo, con HTTPS y sin `/` al final. |
| `Endpoint` | Ruta de consulta por cédula, por ejemplo `/api/clientes`. |
| `ParametroCedula` | Nombre del parámetro en la URL. Normalmente `cedula`. |
| `FormatoCedula` | `Automatico` (por defecto) envía `00112345678` y, si esa API no encuentra registros (o responde 400), repite con `001-1234567-8`. `SinGuiones` / `ConGuiones` envían solo ese formato. |
| `HeaderApiKey` | Encabezado donde va la clave. Normalmente `X-API-Key`. |
| `ApiKey` | **Dejar vacío aquí.** Se configura con user-secrets. |
| `TimeoutSegundos` | Tiempo máximo de espera antes de marcar la fuente como "tiempo agotado". |
| `Reintentos` | Reintentos ante error de conexión, 502, 503 o 504. |

La aplicación arma la URL así: `{BaseUrl}{Endpoint}?{ParametroCedula}={cedula}`.
Ejemplo: `https://url-real-del-grupo-a/api/clientes?cedula=00100000001`.

### 4.2 API Keys en desarrollo (user-secrets)

Cada integrante lo hace **una vez en su propia computadora**, desde la carpeta del proyecto Blazor:

```powershell
cd ConsultaIntegradaDncd
```
```powershell
dotnet user-secrets set "ApisExternas:Bancaria:ApiKey" "CLAVE_DEL_GRUPO_A"
```
```powershell
dotnet user-secrets set "ApisExternas:Policial:ApiKey" "CLAVE_DEL_GRUPO_B"
```
```powershell
dotnet user-secrets set "ApisExternas:Judicial:ApiKey" "CLAVE_DEL_GRUPO_C"
```

Para comprobar lo que quedó guardado:

```powershell
dotnet user-secrets list
```

En Visual Studio también se puede hacer con clic derecho sobre `ConsultaIntegradaDncd` →
**Administrar secretos de usuario**, que abre un `secrets.json` con este formato:

```json
{
  "ApisExternas:Bancaria:ApiKey": "CLAVE_DEL_GRUPO_A",
  "ApisExternas:Policial:ApiKey": "CLAVE_DEL_GRUPO_B",
  "ApisExternas:Judicial:ApiKey": "CLAVE_DEL_GRUPO_C"
}
```

Los secretos se guardan fuera del repositorio, en
`%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`, por eso no se suben a GitHub.

### 4.3 API Keys en un servidor (variables de entorno)

Si la aplicación se publica en un servidor, las claves se definen como variables de entorno
(doble guion bajo `__` en lugar de `:`):

```
ApisExternas__Bancaria__ApiKey=CLAVE_DEL_GRUPO_A
ApisExternas__Policial__ApiKey=CLAVE_DEL_GRUPO_B
ApisExternas__Judicial__ApiKey=CLAVE_DEL_GRUPO_C
```

Cualquier otro campo se puede sobrescribir igual, por ejemplo `ApisExternas__Bancaria__BaseUrl`.

---

## 5. Ejecutar la aplicación

### Visual Studio

1. Abrir `CasoDNCD.sln`.
2. Clic derecho en `ConsultaIntegradaDncd` → **Establecer como proyecto de inicio**.
3. Elegir el perfil `https` y presionar **F5**.
4. Se abre `https://localhost:7030`.

### Línea de comandos

```powershell
dotnet run --project ConsultaIntegradaDncd --launch-profile https
```

Luego abrir `https://localhost:7030` en el navegador.

### VS Code

1. Abrir la vista **Ejecutar y depurar** (icono ▶ con el insecto, o `Ctrl+Shift+D`).
2. En el desplegable de arriba elegir **"Blazor Consulta Integrada"** y presionar ▶ (o **F5**).
3. Se abre `https://localhost:7030` en el navegador.

> ⚠️ **Ojo con la configuración elegida.** `.vscode/launch.json` tiene varias:
>
> | Configuración | Qué abre |
> |---|---|
> | **Blazor Consulta Integrada** | ✅ La app del trabajo final |
> | API DNCD | Nuestra API (Swagger en `/swagger`) |
> | WinForms DNCD | El programa de escritorio viejo del segundo parcial |
> | API + WinForms DNCD | La API y el programa de escritorio viejo, **no la app Blazor** |
>
> Si al presionar F5 se abre una ventana de escritorio o Swagger en lugar de la página de
> consulta, la configuración elegida no es la correcta. La elegida aparece también en la barra
> inferior azul de VS Code.

Para ver datos de nuestra propia API mientras se prueba, ejecutar primero **"API DNCD"** y
después **"Blazor Consulta Integrada"** (ver [8.1](#81-probar-sin-las-api-de-los-otros-grupos)).

### Uso

1. Escribir una cédula ficticia: `00100000001` o `001-0000000-1`.
2. Presionar **Consultar**. Mientras se consulta aparece un indicador por cada fuente.
3. Se muestra:
   - **Resumen:** API consultadas, con resultados, sin registros, con errores y tiempo total.
   - **Una tarjeta por fuente** (con un color por grupo) con su tabla de registros, el aviso de
     "sin registros" o el mensaje de error.
   - **Ver detalle:** cada fila tiene un botón que abre una ventana con todos los datos de ese
     registro (expediente, ficha, cuenta…). Se cierra con **Cerrar**, la **✕** o haciendo clic fuera.
   - **Historial** de las consultas de la sesión, con un botón **Ver** para volver a cada resultado.

### Gestión de casos DNCD (`/casos`)

En el encabezado, **"Gestión de casos DNCD"** abre la página para administrar los expedientes de
**nuestra** API (Grupo D). Usa todos sus endpoints:

| Sección | Qué hace | Endpoint |
|---|---|---|
| **Registrar nuevo caso** | Formulario con nombre, cédula, tipo de caso y descripción. Muestra arriba el número que se asignará (*"Se asignará EXP-2026-015"*). Al guardar confirma el expediente creado. | `GET …/siguiente-expediente`, `POST /api/casos` |
| **Buscar casos** | Por cédula o número de expediente. Muestra **todos** los casos de la cédula, con cuántos son. | `GET /api/casos?cedula=` |
| **Estado** | Selector en cada caso: Abierto, En proceso, Cerrado. | `PATCH /api/casos/{id}/estado` |
| **Eliminar** | Pide confirmación antes de borrar. | `DELETE /api/casos/{id}` |

Necesita su propia configuración en `ConsultaIntegradaDncd`: la URL de nuestra API en
`appsettings.json` y **la clave de GrupoD** (la que tiene permiso de escritura) en user-secrets:

```json
"ApiDncd": {
  "BaseUrl": "https://localhost:7237",
  "ApiKey": "",
  "TimeoutSegundos": 10
}
```

```powershell
cd ConsultaIntegradaDncd
```
```powershell
dotnet user-secrets set "ApiDncd:ApiKey" "dncd_CLAVE_DE_GRUPOD"
```

Cuando la API esté publicada, cambiar `BaseUrl` por su URL pública. Para usar esta página hay que
tener **nuestra API ejecutándose** (configuración "API DNCD" en VS Code).

---

## 6. Cómo funciona por dentro

Se usa **Blazor Server**: el código C# se ejecuta en el servidor y el navegador solo recibe el HTML,
así que las API Keys nunca llegan al navegador (requisito de seguridad de la sección 4 del documento).

```
Navegador ──SignalR──► Blazor Server (ConsultaIntegradaDncd)
                         │
                         ├─ Components/Pages/Home.razor                 ← pantalla de consulta
                         ├─ Components/Shared/ResumenPanel.razor        ← resumen general
                         ├─ Components/Shared/ResultadoFuenteCard.razor ← resultados por fuente
                         ├─ Components/Shared/DetalleRegistroModal.razor ← detalle de un registro
                         ├─ Components/Pages/Casos.razor           ← gestión de casos de nuestra API
                         ├─ Components/Pages/Configuracion.razor   ← URL/clave de cada grupo desde la app
                         ├─ Services/ConfiguracionApisStore.cs     ← guarda App_Data/apis-externas.json
                         ├─ Services/SupabaseAuthService.cs        ← inicio de sesión con Supabase Auth
                         ├─ Services/AdminSesionService.cs         ← sesión para la configuración
                         ├─ Services/DncdCasosService.cs           ← GET/POST/PATCH/DELETE a nuestra API
                         │
                         ├─ Services/ConsultaIntegradaService.cs ← lanza las 3 consultas con Task.WhenAll
                         ├─ Services/ApiExternaService.cs        ← HttpClient, X-API-Key, errores, JSON
                         ├─ Services/CedulaValidator.cs          ← validación y formato de la cédula
                         ├─ Models/RespuestaApi.cs               ← contrato JSON acordado
                         ├─ Models/ResultadoFuente.cs            ← resultado procesado y resumen
                         └─ Configuration/ApiExternaOptions.cs   ← URL, endpoint, clave, timeout
                                     │
              ┌──────────────────────┼──────────────────────┐
              ▼                      ▼                      ▼
     API Grupo A (bancaria)  API Grupo B (policial)  API Grupo C (judicial)
```

La lógica de consumo de API está separada de la interfaz: los componentes `.razor` solo llaman a
`ConsultaIntegradaService`.

### Flujo de una consulta

1. `Home.razor` valida la cédula con `CedulaValidator`: debe tener 11 dígitos. `00112345678`,
   `001-1234567-8`, `001 1234567 8` y `001.1234567.8` son **la misma cédula**. Mientras se escribe,
   una máscara deja solo números, pone los guiones automáticamente y no permite más de 11 dígitos.
   Si está vacía o es inválida, se muestra el mensaje y **no se llama a ninguna API**.
2. `ConsultaIntegradaService` inicia las tres consultas a la vez y espera a que terminen con
   `Task.WhenAll`. El tiempo total es aproximadamente el de la API más lenta, no la suma.
3. `ApiExternaService`, para cada fuente:
   1. arma la URL con la cédula;
   2. agrega el encabezado `X-API-Key` con la clave de esa fuente;
   3. envía la solicitud con un `HttpClient` creado por `IHttpClientFactory`, con su propio timeout;
   4. reintenta ante fallos transitorios;
   5. convierte el JSON en `RespuestaApi` y luego en `ResultadoFuente`.
4. Cada fuente captura sus propios errores, así que si una API falla las otras siguen funcionando.

### Contrato JSON que deben respetar las API

```json
{
  "success": true,
  "cedula": "00100000001",
  "totalRegistros": 2,
  "data": [
    { "id": 1, "descripcion": "Registro de ejemplo", "fecha": "2026-10-15", "estado": "Activo" },
    { "id": 2, "descripcion": "Segundo registro", "fecha": "2026-10-20", "estado": "Cerrado" }
  ]
}
```

Sin registros: `"totalRegistros": 0` y `"data": []`.

Los campos dentro de `data` pueden ser distintos en cada grupo: la tabla genera sus columnas
automáticamente a partir de ellos (`numeroExpediente` o `numero_expediente` se muestran como
"Numero expediente").

### Cómo se interpreta cada respuesta

| Respuesta de la API | Qué muestra la aplicación |
|---|---|
| 200 con `success: true` y registros | Tabla con los registros |
| 200 con `success: true` y `data: []` | "Sin registros" |
| 200 con `success: false` | Error con el mensaje de la API |
| 200 con JSON inválido | Error: no cumple el contrato |
| 400 | Error: solicitud inválida |
| 401 | Error: API Key incorrecta o ausente |
| 403 | Error: la clave no tiene permiso |
| 404 con JSON | "Sin registros" (la API confirmó que la cédula no existe) |
| 404 sin JSON | Error: endpoint incorrecto |
| 5xx | Error interno del servidor de la API |
| Sin respuesta en el tiempo límite | Error: tiempo de espera agotado |
| Servidor caído, DNS o URL incorrecta | Error de conexión |

Una fuente con error **nunca** se cuenta como "sin registros", porque no confirmó nada.

---

## 7. Nuestra API (Grupo D)

Esta es la API que entregamos a los grupos A, B y C.

### Endpoint

```
GET /api/casos?cedula=00100000001
X-API-Key: <clave que entregamos a los otros grupos>
```

- Acepta la cédula con o sin guiones, y también números de expediente `EXP-AAAA-NNN`.
- Sin parámetro o con formato inválido → `400` con `success: false`.
- Sin clave o con clave incorrecta → `401`.
- Sin registros → `200` con `totalRegistros: 0` y `data: []`.
- Si el servidor no tiene ninguna API Key configurada → `503` (no responde datos sin protección).
- Si la cédula tiene **varios casos**, los devuelve todos, del más antiguo al más reciente.
- Documentación interactiva en `/swagger` (botón **Authorize** para poner la clave).

### Todos los endpoints

| Método y ruta | Qué hace | Quién puede usarlo |
|---|---|---|
| `GET /api/casos?cedula=…` | Todos los casos de una cédula (o el de un expediente `EXP-AAAA-NNN`) | Cualquier clave válida |
| `GET /api/casos/siguiente-expediente` | Número que recibirá el próximo caso (vista previa) | Cualquier clave válida |
| `POST /api/casos` | Crea un caso; **la API asigna el número de expediente** | Solo `ClientesConEscritura` |
| `PATCH /api/casos/{id}/estado` | Cambia el estado: `Abierto`, `En proceso` o `Cerrado` | Solo `ClientesConEscritura` |
| `DELETE /api/casos/{id}` | Elimina un caso | Solo `ClientesConEscritura` |

Los demás grupos solo pueden **consultar**: si intentan crear, modificar o eliminar reciben `403`.
Quién puede escribir se define en `ApiDncdCaso/appsettings.json`:

```json
"ClientesConEscritura": [ "GrupoD" ]
```

Solo `GrupoD` puede escribir. La clave general (`ApiKey`) es de solo consulta.

#### Crear un caso

```
POST /api/casos
X-API-Key: <clave de GrupoD>
Content-Type: application/json

{
  "nombre_ciudadano": "Juan Pérez",
  "documento_identidad": "00112345678",
  "tipo_caso": "Investigación de Sustancias",
  "descripcion": "Descripción del caso…"
}
```

- **No se envía el número de expediente.** La API busca el mayor `EXP-{año}-NNN` de la base de
  datos y le suma 1 (si el último es `EXP-2026-012`, el nuevo es `EXP-2026-013`). Al cambiar de año
  empieza en `EXP-2027-001`. Si dos personas crean un caso a la vez y el número choca, la API lo
  recalcula y reintenta.
- La cédula se acepta con o sin guiones y **se guarda siempre como `000-0000000-0`**, para que
  luego se encuentre igual se busque como se busque.
- Validaciones: nombre (3–150 caracteres), cédula de 11 dígitos, tipo de caso (hasta 100) y
  descripción (5–2000). Si algo falla responde `400` con la lista de errores.
- Respuesta `201`:
  ```json
  {
    "success": true,
    "message": "Caso EXP-2026-013 creado exitosamente.",
    "numeroExpediente": "EXP-2026-013",
    "data": { "id": 13, "numeroExpediente": "EXP-2026-013", "nombreCiudadano": "Juan Pérez", "…": "…" }
  }
  ```

#### Cambiar estado y eliminar

```
PATCH /api/casos/13/estado        { "estado": "Cerrado" }
DELETE /api/casos/13
```

Si el ID no existe responden `404`. Si Supabase no permite la operación responden `502` con un
mensaje explicando que falta el permiso (ver [Permisos en Supabase](#permisos-en-supabase)).

### Permisos en Supabase

La tabla `casos_dncd` tiene seguridad por filas (RLS). Con la clave **publishable**, Supabase
permite **leer y crear** casos, pero **no actualizar ni eliminar**. Si la API usa esa clave,
"Cambiar estado" y "Eliminar" responden *"La base de datos no permite…"*.

> ✅ **Configuración elegida por el equipo: opción A.** Verificado el 30/11/2026 con la clave
> secret: buscar, crear (secuencia EXP-2026-013 → 014), cambiar estado y eliminar funcionan.
> Cada integrante que ejecute la API en su PC debe guardar la clave secret en sus propios
> user-secrets (pídanla por un canal privado; **no** es la misma que se entrega a los otros grupos).

Hay dos formas de habilitarlo. **Se recomienda la opción A.**

**A. Que la API use la clave secreta de Supabase (recomendado).** La clave *secret* (o
*service_role*) ignora RLS y solo vive en el servidor de nuestra API, nunca en el navegador ni en
el repositorio. Así nadie puede borrar datos llamando a Supabase directamente.

1. En Supabase: *Project Settings → API Keys* → copiar la clave **secret** (`sb_secret_…`).
2. Guardarla en lugar de la publishable:
   ```powershell
   cd ApiDncdCaso
   ```
   ```powershell
   dotnet user-secrets set "Supabase:Key" "sb_secret_LA_CLAVE"
   ```
   En el servidor: variable de entorno `Supabase__Key`.

**B. Agregar políticas para la clave publishable.** En Supabase: *SQL Editor*, ejecutar:

```sql
create policy "API DNCD puede actualizar casos" on public.casos_dncd
  for update to anon using (true) with check (true);

create policy "API DNCD puede eliminar casos" on public.casos_dncd
  for delete to anon using (true);
```

⚠️ La clave publishable está en el historial público del repositorio, así que con la opción B
**cualquiera** podría modificar o borrar casos llamando a Supabase directamente, sin pasar por
nuestra API. Úsenla solo si aceptan ese riesgo para el trabajo académico.

Respuesta de ejemplo:

```json
{
  "success": true,
  "cedula": "00100000001",
  "totalRegistros": 1,
  "data": [
    {
      "id": 1,
      "numeroExpediente": "EXP-2026-001",
      "nombreCiudadano": "Nombre Ficticio",
      "documentoIdentidad": "001-0000000-1",
      "tipoCaso": "Ejemplo",
      "descripcion": "Registro de ejemplo",
      "fecha": "2026-10-15",
      "estado": "Abierto"
    }
  ]
}
```

### API Keys de nuestra API: una por grupo

Cada grupo que consume nuestra API recibe **su propia clave**. Así:

- si un grupo pierde o filtra su clave, se cambia solo la suya sin afectar a los demás;
- el registro (log) de la API anota qué grupo hizo cada consulta, por ejemplo
  `Consulta de GrupoB: GET /api/casos?cedula=00112345678` (nunca se escribe la clave).

Las claves se guardan en la sección `ApiKeys` (nombre del grupo → clave). En
`ApiDncdCaso/appsettings.json` solo están los nombres, **con valores vacíos**:

```json
"ApiKeys": {
  "GrupoA": "",
  "GrupoB": "",
  "GrupoC": "",
  "GrupoD": ""
}
```

Los valores reales van en user-secrets (en la PC) o en variables de entorno (en el servidor).
`GrupoD` es la clave para nuestras propias pruebas.

#### Paso 1. Generar una clave por grupo

En PowerShell, ejecutar este comando **una vez por cada grupo** y copiar el resultado:

```powershell
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); 'dncd_' + [Convert]::ToBase64String($b).TrimEnd('=').Replace('+','-').Replace('/','_')
```

Genera algo como `dncd_Qm9yN2xXk…` (43 caracteres aleatorios), imposible de adivinar. No inventen
claves a mano como `grupoA123`.

#### Paso 2. Guardar las claves en la PC (user-secrets)

Desde la carpeta `ApiDncdCaso`:

```powershell
cd ApiDncdCaso
```
```powershell
dotnet user-secrets set "ApiKeys:GrupoA" "dncd_CLAVE_GENERADA_PARA_A"
```
```powershell
dotnet user-secrets set "ApiKeys:GrupoB" "dncd_CLAVE_GENERADA_PARA_B"
```
```powershell
dotnet user-secrets set "ApiKeys:GrupoC" "dncd_CLAVE_GENERADA_PARA_C"
```
```powershell
dotnet user-secrets set "ApiKeys:GrupoD" "dncd_CLAVE_GENERADA_PARA_NOSOTROS"
```

Y la clave de la base de datos:

```powershell
dotnet user-secrets set "Supabase:Key" "CLAVE_DE_SUPABASE"
```

Para revisar lo guardado:

```powershell
dotnet user-secrets list
```

En Visual Studio también se puede hacer con clic derecho en `ApiDncdCaso` →
**Administrar secretos de usuario**, que abre un `secrets.json` así:

```json
{
  "ApiKeys:GrupoA": "dncd_CLAVE_GENERADA_PARA_A",
  "ApiKeys:GrupoB": "dncd_CLAVE_GENERADA_PARA_B",
  "ApiKeys:GrupoC": "dncd_CLAVE_GENERADA_PARA_C",
  "ApiKeys:GrupoD": "dncd_CLAVE_GENERADA_PARA_NOSOTROS",
  "Supabase:Key": "CLAVE_DE_SUPABASE"
}
```

#### Paso 3. Configurarlas en el servidor (variables de entorno)

En el panel del hosting donde está publicada la API (sección *Environment variables*, *App
settings* o similar), crear estas variables (doble guion bajo `__` en lugar de `:`) y reiniciar
la API:

| Variable | Valor |
|---|---|
| `ApiKeys__GrupoA` | clave del grupo A |
| `ApiKeys__GrupoB` | clave del grupo B |
| `ApiKeys__GrupoC` | clave del grupo C |
| `ApiKeys__GrupoD` | nuestra clave de pruebas |
| `Supabase__Key` | clave de Supabase |

#### Paso 4. Entregar las claves

Enviar a cada grupo **solo su clave**, por un canal privado (WhatsApp, Teams, correo), junto con
la URL pública y el endpoint `GET /api/casos?cedula=`. Nunca en el repositorio ni en capturas.

#### Cambiar o revocar la clave de un grupo

- **Cambiarla:** generar una nueva (paso 1), reemplazarla con `dotnet user-secrets set` (o en la
  variable del servidor), reiniciar la API y enviarla al grupo. La anterior deja de funcionar.
- **Revocarla:** dejar el valor vacío. Una clave vacía queda desactivada:
  ```powershell
  dotnet user-secrets remove "ApiKeys:GrupoB"
  ```
- **Agregar otro cliente** (por ejemplo, el docente): añadir otra entrada, como
  `ApiKeys:Docente`. No hay que cambiar código.

#### Opción simple: una clave general para todos los grupos (la que usamos)

En lugar de una clave por grupo, se puede usar **una sola clave general** para los grupos A, B y C:

| Variable (Render) | Para qué | Permisos |
|---|---|---|
| `ApiKey` | Clave general que se entrega a **todos** los grupos | Solo consulta (`GET`) |
| `ApiKeys__GrupoD` | Nuestra clave (la usa la página "Gestión de casos") | Consulta y escritura |

En el registro y en `/health` la clave general aparece como `ClaveGeneral`. Como no está en
`ClientesConEscritura`, quien la use **no puede crear, modificar ni eliminar** casos (403).

Para pasar a la clave general en Render: borrar `ApiKeys__GrupoA`, `ApiKeys__GrupoB` y
`ApiKeys__GrupoC`, crear `ApiKey` con una clave generada (paso 1) y **Save Changes**.

En el servidor, eliminar la variable de entorno `ApiKey`.

### Ejecutarla en local

```powershell
dotnet run --project ApiDncdCaso --launch-profile https
```

Swagger queda en `https://localhost:7237/swagger`. El archivo `ApiDncdCaso/ApiDncdCaso.http`
tiene solicitudes de prueba listas para Visual Studio o VS Code.

### Swagger (documentación interactiva)

Swagger está activo también cuando la API se hospeda, porque es la forma en que los otros grupos
prueban nuestra API.

| URL | Qué hace | ¿Pide API Key? |
|---|---|---|
| `https://NUESTRA-API/` | Redirige a la documentación | No |
| `https://NUESTRA-API/swagger` | Documentación interactiva | No (para verla) |
| `https://NUESTRA-API/swagger/v1/swagger.json` | Especificación OpenAPI (para importar en Postman) | No |
| `https://NUESTRA-API/health` | Comprobación de estado para el hosting: `{ "estado": "ok" }` | No |
| `https://NUESTRA-API/api/casos…` | La API | **Sí** |

**Cómo probar un endpoint en Swagger:**

1. Abrir `/swagger` y pulsar **Authorize** (candado verde).
2. Escribir la API Key en `X-API-Key` → **Authorize** → **Close**. Swagger la recuerda en ese navegador.
3. Abrir un endpoint (por ejemplo `GET /api/Casos`) → **Try it out** → escribir la cédula → **Execute**.
4. Abajo se ve la URL llamada, el código HTTP, la respuesta JSON y el tiempo que tardó.

Cada endpoint muestra su descripción, sus parámetros y los códigos que puede responder (200,
400, 401, 403, 404…). Esa información sale de los comentarios `///` de `CasosController.cs`, que se
compilan en un archivo XML (`<GenerateDocumentationFile>` en el `.csproj`).

Para **apagar** Swagger (por ejemplo, después de la presentación), definir la variable de entorno
`Swagger__Habilitado=false`. La raíz `/` mostrará entonces un resumen en JSON.

### Hospedar la API (despliegue)

La API ya está preparada para la mayoría de hostings:

- **Puerto:** si la plataforma define la variable `PORT` (Render, Railway, Fly.io…), la API escucha
  en ese puerto automáticamente.
- **HTTPS detrás de proxy:** la plataforma recibe el HTTPS y reenvía la petición a la API. La API
  lee las cabeceras `X-Forwarded-*`, así que sabe que la petición original era HTTPS: no hay
  bucles de redirección y Swagger usa la URL correcta.
- **Comprobación de estado:** configurar en la plataforma la ruta `/health`.

**Importante: en el servidor no existen los user-secrets.** Todo lo secreto se define como
**variables de entorno** en el panel del hosting (doble guion bajo `__` en lugar de `:`):

| Variable | Valor | Obligatoria |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | Recomendada |
| `Supabase__Key` | Clave **secret** de Supabase (`sb_secret_…`) | Sí |
| `ApiKey` | Clave general para los grupos A, B y C (solo consulta) | Sí (o una por grupo: `ApiKeys__GrupoA`…) |
| `ApiKeys__GrupoD` | Nuestra clave (la usa la página de gestión de casos) | Sí |
| `Swagger__Habilitado` | `false` para apagar Swagger | No |

Sin `Supabase__Key` la API responde error de configuración, y sin ninguna `ApiKeys__…` responde
`503`.

**Publicar los archivos** (para hostings donde se suben los archivos, como IIS o Azure App Service):

```powershell
dotnet publish ApiDncdCaso -c Release -o publicar/api
```

Se sube el contenido de la carpeta `publicar/api`. El comando de inicio es
`dotnet ApiDncdCaso.dll`.

**Después de publicar:**

1. Abrir `https://NUESTRA-API/health` → debe responder `{"estado":"ok"}`.
2. Abrir `https://NUESTRA-API/swagger`, pulsar **Authorize** con nuestra clave y probar
   `GET /api/Casos` con `001-1234567-8`.
3. Enviar a cada grupo la URL pública, el endpoint `GET /api/casos?cedula=` y **su** clave.

### Desplegar en Render (API + app Blazor)

El repositorio ya trae todo lo necesario:

| Archivo | Para qué |
|---|---|
| `render.yaml` | *Blueprint*: crea los dos servicios de una vez |
| `ApiDncdCaso/Dockerfile` | Imagen de la API |
| `ConsultaIntegradaDncd/Dockerfile` | Imagen de la app Blazor |
| `*/.dockerignore` | Evita subir `bin/`, `obj/` y la configuración local |

Render compila las imágenes en su servidor; no hace falta instalar Docker en la PC.

#### Paso 1 · Crear la tabla de configuración en Supabase (una sola vez)

En el plan gratis de Render **el disco se borra** cada vez que el servicio se duerme o se
redespliega. Para no perder lo que se guarda en "Configuración de APIs", la app guarda una copia
en Supabase y la recupera al arrancar. En Supabase → **SQL Editor**, ejecutar:

```sql
create table if not exists public.configuracion_app (
  clave       text primary key,
  valor       jsonb not null,
  actualizado timestamptz not null default now()
);

-- RLS activado y SIN políticas: nadie puede leerla con la clave publishable;
-- solo el servidor de la app, que usa la clave secret.
alter table public.configuracion_app enable row level security;
```

#### Paso 2 · Crear los servicios en Render

1. Entrar a [render.com](https://render.com) con la cuenta de GitHub.
2. **New + → Blueprint** → elegir el repositorio `Caso-DNCD` → Render lee `render.yaml` y muestra
   dos servicios: `api-dncd-grupo-d` y `consulta-integrada-dncd`.
3. Render pide las variables secretas. Llenarlas así:

| Servicio | Variable | Valor |
|---|---|---|
| api-dncd-grupo-d | `Supabase__Key` | Clave **secret** de Supabase |
| api-dncd-grupo-d | `ApiKey` | Clave general para los grupos A, B y C (solo consulta) |
| api-dncd-grupo-d | `ApiKeys__GrupoD` | Nuestra clave |
| consulta-integrada-dncd | `ApiDncd__BaseUrl` | URL de la API en Render (ver paso 3); al principio puede quedar vacía |
| consulta-integrada-dncd | `ApiDncd__ApiKey` | **El mismo valor** que `ApiKeys__GrupoD` |
| consulta-integrada-dncd | `Supabase__SecretKey` | Clave **secret** de Supabase (para la copia de la configuración) |

4. **Apply**. La primera compilación tarda unos minutos. Cuando terminen, cada servicio tiene su
   URL, por ejemplo `https://api-dncd-grupo-d.onrender.com`.

#### Paso 3 · Conectar la app con la API

En Render → `consulta-integrada-dncd` → **Environment** → poner en `ApiDncd__BaseUrl` la URL de
la API (`https://api-dncd-grupo-d.onrender.com`, sin `/` al final) → **Save Changes**. Render
reinicia la app.

#### Paso 4 · Comprobar

1. `https://api-dncd-grupo-d.onrender.com/health` → `{"estado":"ok"}`.
2. `https://api-dncd-grupo-d.onrender.com/swagger` → **Authorize** con nuestra clave → probar
   `GET /api/Casos` con `001-1234567-8`.
3. `https://consulta-integrada-dncd.onrender.com` → consultar `001-1234567-8`.
4. **Configuración de APIs** → iniciar sesión → debe decir *"✔ Copia en Supabase activa"* →
   guardar los datos de los grupos A, B y C.
5. **Gestión de casos DNCD** → buscar `001-1234567-8`.

#### Cosas a saber de Render gratis

- **Se duerme tras 15 minutos sin visitas.** La primera petición después tarda 30–60 s en
  responder (las otras API pueden marcarlo como "tiempo agotado"). Antes de una demostración,
  abran `/health` de los dos servicios para despertarlos, o suban el tiempo de espera de esa
  fuente en "Configuración de APIs".
- **El disco se borra** al dormir o redesplegar: la configuración de APIs se recupera de Supabase
  automáticamente (por eso el paso 1).
- Cada `git push` a `main` vuelve a desplegar (`autoDeploy: true`).
- Si un despliegue falla, los detalles están en Render → el servicio → **Logs**.

### Datos de prueba verificados

Con la base de datos de Supabase activa, nuestra API devuelve:

| Cédula enviada | Resultado |
|---|---|
| `001-1234567-8` o `00112345678` | 200 · 1 registro: **EXP-2026-001**, Juan Pérez, "Investigación de Sustancias", Abierto |
| `00199999999` (no existe) | 200 · `totalRegistros: 0`, `data: []` |
| `123-45678-9` (9 dígitos) | 400 · formato inválido (una cédula tiene 11 dígitos) |
| Sin `X-API-Key` | 401 |

Las cédulas deben tener **11 dígitos**; si en la base de datos hay documentos guardados con otro
formato, no se encontrarán.

---

## 8. Pruebas mínimas y evidencias

Pruebas que pide el documento (sección 11). Guarden una captura de pantalla de cada una en la
carpeta `docs/` como evidencia.

| # | Prueba | Cómo reproducirla | Resultado esperado |
|---|---|---|---|
| 1 | Cédula con registros en las tres API | Usar la cédula de prueba acordada entre los grupos | Tres tarjetas con registros |
| 2 | Cédula con registros en una sola API | Cédula que solo existe en una fuente | Una con registros y dos "Sin registros" |
| 3 | Cédula sin registros en ninguna API | Cédula ficticia que no exista | Tres "Sin registros" |
| 4 | API no disponible | Cambiar el `BaseUrl` de una fuente a `https://localhost:1` | Esa fuente con error de conexión; las demás funcionan |
| 5 | API Key incorrecta | `dotnet user-secrets set "ApisExternas:Policial:ApiKey" "clave-mala"` | Error HTTP 401 en esa fuente |
| 6 | Cédula vacía o inválida | Dejar el campo vacío o escribir `abc` | Mensaje de validación; no se consulta |

Después de las pruebas 4 y 5, **restauren** la URL y la clave correctas.

Cédulas de prueba acordadas con los otros grupos (completar):

| Cédula | Grupo A | Grupo B | Grupo C | Para la prueba |
|---|---|---|---|---|
| `_____________` | ✔ | ✔ | ✔ | 1 |
| `_____________` | ✔ | ✘ | ✘ | 2 |
| `_____________` | ✘ | ✘ | ✘ | 3 |

### 8.1 Probar sin las API de los otros grupos

Mientras los grupos A, B y C no entreguen sus URL y claves, se puede comprobar que la app funciona
conectando **temporalmente** una de las fuentes a nuestra propia API.

1. Ejecutar nuestra API (en VS Code, configuración **"API DNCD"**, o con
   `dotnet run --project ApiDncdCaso --launch-profile https`).
2. Desde la carpeta `ConsultaIntegradaDncd`, apuntar la fuente "Judicial" a nuestra API:
   ```powershell
   dotnet user-secrets set "ApisExternas:Judicial:Nombre" "Casos DNCD (prueba temporal)"
   ```
   ```powershell
   dotnet user-secrets set "ApisExternas:Judicial:BaseUrl" "https://localhost:7237"
   ```
   ```powershell
   dotnet user-secrets set "ApisExternas:Judicial:Endpoint" "/api/casos"
   ```
   ```powershell
   dotnet user-secrets set "ApisExternas:Judicial:ApiKey" "LA_CLAVE_DE_NUESTRA_API"
   ```
3. Ejecutar **"Blazor Consulta Integrada"** y consultar `001-1234567-8`.
4. Resultado esperado (verificado el 27/11/2026):
   - Resumen: 3 API consultadas · 1 con resultados · 0 sin registros · 2 con errores.
   - Grupo A y Grupo B: error *"No se ha configurado la API Key de esta fuente"* (todavía no tienen datos).
   - Grupo C: tabla con el expediente **EXP-2026-001** de Juan Pérez.
   - **Ver detalle** abre la ventana con todos los campos del expediente; **Cerrar** la cierra.
   - Con `00199999999`: *"La consulta fue exitosa, pero no existen registros para esta cédula."*
   - Con `abc`: *"La cédula debe tener 11 dígitos"*, sin llamar a ninguna API.
5. **Al terminar, borrar la configuración temporal** para no confundirla con la del grupo C real:
   ```powershell
   dotnet user-secrets remove "ApisExternas:Judicial:Nombre"
   ```
   ```powershell
   dotnet user-secrets remove "ApisExternas:Judicial:BaseUrl"
   ```
   ```powershell
   dotnet user-secrets remove "ApisExternas:Judicial:Endpoint"
   ```
   ```powershell
   dotnet user-secrets remove "ApisExternas:Judicial:ApiKey"
   ```

---

## 9. Guía para la defensa individual

En la demostración el docente puede pedirle a cualquier integrante que explique estos puntos
(sección 12.1). Aquí está dónde se encuentra cada uno en el código:

| Pregunta del docente | Respuesta corta | Dónde está |
|---|---|---|
| ¿Cómo se consume una API con HttpClient? | Se crea el cliente con `IHttpClientFactory`, se arma un `HttpRequestMessage` GET y se envía con `SendAsync`. | `Services/ApiExternaService.cs`, método `ConsultarAsync` y `EnviarConReintentosAsync`; registro de clientes en `Program.cs` (línea 21) |
| ¿Dónde se configura la API Key? | URL en `appsettings.json`; la clave en user-secrets. Se envía en el encabezado `X-API-Key`. | `appsettings.json` (sección `ApisExternas`), `Configuration/ApiExternaOptions.cs`, `ApiExternaService.cs` línea 81 |
| ¿Cómo se procesa una respuesta JSON? | `JsonSerializer.Deserialize<RespuestaApi>` convierte el JSON al modelo del contrato y luego cada registro se pasa a texto para la tabla. | `Models/RespuestaApi.cs`, `ApiExternaService.cs` método `ProcesarRespuesta` (línea 112) |
| Modificar una cédula y ejecutar otra consulta | Cambiar el texto del campo y presionar **Consultar** de nuevo. | `Components/Pages/Home.razor`, método `ConsultarAsync` |
| ¿Cómo se manejan las excepciones? | `try/catch` por fuente: `TaskCanceledException` (timeout), `HttpRequestException` (conexión), `JsonException` (JSON inválido) y códigos HTTP con `switch`. | `ApiExternaService.cs`, líneas 54–66 y método `ProcesarRespuesta` |
| ¿Qué pasa si una API no está disponible? | Solo esa fuente muestra error; las otras siguen, porque cada consulta captura sus errores y nunca lanza la excepción hacia `Task.WhenAll`. | `ApiExternaService.cs` (catch) y `ConsultaIntegradaService.cs` |
| ¿Cómo se ejecutan las consultas concurrentemente? | Se crean las tres tareas sin esperarlas y luego `await Task.WhenAll(tareas)`. | `Services/ConsultaIntegradaService.cs`, línea 39 |

**Recomendación:** antes de la presentación, cada integrante debe ejecutar la app, hacer las 6
pruebas y recorrer estos archivos por su cuenta.

---

## 10. Problemas comunes

| Síntoma | Causa probable | Solución |
|---|---|---|
| Las tres fuentes dicen "No se ha configurado la API Key" | Faltan los user-secrets en esa computadora | Repetir la [sección 4.2](#42-api-keys-en-desarrollo-user-secrets) |
| Las tres fuentes dicen "Error de conexión" | URLs de ejemplo sin reemplazar, o sin Internet | Revisar `BaseUrl` en `appsettings.json` |
| Una fuente da 401 | Clave incorrecta o con espacios | `dotnet user-secrets list` y corregirla |
| Una fuente da "404 – Endpoint no encontrado" | `Endpoint` mal escrito | Confirmar la ruta con el grupo dueño de la API |
| Una fuente da "Sin registros" con una cédula que sí existe | Esa API guarda la cédula en otro formato | Dejar el formato en **Automático** (prueba ambos) en *Configuración de APIs* |
| "Tiempo de espera agotado" | La API está lenta o dormida (servidores gratuitos tardan en despertar) | Repetir la consulta o subir `TimeoutSegundos` |
| Windows dice *"An Application Control policy has blocked this file"* (o VS Code queda en *"Paused on exception"* con `FileLoadException`) | **Smart App Control** bloquea la DLL recién compilada porque no está firmada. **No es el certificado HTTPS.** Ver [10.1](#101-smart-app-control) | Ver [10.1](#101-smart-app-control) |
| Firefox muestra *"Warning: Potential Security Risk"* en `https://localhost:7030` | Firefox no confía en el certificado de desarrollo de .NET | **Advanced → Accept the Risk and Continue**, o usar Edge/Chrome tras `dotnet dev-certs https --trust` |
| Al presionar F5 se abre una ventana de escritorio o Swagger | Está elegida otra configuración de VS Code | Elegir **"Blazor Consulta Integrada"** (ver [sección 5](#vs-code)) |
| Error de certificado HTTPS en local | Certificado de desarrollo no confiable | `dotnet dev-certs https --trust` |
| La API del Grupo D responde 503 | No tiene ninguna API Key configurada | Ver [sección 7](#api-keys-de-nuestra-api-una-por-grupo) |
| "Configuración de APIs" dice *"La configuración está bloqueada"* | Falta `Supabase:Url` o `Supabase:PublishableKey` en `appsettings.json` | Revisar la sección `Supabase` |
| *"Correo o contraseña incorrectos"* | El usuario no existe en Supabase Auth o la contraseña es otra | Revisar en *Authentication → Users* |
| *"Su usuario no tiene el rol admin"* | Está activado `"RolAdmin": "admin"` y el usuario no tiene ese rol | Asignar el rol (sección 4.0) o dejar `"RolAdmin": ""` |
| *"El correo de este usuario no está confirmado"* | Se creó sin *Auto Confirm User* | En *Authentication → Users*, confirmar el usuario |
| *"Demasiados intentos fallidos"* en la configuración | 5 intentos incorrectos en esa pestaña | Recargar la página |
| La configuración guardada desapareció tras desplegar | El hosting borra los archivos en cada despliegue | Disco persistente + `Datos__Directorio` (sección 4.0) |
| "Cambiar estado" o "Eliminar" dicen *"La base de datos no permite…"* | Supabase no da permiso de UPDATE/DELETE a la clave publishable | Ver [Permisos en Supabase](#permisos-en-supabase) |
| Un grupo recibe 403 al crear o eliminar | Su clave es de solo lectura (correcto) | Solo `ClientesConEscritura` puede escribir |
| La página de casos dice "La API DNCD no está configurada" | Falta `ApiDncd:ApiKey` | `dotnet user-secrets set "ApiDncd:ApiKey" "…"` en `ConsultaIntegradaDncd` |
| Un grupo recibe 401 de nuestra API | Su clave no coincide, tiene espacios o fue revocada | Revisar `ApiKeys:GrupoX` con `dotnet user-secrets list` (o la variable del servidor) |

### 10.1 Smart App Control

Windows 11 puede traer activado **Smart App Control**, que solo deja ejecutar programas firmados
por un editor de confianza o conocidos por Microsoft. Cada compilación de .NET genera una DLL nueva
sin firmar, así que Windows **a veces** la bloquea (por eso puede funcionar un rato y luego no).

**Cómo confirmarlo** (PowerShell):

```powershell
Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy' | Select-Object VerifiedAndReputablePolicyState
```

`1` = activado, `2` = en evaluación, `0` = desactivado. El visor de eventos
(*Microsoft-Windows-CodeIntegrity/Operational*) muestra el bloqueo con el mensaje
*"did not meet the … signing level requirements"*.

**Opciones:**

| Opción | ¿Sirve? |
|---|---|
| Firmar la DLL con un certificado propio (autofirmado) | ❌ Smart App Control no lo acepta |
| Desactivar Smart App Control en *Seguridad de Windows → Control de aplicaciones y navegador → Configuración de Smart App Control* | ✅ Lo resuelve. Windows **no permite reactivarlo** sin reinstalar o restablecer el sistema; Defender sigue protegiendo. Decisión de cada uno. |
| Ejecutar desde otra PC (laboratorio, compañero) | ✅ Sin tocar la seguridad del equipo |

---

## 11. Reglas del equipo

- **Nunca subir claves a GitHub.** Ni en `appsettings.json`, ni en código, ni en capturas. Si una
  clave se subió por error, avisar al grupo dueño para que la cambie.
- Las claves se comparten **por un canal privado** del equipo, no en el repositorio ni en issues.
- `bin/` y `obj/` no se suben (ya están en `.gitignore`).
- Trabajar en una rama propia y unir los cambios con un *pull request*.
- No modificar los datos ni la estructura de nuestra API sin avisar a los otros grupos: ellos
  dependen de ella durante las pruebas y la presentación.
- Usar solo datos ficticios.

### Mejoras opcionales ya incluidas

- Historial de consultas de la sesión.
- Medición del tiempo de respuesta de cada API y del tiempo total.
- Reintento controlado cuando una API no está disponible.
- Indicadores visuales y un color distinto por fuente.
- Visualización de detalles mediante ventana modal ("Ver detalle" en cada registro).
