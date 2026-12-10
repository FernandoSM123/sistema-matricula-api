# Spec: cambios-estado

Módulo `cambios-estado` del [mapa de módulos](mapa-modulos.md): cambios de estado de los grupos de un periodo en lote, con vista previa, que el administrador ejecuta a mano. Depende de `grupos` (estados de RF-47, `Grupo.ChangeEstado`) y de `matriculas` (el contador `CuposOcupados`, que decide qué grupos se cancelan al iniciar).

| Estado | Plan | Tareas | Avance |
|---|---|---|---|
| **Aprobada** | [Aprobado](../tasks/13-cambios-estado/plan.md) | [Aprobadas](../tasks/13-cambios-estado/todo.md) | 4/4 tareas |

**Historial:**
- 2026-12-09: v1 en revisión. El usuario preguntó si los grupos pasan solos a En curso y Finalizado. Hoy no: los cambios de estado son manuales, uno por grupo (supuesto 5 de `SPEC-06-grupos`). Antes de redactar, el usuario decidió:
  - **Nada automático** (sin Hangfire ni `BackgroundService`): el administrador ejecuta cada proceso desde un dashboard del SPA, después de ver qué va a pasar.
  - **Un proceso por transición**, que se ejecuta por separado: abrir, cerrar, iniciar y finalizar. Nunca todos a la vez.
  - **Se respetan los estados intermedios:** cada proceso avanza un solo paso.
  - **Abrir** solo incluye los grupos Planificados con horario y con sus datos obligatorios completos.
  - **Al iniciar las clases**, los grupos sin matrículas se cancelan.
  - **Las fechas del periodo no bloquean:** la vista previa muestra un aviso si todavía no llegó la fecha del proceso, y el administrador decide.
  - Rutas `GET` y `POST /api/v1/periodos/{id}/cambios-estado/{proceso}`, con `{proceso}` = `apertura`, `cierre`, `inicio` o `finalizacion`, y el id de módulo `cambios-estado`.
- 2026-12-09: v1 aprobada por el usuario, con sus cinco supuestos. Plan y lista de 4 tareas en revisión.
- 2026-12-09: plan y tareas aprobados. Las tareas empiezan después de implementar COR-07, en la misma rama.
- 2026-12-09: T1 completada: `ProcesoCambioEstado`, `CambioEstadoDecision` y `CambioEstadoRules`, con 34 casos en `CambioEstadoRulesTests`. Sin cambios de alcance. `Motivo` lanza `ArgumentOutOfRangeException` para `Change` y `Cancel`, que no tienen motivo.
- 2026-12-09: T2 completada: `CambioEstadoService.PreviewAsync`, `CambioEstadoPreviewResponse`, `CambioEstadoGrupoResponse` y la acción `PreviewCambioEstado` en `PeriodosController`. **Desviación menor:** el model binding acepta un número que sea un valor válido del enum (`/cambios-estado/1` sería `Cierre`), así que la ruta usa la restricción `{proceso:alpha}` y un número responde `404` en lugar de `400`; un texto desconocido sigue dando `400`. Verificado sobre la BD sembrada: apertura del periodo futuro (4 en `aCambiar`, 1 sin horarios en `excluidos`, aviso), inicio del vigente (1 con matrículas en `aCambiar` y el grupo 9, llevado a Cerrado sin matrículas con `POST /grupos/9/estado`, en `aCancelar`, aviso), cierre del pasado (listas vacías), `APERTURA` igual que `apertura`, `otro` → `400`, periodo inexistente → `404`, profesor y estudiante → `403`, sin token → `401`, ningún registro nuevo de auditoría y el OpenAPI con la ruta, el enum y los dos esquemas.
- 2026-12-09: T3 completada: `ExecuteAsync`, `ExecuteCambioEstadoRequest` y su validador, `CambioEstadoResultResponse`, `CambioEstadoGrupoResultResponse`, `CambioEstadoOmitidoResponse` y la acción `ExecuteCambioEstado`. Sin cambios de alcance. Verificado sobre la BD sembrada: cierre del vigente con los ids de la vista previa menos uno (solo cambia el enviado; repetirlo lo omite por estado); `inicio` con el grupo 9 de `aCancelar` matriculado antes por el administrador (pasa a En curso, no se cancela); apertura del futuro con un grupo sin horarios, uno de otro periodo y uno inexistente (los tres en `omitidos` con su motivo); el mismo grupo llevado por cierre e inicio se cancela sin matrículas; la finalización pasa a Finalizado; `400` con lista vacía, ausente, repetidos, un `0` o 501 ids; `404` con periodo inexistente; `403` para profesor y estudiante; la auditoría registra un `Modificacion` por grupo, con el administrador como autor y el mismo `operacionId` en todo el lote. **No reproducido:** el `409` por concurrencia; dos ejecuciones simultáneas sobre el mismo grupo se serializaron (una lo cambió y la otra lo omitió por estado), que también es correcto.
- 2026-12-09: T4 completada y módulo completado (4/4 tareas). RF-61 y su fila de permisos en `docs/requerimientos.md`, nota en RF-47, la ruta en `docs/arquitectura.md` §3, `AGENTS.md` (RF-01..RF-61), historial de SPEC-06-grupos y decisión 17 del mapa; el README no lista endpoints con sesión y no cambia. Verificación final con la BD recreada (semilla 1417703334), toda la tabla en verde: vista previa de los cuatro procesos con su aviso, ejecución parcial y repetida, reevaluación (un grupo de `aCancelar` matriculado antes del inicio pasa a En curso), omisiones por horarios, periodo e inexistencia, cancelación al inicio, finalización, auditoría con el administrador y un `operacionId` por lote, `400`/`404`/`403`/`401` en GET y POST, y ninguna auditoría por las vistas previas. El `409` por concurrencia sigue sin reproducirse manualmente (ver T3).

