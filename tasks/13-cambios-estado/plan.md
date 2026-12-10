# Plan: cambios-estado

Módulo `cambios-estado` del [mapa](../../specs/mapa-modulos.md). Spec: [`specs/SPEC-13-cambios-estado.md`](../../specs/SPEC-13-cambios-estado.md) · Tareas: [`todo.md`](todo.md)

**Estado del plan:** Aprobado (2026-12-09)

## Enfoque

El mismo orden de los módulos anteriores:
1. **Las reglas puras** sin endpoints: qué hace cada proceso, el aviso y la clasificación de un grupo, con sus pruebas unitarias. Es lo único que se puede probar sin BD, así que concentra las decisiones.
2. **La vista previa**, que solo lee: se verifica con los datos de prueba sin cambiar nada.
3. **La ejecución**, que reusa la misma clasificación de la vista previa, de modo que las dos nunca dicen cosas distintas.
4. **El cierre:** requerimientos (RF-61), documentos y la tabla de verificación completa.

Sin migración ni paquetes nuevos. Cada tarea termina con `dotnet build` sin warnings, las pruebas unitarias en verde, su verificación manual y un commit que cite RF-61. Las peticiones nuevas se agregan a `Matricula.Api.http` en la misma tarea.

## Componentes y orden

| # | Componente | Depende de | Notas |
|---|---|---|---|
| 1 | **Dominio:** `ProcesoCambioEstado`, `CambioEstadoDecision` y `CambioEstadoRules` | — | Solo pruebas unitarias |
| 2 | **Vista previa:** DTOs, `CambioEstadoService.PreviewAsync`, `GET` en `PeriodosController` | 1 | Solo lectura |
| 3 | **Ejecución:** request y validador, `ExecuteAsync`, `POST` en `PeriodosController` | 1, 2 | Un guardado; auditoría |
| 4 | **Cierre:** requerimientos, README, mapa, `SPEC-06-grupos`, verificación completa | 1–3 | |

## Decisiones de implementación

- **Enum de dominio** `ProcesoCambioEstado { Apertura, Cierre, Inicio, Finalizacion }` en `Domain/Enums` (decisión 1 de la spec). Se serializa como texto, como los demás enums (`JsonSettings`), y aparece en el OpenAPI con sus cuatro valores.
- **Enum técnico** `CambioEstadoDecision { Change, Cancel, ExcludeWithoutHorarios, SkipEstado }` en `Domain/Rules`: es el resultado interno de la clasificación, no sale en el JSON, así que va en inglés (§8.1).
- **`CambioEstadoRules`** (estático, puro), en `Domain/Rules`:
  - `Origen(proceso)` y `Destino(proceso)`: con un `switch` exhaustivo; un valor fuera del enum lanza `ArgumentOutOfRangeException`.
  - `FechaReferencia(proceso, periodo)`: `InicioMatricula`, `FinMatricula`, `InicioClases` o `FinClases`.
  - `Aviso(proceso, periodo, hoy)`: `string?` con la fecha en `dd/MM/yyyy`, por ejemplo *"La matrícula del periodo 2026 - II ciclo termina el 15/05/2026: todavía se pueden matricular estudiantes."*. `null` si no hay aviso. Las condiciones son las de la tabla de la spec (punto 1).
  - `Classify(proceso, estado, tieneHorarios, cuposOcupados)`: recibe valores simples, no la entidad, para que la vista previa (que proyecta con `Select`) y la ejecución (que carga entidades) usen la misma función.
    - Estado distinto del origen → `SkipEstado`.
    - `Apertura` sin horarios → `ExcludeWithoutHorarios`.
    - `Inicio` con `cuposOcupados == 0` → `Cancel`.
    - Si no, `Change`.
  - `Motivo(decision, proceso)`: el texto de `excluidos` y `omitidos` ("El grupo no tiene horarios", "El grupo ya no está en estado Abierto").
