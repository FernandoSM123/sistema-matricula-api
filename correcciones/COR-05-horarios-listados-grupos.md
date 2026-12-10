# COR-05: Los listados de grupos no traen los horarios

| Estado | Fecha | Origen | Módulos afectados |
|---|---|---|---|
| **Cerrado** | 2026-11-30 | Brecha B-08, detectada en la spec de `catalogos` del frontend (pregunta abierta 1) | `grupos` |

## Contexto

`GrupoResponse`, el DTO de los listados de grupos, no tiene los horarios: solo los trae `GrupoDetailResponse`, el de `GET /grupos/{id}`. El frontend los necesita en tres vistas, todas con la columna "Horario" en sus wireframes (por ejemplo, "Martes y jueves, 5:00 p. m. - 7:00 p. m."):

| Vista del SPA | Endpoint | Requerimiento del SPA |
|---|---|---|
| V-22 Detalle de curso, sección "Grupos" | `GET /cursos/{id}/grupos` | RFF-20: "NRC, periodo, profesor, modalidad, horarios, cupos disponibles y estado" |
| V-35 Mis grupos (profesor) | `GET /me/grupos` | RFF-37: "NRC, curso, periodo, modalidad, aula, horarios, cupos..." |
| V-19 Detalle de profesor, sección "Grupos" | `GET /profesores/{id}/grupos` | RFF-37 |

Sin el campo, el SPA tendría que pedir `GET /grupos/{id}` por cada fila (hasta 100 peticiones por página) o quitar la columna y apartarse de RFF-20 y RFF-37.

| Punto | Brecha | Decisión | Estado |
|---|---|---|---|
| C-01 (B-08) | `GrupoResponse` no trae los horarios en los listados | Resolver: agregar `Horarios` a `GrupoResponse` y proyectarlos en `ToResponseExpression` | Completado |
| C-02 | El orden de los bloques está copiado en dos lugares y pasaría a tres | Resolver: un solo helper de orden, compartido por el detalle, la oferta y los listados, con pruebas unitarias | Completado |

---

## C-01: `GrupoResponse` no trae los horarios

**Problema.** Los cuatro endpoints que devuelven `PagedResult<GrupoResponse>` (`GET /grupos`, `GET /cursos/{id}/grupos`, `GET /profesores/{id}/grupos` y `GET /me/grupos`) no traen los bloques de horario de cada grupo.

**Verificación en el código:**
- `src/Matricula.Application/Grupos/GrupoResponse.cs`: el record no tiene `Horarios`. Su comentario dice "El detalle agrega los horarios".
- `src/Matricula.Application/Grupos/GrupoProjections.cs`: `ToResponseExpression` no proyecta `g.Horarios`. `ToDetailExpression` sí, con `g.Horarios.Select(h => new HorarioResponse(h.Id, h.Dia, h.HoraInicio, h.HoraFin)).ToList()`.
- `GrupoService.QueryPageAsync` es el único que usa `ToResponseExpression`, y lo comparten `ListAsync`, `ListByCursoAsync`, `ListByProfesorAsync` y `ListMineAsync`. Con un solo cambio se cubren los cuatro endpoints.
- `OfertaAcademicaService.ListAsync` ya proyecta los horarios en un listado paginado con `ToPagedResultAsync` y después los ordena en memoria. El patrón ya existe y está probado en la API.

**Opciones evaluadas:**

| Opción | Ventaja | Desventaja |
|---|---|---|
| a. Agregar `Horarios` a `GrupoResponse` | Una consulta por página; mismo patrón que la oferta; los cuatro endpoints quedan cubiertos | La respuesta del listado crece un poco |
| b. Un endpoint aparte para los horarios de varios grupos (`?ids=`) | `GrupoResponse` no cambia | Un endpoint nuevo y dos peticiones por vista para algo que el listado puede traer |
| c. No hacer nada | Sin cambios en la API | El SPA pide el detalle por fila (N+1) o quita la columna y se aparta de RFF-20 y RFF-37 |

