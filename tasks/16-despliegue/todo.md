# Tareas: despliegue

Módulo `despliegue` del [mapa](../../specs/mapa-modulos.md). Spec: [`specs/SPEC-16-despliegue.md`](../../specs/SPEC-16-despliegue.md) · Plan: [`plan.md`](plan.md)

**Estado de la lista:** Aprobada (2026-12-15)

Cada tarea termina con:
- `dotnet build` sin warnings.
- `dotnet test tests/Matricula.UnitTests` y `dotnet test tests/Matricula.IntegrationTests` en verde (desde T3, también en la CI).
- Las pruebas nuevas con su `DisplayName`, sus traits y el `<summary>` de su clase, según la lista de verificación de `tests/Matricula.IntegrationTests/README.md`, y sus filas en `tasks/14-pruebas-integracion/cobertura.md`.
- Un commit pequeño que cite el módulo (`despliegue Tn: …`).

## Estado

| Tarea | Estado | Código | Unitarias | Integración | Verificación manual | Commit |
|---|---|:---:|:---:|:---:|:---:|:---:|
| T1. COR-10: documentación desfasada | Completada | ✅ | ➖ | ➖ | ✅ | ✅ |
| T2. Encabezados reenviados del proxy | Completada | ✅ | ➖ | ✅ | ➖ | ✅ |
| T3. CI: compilación y pruebas en GitHub Actions | Completada | ✅ | ➖ | ➖ | ✅ | ✅ |
| T4. Imagen Docker con migraciones y prueba de humo | Completada | ✅ | ➖ | ➖ | ✅ | ✅ |
| T5. Primer despliegue en Render, Neon y Brevo | Completada | ✅ | ➖ | ✅ | ✅ | ✅ |
| T6. CD: despliegue automático desde `main` | En progreso | ⬜ | ➖ | ➖ | ⬜ | ⬜ |
| T7. Cierre del módulo | Pendiente | ⬜ | ➖ | ➖ | ⬜ | ⬜ |

**Estados de tarea:**
- **Pendiente:** no se ha empezado.
- **En progreso:** se está trabajando en ella.
- **Implementada:** el código está hecho, pero falta alguna columna (pruebas, verificación o commit).
- **Bloqueada:** no puede avanzar; se indica el motivo debajo de la tabla.
- **Completada:** todas las columnas en ✅, ➖ o ⏳.

**Columnas:** ✅ hecho · ⬜ pendiente · ➖ no aplica · ⏳ parte diferida a otro módulo (anotada en sus tareas)

## Verificaciones heredadas

Ninguna.

## Detalle

### T1. COR-10: documentación desfasada
- Acceptance:
  - `AGENTS.md`: la frase de la numeración de los módulos ya no nombra el último módulo.
  - `specs/mapa-modulos.md`: la fila de `datos-prueba` dice que siembra en cualquier entorno.
  - `docs/arquitectura.md` §5.1: `UsuarioCorreo` se lee de la cuenta al guardar (SPEC-08, supuesto 3).
  - `correcciones/COR-10-documentacion-desfasada.md` cerrada, con sus tres puntos completados, y su fila en `correcciones/README.md`.
- Verify:
  - Cada frase nueva coincide con el código: `CapturaAuditoria` (o la clase que la reemplazó) lee el correo de la cuenta; `TestDataSeedService.RunAsync` no recibe el entorno.
  - Una búsqueda de "14 `pruebas-integracion`", "en `Development`" (en el mapa) y "no expone el correo" no encuentra frases desfasadas fuera de los documentos históricos (decisión 15 del mapa).
- Files: `AGENTS.md`, `specs/mapa-modulos.md`, `docs/arquitectura.md`, `correcciones/COR-10-documentacion-desfasada.md`, `correcciones/README.md`.

### T2. Encabezados reenviados del proxy
- Acceptance:
  - Con `FORWARDEDHEADERS_ENABLED=true`, el rate limiting usa la IP de `X-Forwarded-For` y el `Location` de un `201` usa el esquema de `X-Forwarded-Proto`.
  - Sin la variable (desarrollo y las demás pruebas), nada cambia: un `X-Forwarded-For` enviado por el cliente se ignora.
- Verify, con `Fundacion/ForwardedHeadersTests`:
  - Con la variable: once `POST /api/v1/auth/login` con `X-Forwarded-For: 203.0.113.1` → el último da `429`; uno con `203.0.113.2` → no da `429`.
  - Con la variable: un `POST` de creación con `X-Forwarded-Proto: https` → `Location` empieza con `https://`.
  - Sin la variable: once logins con `X-Forwarded-For` distintos → el último da `429` (la IP reenviada no se usa).
  - Las filas nuevas en `cobertura.md`.
