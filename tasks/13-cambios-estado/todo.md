# Tareas: cambios-estado

Módulo `cambios-estado` del [mapa](../../specs/mapa-modulos.md). Spec: [`specs/SPEC-13-cambios-estado.md`](../../specs/SPEC-13-cambios-estado.md) · Plan: [`plan.md`](plan.md)

**Estado de la lista:** Aprobada (2026-12-09)

Cada tarea termina con `dotnet build` sin warnings, `dotnet test tests/Matricula.UnitTests` en verde, la verificación indicada y un commit pequeño que cite RF-61. Las peticiones nuevas se agregan a `src/Matricula.Api/Matricula.Api.http` en la misma tarea. La verificación manual usa la BD de desarrollo con los datos de prueba (periodos pasado, vigente y futuro).

## Estado

| Tarea | Estado | Código | Pruebas unitarias | Verificación manual | Commit |
|---|---|:---:|:---:|:---:|:---:|
| T1. Dominio: procesos, aviso y clasificación | Completada | ✅ | ✅ | ➖ | ✅ |
| T2. Vista previa `GET …/cambios-estado/{proceso}` | Completada | ✅ | ➖ | ✅ | ✅ |
| T3. Ejecución `POST …/cambios-estado/{proceso}` | Completada | ✅ | ➖ | ✅ | ✅ |
| T4. Cierre del módulo | Completada | ✅ | ➖ | ✅ | ✅ |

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

### T1. Dominio: procesos, aviso y clasificación
- Acceptance:
  - Enum `ProcesoCambioEstado { Apertura, Cierre, Inicio, Finalizacion }` en `Domain/Enums`.
  - Enum `CambioEstadoDecision { Change, Cancel, ExcludeWithoutHorarios, SkipEstado }` en `Domain/Rules`.
  - `CambioEstadoRules` con `Origen`, `Destino`, `FechaReferencia`, `Aviso`, `Classify` y `Motivo`, según el plan.
- Verify: `dotnet test`, con `CambioEstadoRulesTests` (método en inglés y `DisplayName` en español, COR-04):
  - Origen y destino de los cuatro procesos (Planificado → Abierto, Abierto → Cerrado, Cerrado → EnCurso, EnCurso → Finalizado).
  - `FechaReferencia` de cada proceso.
  - Aviso de `apertura`: un día antes de `InicioMatricula` (aviso), ese día y el último día de matrícula (sin aviso), el día siguiente a `FinMatricula` (aviso).
  - Aviso de `cierre`: el día de `FinMatricula` (aviso) y el siguiente (sin aviso).
  - Aviso de `inicio` y `finalizacion`: un día antes de su fecha (aviso) y ese día (sin aviso).
  - `Classify`: estado distinto del origen → `SkipEstado` (en los cuatro procesos); `Apertura` sin horarios → `ExcludeWithoutHorarios` y con horarios → `Change`; `Inicio` con 0 ocupados → `Cancel` y con 1 → `Change`; `Cierre` y `Finalizacion` con 0 ocupados → `Change` (solo `inicio` cancela).
  - `Motivo` nombra el estado de origen en `SkipEstado`.
- Files: `src/Matricula.Domain/Enums/ProcesoCambioEstado.cs`, `src/Matricula.Domain/Rules/CambioEstadoDecision.cs`, `src/Matricula.Domain/Rules/CambioEstadoRules.cs`, `tests/Matricula.UnitTests/Domain/CambioEstadoRulesTests.cs`.

### T2. Vista previa `GET /api/v1/periodos/{id}/cambios-estado/{proceso}`
- Acceptance:
  - `CambioEstadoPreviewResponse` y `CambioEstadoGrupoResponse` con los campos de la spec (punto 2).
  - `CambioEstadoService.PreviewAsync(periodoId, proceso, ct)`: `404` si el periodo no existe; consulta `AsNoTracking` proyectada, ordenada por código de curso y NRC; clasificación con `CambioEstadoRules.Classify`; aviso con `ILocalClock.Today()`.
  - Registro de `CambioEstadoService` en `AddApplication()`.
  - Acción `PreviewCambioEstado` en `PeriodosController`, solo para administradores, con sus `ProducesResponseType` y comentario XML.
  - Peticiones de vista previa en `Matricula.Api.http`.
