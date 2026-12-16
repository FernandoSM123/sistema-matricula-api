# API — Sistema de Matrícula

API REST en .NET 10 + EF Core para el sistema de matrícula. Los requerimientos están en `docs/requerimientos.md` y las pautas de arquitectura en `docs/arquitectura.md`.

## Estructura

```
src/
  Matricula.Api             Controllers, middleware, Program.cs, configuración
  Matricula.Application     Servicios (casos de uso), DTOs, validadores, interfaces
  Matricula.Domain          Entidades, enums y reglas de negocio puras
  Matricula.Infrastructure  EF Core (AppDbContext, configuraciones, migraciones), correo, seeds (admin y datos de prueba)
tests/
  Matricula.UnitTests
  Matricula.IntegrationTests
```

Dependencias: `Api → Application → Domain`, `Infrastructure → Application`. `Api` referencia `Infrastructure` solo para registrar dependencias.

## Requisitos

- .NET SDK 10
- PostgreSQL 17 instalado localmente (puerto 5432)
- Herramienta de EF: `dotnet tool install --global dotnet-ef`
- smtp4dev para ver los correos en desarrollo: `dotnet tool install --global Rnwood.Smtp4dev`

## Levantar el entorno

En Windows, `dev.cmd` (en la raíz de `API`) abre dos ventanas: una con smtp4dev y otra con la API en `dotnet watch`, que muestra las URLs disponibles. Puedes ejecutarlo con doble clic o con `.\dev.cmd` desde la terminal. Con `dotnet watch`, los cambios se aplican al guardar. Si un cambio necesita reiniciar la API, se reinicia sola, y con `Ctrl+R` puedes forzar el reinicio.

Antes de la primera ejecución, y cada vez que haya migraciones nuevas, actualiza la base de datos con el comando `dotnet ef database update` de abajo.

Paso a paso, sin el script:

```bash
smtp4dev --smtpport=2525 --urls=http://localhost:5080   # en otra terminal; bandeja web en http://localhost:5080
dotnet ef database update --project src/Matricula.Infrastructure --startup-project src/Matricula.Api
dotnet run --project src/Matricula.Api
```

- Documentación interactiva (Scalar): http://localhost:5022/scalar
- Health check: http://localhost:5022/health

## Configuración y credenciales

Los archivos `appsettings.json` y `appsettings.Development.json` solo guardan la **estructura** de la configuración, con valores por defecto para desarrollo (`Username=postgres;Password=postgres`, los mismos del `docker-compose.yml`). Si tu PostgreSQL usa esas credenciales, no necesitas configurar nada más. Las credenciales reales nunca se suben al repositorio:

- **Desarrollo:** [user-secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) de .NET, guardados fuera del proyecto, en tu perfil de usuario.
- **Otros entornos:** variables de entorno (`ConnectionStrings__Matricula`, `Smtp__Host`, …).

En Development, los user-secrets se cargan después de los `appsettings*.json`, así que sobrescriben los valores por defecto sin cambiar el código.

### Configurar user-secrets (una sola vez por equipo)

1. Desde la carpeta `API`, inicializa los secrets del proyecto (si el `.csproj` ya tiene un `<UserSecretsId>`, omite este paso):

   ```powershell
   dotnet user-secrets init --project src/Matricula.Api
   ```

2. Crea el archivo `secrets.json` en:

   ```
   %APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json
   ```

   `<UserSecretsId>` es el GUID que aparece en `src/Matricula.Api/Matricula.Api.csproj`. Si la carpeta no existe, créala. En Visual Studio también puedes abrirlo con clic derecho en el proyecto → *Manage User Secrets*.

3. Copia `secrets.example.json` (en la raíz) como tu `secrets.json` y reemplaza los valores de ejemplo. La plantilla tiene todos los secretos que usa la API, con comentarios. Si solo necesitas la conexión, basta con esto:

   ```json
   {
     "ConnectionStrings": {
       "Matricula": "Host=localhost;Port=5432;Database=matricula;Username=postgres;Password=\"TU_CONTRASEÑA\""
     }
   }
   ```

   Si la contraseña contiene `;`, `"` o `'`, enciérrala entre comillas dobles escapadas (`\"...\"`) como en el ejemplo.

   Con valores sin caracteres especiales también puedes usar el comando `dotnet user-secrets set "ConnectionStrings:Matricula" "<cadena>" --project src/Matricula.Api`. En PowerShell, las comillas dentro del valor se pierden, así que en ese caso edita el archivo a mano.

