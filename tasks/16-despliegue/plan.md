# Plan: despliegue

Módulo `despliegue` del [mapa](../../specs/mapa-modulos.md). Spec: [`specs/SPEC-16-despliegue.md`](../../specs/SPEC-16-despliegue.md) · Tareas: [`todo.md`](todo.md)

**Estado del plan:** Aprobado (2026-12-15)

## Enfoque

Se avanza de lo que se puede verificar en el repositorio hacia lo que depende de servicios externos, para que cada paso tenga una red de seguridad debajo:
1. **La documentación desfasada** (COR-10). Es independiente y deja los documentos en orden antes de tocarlos de nuevo.
2. **La API detrás de un proxy.** Se prueba en la suite de integración, sin servicios externos.
3. **La CI.** Desde aquí, cada tarea siguiente se verifica también en GitHub.
4. **La imagen Docker**, verificada por la CI con la prueba de humo, sin necesitar Docker en el equipo del usuario.
5. **El primer despliegue a mano** en Render, Neon y Brevo. Se hace a mano primero para aislar los problemas de configuración de los de automatización.
6. **La CD**, que automatiza lo que ya funcionó a mano.
7. **El cierre:** documentos, mapa y verificación completa.

Cada tarea termina con:
- `dotnet build` sin warnings y las dos suites en verde (desde T3, también en la CI);
- un commit pequeño que cite el módulo (`despliegue Tn: …`), en la rama `despliegue`, con un pull request al final, como en los módulos anteriores.

No hay migraciones ni paquetes NuGet nuevos.

## Componentes y orden

| # | Componente | Depende de | Notas |
|---|---|---|---|
| 1 | **COR-10:** `AGENTS.md`, `specs/mapa-modulos.md`, `docs/arquitectura.md` §5.1 | — | Solo documentos |
| 2 | **Encabezados reenviados:** prueba de integración con `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | — | Puede no requerir código |
| 3 | **CI:** `.github/workflows/ci.yml`, job `build-test` | — | Primera corrida de las suites en Linux |
| 4 | **Imagen:** `Dockerfile`, `.dockerignore`, job `docker` con prueba de humo | 3 | |
| 5 | **Primer despliegue manual:** Neon, Brevo, Render y sus variables | 2, 4 | La hace el usuario, guiado |
| 6 | **CD:** job `deploy`, secretos de GitHub, protección de `main` | 3, 4, 5 | |
| 7 | **Cierre:** README, arquitectura, `AGENTS.md`, mapa, `Matricula.Api.http` | 1–6 | |

## Decisiones de implementación

### COR-10 (T1)
- `AGENTS.md`: la frase de la numeración deja de nombrar el último módulo ("según el orden de `specs/mapa-modulos.md`; un módulo nuevo toma el siguiente número"), para que no vuelva a quedar desfasada con cada módulo nuevo.
- `specs/mapa-modulos.md`: la fila de `datos-prueba` dice "al arrancar con `TestData:Enabled`, en cualquier entorno (desde `modo-demo`)". La decisión 13 ya tiene su ajuste y no cambia.
- `docs/arquitectura.md` §5.1: "`UsuarioCorreo` se lee de la cuenta en la BD al guardar, con una consulta por clave primaria sin seguimiento, solo si hay registros que escribir y un usuario (SPEC-08, supuesto 3)".
- El detalle y la verificación de cada punto quedan en `correcciones/COR-10-documentacion-desfasada.md`, y su fila en `correcciones/README.md`.

### Encabezados reenviados (T2)
- La variable `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` hace que el host agregue `UseForwardedHeaders` al inicio del pipeline, con `X-Forwarded-For` y `X-Forwarded-Proto`, `ForwardLimit = 1` y sin proxies conocidos.
- **Prueba:** `Fundacion/ForwardedHeadersTests`, con un host aparte (`Factory.WithWebHostBuilder(b => b.UseSetting("FORWARDEDHEADERS_ENABLED", "true"))`, el mismo patrón de los topes de correo en SPEC-15):
  - once logins con `X-Forwarded-For: 203.0.113.1` dan `429` en el último, y uno con `X-Forwarded-For: 203.0.113.2` sigue respondiendo;
  - un `POST` que crea un recurso con `X-Forwarded-Proto: https` devuelve un `Location` que empieza con `https://`.
