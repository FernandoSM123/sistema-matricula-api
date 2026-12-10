# COR-08: Alineación de la documentación viva con el código

| Estado | Fecha | Origen | Módulos afectados |
|---|---|---|---|
| **Cerrado** (implementado en la tarea T1 de [pruebas-integracion](../tasks/14-pruebas-integracion/todo.md)) | 2026-12-09 | Análisis general del proyecto pedido por el usuario | Ninguno en el código; documentos: `docs/arquitectura.md`, `docs/requerimientos.md`, `specs/mapa-modulos.md` |

## Contexto

Al analizar el proyecto se encontraron desfases entre la documentación viva y el código, sobre todo por la corrección `nombres` y por los ajustes posteriores. Ninguno cambia el funcionamiento de la API. El usuario pidió trabajarlos dentro de la spec `pruebas-integracion` (Alcance, punto 4) y registrarlos además aquí, según la convención de este directorio.

Solo se corrigen los documentos vivos. Las specs, planes y tareas de los módulos cerrados, y COR-01 a COR-03, conservan los nombres de su época (decisión 15 del mapa).

| Punto | Tema | Decisión | Estado |
|---|---|---|---|
| C-01 | `Matricula.Retirar` en la arquitectura | Cambiar a `Matricula.Withdraw` | Completado |
| C-02 | Rutas sin `/v1` y perfil en `/auth/perfil` | Rutas con `/api/v1` y perfil en `GET /api/v1/me` | Completado |
| C-03 | Parámetro `orden=nombre` no implementado | Quitarlo de la arquitectura | Completado |
| C-04 | Sin fila de RF-59 en la matriz de permisos | Agregar la fila, solo administrador | Completado |
| C-05 | Nombres anteriores a `nombres` en el mapa | Corregir la tabla; anotar el nombre actual en las decisiones | Completado |

---

## C-01: `Matricula.Retirar` en la arquitectura

**Problema.** `docs/arquitectura.md` §6 (línea 246) dice `Matricula.Retirar(fecha, motivo)`.

**Verificación en el código.** El método es `Matricula.Withdraw(DateOnly fecha, MotivoRetiro motivo)` (`src/Matricula.Domain/Entities/Matricula.cs:45`). La misma arquitectura ya lo nombra bien en §2.2 y en la tabla de §8.1.

**Cambio propuesto.** §6: `Matricula.Withdraw(fecha, motivo)`.

**Documentos afectados:** `docs/arquitectura.md` §6.

## C-02: rutas sin `/v1` y ruta del perfil

**Problema.** Los ejemplos de `docs/arquitectura.md` §3 usan `/api/estudiantes`, `/api/auth/login`, etc., y el mismo apartado dice al final que se usa el prefijo `/api/v1`. El perfil aparece como `GET /api/auth/perfil` (o `/api/me`).

**Verificación en el código.** `ApiControllerBase` define `[Route("api/v1/[controller]")]`; el perfil es la acción `[HttpGet]` de `MeController`, es decir, `GET /api/v1/me`. `AuthController` no tiene `perfil`.

**Cambio propuesto.** Escribir los ejemplos de §3 con `/api/v1/...` y dejar el perfil como `GET /api/v1/me`.

**Documentos afectados:** `docs/arquitectura.md` §3.

## C-03: parámetro `orden` de la paginación

**Problema.** `docs/arquitectura.md` §3 describe la paginación estándar como `?page=1&pageSize=20&search=...&estado=Activos&orden=nombre`.

**Verificación en el código.** `Application/Common/Pagination/` (`PageRequest`, `PaginationExtensions`) no tiene un parámetro de orden, y ningún request de listado lo declara: cada servicio aplica un orden fijo.

**Decisión (aprobada por el usuario, 2026-12-09).** Quitar `orden=nombre` del documento, en lugar de implementarlo: nunca se implementó y ningún cliente lo pidió.

**Documentos afectados:** `docs/arquitectura.md` §3.

## C-04: RF-59 en la matriz de permisos

**Problema.** La matriz de `docs/requerimientos.md` §2.2 tiene la fila "Consultar la auditoría de cambios" (RF-57), pero no una para el registro de errores (RF-59).

**Verificación en el código.** `ErroresController` exige el rol Administrador, como RF-59 y la consulta 12 de §6.

**Cambio propuesto.** Agregar la fila "Consultar el registro de errores (RF-59)": solo Administrador.

**Documentos afectados:** `docs/requerimientos.md` §2.2.