## Objetivo

Al empezar y terminar cada etapa de un periodo, el administrador tiene que cambiar el estado de todos sus grupos, uno por uno, con `POST /grupos/{id}/estado`. Con decenas de grupos es lento y es fácil olvidar alguno. Con este módulo, el administrador elige un periodo y un proceso, ve en una **vista previa** qué grupos cambiarán, cuáles se cancelarán y cuáles no pueden cambiar (y por qué), quita los que no quiera incluir y **ejecuta** el cambio de todos juntos.

Cubre un requerimiento nuevo, **RF-61**, que se agrega a `docs/requerimientos.md`. No cambia RF-47: el cambio individual sigue existiendo y ningún estado cambia solo por las fechas.

**Usuarios:** solo el administrador.

### Alcance

1. **Los cuatro procesos.** Cada uno mueve los grupos de un estado de origen al siguiente estado del flujo de RF-47:

   | `{proceso}` | Origen → destino | Fecha de referencia del periodo | Aviso si `hoy` (`ILocalClock.Today()`)… | No cambian (excluidos) |
   |---|---|---|---|---|
   | `apertura` | Planificado → Abierto | `InicioMatricula` | …es anterior a `InicioMatricula`, o posterior a `FinMatricula` | Sin bloques de horario |
   | `cierre` | Abierto → Cerrado | `FinMatricula` | …es igual o anterior a `FinMatricula` (la matrícula sigue abierta ese día, `IsInMatriculaRange`) | — |
   | `inicio` | Cerrado → En curso | `InicioClases` | …es anterior a `InicioClases` | — |
   | `finalizacion` | En curso → Finalizado | `FinClases` | …es anterior a `FinClases` | — |

   - **Cancelación al iniciar.** En `inicio`, los grupos Cerrados **sin matrículas activas** (`CuposOcupados == 0`) pasan a **Cancelado** en lugar de En curso. No tienen matrículas que retirar, así que RN-12 no cambia nada.
   - **Datos obligatorios.** El dominio ya garantiza que todo grupo tiene curso, profesor, periodo, NRC, cupo y modalidad, y aula si es presencial o híbrido (RN-09, `Grupo.SetData`). RN-37 impide desactivar un profesor, curso o aula con grupos Planificados. En la práctica, lo único que puede faltar para abrir es el horario, que `Grupo.ChangeEstado` ya exige (RF-47).
   - **Grupos en otros estados.** Un proceso solo considera los grupos del periodo que están en su estado de origen. Los demás no aparecen en la vista previa: por ejemplo, un grupo Abierto no aparece en `inicio`, porque primero hay que cerrarlo.
   - **El aviso no bloquea.** Se muestra en la vista previa; la ejecución no lo revisa.