**Decisión (aprobada por el usuario):** opción **a**.
- `Horarios` (`IReadOnlyList<HorarioResponse>`) va **después de `Estado`**, en la misma posición que en `GrupoDetailResponse`.
- `ToResponseExpression` lo proyecta igual que `ToDetailExpression`.
- **Consulta:** una sola, sin `AsSplitQuery`, como la oferta. Solo hay una colección, así que no hay explosión cartesiana. EF pagina los grupos en una subconsulta y une sus horarios. El `CountAsync` de la paginación no cambia. Una página trae como máximo 100 grupos (el `PageSize` máximo), con pocos bloques cada uno.
- **No cambian** los filtros, el orden de los grupos ni lo que ve cada rol (RN-18). Cada rol solo recibe los horarios de grupos que ya puede listar; los de los grupos `Abierto` ya son públicos en la oferta (RF-50).
- **Compatibilidad:** es un campo nuevo, así que ningún cliente se rompe. Un grupo sin bloques trae una lista vacía, nunca `null`.

**Documentos afectados:** `GrupoResponse.cs` (record y comentario XML), `GrupoProjections.cs`, `GrupoService.cs`, `specs/SPEC-06-grupos.md` (alcance §2 e historial) y la decisión 14 de `specs/mapa-modulos.md`.

**Estado:** Completado.

---

## C-02: el orden de los bloques está copiado

**Problema.** El día se guarda como texto, así que en SQL los bloques se ordenarían alfabéticamente (Domingo, Jueves, Lunes...). Por eso se ordenan en memoria, de lunes a domingo (el orden del enum `DiaSemana`) y por hora de inicio. Hoy esa expresión está escrita dos veces:
- `GrupoProjections.SortHorarios(GrupoDetailResponse)`, para el detalle.
- `OfertaAcademicaService.ListAsync`, en línea, para la oferta.

Con C-01 serían tres copias, y el detalle, la oferta y los listados podrían terminar con órdenes distintos.

**Decisión (aprobada por el usuario):**
- Un helper puro en `GrupoProjections`: `SortHorarios(IEnumerable<HorarioResponse>)`, que devuelve `IReadOnlyList<HorarioResponse>` ordenada por `Dia` y después por `HoraInicio`.
- Lo usan el detalle (`SortHorarios(GrupoDetailResponse)` pasa a llamarlo), la oferta y los listados (`QueryPageAsync`, sobre cada grupo de la página, como en la oferta).
- No cambia `HorarioSemanalService`: ordena otro tipo (bloques con NRC y curso) y además desempata por NRC.

El SPA vuelve a ordenar los bloques al mostrarlos (`formatSchedule`), así que este orden es una garantía del contrato de la API, no un requisito del cliente.

**Documentos afectados:** `GrupoProjections.cs`, `OfertaAcademicaService.cs` y `GrupoService.cs`, y una prueba unitaria nueva.

**Estado:** Completado.

---

## Ajuste a los criterios de aceptación de B-08

El criterio 4 de la brecha pide "al menos una prueba que cubra los horarios en el listado". Eso sería una prueba de servicio o de integración, y esas están diferidas (`AGENTS.md`, `docs/arquitectura.md` §1). Se reemplaza por:
- **Pruebas unitarias** del helper de C-02. Van en `tests/Matricula.UnitTests/Grupos/GrupoProjectionsTests.cs`, porque el proyecto de pruebas ya referencia Application.
- **Verificación manual** de los cuatro endpoints, como en los demás módulos.

Los criterios 1 a 3 se mantienen.

## Plan de implementación

1. **C-02:** agregar `GrupoProjections.SortHorarios(IEnumerable<HorarioResponse>)`, hacer que el detalle y la oferta lo usen y escribir sus pruebas unitarias:
   - `SortHorarios_UnorderedDays_OrdersMondayToSunday`: "Los bloques se ordenan de lunes a domingo, no alfabéticamente".
   - `SortHorarios_SameDay_OrdersByStartTime`: "Los bloques del mismo día se ordenan por hora de inicio".
   - `SortHorarios_Empty_ReturnsEmpty`: "Un grupo sin bloques devuelve una lista vacía".
2. **C-01:** agregar `Horarios` a `GrupoResponse`, proyectarlos en `ToResponseExpression`, ordenar los de cada grupo en `QueryPageAsync` y actualizar el comentario XML.
3. **Documentación:** `specs/SPEC-06-grupos.md` (las filas de los cuatro listados en el alcance §2 y el historial), la decisión 14 de `specs/mapa-modulos.md` y el cierre de este documento y de su fila en `correcciones/README.md`.
4. `dotnet build` sin warnings y las pruebas unitarias en verde. Un commit que cite B-08 y COR-05.