- Verify:
  - `apertura` del periodo futuro: los Planificados con horario en `aCambiar`, los sin horario en `excluidos` con su motivo, y aviso.
  - `inicio` del periodo vigente: los Cerrados con matrículas en `aCambiar` y los sin matrículas en `aCancelar`, con aviso.
  - `cierre` del periodo pasado: las tres listas vacías.
  - `/cambios-estado/APERTURA` funciona igual que `apertura`; `/cambios-estado/otro` responde `400` y `/cambios-estado/1` responde `404` (la ruta usa `{proceso:alpha}`; ver el historial de la spec).
  - Periodo inexistente: `404`. Token de profesor o estudiante: `403`. Sin token: `401`.
  - Ningún registro nuevo en `GET /auditoria` (la vista previa no escribe).
  - OpenAPI: la ruta, el enum `ProcesoCambioEstado` con sus cuatro valores y los dos esquemas nuevos.
- Files: `CambioEstadoPreviewResponse.cs`, `CambioEstadoGrupoResponse.cs`, `CambioEstadoService.cs`, `src/Matricula.Application/DependencyInjection.cs`, `PeriodosController.cs`, `Matricula.Api.http`.

### T3. Ejecución `POST /api/v1/periodos/{id}/cambios-estado/{proceso}`
- Acceptance:
  - `ExecuteCambioEstadoRequest` (`GrupoIds`) y su validador (1 a 500 ids, sin repetidos, mayores que 0).
  - `CambioEstadoResultResponse` con `cambiados`, `cancelados` y `omitidos`.
  - `CambioEstadoService.ExecuteAsync`: `404` si el periodo no existe; omite con su motivo los ids inexistentes y de otro periodo; reevalúa el resto con `Classify`; cambia con `Grupo.ChangeEstado`; un solo `SaveChangesAsync`.
  - Acción `ExecuteCambioEstado` en `PeriodosController`, solo para administradores, con sus `ProducesResponseType` (incluido `409`) y comentario XML.
  - Peticiones de ejecución en `Matricula.Api.http`.
- Verify:
  - `POST …/cierre` del vigente con los ids de la vista previa menos uno: solo esos pasan a Cerrado y el quitado sigue Abierto; los que la vista previa puso en `aCambiar` son los que salen en `cambiados`.
  - El mismo `POST` otra vez: `200`, todos en `omitidos` con "ya no está en estado Abierto".
  - `POST …/inicio` con un grupo sin matrículas: queda Cancelado y los demás En curso.
  - El administrador matricula a un estudiante en un grupo de `aCancelar` y luego ejecuta `inicio` con su id: el grupo pasa a En curso.
  - `POST …/apertura` con un grupo sin horarios: sale en `omitidos` y sigue Planificado.
  - Un id de otro periodo y uno inexistente: en `omitidos` con su motivo; los demás cambian.
  - `grupoIds` vacío, con repetidos, con un `0` o con 501 ids: `400` en `grupoIds`.
  - Periodo inexistente: `404`. Token de profesor o estudiante: `403`.
  - `GET /auditoria?entidad=Grupo` después de un `POST`: un registro de `Modificacion` por grupo cambiado o cancelado, todos con el mismo `operacionId` y el administrador como autor.
- Files: `ExecuteCambioEstadoRequest.cs`, `ExecuteCambioEstadoRequestValidator.cs`, `CambioEstadoResultResponse.cs`, `CambioEstadoService.cs`, `PeriodosController.cs`, `Matricula.Api.http`.

### T4. Cierre del módulo
- Acceptance:
  - `docs/requerimientos.md`: RF-61 en §3.9 (después de RF-50), su fila en la matriz de §2.2 ("Cambiar el estado de los grupos de un periodo en lote": solo administrador) y una nota en RF-47 que remite a RF-61. El rango de RF en `AGENTS.md` pasa a RF-01..RF-61.
  - `specs/SPEC-06-grupos.md`: línea en el historial que remite a este módulo (el supuesto 5 sigue vigente: nada cambia por fechas).
  - `specs/mapa-modulos.md`: decisión nueva, estado del módulo y la responsabilidad de `grupos` sin cambios.
  - `README.md` si lista los endpoints o los módulos.
  - La spec con su historial y avance; esta lista con todas las columnas.
- Verify:
  - La tabla de verificación manual completa de la spec, con la BD recreada y los datos de prueba.
  - Los 5 criterios de éxito.
  - Aviso al usuario: el dashboard del SPA necesita su spec.
- Files: `docs/requerimientos.md`, `AGENTS.md`, `README.md`, `specs/SPEC-06-grupos.md`, `specs/mapa-modulos.md`, `specs/SPEC-13-cambios-estado.md`, este `todo.md`.