2. **Vista previa:** `GET /api/v1/periodos/{id}/cambios-estado/{proceso}`. Responde `200` con `CambioEstadoPreviewResponse`:

   | Campo | Contenido |
   |---|---|
   | `periodoId`, `periodoNombre` | El periodo |
   | `proceso` | `Apertura`, `Cierre`, `Inicio` o `Finalizacion` |
   | `estadoOrigen`, `estadoDestino` | Por ejemplo, `Cerrado` y `EnCurso` |
   | `fechaReferencia` | La fecha del periodo de la tabla anterior |
   | `aviso` | Texto si todavía no llegó la fecha (o, en `apertura`, si ya pasó la matrícula); `null` si no hay aviso |
   | `aCambiar` | Grupos que pasarán al estado destino |
   | `aCancelar` | Solo en `inicio`: grupos sin matrículas que pasarán a Cancelado. Vacío en los demás |
   | `excluidos` | Grupos en el estado de origen que no pueden cambiar, con su `motivo` (en `apertura`: "El grupo no tiene horarios") |

   Cada grupo de las tres listas (`CambioEstadoGrupoResponse`) trae: `grupoId`, `nrc`, `cursoCodigo`, `cursoNombre`, `profesorNombre`, `modalidad`, `cupo`, `cuposOcupados` y, en `excluidos`, `motivo`. Ordenados por código de curso y NRC. Sin paginación: son los grupos de un solo periodo en un solo estado.

3. **Ejecución:** `POST /api/v1/periodos/{id}/cambios-estado/{proceso}` con el body `{ "grupoIds": [1, 2, 3] }`: los ids que el administrador confirmó en la vista previa, sin los que quitó. El servidor **vuelve a evaluar** cada grupo, porque pudo cambiar después de la vista previa:
   - Si sigue siendo del periodo, sigue en el estado de origen y cumple las condiciones, cambia de estado (o se cancela en `inicio`, si en ese momento no tiene matrículas activas).
   - Si no, se **omite** con su motivo: "No existe el grupo", "El grupo no es de este periodo", "El grupo ya no está en estado Cerrado" o "El grupo no tiene horarios".
   - Los cambios se hacen con `Grupo.ChangeEstado`, y la cancelación con la misma lógica de RN-12 que `GrupoService.ChangeEstadoAsync`.
   - **Un solo `SaveChangesAsync`:** se guardan todos o ninguno. La auditoría registra cada grupo con el administrador como autor y el mismo identificador de operación (RN-42).
   - Si otro usuario modificó uno de los grupos entre la carga y el guardado (por ejemplo, un estudiante que se matriculó en un grupo que se iba a cancelar), `xmin` hace fallar el guardado: `409` con `code: "CONCURRENCIA"`, sin cambios. El administrador vuelve a pedir la vista previa.

   Responde `200` con `CambioEstadoResultResponse`: `cambiados` y `cancelados` (`grupoId`, `nrc`, `estadoNuevo`) y `omitidos` (`grupoId`, `nrc` si existe, `motivo`). Si todos se omiten, responde igual `200`, sin cambios.

4. **Validación:**
   - `{proceso}` fuera de los cuatro valores: `400` (model binding). Sin distinguir mayúsculas.
   - `grupoIds` obligatorio, con entre 1 y 500 ids, sin repetidos y todos mayores que 0: `400` (validador).
   - Periodo inexistente: `404`.

5. **Reglas puras** en `Domain/Rules/CambioEstadoRules.cs`, sin BD:
   - El estado de origen y de destino de cada proceso.
   - El aviso según el proceso, las fechas del periodo y `hoy`.
   - La clasificación de un grupo: cambiar, cancelar, excluir (con su motivo) u omitir por estado.

6. **Endpoints en `PeriodosController`** (las rutas cuelgan de `/periodos/{id}`, como los horarios de `/grupos/{id}`), con `[Authorize(Policy = Policies.Administrador)]` y los `ProducesResponseType` de cada respuesta. La lógica vive en `CambioEstadoService`, en `Application/CambiosEstado/`.

7. **Documentación:** RF-61 y su fila en la matriz de permisos (§2.2) en `docs/requerimientos.md`; una nota en RF-47 de que el cambio en lote es RF-61; `Matricula.Api.http`; README si corresponde; decisión nueva en el mapa.

### Fuera de alcance

- **Cambios automáticos por fecha**, con un `BackgroundService` o Hangfire (decisión del usuario).
- **Retroceder estados** (por ejemplo, reabrir un grupo cerrado) o saltar uno: RF-47 no cambia.
- **Cancelar en lote** fuera del proceso de `inicio`.
- **Un historial de procesos ejecutados.** Lo que hizo cada ejecución queda en la auditoría, agrupado por el identificador de operación.
- **Notificar por correo** a los estudiantes de un grupo cancelado. Un grupo que se cancela en `inicio` no tiene matrículas.
- **El dashboard del SPA.** Va en una spec del SPA; este módulo solo fija el contrato.

## Tech Stack