- **Riesgo conocido:** `TestClientIpStartupFilter` también fija la IP del cliente en las pruebas. Si su orden con el filtro de los encabezados reenviados hace que la prueba no vea la IP del encabezado, se ajusta el filtro de pruebas para no pisar una IP ya reenviada, sin tocar el código de la API.
- Si la variable integrada no alcanza (por ejemplo, porque el proxy de Render agrega más de un salto), se configura `UseForwardedHeaders` en `Program.cs` detrás de la misma variable, y se avisa antes (límite de la spec).

### CI (T3)
- **Disparadores:** `pull_request` hacia `main` y `push` a `main`. `concurrency: ci-${{ github.ref }}` con `cancel-in-progress: true`.
- **Job `build-test`**, en `ubuntu-latest`:
  - el *service* `postgres:17` con `pg_isready` como *health check*;
  - `actions/setup-dotnet@v4` con `10.0.x`;
  - `dotnet restore`, `dotnet build -c Release --no-restore` y los dos `dotnet test -c Release --no-build`, con `--logger trx`;
  - los resultados (`*.trx`) se suben como artefacto también cuando fallan (`if: always()`), para revisar qué prueba falló.
- **Primera corrida en Linux:** pueden aparecer pruebas que dependen de Windows: finales de línea, mayúsculas en rutas, cultura (`es-CR` frente a la invariante) o zonas horarias. Cada falla se corrige en la prueba si el problema es de la prueba, y en el código si es un bug real de la API (que también afectaría a Render, que corre en Linux). Si es un bug de la API, se registra como un punto nuevo y se pregunta antes de corregirlo.
- `ConnectionStrings__MatriculaTests` se define a nivel del job; no hace falta ningún secreto.

### Imagen (T4)
- **`Dockerfile` en dos etapas:**
  - `build` (`sdk:10.0`): copia los `.csproj` y `Directory.Build.props` primero y restaura, para aprovechar la caché de capas; copia el resto; `dotnet publish src/Matricula.Api -c Release -o /app/publish`; instala `dotnet-ef` (versión 10) y genera `efbundle` con `--runtime linux-x64 --self-contained`.
  - `final` (`aspnet:10.0`): copia la publicación y el bundle, `USER $APP_UID`, `EXPOSE 8080` y el `ENTRYPOINT` de la spec.
- **El bundle construye el host** de la API para obtener el `DbContext`, igual que `dotnet ef`. Las siembras no corren, porque las herramientas de EF detienen el host después de `Build()`. Se confirma en la prueba de humo: el log del bundle no debe mostrar las siembras.
- **`.dockerignore`:** `**/bin`, `**/obj`, `.git`, `.github`, `tests`, `docs`, `specs`, `tasks`, `correcciones`, `explicaciones`, `*.md` y `secrets*.json`.
- **Job `docker`**, después de `build-test`, con su propio *service* `postgres:17`:
  - `docker build -t matricula-api .`;
  - `docker run -d --network host` con `ASPNETCORE_ENVIRONMENT=Production`, `ConnectionStrings__Matricula` apuntando a una BD `matricula_smoke`, `Jwt__Key` y `AdminSeed__Password` generados en el momento (no son secretos: la BD se descarta) y `ASPNETCORE_HTTP_PORTS=8080`;
  - espera hasta 60 segundos a que `/health` responda `200`; si no responde, muestra `docker logs` y falla;
  - `POST /api/v1/auth/login` con el administrador inicial responde `200`;
  - `/scalar` responde `404`.
- La imagen no se publica en ningún registro.

### Primer despliegue (T5)
Lo hace el usuario en las consolas de cada servicio; Claude prepara la guía paso a paso (que se vuelve la sección *Despliegue* del README en T7) y verifica con `Matricula.Api.http`.
- **Neon:** proyecto en `us-east-1`, PostgreSQL 17, BD `matricula`. Se copia la cadena del endpoint directo y se convierte al formato de Npgsql: `Host=<ep-…>.us-east-1.aws.neon.tech;Port=5432;Database=matricula;Username=<rol>;Password=<…>;SSL Mode=VerifyFull;Connection Idle Lifetime=60`.
- **Brevo:** cuenta, remitente verificado (pregunta abierta 2) y clave SMTP.
- **Render:** *New Web Service* → el repositorio → *Docker*, región Virginia, plan Free, *Health Check Path* `/health`, *Auto-Deploy* en *Off*, la rama `main` y las variables de la tabla de la spec, más `PORT=8080`.
- **Confirmación de los planes** (supuesto 5): al crear cada cuenta se anotan los límites vigentes en el historial de la spec.
- El primer despliegue se lanza a mano desde Render (*Manual Deploy*) con la rama `despliegue` mezclada o, si todavía no lo está, apuntando el servicio a esa rama durante la prueba y devolviéndolo a `main` al terminar.