4. Comprueba lo que quedó guardado:

   ```powershell
   dotnet user-secrets list --project src/Matricula.Api
   ```

Para quitar un valor, usa `dotnet user-secrets remove "<clave>" --project src/Matricula.Api`. Para borrarlos todos, usa `dotnet user-secrets clear --project src/Matricula.Api`.

> El `secrets.json` se guarda en texto plano, sin cifrar. Solo sirve para que las credenciales no terminen en el repositorio. No usar en producción.

### Todas las claves

Como variable de entorno, cada clave usa `__` en lugar de `:` (por ejemplo `Jwt__Key`). Las marcadas como **secreto** van solo en user-secrets o en variables de entorno, nunca en `appsettings*.json`.

> **Si ya tenías user-secrets de antes de la corrección `nombres`**, renombra las claves en tu `secrets.json` (`%APPDATA%\Microsoft\UserSecrets\<id>\secrets.json`, o *Manage User Secrets* en Visual Studio): `Jwt:Clave` → `Jwt:Key`, `AdminSeed:ContrasenaTemporal` → `AdminSeed:TemporaryPassword`, `Smtp:Usuario`/`Contrasena` → `Smtp:User`/`Password` y `DatosPrueba:Habilitado`/`Contrasena`/`Semilla` → `TestData:Enabled`/`Password`/`Seed`. Sin `Jwt:Key` la API no arranca y el error lo dice; en cambio, las claves viejas de `DatosPrueba` se ignoran **sin aviso** y la siembra no se ejecuta.

> **Si ya tenías user-secrets de antes del módulo `modo-demo`**, renombra `AdminSeed:TemporaryPassword` → `AdminSeed:Password`:
>
> ```powershell
> dotnet user-secrets remove "AdminSeed:TemporaryPassword" --project src/Matricula.Api
> dotnet user-secrets set "AdminSeed:Password" "<tu contraseña>" --project src/Matricula.Api
> ```
>
> En una BD que ya tiene administradores, la clave vieja ya no se usa: al arrancar, el administrador inicial queda marcado como propietario y conserva su contraseña.