Sin cambios ni paquetes nuevos. **Sin cambios de esquema ni migración:** solo cambia la columna `estado` de `grupo`, que ya existe.

## Commands

```bash
dotnet build
dotnet test tests/Matricula.UnitTests
dotnet run --project src/Matricula.Api      # Scalar: http://localhost:5022/scalar
```

## Project Structure

```
src/Matricula.Domain/Enums/ProcesoCambioEstado.cs                  (Apertura, Cierre, Inicio, Finalizacion)
src/Matricula.Domain/Rules/CambioEstadoRules.cs
src/Matricula.Application/CambiosEstado/CambioEstadoService.cs
src/Matricula.Application/CambiosEstado/CambioEstadoPreviewResponse.cs
src/Matricula.Application/CambiosEstado/CambioEstadoGrupoResponse.cs
src/Matricula.Application/CambiosEstado/ExecuteCambioEstadoRequest.cs (+ Validator)
src/Matricula.Application/CambiosEstado/CambioEstadoResultResponse.cs
src/Matricula.Application/DependencyInjection.cs                    (+ CambioEstadoService)
src/Matricula.Application/Grupos/GrupoService.cs                    (la retirada de RN-12, compartida si hace falta)
src/Matricula.Api/Controllers/PeriodosController.cs                 (+ PreviewCambioEstado, ExecuteCambioEstado)
src/Matricula.Api/Matricula.Api.http
tests/Matricula.UnitTests/Domain/CambioEstadoRulesTests.cs
```

## Code Style

```csharp
// Application/CambiosEstado/CambioEstadoService.cs
/// <summary>
/// RF-61: aplica un proceso a los grupos que confirmó el administrador. Cada grupo se vuelve a evaluar, porque pudo
/// cambiar después de la vista previa; los que ya no cumplen se omiten con su motivo. Un solo guardado.
/// </summary>
public async Task<CambioEstadoResultResponse> ExecuteAsync(
    int periodoId, ProcesoCambioEstado proceso, ExecuteCambioEstadoRequest request, CancellationToken cancellationToken)
{
    ArgumentNullException.ThrowIfNull(request);
    await EnsurePeriodoExistsAsync(periodoId, cancellationToken);

    // Con horarios: abrir exige al menos un bloque (RF-47).
    var grupos = await db.Grupos
        .Include(g => g.Horarios)
        .Where(g => request.GrupoIds.Contains(g.Id))
        .ToDictionaryAsync(g => g.Id, cancellationToken);

    var resultado = new CambioEstadoResultBuilder();
    foreach (var id in request.GrupoIds)
    {
        var grupo = grupos.GetValueOrDefault(id);
        switch (CambioEstadoRules.Classify(proceso, periodoId, grupo))
        {
            case CambioEstadoDecision.Change:
                grupo!.ChangeEstado(CambioEstadoRules.Destino(proceso));
                resultado.Changed(grupo);
                break;
            case CambioEstadoDecision.Cancel:
                grupo!.ChangeEstado(EstadoGrupo.Cancelado);
                resultado.Cancelled(grupo);
                break;
            case var omitido:
                resultado.Skipped(id, grupo?.Nrc, CambioEstadoRules.Motivo(omitido, proceso));
                break;
        }
    }

    // Todos o ninguno; xmin detecta un grupo modificado mientras tanto (409 CONCURRENCIA).
    await db.SaveChangesAsync(cancellationToken);
    return resultado.Build();
}
```

## Testing Strategy

- **Unitarias** (`tests/Matricula.UnitTests/Domain/CambioEstadoRulesTests.cs`), reglas puras sin BD, con `DisplayName` en español (COR-04):
  - Origen y destino de los cuatro procesos.
  - El aviso en el límite de cada fecha: `apertura` un día antes de `InicioMatricula`, ese día, el último día de matrícula y el siguiente; `cierre` el día de `FinMatricula` (con aviso) y el siguiente (sin aviso); `inicio` y `finalizacion` un día antes de su fecha y ese día.
  - La clasificación: un Planificado sin horarios se excluye en `apertura`; un Cerrado con `CuposOcupados == 0` se cancela en `inicio` y con matrículas pasa a En curso; un grupo de otro estado, de otro periodo o inexistente se omite.