## C-05: nombres anteriores a la corrección `nombres` en el mapa

**Problema.** `specs/mapa-modulos.md` es un documento vivo, pero conserva nombres que ya no existen en el código.

**Verificación en el código.**

| Dónde | Dice | Nombre actual |
|---|---|---|
| Tabla de módulos, fila `datos-prueba` | `DatosPrueba:Habilitado` | `TestData:Enabled` |
| Decisión 11 | `AuditoriaInterceptor`, renombrado "por ejemplo, a `FechasInterceptor`" | `TimestampsInterceptor` |
| Decisión 12 | `EnvioCorreos`, `Errores:DiasRetencion` | `EmailDispatcher`, `ErrorLog:RetentionDays` |
| Decisión 13 | `DatosPrueba:Habilitado` | `TestData:Enabled` |
| Decisión 14 (COR-03) | `OpcionesJson` | `JsonSettings` |
| Verificaciones heredadas, `grupos` T1 | `Grupo.ActualizarDatos` | `Grupo.Update` |

**Decisión (aprobada por el usuario, 2026-12-09).** Corregir la tabla de módulos, que describe el estado actual. En las decisiones y en la verificación heredada, que son registros fechados, conservar el texto y agregar el nombre actual entre paréntesis, por ejemplo "`EnvioCorreos` (hoy `EmailDispatcher`)". La decisión 13 no estaba en la lista original; se encontró al implementar y recibió el mismo trato.

**Documentos afectados:** `specs/mapa-modulos.md`.

## Implementación (2026-12-09)

| Punto | Cambio |
|---|---|
| C-01 | `docs/arquitectura.md` §6: `Matricula.Withdraw(fecha, motivo)` |
| C-02 | `docs/arquitectura.md` §3: todas las rutas de ejemplo con `/api/v1`; "el perfil propio es `GET /api/v1/me` (RF-13)" en lugar de `GET /api/auth/perfil (o /api/me)` |
| C-03 | `docs/arquitectura.md` §3: la paginación estándar queda `?page=1&pageSize=20&search=...&estado=Activos` |
| C-04 | `docs/requerimientos.md` §2.2: fila "Consultar el registro de errores (RF-59)", solo Administrador |
| C-05 | `specs/mapa-modulos.md`: la fila `datos-prueba` dice `TestData:Enabled`; decisiones 11, 12, 13 y 14 y la verificación heredada de `grupos` T1 con el nombre actual entre paréntesis |

## Verificación

Cada nombre nuevo se buscó en `src/`:

| Nombre | Dónde está |
|---|---|
| `Matricula.Withdraw` | `src/Matricula.Domain/Entities/Matricula.cs:45` |
| `GET /api/v1/me` | `ApiControllerBase` (`[Route("api/v1/[controller]")]`) + `[HttpGet]` de `MeController` |
| `TimestampsInterceptor` | `src/Matricula.Infrastructure/Persistence/Interceptors/TimestampsInterceptor.cs` |
| `EmailDispatcher` | `src/Matricula.Application/Email/EmailDispatcher.cs` |
| `ErrorLog:RetentionDays` | `ErrorLogOptions.SectionName = "ErrorLog"` y la validación de `RetentionDays` en `DependencyInjection` |
| `TestData:Enabled` | `TestDataOptions.SectionName = "TestData"`, propiedad `Enabled` |
| `JsonSettings` | `src/Matricula.Api/Common/JsonSettings.cs` |
| `Grupo.Update` | `src/Matricula.Domain/Entities/Grupo.cs:125` |
| `ErroresController` solo para administradores | `[Authorize(Policy = Policies.Administrador)]` en la clase |

Además: ninguna ruta de `docs/arquitectura.md` queda sin `/v1`, y `orden=` no aparece en `docs/`, `AGENTS.md`, el README ni el mapa. El `pageSize` máximo de 100 que menciona §3 coincide con `PageRequest.MaxPageSize`.

## Historial

- 2026-12-09: abierto, en revisión junto con SPEC-14-pruebas-integracion (Alcance, punto 4).
- 2026-12-09: el usuario aprobó la decisión de C-03 (quitar `orden=nombre`).
- 2026-12-09: aprobado por el usuario junto con la spec. Los cinco puntos quedan Pendientes para la tarea T1 del módulo.
- 2026-12-09: implementado y verificado en `pruebas-integracion` T1. Se agregó la decisión 13 del mapa a C-05. Cerrado.