- **Lo que no es del dominio queda en el servicio:** "No existe el grupo" y "El grupo no es de este periodo" se deciden en `ExecuteAsync`, antes de `Classify`, porque dependen de la consulta.
- **Vista previa:** una consulta `AsNoTracking` de los grupos del periodo en el estado de origen, proyectada a un registro intermedio (`Id`, `Nrc`, curso, profesor, modalidad, `Cupo`, `CuposOcupados`, `Horarios.Any()`), ordenada por `Curso.Codigo` y `Nrc`. Se clasifica en memoria y se reparte en las tres listas. El nombre del profesor se arma como en `GrupoProjections` (`Nombre + " " + Apellidos`).
- **Ejecución:**
  - Carga con seguimiento `db.Grupos.Include(g => g.Horarios).Where(g => ids.Contains(g.Id))`.
  - Recorre los ids **en el orden recibido** y aplica `Classify`. El cambio se hace con `Grupo.ChangeEstado` (que vuelve a validar RF-47 como invariante).
  - **La cancelación en `inicio` no retira matrículas:** solo se cancela con `CuposOcupados == 0`, es decir, sin matrículas activas, así que RN-12 no tiene nada que retirar (supuesto 3 de la spec). No hace falta compartir `GrupoService.WithdrawForCancelacionAsync`, y `GrupoService` no cambia.
  - Un solo `SaveChangesAsync`, aunque no haya cambios (en ese caso no escribe nada). El `DbUpdateConcurrencyException` lo convierte el `GlobalExceptionHandler` en `409 CONCURRENCIA`, como hoy.
- **Validador** `ExecuteCambioEstadoRequestValidator`: `GrupoIds` obligatorio, `Count` entre 1 y 500, sin repetidos (`Distinct().Count() == Count`) y cada id `> 0`. Mensajes en español.
- **Controller:** dos acciones en `PeriodosController` (que pasa a recibir también `CambioEstadoService`), con `[HttpGet("{id:int}/cambios-estado/{proceso}")]` y `[HttpPost(...)]`, `[Authorize(Policy = Policies.Administrador)]` y `ProducesResponseType` de `200`, `400`, `401`, `403`, `404` y, en el `POST`, `409`. El `{proceso}` se enlaza como `ProcesoCambioEstado`: un valor desconocido no se enlaza y `[ApiController]` responde `400`; los nombres no distinguen mayúsculas, así que `apertura` funciona.
- **"Hoy":** `ILocalClock.Today()`, una vez por petición.

## Riesgos y mitigación

| Riesgo | Mitigación |
|---|---|
| La vista previa y la ejecución clasifican distinto | Las dos usan `CambioEstadoRules.Classify` con los mismos datos; probado en T1 y comparado a mano en T3 (lo que la vista previa pone en `aCambiar` es lo que la ejecución cambia) |
| Un número en la ruta (`/cambios-estado/1`) se enlaza como valor del enum | Se verifica en T2. Si se enlaza, la acción valida `Enum.IsDefined` y responde `400` |
| Un grupo cambia entre la vista previa y la ejecución | La ejecución reevalúa cada grupo; se verifica en T3 matriculando en un grupo de `aCancelar` antes de ejecutar `inicio` |
| Dos administradores ejecutan el mismo proceso a la vez | `xmin` hace fallar uno con `409`; el otro ya cambió los grupos, así que al reintentar todos salen en `omitidos`. Difícil de reproducir a mano: se documenta como no verificado si no se logra |
| El `POST` con cientos de ids cambia demasiado de una vez | Límite de 500 ids y el administrador confirma la lista desde la vista previa |
| La auditoría no agrupa el lote | Un solo `SaveChangesAsync` comparte el `TraceId` de la petición; se verifica en T3 con `GET /auditoria` |

## Puntos de verificación

- **Después de T1:** las pruebas de `CambioEstadoRulesTests` cubren los cuatro procesos, los límites de cada fecha y las cuatro decisiones.
- **Después de T2:** la vista previa de los cuatro procesos sobre los tres periodos de prueba, sin cambios en la BD.
- **Después de T3:** toda la tabla de verificación de la spec.
- **Después de T4:** los 5 criterios de éxito de la spec.

## Fuera de este plan

- El dashboard del SPA. Va en una spec del SPA, con el contrato de este módulo.
- La corrección COR-07, que se implementa aparte.