| Clave | Secreto | Por defecto | Para qué |
|---|---|---|---|
| `ConnectionStrings:Matricula` | **Sí** | En Development, `postgres`/`postgres` en `localhost:5432` | Conexión a PostgreSQL. Sin ella, la API no arranca |
| `Jwt:Key` | **Sí** | — | Firma de los tokens. Obligatoria, de 32 caracteres o más |
| `Jwt:Issuer`, `Jwt:Audience` | No | `matricula-api`, `matricula-app` | Emisor y audiencia de los tokens |
| `Jwt:AccessTokenMinutes` | No | `15` | Vigencia del token de acceso (RN-50) |
| `Jwt:RefreshTokenMinutes` | No | `480` | Duración máxima de la sesión desde el ingreso; renovarla no la extiende (RF-60, RN-50). Debe ser mayor que `AccessTokenMinutes` |
| `AdminSeed:Password` | **Sí** | — | Contraseña definitiva del administrador inicial (propietario). Obligatoria mientras no haya administradores; solo se usa al crearlo |
| `AdminSeed:Correo`, `Cedula`, `Nombre`, `Apellidos`, `Telefono` | No | Datos genéricos (`admin@instituto.local`, John Doe) | Datos del administrador inicial |
| `Smtp:Host`, `Smtp:Port`, `Smtp:UseSsl` | No | En Development, `localhost:2525` (smtp4dev), sin SSL | Servidor de correo |
| `Smtp:User`, `Smtp:Password` | **Sí** | Vacíos | Solo si el servidor SMTP pide autenticación |
| `Smtp:SenderEmail`, `Smtp:SenderName` | No | `no-responder@instituto.local`, `Sistema de Matrícula` | Remitente de los correos |
| `Smtp:TimeoutSeconds` | No | `15` | Segundos que se espera al servidor SMTP en cada paso; al vencer, el envío cuenta como fallido y queda en el registro de errores (COR-12). Entre 1 y 300 |
| `Cors:AllowedOrigins` | No | En Development, `http://localhost:5173` | Orígenes de los frontends |
| `ForwardedHeaders:ClientIpHeader` | No | Vacío (`X-Forwarded-For`) | Solo detrás de un proxy (`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`): el encabezado con la IP del cliente. En Render, `CF-Connecting-IP` (SPEC-16-despliegue) |
| `Institute:TimeZone` | No | `America/Costa_Rica` | Zona de la fecha de hoy |
| `ErrorLog:RetentionDays` | No | `90` | Días que se guarda el registro de errores |
| `TestData:Enabled` | No | `false` | Activa la siembra de datos de prueba, en cualquier entorno |
| `TestData:Password` | **Sí** | — | Contraseña de las cuentas de prueba (no la del administrador inicial) |
| `TestData:Seed`, `Cursos`, `Aulas`, `Profesores`, `Estudiantes`, `GruposPerPeriodo`, `MaxMatriculasPerEstudiante`, `Errores` | No | Ver "Datos de prueba" | Cantidades de la siembra |
| `Demo:Enabled` | No | `false` | Crea las cuentas de demostración (RF-62) |
| `Demo:Password` | **Sí** | — | Contraseña común de las cuentas de demostración. Obligatoria con `Demo:Enabled`; se publica para los visitantes |
| `Demo:Administrador`, `Demo:Profesor`, `Demo:Estudiante` (`Correo`, `Cedula`, `Nombre`, `Apellidos`, `Telefono`) | No | `admin.demo@demo.local`, `profesor.demo@demo.local`, `estudiante.demo@demo.local` | Datos de cada cuenta de demostración |
| `EmailLimits:DailyTotal`, `EmailLimits:DailyPerRecipient` | No | `50`, `3` | Topes diarios de correos, en total y por destinatario (RN-54). Mayores que cero, y el segundo no mayor que el primero |
| `ASPNETCORE_ENVIRONMENT` | No | `Development` con `dotnet run` | Entorno. Los user-secrets y Scalar solo funcionan en `Development` |

### CORS

La sección `Cors:AllowedOrigins` indica desde qué orígenes (URL del frontend) el navegador puede llamar a la API:

| Archivo | Valor |
|---|---|
| `appsettings.json` | `[]`: no se permite ningún origen (valor seguro por defecto) |
| `appsettings.Development.json` | `["http://localhost:5173"]` (provisional, hasta definir el puerto del frontend) |

Para cambiarlo en desarrollo, edita `appsettings.Development.json`. En otros entornos, usa variables de entorno con un índice por origen:

```powershell
$env:Cors__AllowedOrigins__0 = "https://matricula.ejemplo.com"
$env:Cors__AllowedOrigins__1 = "https://admin.ejemplo.com"
```

La lista se lee al arrancar, así que hay que reiniciar la API después de cambiarla. CORS solo afecta a los navegadores; herramientas como `curl` o Scalar no lo necesitan.

La política también expone dos encabezados de respuesta que el navegador no deja leer desde otro origen si no se declaran (`Access-Control-Expose-Headers`):
- `Retry-After`: los segundos de espera de un `429`, para que el frontend muestre cuánto falta y deshabilite el envío ese tiempo.
- `Location`: la ruta del recurso creado en un `201`.

Ver [COR-02](correcciones/COR-02-encabezados-cors.md).

### Institute (zona horaria)

