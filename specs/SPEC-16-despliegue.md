# Spec: despliegue

Módulo `despliegue` del [mapa de módulos](mapa-modulos.md): publicar la API en internet de forma gratuita y automatizar su verificación y su despliegue (CI/CD). Depende de todos los módulos, en especial de `modo-demo`, que preparó la API para usarse como demostración pública.

| Estado | Plan | Tareas | Avance |
|---|---|---|---|
| **Aprobada** | [Aprobado](../tasks/16-despliegue/plan.md) | [Aprobadas](../tasks/16-despliegue/todo.md) | 7/7 tareas |

**Historial:**
- 2026-12-15: v1 en revisión. El usuario preguntó qué es CI/CD y dónde desplegar gratis un proyecto personal de aprendizaje. Antes de redactar decidió:
  1. **Render** para la API, **Neon** para PostgreSQL y **Brevo** para el correo.
  2. Scalar y el OpenAPI siguen **solo en `Development`**: no se publican.
  3. Se implementa CI/CD con GitHub Actions.
  4. La corrección de tres inconsistencias de la documentación, detectadas al analizar el proyecto, se registra como [COR-10](../correcciones/COR-10-documentacion-desfasada.md) y se hace como la primera tarea de este módulo.
- 2026-12-15: el usuario confirmó que el repositorio es **público** (se cierra la pregunta abierta 1: GitHub Actions no tiene límite de minutos) y aprobó la spec, el plan y las tareas (7). Empieza T1, en la rama `despliegue`.
- 2026-12-15: T1 completada: [COR-10](../correcciones/COR-10-documentacion-desfasada.md) cerrada. `AGENTS.md` ya no nombra el último módulo, la fila de `datos-prueba` del mapa dice que siembra en cualquier entorno y `docs/arquitectura.md` §5.1 describe la lectura del correo del autor en `AuditCapture.GetAuthorAsync`. Solo documentos: no se corrieron las suites.
- 2026-12-15: T2 completada, **sin cambios en `src/`**: la variable integrada alcanza (decisión 2). `Fundacion/ForwardedHeadersTests` (4 pruebas): con `FORWARDEDHEADERS_ENABLED`, el límite del login separa a los clientes por `X-Forwarded-For`, solo cuenta la última IP del encabezado (un cliente no puede falsificar la suya) y el `Location` de un `201` sale con `https`; sin la variable, `X-Forwarded-For` se ignora. Ajuste previsto en el plan: `TestClientIpStartupFilter` respeta la IP que ya dieron los encabezados reenviados. Build sin warnings; 1193 unitarias y 1158 de integración en verde. La verificación con el proxy real de Render queda para T5.
- 2026-12-15: T3 completada. `.github/workflows/ci.yml` (job `build-test`) y PR [#21](https://github.com/FernandoSM123/sistema-matricula-api/pull/21). La CI encontró dos problemas que en el equipo del usuario no se veían, registrados y corregidos en [COR-11](../correcciones/COR-11-paquetes-vulnerables.md): paquetes con vulnerabilidades conocidas (NuGet Audit con la restauración desde cero; paquetes de Microsoft a 10.0.16 y `Microsoft.Bcl.Cryptography` fijado en 10.0.16) y la regla CA2026 del SDK más nuevo de la CI. No hubo fallas propias de Linux: las 1193 unitarias y las 1158 de integración pasan en `ubuntu-latest`, y la suite de integración tarda ~1,5 minutos en lugar de ~4. Verificado: una prueba rota a propósito deja el check en rojo y sube `test-results` como artefacto (corrida 49597392986); revertida, la CI vuelve a verde (corrida 49597782052). Las acciones pasaron a Node 24 (`checkout@v7`, `setup-dotnet@v6`, `upload-artifact@v7`).
- 2026-12-15: T4 completada. `Dockerfile` (dos etapas: publish y EF bundle; imagen final `aspnet:10.0` con `USER $APP_UID`), `.dockerignore` y el job `docker` de la CI. Corrida en verde 49601636411: la imagen se construye, el bundle aplica las 12 migraciones antes de arrancar (y no corre las siembras: el administrador lo crea la API después), `/health` responde en 4 s (la imagen trae los datos de zonas horarias, no hizo falta `tzdata`), el login del administrador inicial da `200` y `/scalar` y `/openapi/v1.json` dan `404`. Dos ajustes frente al plan:
  - La restauración usa `--runtime linux-x64`, porque el bundle autocontenido lo exige (`NETSDK1047`).
  - Sin token, `/scalar` responde `401` y no `404`: la política de respaldo (`Policies.SetFallbackPolicy`) exige sesión también en las rutas que no existen. Es el comportamiento de siempre de la API; la prueba de humo usa el token del login y espera `404`. En `Development`, Scalar es anónimo y responde `200`.
  - Avisos esperados en el log: la BD de la prueba no existía y EF la creó (`20004`); las llaves de DataProtection quedan en el contenedor (la API no las usa: el JWT se firma con `Jwt:Key` y las contraseñas usan `PasswordHasher`); `HttpsRedirection` no encuentra el puerto HTTPS, porque detrás de Render el HTTPS lo termina el proxy.
- 2026-12-15: T5 en progreso. El usuario creó Neon (proyecto propio, `us-east-1`, BD `matricula`, endpoint directo con `SSL Mode=VerifyFull;Channel Binding=Require;Connection Idle Lifetime=60`), Brevo y el servicio de Render (rama `despliegue`, despliegue automático apagado); el primer despliegue quedó *Live* en `https://sistema-matricula-api.onrender.com` y el bundle creó las tablas y la siembra en Neon. Verificado desde afuera: `/health` `200`, `/scalar` y `/openapi/v1.json` `401` sin token, periodo vigente y oferta académica con los datos sembrados, `http` → `301` a `https`. **Falla encontrada:** once logins seguidos desde la misma IP no dieron `429`. Delante de Render está **Cloudflare** (`Server: cloudflare`, `CF-RAY`): la última IP de `X-Forwarded-For` es la del nodo de Cloudflare y cambia en casi cada petición, así que cada login caía en otro contador. **Se corrige la decisión 2** (con aprobación del usuario): la opción `ForwardedHeaders:ClientIpHeader` en `Program.cs` cambia el encabezado del que se lee la IP; en Render vale `CF-Connecting-IP`, que Cloudflare llena con la IP real y reemplaza si el cliente la envía. Vacía por defecto: desarrollo y pruebas no cambian. Prueba nueva en `Fundacion/ForwardedHeadersTests`; 1193 unitarias y 1159 de integración en verde.
- 2026-12-15: T5, correo. Los envíos daban `correoEnviado: false` y Brevo no registraba nada: el plan gratuito de Render bloquea desde septiembre de 2025 la salida a los puertos SMTP 25, 465 y 587 (changelog de Render). Brevo también acepta SMTP en el puerto 2525, que no está bloqueado: con `Smtp__Port=2525` el correo llega. Sin cambios de código. Pendiente de revisar: el fallo de conexión no apareció en el registro de errores (debería crear un `RegistroError` de origen `Correo`), y con el tope de RN-54 la API responde igual que con un fallo real, así que el SPA invita a reintentar sin sentido. Para el SPA local se agregó en Render `Cors__AllowedOrigins__0=http://localhost:5173`, temporal hasta publicar el SPA.
- 2026-12-15: T5 completada. Verificado por el usuario desde el SPA local apuntando a Render: login del propietario (`AdminSeed__Correo`) y de la cuenta demo de administrador, oferta académica, correo de Brevo recibido (puerto 2525), `Location` con `https://` en un `201` y la API despierta sin errores tras más de 15 minutos sin tráfico. Verificado por Claude: el login número 11 desde la misma IP da `429` con `Retry-After: 60`, y un `CF-Connecting-IP` falsificado lo rechaza Cloudflare (`403`). No se probó el login desde otra red mientras la primera estaba bloqueada (opcional). Límites gratuitos vigentes según sus páginas: Render, 750 horas de instancia al mes, 512 MB y la API se duerme tras 15 minutos sin tráfico, sin salida a los puertos SMTP 25, 465 y 587; Neon, 0,5 GB por proyecto y el cómputo se suspende sin uso; Brevo, 300 correos al día. Queda abierto: el fallo de conexión SMTP con el puerto 587 no dejó ningún `RegistroError` (ver la corrección propuesta).
- 2026-12-15: [COR-12](../correcciones/COR-12-fallos-de-correo.md), con lo encontrado en T5: plazo propio del SMTP (`Smtp:TimeoutSeconds`, 15 s), para que un servidor que no responde quede en el registro de errores, y `topeCorreoAlcanzado` en las respuestas con `correoEnviado`. Implementada en esta rama y verificada en Render por el usuario: cerrada.
- 2026-12-15: T6 completada. Job `deploy` en `ci.yml` (`needs: [build-test, docker]`, solo en un push a `main`, `concurrency: deploy` sin cancelar): llama al deploy hook con `ref=<commit>` para desplegar justo el commit que pasó la CI, sigue el despliegue con la API de Render cada 15 s hasta `live` y verifica `/health`. El hook devuelve el id del despliegue (`.deploy.id`), así que no hizo falta el respaldo con el último despliegue. La concurrencia del workflow ya no cancela corridas en `main`, solo en los PR. El usuario configuró los tres secretos y la variable `RENDER_SERVICE_URL`, cambió la rama de Render a `main` (Auto-Deploy apagado) y protegió `main` con el ruleset `proteger-main` (PR obligatorio, 0 aprobaciones, checks `build-test` y `docker`). Al mezclar el PR #21, la corrida 49673684157 desplegó `ec4d24a` (`dep-dcgt68avcj2c7393adig`): `live` en un minuto y `/health` `200`, con los secretos como `***` en el log. La primera vez el job falló en la comprobación inicial porque faltaba la variable, sin llamar a Render. Queda para el PR de T7 comprobar que un PR con la CI en rojo no se puede mezclar.
- 2026-12-15: T7 completada. README con la sección *Despliegue* (diagrama, qué hace cada job, secretos de GitHub, la imagen, cómo montarlo desde cero con Neon, Brevo y Render, operación, límites gratuitos y los detalles encontrados: el `401` de las rutas que no existen, Cloudflare y `CF-Connecting-IP`, y el correo); `docs/arquitectura.md` §1 (fila de despliegue), §4 (encabezados reenviados), §8.2 (el `Dockerfile` es solo para publicar) y §9 (paso 11); `AGENTS.md` (la CI/CD, `main` protegida y los secretos de producción fuera del repositorio); el mapa (estado *Completado* y decisión 20) y el `@host` publicado en `Matricula.Api.http`. Criterios de éxito:
  1. COR-10 cerrada en T1.
  2. El check aparece en cada PR; con una prueba rota quedó en rojo (corrida 49597392986, T3). Con el ruleset `proteger-main`, GitHub no deja mezclar un PR en rojo: en el PR #22, una prueba rota temporal (`c3d3f4a`, revertida) dejó `build-test` en rojo (corrida 49680068165), `docker` y `deploy` sin correr, y el PR en *Merging is blocked* (visto por el usuario).
  3. Las dos suites pasan en Linux en cada corrida (T3 en adelante), sin cambios en Windows.
  4. `/health` `200` y `/scalar` cerrado (`401` sin token, `404` con token, ver T4); login del propietario y de la cuenta demo de administrador desde el SPA (T5). Las cuentas demo de profesor y estudiante no se probaron una por una: comparten la siembra y la contraseña con la de administrador.
  5. La temporal llegó por Brevo a un buzón real (T5, puerto 2525).
  6. El login 11 da `429` por la IP real (`CF-Connecting-IP`) y el `Location` usa `https` (T5).
  7. La mezcla del PR #21 se desplegó y verificó sola (T6); un push con la CI en rojo no llega a `deploy` por `needs`.
  8. Verificado con las 12 migraciones existentes: el bundle las aplicó en la prueba de humo de la CI (T4) y en Neon en el primer despliegue (T5), y en los despliegues siguientes no aplica nada. Todavía no hubo una migración **nueva** después de publicar; la primera que llegue se aplicará en su despliegue con el mismo mecanismo.
  9. Esta tarea.

## Objetivo

Que la API quede publicada en una URL pública con HTTPS, con los datos de prueba y las cuentas de demostración de `modo-demo`, y que:
- **CI:** cada pull request y cada push a `main` compile el proyecto sin warnings y corra las dos suites de pruebas en GitHub, sin depender de la máquina del usuario;
- **CD:** cada cambio que llega a `main` con la CI en verde se despliegue solo, con sus migraciones;
- un cambio con la compilación o las pruebas en rojo **nunca** llegue a producción.

Es un proyecto personal de aprendizaje: todo debe caber en los planes gratuitos, sin tarjeta de crédito si se puede evitar.

**Usuarios:**
- **El usuario (propietario)**, que publica y mantiene la API.
- **Los visitantes de la demo**, que usan la API desde el SPA (cuando se publique) o con un cliente HTTP.

### Alcance

1. **Corrección de la documentación** ([COR-10](../correcciones/COR-10-documentacion-desfasada.md)). Tres frases quedaron desfasadas respecto del código:
   - `AGENTS.md` dice que la numeración de los módulos llega a "14 `pruebas-integracion`".
   - La fila de `datos-prueba` en `specs/mapa-modulos.md` dice "al arrancar en `Development`", algo que dejó de ser cierto con `modo-demo` (decisión 19).
   - `docs/arquitectura.md` §5.1 dice que `ICurrentUser` no expone el correo y que "la spec del módulo decide". SPEC-08 ya lo decidió: el correo se lee de la cuenta al guardar.

2. **La API detrás del proxy de Render.** Render termina el HTTPS en su proxy y le pasa a la API la petición por HTTP, con la IP real del cliente en `X-Forwarded-For` y el esquema en `X-Forwarded-Proto`. Sin leer esos encabezados:
   - **el rate limiting** (`RateLimitPolicies.ByIp`) agruparía a todos los visitantes bajo la IP del proxy, y diez logins de cualquiera bloquearían el login de todos;
   - **el `Location` de los `201`** saldría con `http://` en lugar de `https://`.

   Se activa el middleware de encabezados reenviados de ASP.NET Core **solo en el entorno publicado**, con la variable `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`. Es una función integrada del framework y no requiere código (decisión 2). En desarrollo y en las pruebas no se activa, para que nadie pueda falsificar su IP con el encabezado.

3. **CI con GitHub Actions** (`.github/workflows/ci.yml`). Se ejecuta en cada pull request hacia `main` y en cada push a `main`:
   - Instala el SDK de .NET 10, restaura y compila en `Release` (los warnings ya son errores por `Directory.Build.props`).
   - Corre `tests/Matricula.UnitTests`.
   - Corre `tests/Matricula.IntegrationTests` contra un PostgreSQL 17 que GitHub levanta como *service container* del runner, con `ConnectionStrings__MatriculaTests` apuntando a `matricula_tests`. El nombre ya cumple la regla del sufijo `_tests` de `TestDatabase`.
   - Construye la imagen Docker de la API (punto 4) y hace una **prueba de humo**: arranca el contenedor contra el mismo PostgreSQL, espera a que `/health` responda `200` y verifica que el administrador inicial puede iniciar sesión. Así se prueban el `Dockerfile`, las migraciones y la configuración por variables de entorno antes de que lleguen a Render.
   - Una corrida nueva del mismo PR cancela la anterior (`concurrency`).

   El *service container* usa Docker **en la máquina de GitHub**, no en el proyecto ni en el equipo del usuario. La regla de `AGENTS.md` ("no se usa Docker", "nada de Testcontainers") sigue igual: las pruebas no dependen de Docker y se corren igual en local (decisión 3).

4. **Imagen de la API** (`Dockerfile` y `.dockerignore` en la raíz). Render no tiene un entorno nativo de .NET, así que la API se publica como contenedor:
   - **Etapa de compilación** con `mcr.microsoft.com/dotnet/sdk:10.0`: `dotnet publish` de `Matricula.Api` y un **EF bundle** (`dotnet ef migrations bundle`), el ejecutable autocontenido que aplica las migraciones, como pide `docs/arquitectura.md` §5 ("en producción, aplica las migraciones con un script o bundle").
   - **Etapa final** con `mcr.microsoft.com/dotnet/aspnet:10.0`, sin el SDK y con el usuario sin privilegios de la imagen (`app`).
   - **Al arrancar**, el contenedor aplica las migraciones pendientes con el bundle y, solo si eso termina bien, arranca la API (decisión 4). Si una migración falla, la API no arranca y Render conserva la versión anterior.
   - Escucha en el puerto `8080` (valor por defecto de la imagen).
   - La imagen necesita los datos de zonas horarias para `Institute:TimeZone` (README, *Institute*). La prueba de humo del punto 3 lo verifica: sin ellos, la API no arranca.

   El `docker-compose.yml` no cambia: sigue siendo una alternativa opcional para desarrollo.

5. **Servicios externos** (configuración manual del usuario, guiada en el README):
   - **Neon:** un proyecto PostgreSQL 17 en la región AWS `us-east-1` (Virginia), con la BD `matricula`. La API se conecta al endpoint **directo**, no al *pooler*, con `SSL Mode=VerifyFull` y `Connection Idle Lifetime=60` (supuesto 4). La cadena va en `ConnectionStrings__Matricula`, en formato de Npgsql (`Host=…;Database=…`), no como URL `postgres://`.
   - **Brevo:** una cuenta gratuita con un remitente verificado. La API envía por SMTP a `smtp-relay.brevo.com:2525` con STARTTLS (no 587: el plan gratuito de Render bloquea la salida a los puertos 25, 465 y 587; corregido en T5) (`Smtp__UseSsl=true`, que en `SmtpEmailSender` ya significa STARTTLS) y con la clave SMTP de Brevo en `Smtp__Password`.
   - **Render:** un *Web Service* gratuito de tipo Docker, en la región `Virginia`, conectado al repositorio, con `/health` como *health check* y el **despliegue automático apagado**: solo despliega cuando se lo pide la CD (punto 6).

   **Variables de entorno en Render** (los secretos nunca van en el repositorio):

   | Variable | Valor |
   |---|---|
   | `ASPNETCORE_ENVIRONMENT` | `Production` (Scalar y el OpenAPI quedan apagados) |
   | `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` (punto 2) |
   | `ForwardedHeaders__ClientIpHeader` | `CF-Connecting-IP` (decisión 2, corregida en T5) |
   | `ConnectionStrings__Matricula` | **Secreto.** La cadena de Neon |
   | `Jwt__Key` | **Secreto.** Una clave aleatoria nueva, distinta de la de desarrollo |
   | `AdminSeed__Password`, `AdminSeed__Correo` | **Secreto** la contraseña. El correo, uno real del usuario, para poder recuperar la cuenta con el olvido de contraseña |
   | `Smtp__Host`, `Smtp__Port`, `Smtp__UseSsl`, `Smtp__User`, `Smtp__Password`, `Smtp__SenderEmail` | Los de Brevo, con `Smtp__Port=2525` y `Smtp__UseSsl=true`; **secreto** la contraseña |
   | `Demo__Enabled`, `Demo__Password` | `true` y una contraseña pública que cumpla RN-26 |
   | `TestData__Enabled`, `TestData__Password` | `true` y una contraseña que cumpla RN-26 (decisión 5) |
   | `Cors__AllowedOrigins__0` | Vacío hasta publicar el SPA (fuera de alcance) |

   `EmailLimits`, `Institute` y `ErrorLog` mantienen los valores de `appsettings.json`.

6. **CD con GitHub Actions.** Un job `deploy` en el mismo workflow, que:
   - solo corre en los **push a `main`**, nunca en un pull request;
   - depende de los jobs de la CI (`needs`): si alguno falla, no despliega;
   - llama al **deploy hook** de Render (una URL secreta, `RENDER_DEPLOY_HOOK_URL` en los secretos del repositorio);
   - espera a que el despliegue termine consultando la API de Render (`RENDER_API_KEY`, `RENDER_SERVICE_ID`) y falla si el despliegue falla, para que el resultado quede visible en GitHub;
   - al final, verifica que `https://<servicio>.onrender.com/health` responde `200`.

   Además, el usuario protege la rama `main` en GitHub para que un pull request no se pueda mezclar con la CI en rojo.

7. **Documentos:**
   - **README:** una sección *Despliegue* con la arquitectura del despliegue, los pasos para crear Neon, Brevo y Render, la tabla de variables, cómo funcionan la CI y la CD, cómo ver los logs y cómo reiniciar la BD publicada.
   - **`docs/arquitectura.md`:**
     - §1, una fila de despliegue en el stack;
     - §4, la nota sobre los encabezados reenviados;
     - §8.2, el `docker-compose.yml` ya no es "para el despliegue futuro";
     - §9, un paso 11 con el despliegue.
   - **`AGENTS.md`:** la CI como condición para mezclar a `main` y la aclaración de que el `Dockerfile` es solo para publicar.
   - **`specs/mapa-modulos.md`:** la fila del módulo, su estado y una decisión nueva.
   - **`src/Matricula.Api/Matricula.Api.http`:** cómo apuntar `@host` a la URL publicada.

### Fuera de alcance
- **Publicar el SPA**, y con él el valor de `Cors__AllowedOrigins__0`. Va en la spec del SPA.
- **Un dominio propio**, y con él SPF, DKIM y DMARC para el correo (supuesto 3).
- **Un entorno de *staging*** o despliegues de vista previa por pull request.
- **Copias de seguridad** de la BD más allá de lo que incluye Neon gratis.
- **Monitoreo y alertas** externas (por ejemplo, un servicio que llame a `/health` para que Render no se duerma). Se acepta el arranque en frío (supuesto 1).
- **Publicar la imagen** en un registro de contenedores: Render la construye desde el `Dockerfile`.
- **Cambios de reglas de negocio** o de esquema: el módulo no agrega RF ni RN, ni migraciones.

## Tech Stack

Sin paquetes NuGet nuevos. Se agregan servicios externos, aprobados por el usuario el 2026-12-15:

| Pieza | Servicio | Plan |
|---|---|---|
| CI/CD | GitHub Actions | Gratis y sin límite de minutos (el repositorio es público) |
| API | Render, Web Service con Docker | Free |
| PostgreSQL | Neon | Free |
| Correo | Brevo, SMTP | Free (300 correos al día) |

`dotnet-ef`, que ya es requisito del README, se instala dentro de la imagen de compilación para generar el bundle.

## Commands

```bash
# Lo que corre la CI (también se puede correr en local)
dotnet build -c Release
dotnet test tests/Matricula.UnitTests -c Release --no-build
dotnet test tests/Matricula.IntegrationTests -c Release --no-build

# El bundle de migraciones, como lo genera el Dockerfile
dotnet ef migrations bundle --project src/Matricula.Infrastructure --startup-project src/Matricula.Api --runtime linux-x64 --self-contained -o efbundle

# Aplicar las migraciones a Neon desde el equipo del usuario (solo si hiciera falta a mano)
dotnet ef database update --project src/Matricula.Infrastructure --startup-project src/Matricula.Api --connection "<cadena de Neon>"
```

## Project Structure

```
.github/workflows/ci.yml          CI (build, pruebas, imagen y prueba de humo) y CD (deploy a Render)
Dockerfile                        Imagen de la API: publish + EF bundle; aplica migraciones y arranca
.dockerignore                     bin/, obj/, tests/, docs/, specs/, tasks/, correcciones/, .git
correcciones/COR-10-documentacion-desfasada.md
README.md                         (+ sección Despliegue)
docs/arquitectura.md              (§1, §4, §8.2, §9)
AGENTS.md, specs/mapa-modulos.md
src/Matricula.Api/Matricula.Api.http  (@host publicado)
```

No cambia ningún archivo de `src/`, salvo `Matricula.Api.http`, a menos que la tarea de los encabezados reenviados (T2) muestre que la variable integrada no alcanza.

## Code Style

```yaml
# .github/workflows/ci.yml (extracto)
jobs:
  build-test:
    runs-on: ubuntu-latest
    services:
      postgres:
        image: postgres:17
        env:
          POSTGRES_USER: postgres
          POSTGRES_PASSWORD: postgres
        ports: [ "5432:5432" ]
        options: >-
          --health-cmd pg_isready --health-interval 5s --health-timeout 5s --health-retries 10
    env:
      ConnectionStrings__MatriculaTests: Host=localhost;Port=5432;Database=matricula_tests;Username=postgres;Password=postgres
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: 10.0.x
      - run: dotnet build -c Release
      - run: dotnet test tests/Matricula.UnitTests -c Release --no-build
      - run: dotnet test tests/Matricula.IntegrationTests -c Release --no-build

  deploy:
    needs: [build-test, docker]
    if: github.event_name == 'push' && github.ref == 'refs/heads/main'
```

```dockerfile
# Dockerfile (extracto): primero las migraciones; si fallan, la API no arranca
ENTRYPOINT ["/bin/sh", "-c", "./efbundle --connection \"$ConnectionStrings__Matricula\" && exec dotnet Matricula.Api.dll"]
```

## Testing Strategy

- **La CI misma es la prueba principal:** compila y corre las dos suites completas en Linux. Hasta hoy solo se corrieron en Windows.
- **Prueba de humo del contenedor** en la CI (punto 3): migraciones aplicadas por el bundle, arranque con variables de entorno, `/health` en `200` y login del administrador inicial.
- **Encabezados reenviados** (T2): una prueba de integración con el middleware activado, que verifica que el rate limiting separa a dos clientes por su `X-Forwarded-For` y que el `Location` de un `201` sale con `https`. Va en `tests/Matricula.IntegrationTests/Fundacion` y en `cobertura.md`.
- **Verificación manual en Render** (T5 y T6), con `Matricula.Api.http` apuntando a la URL publicada:
  - `/health` en `200` y `/scalar` y `/openapi/v1.json` en `404`;
  - el login del propietario y de las tres cuentas de demostración;
  - el registro de un administrador o profesor con un correo real del usuario: llega la temporal enviada por Brevo;
  - once logins seguidos desde un equipo dan `429`, y desde otra red (por ejemplo, los datos del celular) el login sigue funcionando;
  - un pull request con una prueba rota no se puede mezclar y no despliega; uno en verde, al mezclarse, despliega solo.

## Boundaries

- **Siempre:**
  - Los secretos solo en las variables de entorno de Render y en los secretos de GitHub Actions; nunca en el repositorio, en el workflow ni en los logs.
  - Una `Jwt:Key` y una `AdminSeed:Password` propias del entorno publicado, distintas de las de desarrollo.
  - Desplegar solo desde `main` y solo con la CI en verde.
- **Preguntar antes:**
  - Cambiar de proveedor o pasar a un plan de pago.
  - Cambiar código de `src/` para el despliegue, más allá de lo que defina el plan.
  - Exponer Scalar o el OpenAPI fuera de `Development`.
- **Nunca:**
  - Apuntar la CI o las pruebas a la BD de Neon.
  - Usar `EnsureCreated` o `Database.Migrate()` al arrancar en lugar del bundle.
  - Activar los encabezados reenviados en desarrollo o en las pruebas generales (solo en la prueba que los verifica).
  - Agregar Docker o Testcontainers como dependencia de las pruebas.

## Success Criteria

1. COR-10 cerrada: las tres frases corregidas.
2. Cada pull request hacia `main` muestra el check de la CI; con una prueba rota queda en rojo y GitHub no deja mezclarlo.
3. Las dos suites pasan en Linux, en GitHub Actions, sin cambiar su comportamiento en Windows.
4. La API responde en `https://<servicio>.onrender.com`: `/health` da `200`, `/scalar` da `404`, y el propietario y las tres cuentas de demostración inician sesión.
5. Un correo de contraseña temporal sale por Brevo y llega a un buzón real.
6. El rate limiting distingue a los clientes por su IP real, y el `Location` de un `201` usa `https`.
7. Un push a `main` con la CI en verde termina desplegado y verificado, sin pasos manuales; con la CI en rojo, no despliega.
8. Una migración nueva se aplica sola en el siguiente despliegue.
9. El README, la arquitectura, `AGENTS.md`, el mapa y `Matricula.Api.http` están actualizados.

## Supuestos

1. **Render gratis se duerme** tras ~15 minutos sin tráfico; la primera petición tarda cerca de un minuto en despertarlo. Se acepta para una demo. Al despertar, el contenedor vuelve a correr el bundle, que no hace nada si no hay migraciones pendientes, y las siembras, que no hacen nada si ya hay datos.
2. **La cuota de correo en memoria** (`MemoryEmailQuota`, supuesto 3 de SPEC-15) se reinicia cada vez que Render duerme y despierta la API. Un abuso que mantiene la API despierta no la reinicia, así que el riesgo no cambia.
3. **Sin dominio propio**, el remitente de Brevo es un correo verificado del usuario. Algunos correos pueden llegar a *spam*. Se acepta.
4. **Neon gratis suspende la BD** tras unos minutos sin uso. `Connection Idle Lifetime=60` hace que Npgsql cierre sus conexiones inactivas antes de esa suspensión, para no reutilizar una conexión que Neon ya cortó. No se usa `EnableRetryOnFailure`, que no es compatible con las transacciones explícitas de la auditoría (§5.1).
5. **Los límites de los planes gratuitos** son los que se conocen hoy (2026-12-15). Se confirman al crear las cuentas (T5); si alguno cambió, se avisa antes de seguir.
6. **Una sola instancia de la API**, que es lo que ofrece el plan gratuito y lo que suponen la cuota de correo y el rate limiting en memoria.

## Decisiones

Las del usuario del 2026-12-15 (historial). Además, propuestas para aprobar con la spec:

1. **Render, Neon y Brevo** frente a las alternativas analizadas:
   - **Azure App Service F1:** sin Docker, pero con una cuota diaria de CPU muy corta.
   - **Oracle Cloud Always Free:** siempre encendida, pero hay que administrar el servidor, el HTTPS y las actualizaciones.
   - **Koyeb:** similar a Render, con menos documentación para .NET.
   - **Fly.io y Railway:** ya no tienen un plan gratuito para cuentas nuevas.
   - **Render Postgres gratis:** se borra a los 30 días.
   - **Supabase:** pausa el proyecto tras una semana sin uso.
2. **Encabezados reenviados con la variable integrada** `ASPNETCORE_FORWARDEDHEADERS_ENABLED`, que activa el middleware con `X-Forwarded-For` y `X-Forwarded-Proto` y acepta el proxy de Render sin conocer su IP. ~~Toma solo el último valor del encabezado (el que agrega el proxy), así que un cliente no puede hacerse pasar por otra IP.~~ **Corregida en T5 (2026-12-15):** delante de Render está Cloudflare, y el último valor de `X-Forwarded-For` es la IP del nodo de Cloudflare, no la del cliente. La IP del cliente se lee de `CF-Connecting-IP`, con la opción `ForwardedHeaders:ClientIpHeader` (`ForwardedHeaders__ClientIpHeader=CF-Connecting-IP` en Render), que cambia `ForwardedHeadersOptions.ForwardedForHeaderName` en `Program.cs`. Cloudflare reemplaza ese encabezado si el cliente lo envía, así que no se puede falsificar. Si Render dejara de usar Cloudflare, el encabezado faltaría y todos compartirían un contador: se notaría como `429` frecuentes.
3. **El PostgreSQL de la CI es un *service container*** del runner de GitHub. Es la forma estándar de tener PostgreSQL en GitHub Actions y no cambia nada del proyecto.
4. **Las migraciones se aplican al arrancar el contenedor, con el EF bundle**, y no desde un paso de GitHub Actions. Así cualquier despliegue, manual o automático, deja la BD al día, y la cadena de Neon solo vive en Render. Alternativa descartada: correr el bundle desde la CD antes del deploy hook, que evita unos segundos en cada arranque en frío, pero exige guardar la cadena de Neon también en GitHub y separa la migración del código que la necesita.
5. **La demo publicada siembra los datos de prueba y las cuentas de demostración** (`TestData__Enabled` y `Demo__Enabled` en `true`), que es el uso que previó `modo-demo`. Los registros de error de prueba (`TestData:Errores`, 40) también se siembran, para que el módulo de errores tenga algo que mostrar.
6. **La CD llama al deploy hook desde GitHub Actions**, con el despliegue automático de Render apagado. Así todo el flujo queda en un solo workflow, visible en GitHub. Alternativa descartada: la opción de Render de desplegar después de que pasen los checks de GitHub, que funciona, pero deja la CD como una configuración fuera del repositorio.
7. **Región Virginia** (Render) y `us-east-1` (Neon), la misma zona para ambos, la más cercana a Costa Rica de las que ofrecen los dos.

## Preguntas abiertas

1. ~~¿El repositorio es público o privado?~~ Cerrada (2026-12-15): es público.
2. ¿Qué **correo real** se usará como remitente verificado en Brevo y como `AdminSeed__Correo`? Hace falta en T5, no antes.