- **Manual** con `Matricula.Api.http` y Scalar, sobre la BD con los datos de prueba (tienen grupos Planificados, Abiertos, Cerrados y Cancelados):

  | Caso | Resultado esperado |
  |---|---|
  | `GET …/cambios-estado/apertura` del periodo futuro | Los Planificados con horario en `aCambiar`; los que no tienen horario en `excluidos`; aviso porque la matrícula todavía no empieza |
  | `GET …/cambios-estado/inicio` del periodo vigente | Los Cerrados con matrículas en `aCambiar`, los sin matrículas en `aCancelar`; aviso porque las clases no empezaron |
  | `GET …/cambios-estado/cierre` del periodo pasado | Listas vacías (sus grupos ya están Finalizados o Cancelados) |
  | `POST …/cierre` con los ids de la vista previa menos uno | Solo esos pasan a Cerrado; el quitado sigue Abierto |
  | `POST …/cierre` otra vez con los mismos ids | `200`, todos en `omitidos` ("ya no está en estado Abierto") |
  | `POST …/inicio` con un grupo sin matrículas | Ese grupo queda Cancelado y los demás En curso |
  | `POST` con un id de otro periodo y uno inexistente | Ambos en `omitidos`, con su motivo; los demás cambian |
  | `POST` con `grupoIds` vacío, repetidos o más de 500 | `400` |
  | `GET …/cambios-estado/otro` | `400`; un número (`…/cambios-estado/1`) da `404`, porque la ruta solo admite letras |
  | Periodo inexistente | `404` |
  | Con un token de profesor o estudiante | `403` |
  | `GET /auditoria?entidad=Grupo` después de un `POST` | Un registro de `Modificacion` por grupo, todos con el mismo `operacionId` y el administrador como autor |
  | El administrador matricula a un estudiante en un grupo de `aCancelar` (RN-11 le permite hacerlo en un Cerrado) y luego se ejecuta `inicio` con su id | El grupo pasa a En curso (se reevalúa), no se cancela |
  | OpenAPI | Las dos rutas, el enum `ProcesoCambioEstado` con sus cuatro valores y los esquemas nuevos |

## Boundaries

- **Siempre:**
  - Cambiar los estados con `Grupo.ChangeEstado`, que valida RF-47; nunca asignar `Estado` directamente.
  - Reevaluar cada grupo en la ejecución; nunca confiar en la vista previa.
  - Un solo `SaveChangesAsync` por ejecución, con el change tracker.
  - `ILocalClock.Today()` para el aviso.
  - Commit por tarea, citando RF-61.
- **Preguntar antes:**
  - Agregar procesos, cambiar cuándo se cancela un grupo o hacer que una fecha bloquee.
  - Cualquier cambio de esquema.
- **Nunca:**
  - Cambiar estados de forma automática (`BackgroundService`, Hangfire, temporizadores).
  - Saltar un estado intermedio o retroceder.
  - `ExecuteUpdate` o SQL manual para cambiar los estados: se saltaría la auditoría (RN-42).

## Success Criteria

1. `dotnet build` sin warnings y las pruebas unitarias en verde, con las nuevas de `CambioEstadoRulesTests`.
2. Sin migración nueva.
3. Todos los casos de la tabla de verificación manual dan el resultado esperado.
4. Una ejecución deja un registro de auditoría por grupo cambiado, con el mismo identificador de operación.
5. `docs/requerimientos.md` tiene RF-61 y su fila en §2.2; `Matricula.Api.http`, el mapa y el README están actualizados.

## Supuestos

1. **Los ids que no corresponden se omiten, no dan error.** Un id inexistente o de otro periodo se informa en `omitidos`, igual que un grupo que cambió de estado: la ejecución aplica lo que puede y dice por qué omitió el resto.
2. **Máximo de 500 ids por ejecución.** Un periodo del instituto tiene decenas de grupos; el límite evita peticiones desproporcionadas.
3. **"Sin matrículas" se lee de `CuposOcupados`,** el contador que mantienen la matrícula, el retiro y el cambio de grupo, con `xmin` como token de concurrencia. Es el mismo dato que muestra la vista previa.
4. **El aviso de `apertura` también avisa si la matrícula ya terminó:** abrir un grupo después de `FinMatricula` solo permite matrículas del administrador (RN-04 no se le aplica; supuesto 1 de `SPEC-07-matriculas`).
5. **Los grupos no se paginan en la vista previa:** se muestran todos los del periodo en el estado de origen.

## Decisiones

Se aplican las decisiones del usuario del 2026-12-09 (historial) y las decisiones 3, 5 y 9 del mapa. Además:

1. **Enum `ProcesoCambioEstado`** con los valores `Apertura`, `Cierre`, `Inicio` y `Finalizacion`, en `Domain/Enums`: es un concepto del instituto, en español (§8.1). En la ruta va en minúsculas.

## Preguntas abiertas

Ninguna.