Sin paquetes nuevos, sin cambios de esquema de BD ni migraciones, y sin cambios en las reglas de negocio.

## Verificación manual

| Caso | Resultado esperado |
|---|---|
| `openapi/v1.json` | `GrupoResponse.horarios` se declara como arreglo de `HorarioResponse`, requerido y no anulable, igual que `GrupoDetailResponse.horarios` (criterio 1) |
| `GET /grupos` como administrador | Cada grupo trae sus bloques, de lunes a domingo y por hora de inicio (criterio 2) |
| `GET /cursos/{id}/grupos` como estudiante | Solo grupos `Abierto`, como antes, ahora con sus bloques (criterios 2 y 3) |
| `GET /profesores/{id}/grupos` como administrador y `GET /me/grupos` como profesor | Los mismos grupos que antes, en el mismo orden, con sus bloques (criterios 2 y 3) |
| Un grupo `Planificado` sin bloques | `"horarios": []` (criterio 2) |
| Un grupo con bloques agregados fuera de orden (por ejemplo, jueves y luego martes) | Martes antes que jueves, en el listado, el detalle y la oferta (C-02) |
| `totalCount` y la paginación | Sin cambios respecto de antes (criterio 3) |

## Implementación (2026-11-30)

- `GrupoProjections.cs`:
  - `SortHorarios(IEnumerable<HorarioResponse>)` (nuevo) es el único orden de los bloques.
  - `SortHorarios(GrupoDetailResponse)` lo usa, y se agrega `SortHorarios(GrupoResponse)`.
  - `ToResponseExpression` proyecta `g.Horarios`.
- `GrupoResponse.cs`: `IReadOnlyList<HorarioResponse> Horarios` después de `Estado`, y comentario XML actualizado.
- `GrupoService.QueryPageAsync`: ordena los bloques de cada grupo de la página después de la consulta.
- `OfertaAcademicaService.ListAsync`: usa el helper en lugar de su copia del orden.
- `tests/Matricula.UnitTests/Grupos/GrupoProjectionsTests.cs` (nuevo): las tres pruebas del plan.
- Documentación: `specs/SPEC-06-grupos.md` (alcance §2 e historial) y la decisión 14 de `specs/mapa-modulos.md`.

## Resultado de la verificación

`dotnet build` sin warnings y 1123 pruebas unitarias en verde, entre ellas las 3 nuevas.

Para la verificación se levantó una instancia aparte en `:5023`, con la BD de desarrollo, porque la de `:5022` bloqueaba los DLL:

| Caso | Resultado |
|---|---|
| `openapi/v1.json` (criterio 1) | `GrupoResponse.horarios` es `{"type": "array", "items": {"$ref": "HorarioResponse"}}`, está en `required` y es idéntico a `GrupoDetailResponse.horarios` ✅ |
| `GET /api/v1/oferta-academica` (C-02) | Mismo formato que antes, con los bloques ordenados por el helper compartido ✅ |

**Verificado por el usuario** (con sesión, sobre la API reiniciada en `:5022`): ✅ el resto de los casos de la tabla de verificación manual:
- Los cuatro listados con sus roles.
- Un grupo sin bloques.
- Un grupo con bloques agregados fuera de orden.
- La paginación.

## Fuera de la API

Cuando se cierre este documento, el SPA:
- Regenera `src/app/api/schema.d.ts` con `pnpm api:types`.
- Cierra la fila B-08 de `docs/requerimientos.md` (sección 8).
- Resuelve la decisión 1 de `specs/SPEC-05-catalogos.md`.

---

## Historial

- 2026-11-30: documento creado a partir de la brecha B-08 del frontend. Se propone resolver C-01 (opción a) y se agrega C-02 (un solo helper para el orden de los bloques). El criterio 4 de la brecha se ajusta a la política de pruebas vigente: pruebas unitarias del helper y verificación manual de los endpoints. En espera de aprobación.
- 2026-11-30: el usuario aprueba C-01 y C-02. Ambos quedan implementados; el OpenAPI y la oferta están verificados. Falta la verificación manual de los listados con sesión.
- 2026-11-30: el usuario verifica los listados con sesión y aprueba el cierre. Los dos puntos quedan completados en un solo commit. **Documento cerrado.**