### CD (T6)
- **Job `deploy`:** `needs: [build-test, docker]`, `if: github.event_name == 'push' && github.ref == 'refs/heads/main'`, y `concurrency: deploy` sin cancelar el que esté en curso (dos despliegues no se pisan).
  1. `curl -fsS -X POST "$RENDER_DEPLOY_HOOK_URL"` y se lee el id del despliegue de la respuesta. El formato exacto de la respuesta se confirma en esta tarea; si no trae el id, se toma el último despliegue del servicio con la API de Render.
  2. Cada 15 segundos, `GET https://api.render.com/v1/services/$RENDER_SERVICE_ID/deploys/<id>` con `Authorization: Bearer $RENDER_API_KEY`, hasta que el estado sea `live` (éxito) o uno de error (`build_failed`, `update_failed`, `canceled`), con un máximo de 20 minutos.
  3. `curl -fsS https://<servicio>.onrender.com/health`.
- **Secretos de GitHub** (*Settings → Secrets and variables → Actions*): `RENDER_DEPLOY_HOOK_URL`, `RENDER_API_KEY` y `RENDER_SERVICE_ID`. La URL pública va como *variable* (no es secreta): `RENDER_SERVICE_URL`.
- **Protección de `main`** (*Settings → Branches* o *Rules*): exigir pull request y que pasen los checks `build-test` y `docker`.
- Los secretos nunca se imprimen: los pasos no usan `set -x`, y GitHub enmascara los valores en el log.

### Cierre (T7)
- README, sección *Despliegue*: diagrama simple (GitHub → Actions → Render ↔ Neon, Brevo), los pasos de T5, la tabla de variables, qué hace cada job, cómo ver los logs en Render, cómo relanzar un despliegue, cómo reiniciar la BD publicada (borrar y recrear la BD en Neon y redesplegar) y los límites de los planes.
- `docs/arquitectura.md` §1, §4, §8.2 y §9, como dice la spec.
- `AGENTS.md`: en *Comandos*, que la CI corre lo mismo que `dotnet build` y las dos suites; en *Límites*, que el `Dockerfile` es solo para publicar y que la CI en verde es condición para mezclar.
- `specs/mapa-modulos.md`: estado *Completado* y la decisión 20 (despliegue).
- `Matricula.Api.http`: un comentario con el `@host` publicado.

## Riesgos y mitigación

| Riesgo | Mitigación |
|---|---|
| Pruebas que pasan en Windows y fallan en Linux | Es justo lo que la CI debe descubrir. T3 reserva tiempo para corregirlas, distinguiendo bugs de la prueba y bugs de la API |
| La imagen no trae los datos de zonas horarias y la API no arranca | La prueba de humo de T4 arranca la API real; si falla, se instala `tzdata` en la etapa final |
| El proxy de Render agrega más de un salto y la IP reenviada no es la del cliente | La verificación manual de T5 con dos redes distintas; si falla, se configura `ForwardLimit` o las redes conocidas en `Program.cs` (decisión 2 de la spec) |
| Neon corta una conexión del pool durante la suspensión y una petición da `500` | `Connection Idle Lifetime=60` (supuesto 4); si aun así ocurre, aparece en `registro_error` y se evalúa antes de seguir |
| La API de Render o el formato del deploy hook cambian | T6 confirma el formato; si el seguimiento no es posible, el job se limita a llamar al hook y verificar `/health` con reintentos, y se anota |
| Los planes gratuitos cambiaron sus límites | Supuesto 5: se confirman en T5 y se avisa antes de seguir si alguno ya no sirve |
| Un secreto se filtra en el log de Actions o en el repositorio | Los secretos solo en *Secrets* de GitHub y en Render; `.dockerignore` excluye `secrets*.json`; se revisa el log de la primera corrida de la CD |