- Files: `tests/Matricula.IntegrationTests/Fundacion/ForwardedHeadersTests.cs`, posiblemente `tests/…/Infrastructure/TestClientIpStartupFilter.cs`, `cobertura.md`. Sin cambios en `src/`, salvo lo que prevé el plan.

### T3. CI: compilación y pruebas en GitHub Actions
- Acceptance:
  - `.github/workflows/ci.yml` con el job `build-test`, según el plan.
  - Las dos suites en verde en `ubuntu-latest`.
- Verify:
  - Un pull request de la rama `despliegue` muestra el check `build-test` en verde.
  - Un commit temporal con una prueba rota deja el check en rojo y el artefacto `*.trx` muestra la prueba que falló; después se revierte.
  - Las fallas propias de Linux, si aparecen, quedan corregidas y anotadas en el historial de la spec (o como punto nuevo, si son un bug de la API).
- Files: `.github/workflows/ci.yml` y, si hace falta, pruebas o código con fallas de Linux.

### T4. Imagen Docker con migraciones y prueba de humo
- Acceptance:
  - `Dockerfile` en dos etapas y `.dockerignore`, según el plan.
  - El contenedor aplica las migraciones con `efbundle` y después arranca la API; si el bundle falla, la API no arranca.
  - El job `docker` en `ci.yml`, con la prueba de humo.
- Verify, en la CI:
  - El job `docker` construye la imagen y la API arranca en `Production` sobre una BD vacía.
  - `/health` → `200`, login del administrador inicial → `200`, `/scalar` → `404`.
  - El log del contenedor muestra las migraciones aplicadas y que el bundle no corrió las siembras.
  - Si la zona horaria falta en la imagen, la prueba de humo falla y se corrige con `tzdata`.
- Files: `Dockerfile`, `.dockerignore`, `.github/workflows/ci.yml`.

### T5. Primer despliegue en Render, Neon y Brevo
- Acceptance:
  - Proyecto de Neon, cuenta de Brevo con remitente verificado y *Web Service* de Render, configurados según el plan por el usuario, con la guía que prepara Claude.
  - Primer despliegue manual en Render, en estado *Live*.
  - Los límites vigentes de los tres planes, anotados en el historial de la spec.
- Verify, con `Matricula.Api.http` apuntando a la URL publicada:
  - `/health` → `200`; `/scalar` y `/openapi/v1.json` → `404`.
  - Login del propietario y de las tres cuentas de demostración → `200`; `GET /api/v1/oferta-academica` trae los grupos sembrados.
  - Crear un profesor con un correo real del usuario → llega la temporal enviada por Brevo.
  - Once logins fallidos desde el equipo del usuario → `429`; desde otra red, el login sigue respondiendo.
  - Un `201` de creación trae un `Location` con `https://`.
  - Después de que Render duerma la API (más de 15 minutos sin tráfico), la primera petición responde, más lenta, y no deja un `500` en `GET /api/v1/errores`.
- Files: ninguno del repositorio (la guía se incorpora al README en T7).

### T6. CD: despliegue automático desde `main`
- Acceptance:
  - El job `deploy` en `ci.yml`, según el plan.
  - Los secretos `RENDER_DEPLOY_HOOK_URL`, `RENDER_API_KEY` y `RENDER_SERVICE_ID`, y la variable `RENDER_SERVICE_URL`, configurados por el usuario en GitHub.
  - `main` protegida: exige pull request y los checks `build-test` y `docker`.
- Verify:
  - Al mezclar el pull request del módulo, el job `deploy` llama al hook, espera el estado `live` y verifica `/health`; Render muestra el despliegue del commit mezclado.
  - Un pull request con la CI en rojo no se puede mezclar, y ningún push a otra rama despliega.
  - El log del job no muestra ningún secreto.
- Files: `.github/workflows/ci.yml`.

### T7. Cierre del módulo
- Acceptance:
  - README con la sección *Despliegue*; `docs/arquitectura.md` (§1, §4, §8.2, §9); `AGENTS.md`; `Matricula.Api.http`.
  - `specs/mapa-modulos.md`: estado del módulo y decisión 20.
  - El historial de la spec y este `todo.md` al día.
- Verify:
  - Los criterios de éxito 1 a 9 de la spec, cada uno con su evidencia en el historial.
  - Siguiendo solo el README, se puede reconstruir el despliegue desde cero (revisión del usuario).
- Files: `README.md`, `docs/arquitectura.md`, `AGENTS.md`, `specs/mapa-modulos.md`, `specs/SPEC-16-despliegue.md`, `src/Matricula.Api/Matricula.Api.http`.