La opción `Institute:TimeZone` define qué día es "hoy" para el sistema. Está en `appsettings.json` con el valor `America/Costa_Rica`. Es un identificador [IANA](https://en.wikipedia.org/wiki/List_of_tz_database_time_zones) y no es un secreto.

```json
"Institute": {
  "TimeZone": "America/Costa_Rica"
}
```

**Por qué existe:** el periodo vigente, las fechas de matrícula y retiro (RN-04, RN-10), la fecha de registro del estudiante y la validación de la fecha de nacimiento comparan fechas sin hora. Con la fecha UTC, desde las 18:00 en Costa Rica el sistema ya estaría en el día siguiente y, por ejemplo, cerraría la matrícula seis horas antes de tiempo.

**Cómo se usa en el código:** `ILocalClock.Today()` es el único punto que calcula la fecha de hoy. Las marcas de tiempo (`FechaCreacion`, vencimientos de temporales, tokens) siguen en UTC con `TimeProvider`.

Para cambiarla, edita `appsettings.json` o, en otros entornos, usa una variable de entorno y reinicia la API:

```powershell
$env:Institute__TimeZone = "America/Costa_Rica"
```

Si la opción falta o no es una zona válida, **la API no arranca** y lo indica en el error. Esto también ocurre si el entorno no tiene datos de zonas horarias, como algunas imágenes mínimas de Docker: hay que instalarlos (`tzdata`) y no activar la globalización invariante.

### Jwt

La API emite tokens JWT firmados con una clave simétrica (HS256), y junto a ellos un refresh token para renovar la sesión (`POST /api/v1/auth/refresh`). `Issuer`, `Audience`, `AccessTokenMinutes` (15) y `RefreshTokenMinutes` (480) están en `appsettings.json`; para probar los vencimientos se pueden bajar en user-secrets (por ejemplo, 1 y 3). la **clave** va solo en user-secrets o en la variable de entorno `Jwt__Key`. Sin una clave de al menos 32 caracteres, **la API no arranca** y lo indica en el error.

Para generar una clave aleatoria en PowerShell:

```powershell
[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
```

y agrégala a tu `secrets.json`:

```json
"Jwt": { "Key": "<la clave generada>" }
```

Cambiar la clave invalida todos los tokens emitidos (hay que volver a iniciar sesión).

### AdminSeed (primer administrador)

Al arrancar, si no existe ningún administrador, la API crea uno con los datos genéricos de `appsettings.json` (`admin@instituto.local`, John Doe, cédula `000000000`) y la contraseña definitiva de `AdminSeed:Password`, que va solo en user-secrets o en `AdminSeed__Password`. Es la cuenta del **propietario** (RN-53): solo ella misma puede modificarla, desactivarla o reenviarse una temporal.

```json
"AdminSeed": { "Password": "TuClave123" }
```

- Debe cumplir la política de contraseñas: al menos 8 caracteres, una mayúscula y un número.
- No se envía por correo: es la que configuras. Entra directo, sin cambio obligatorio.
- Si no hay administradores y falta la clave, la API no arranca y lo indica.
- Solo se usa al crear la cuenta. Después se cambia desde la API (`POST /api/v1/auth/cambiar-contrasena`) o se recupera con el olvido de contraseña; si reinicias la BD, vuelve al valor de la clave.
- En una BD de antes del módulo `modo-demo`, el arranque marca como propietario al primer administrador sin creador, sin cambiar su contraseña.

**Primer ingreso:**

1. Aplica las migraciones y arranca la API (ver arriba).
2. `POST /api/v1/auth/login` con `admin@instituto.local` y la contraseña de `AdminSeed:Password`.
3. Con ese token, `PUT /api/v1/administradores/1` reemplaza los datos genéricos por los reales.

En Scalar, pega el `accessToken` en la autenticación Bearer. `src/Matricula.Api/Matricula.Api.http` tiene el recorrido completo.

### Datos de prueba

Para no crear datos a mano, la API puede sembrar al arrancar cursos, aulas, tres periodos (pasado, vigente y futuro), profesores, estudiantes, grupos con horarios y matrículas. Los datos se generan con [Bogus](https://github.com/bchavez/Bogus) y cumplen las reglas del sistema: sin traslapes, con cupos consistentes y con grupos y matrículas en todos sus estados. El detalle está en `specs/SPEC-10-datos-prueba.md`.

**Activarlo** en user-secrets. La contraseña de las cuentas de prueba debe cumplir la política (8 caracteres, una mayúscula y un número):

```json
"TestData": { "Enabled": true, "Password": "TuPrueba123" }
```

La siembra se ejecuta en cualquier entorno (también en la demo publicada) si se cumplen las dos condiciones:

- `TestData:Enabled` es `true`;
- la BD no tiene datos de negocio (con datos, escribe "La BD ya tiene datos" y no hace nada).

Si la configuración no es válida, por ejemplo sin `Password` o con una cantidad fuera de rango, la API no arranca y el error nombra la clave. La siembra no envía correos y nunca escribe la contraseña en el log.

**Empezar de cero** (borra todos los datos de la BD de desarrollo):

```bash
dotnet ef database drop --force --project src/Matricula.Infrastructure --startup-project src/Matricula.Api
dotnet ef database update --project src/Matricula.Infrastructure --startup-project src/Matricula.Api
dotnet run --project src/Matricula.Api
```

Al arrancar, el log muestra un resumen con la semilla usada, los totales y los grupos y matrículas por estado.

Fuera de desarrollo, los datos de prueba también crean los errores de prueba de `registro_error`. Para no crearlos, configura `TestData__Errores=0`.

Los periodos se llaman `<año> - <romano> ciclo` (por ejemplo, `2026 - II ciclo`) según el cuatrimestre de su inicio de clases. La siembra también crea errores de prueba en `registro_error` para el listado de errores (`GET /api/v1/errores`): su descripción y su mensaje empiezan con `[DATO DE PRUEBA]` y no son errores reales.

**Cuentas** (con `TestData:Password`, salvo el administrador inicial):

| Correo | Caso |
|---|---|
| `admin@instituto.local` | El administrador inicial. No es una cuenta de prueba: conserva la contraseña de `AdminSeed:Password` |
| `profesor1@prueba.test` | Profesor con grupos en los periodos pasado y vigente |
| `estudiante1@prueba.test` | Estudiante con matrículas en los periodos pasado y vigente |
| `profesor2@prueba.test`, `estudiante2@prueba.test` | Con cambio obligatorio pendiente: la contraseña es una temporal que vence a las 72 horas. Para renovarla, se vuelve a sembrar |
| `nombre.apellido.N@prueba.test` | El resto. Alrededor de un 10 % de los estudiantes y un profesor están desactivados |

**Cantidades** (en `appsettings.json`, se cambian en user-secrets o en `appsettings.Development.json`):

| Clave | Por defecto | Rango |
|---|---|---|
| `Seed` | `null` (datos distintos en cada siembra) | Un número reproduce siempre los mismos datos |
| `Cursos` | 8 | 1–200 |
| `Aulas` | 5 | 1–100 |
| `Profesores` | 6 | 1–200 |
| `Estudiantes` | 30 | 0–5000 |
| `GruposPerPeriodo` | 5 | 0–200 |
| `MaxMatriculasPerEstudiante` | 2 | 0–6 |
| `Errores` | 40 | 0–500. Errores de prueba para el listado de errores; con alguno, se agregan 3 vencidos que la depuración borra al arrancar |

Si los profesores o las aulas no alcanzan para todos los grupos sin traslapes, se crean menos grupos y el log lo advierte. Con los valores por defecto, la siembra tarda alrededor de 1 segundo.

### Modo demo (publicar la API para que otros la prueben)

Para una demo pública, la API puede crear una cuenta fija por rol con una contraseña conocida (RF-62). Nadie puede modificar, desactivar ni eliminar esas cuentas, ni cambiarles la contraseña, ni siquiera desde la propia cuenta (RN-53). Cerrar sesión en ellas termina solo la sesión actual, para no sacar a los demás visitantes (RN-52). El detalle está en `specs/SPEC-15-modo-demo.md`.

```json
"Demo": { "Enabled": true, "Password": "TuDemo123" }
```

| Correo | Rol |
|---|---|
| `admin.demo@demo.local` | Administrador |
| `profesor.demo@demo.local` | Profesor |
| `estudiante.demo@demo.local` | Estudiante |

- Se crean al arrancar, después de los datos de prueba. En cada arranque, si ya existen, solo se vuelve a aplicar la contraseña si cambiaste `Demo:Password`.
- Si alguien ya registró uno de esos correos, esa cuenta no se toca y el log lo advierte.
- Las respuestas de administrador, estudiante, profesor y perfil traen `proteccion` (`Ninguna`, `Propietario` o `Demo`), para que el frontend oculte las acciones bloqueadas. Intentarlas responde `409` con `code: "RN-53"`.
- Los datos que los visitantes crean se conservan. Para limpiar, reinicia la BD (ver "Empezar de cero").

**Topes de correo (RN-54).** Aplican siempre, con o sin demo: como máximo `EmailLimits:DailyTotal` correos al día (50) y `EmailLimits:DailyPerRecipient` al mismo destinatario (3). Los que pasan el tope no se envían: la operación se completa igual (con `correoEnviado: false` y `topeCorreoAlcanzado: true` donde existe, COR-12) y el log lo advierte. Los contadores están en memoria y se reinician al reiniciar la API.

En producción, todo va por variables de entorno, por ejemplo:

```
AdminSeed__Password=...  Demo__Enabled=true  Demo__Password=...  TestData__Enabled=true  TestData__Password=...
EmailLimits__DailyTotal=50  EmailLimits__DailyPerRecipient=3
```

## Endpoints sin sesión y límites de peticiones

Todo endpoint exige un token, salvo estos, que tienen un límite de peticiones por IP. Al superarlo responden `429` con `Retry-After`. Los contadores viven en memoria y se reinician al reiniciar la API.

| Endpoint | Límite |
|---|---|
| `POST /api/v1/auth/login` | 10 por minuto |
| `POST /api/v1/auth/olvido-contrasena` | 5 cada 15 minutos |
| `POST /api/v1/estudiantes/registro` (registro público de estudiantes) | 10 cada 15 minutos |

También están abiertos, sin límite, las consultas públicas de solo lectura `GET /api/v1/oferta-academica` y `GET /api/v1/periodos/vigente` (COR-01), además de `/health`, y en `Development` OpenAPI y Scalar (en `Production` están apagados).

## Migraciones

```bash
dotnet ef migrations add <Nombre> --project src/Matricula.Infrastructure --startup-project src/Matricula.Api --output-dir Persistence/Migrations
dotnet ef database update --project src/Matricula.Infrastructure --startup-project src/Matricula.Api
```

## Pruebas

```bash
dotnet test tests/Matricula.UnitTests          # unitarias: reglas puras del dominio, sin BD ni configuración
dotnet test tests/Matricula.IntegrationTests   # integración: los 79 endpoints por HTTP, sobre PostgreSQL local (~3 min)
```

**Preparar las pruebas de integración** (una vez por equipo):

1. Tener PostgreSQL corriendo con un usuario que pueda crear bases de datos (`postgres` puede). No se usa Docker.
2. Si la contraseña de `postgres` no es `postgres`, darle la cadena de conexión en los user-secrets de la API:
   ```powershell
   dotnet user-secrets set "ConnectionStrings:MatriculaTests" "Host=localhost;Port=5432;Database=matricula_tests;Username=postgres;Password=TU_CONTRASEÑA" --project src/Matricula.Api
   ```
   o en la variable de entorno `ConnectionStrings__MatriculaTests`, que tiene prioridad.
3. No hace falta crear `matricula_tests`: cada corrida la borra y la vuelve a crear con las migraciones, y la vacía antes de cada prueba. El nombre de la BD debe terminar en `_tests`; si no, la corrida se detiene sin tocar nada, así que nunca borra la BD de desarrollo `matricula`.

Cómo filtrar por regla, endpoint o tipo de caso, cómo está organizada la suite y la lista de verificación para agregar una prueba: [`tests/Matricula.IntegrationTests/README.md`](tests/Matricula.IntegrationTests/README.md). Qué casos cubre cada endpoint: [`tasks/14-pruebas-integracion/cobertura.md`](tasks/14-pruebas-integracion/cobertura.md).

Las dos suites deben quedar en verde antes de cerrar una tarea. Para revisar a mano siguen disponibles Scalar (http://localhost:5022/scalar), `src/Matricula.Api/Matricula.Api.http` y smtp4dev (http://localhost:5080).

## Docker (opcional)

`docker-compose.yml` levanta PostgreSQL (:5432) y smtp4dev (:2525, web :5080) con `docker compose up -d`, como alternativa a instalarlos localmente. No es necesario para desarrollar.

El `Dockerfile` de la raíz no es para desarrollar: construye la imagen que se publica en Render (ver *Despliegue*).

## Despliegue

La API está publicada en **https://sistema-matricula-api.onrender.com** con planes gratuitos. El detalle y las decisiones están en [`specs/SPEC-16-despliegue.md`](specs/SPEC-16-despliegue.md).

```
GitHub (PR → main) ──► GitHub Actions: build-test ─► docker ─► deploy
                                                                │ deploy hook + API de Render
                                                                ▼
                    Cloudflare ─► Render (contenedor: EF bundle, luego la API) ─► Neon (PostgreSQL)
                                                                              └─► Brevo (SMTP, puerto 2525)
```

### Qué hace la CI/CD (`.github/workflows/ci.yml`)

| Job | Cuándo | Qué hace |
|---|---|---|
| `build-test` | Cada PR hacia `main` y cada push a `main` | `dotnet build -c Release` (warnings = errores) y las dos suites, con PostgreSQL 17 como *service container* del runner. Sube los `.trx` como artefacto `test-results` |
| `docker` | Después de `build-test` | Construye la imagen y la prueba de punta a punta con un PostgreSQL desechable: migraciones con el bundle, arranque en `Production`, `/health`, login del administrador inicial, y `/scalar` y `/openapi/v1.json` en `404` |
| `deploy` | Solo en un push a `main`, con los dos anteriores en verde | Llama al deploy hook de Render con `ref=<commit>`, sigue el despliegue con la API de Render hasta `live` (máximo 20 min) y verifica `/health` en la URL publicada |

`main` está protegida (ruleset `proteger-main`): solo se cambia con un pull request, y `build-test` y `docker` deben pasar. Los cambios se trabajan en una rama, se abre el PR, se espera la CI en verde y se mezcla: el despliegue es automático.

**Secretos y variables de GitHub** (*Settings → Secrets and variables → Actions*):

| Nombre | Tipo | Valor |
|---|---|---|
| `RENDER_DEPLOY_HOOK_URL` | Secreto | Render → el servicio → *Settings → Deploy Hook* (`https://api.render.com/deploy/srv-…?key=…`) |
| `RENDER_API_KEY` | Secreto | Render → *Account Settings → API Keys* (`rnd_…`) |
| `RENDER_SERVICE_ID` | Secreto | El id del servicio con su prefijo, `srv-…` (está en la URL del panel) |
| `RENDER_SERVICE_URL` | Variable | `https://sistema-matricula-api.onrender.com`, sin barra al final |

### La imagen (`Dockerfile`)

Dos etapas: la primera publica la API y genera un **EF bundle** (`efbundle`, un ejecutable con las migraciones); la final (`aspnet:10.0`, usuario sin privilegios, puerto 8080) ejecuta al arrancar `./efbundle` contra `ConnectionStrings__Matricula` y después la API. Así **cada despliegue aplica solo las migraciones pendientes** antes de atender peticiones; si una migración falla, el contenedor no arranca y Render mantiene la versión anterior. Las siembras (administrador inicial, cuentas de demostración, datos de prueba) las hace la API al arrancar, como en desarrollo.

### Montar el despliegue desde cero

1. **Neon** (neon.tech): un proyecto propio para esta API, región AWS `us-east-1`, con una BD `matricula`. Copiar la cadena del endpoint **directo** (no el *pooler*) y pasarla al formato de Npgsql:
   ```
   Host=<endpoint>.neon.tech;Port=5432;Database=matricula;Username=<usuario>;Password=<contraseña>;SSL Mode=VerifyFull;Channel Binding=Require;Connection Idle Lifetime=60
   ```
2. **Brevo** (brevo.com): una cuenta gratuita, un remitente verificado y una clave SMTP (*Configuración → SMTP y API*). El servidor es `smtp-relay.brevo.com`, **puerto 2525**: el plan gratuito de Render bloquea la salida a los puertos 25, 465 y 587.
3. **Render** (render.com): *New Web Service* → este repositorio → runtime **Docker**, región Virginia, plan Free, rama `main`, *Health Check Path* `/health` y **Auto-Deploy en Off** (despliega la CI). Variables de entorno:

   | Variable | Valor |
   |---|---|
   | `ASPNETCORE_ENVIRONMENT` | `Production` (Scalar y el OpenAPI quedan apagados) |
   | `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true`: Render y Cloudflare están delante de la API |
   | `ForwardedHeaders__ClientIpHeader` | `CF-Connecting-IP`: la IP real del cliente, para el rate limiting |
   | `PORT` | `8080` |
   | `ConnectionStrings__Matricula` | **Secreto.** La cadena de Neon del paso 1 |
   | `Jwt__Key` | **Secreto.** Una clave aleatoria nueva (`openssl rand -base64 48`), distinta de la de desarrollo |
   | `AdminSeed__Correo`, `AdminSeed__Password` | Un correo real del propietario (para poder usar el olvido de contraseña) y su contraseña (**secreto**) |
   | `Smtp__Host`, `Smtp__Port`, `Smtp__UseSsl` | `smtp-relay.brevo.com`, `2525`, `true` (STARTTLS) |
   | `Smtp__User`, `Smtp__Password`, `Smtp__SenderEmail` | El usuario SMTP de Brevo, la clave SMTP (**secreto**) y el remitente verificado |
   | `Demo__Enabled`, `Demo__Password` | `true` y la contraseña pública de las cuentas de demostración (RN-26) |
   | `TestData__Enabled`, `TestData__Password` | `true` y la contraseña de las cuentas sembradas (RN-26) |
   | `Cors__AllowedOrigins__0` | El origen del SPA. Hoy, `http://localhost:5173`, para probar el SPA local contra la API publicada; cambiarlo cuando el SPA se publique |

4. **GitHub:** los secretos y la variable de la tabla anterior, y el ruleset de `main` (PR obligatorio con 0 aprobaciones, checks `build-test` y `docker`; no exigir `deploy`, que en los PR queda *skipped*).
5. El primer despliegue: un push a `main` (o *Manual Deploy* en Render). Comprobar `/health` y el login del propietario.

**Nunca** se ponen estos valores en `appsettings*.json` ni en el repositorio, que es público.

### Operación

- **Logs:** Render → el servicio → *Logs*. Ahí salen los avisos que no van al registro de errores, como el tope de correos (RN-54). Los errores inesperados también se consultan en `GET /api/v1/errores`.
- **Relanzar un despliegue:** en GitHub, la corrida de `main` → *Re-run jobs*; o en Render, *Manual Deploy → Deploy latest commit*.
- **Reiniciar la BD publicada** (borra todo; vuelven el propietario, las cuentas de demostración y los datos de prueba): en Neon, borrar la BD `matricula` y crearla de nuevo con el mismo nombre y dueño, y después redesplegar en Render. El bundle crea las tablas y la API siembra los datos al arrancar.
- **Probar contra la API publicada:** en `src/Matricula.Api/Matricula.Api.http`, cambiar `@host` por la URL publicada.

### Límites de los planes gratuitos (diciembre de 2026)

- **Render:** la API se duerme tras 15 minutos sin tráfico y la primera petición tarda cerca de un minuto en despertarla; 750 horas de instancia al mes y 512 MB de memoria; sin salida a los puertos SMTP 25, 465 y 587. Los contadores en memoria (rate limiting, topes de correo) se reinician al dormirse o redesplegar.
- **Neon:** 0,5 GB por proyecto; el cómputo se suspende sin uso y la primera conexión tarda un poco más.
- **Brevo:** 300 correos al día, por debajo de lo que permiten los topes de la API (50). Con un remitente de dominio gratuito (Gmail, Outlook) algunos correos pueden llegar a spam.

### Detalles a tener en cuenta

- **Rutas que no existen:** sin token responden `401` y no `404`, porque la política de respaldo de la autorización exige sesión en toda ruta sin `[AllowAnonymous]` (también en `/scalar` en `Production`). Con token, `404`.
- **IP del cliente:** delante de Render está Cloudflare; la última IP de `X-Forwarded-For` es la de un nodo de Cloudflare y cambia en cada petición. Por eso la IP sale de `CF-Connecting-IP`, que Cloudflare llena y no deja falsificar. Si el servicio dejara de estar detrás de Cloudflare, ese encabezado faltaría y todos los clientes compartirían un contador (se notaría como `429` frecuentes).
- **Correo:** si Brevo no registra nada, el problema está antes de Brevo (puerto, credenciales). Con `Smtp:TimeoutSeconds` (15 s) un servidor que no responde queda en el registro de errores con origen `Correo` (COR-12).
