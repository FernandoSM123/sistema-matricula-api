# COR-06: La búsqueda de los listados de grupos no encuentra por curso

| Estado | Fecha | Origen | Módulos afectados |
|---|---|---|---|
| **Cerrado** | 2026-12-07 | Brecha B-09, detectada en la spec de `matricula` del frontend (pregunta abierta 2) | `grupos` |

## Contexto

En la ventana "Matricular en un grupo" (`V-32`) del frontend, el administrador elige el grupo donde matricula a un estudiante. RFF-31 pide para eso "un buscador por NRC o curso", filtrado por periodo. El endpoint que usa es `GET /grupos`, cuyo `search` solo busca en el NRC (`SPEC-06-grupos`, alcance §2). Con la API actual, el administrador solo encuentra el grupo si ya conoce su NRC.

La oferta académica (`GET /oferta-academica`) ya busca "en el nombre o código del curso y en el NRC" (`ListOfertaRequest`, `OfertaAcademicaService`).

| Punto | Brecha | Decisión | Estado |
|---|---|---|---|
| C-01 (B-09) | `search` de los listados de grupos solo busca en el NRC | Resolver: buscar también en el código y el nombre del curso, como la oferta | Completado |

---

## C-01: `search` de los listados de grupos solo busca en el NRC

**Problema.** `GET /grupos?search=ingles` no encuentra los grupos de "Inglés conversacional I": solo compara el término con el NRC.

**Verificación en el código:**
- `src/Matricula.Application/Grupos/GrupoService.cs`, `QueryPageAsync`: `query.Where(g => g.Nrc.Contains(termino))`, con el término en mayúsculas.
- `QueryPageAsync` lo comparten `ListAsync`, `ListByCursoAsync`, `ListByProfesorAsync` y `ListMineAsync`, así que el mismo filtro rige en `GET /grupos`, `GET /cursos/{id}/grupos`, `GET /profesores/{id}/grupos` y `GET /me/grupos`.
- `OfertaAcademicaService.ListAsync` ya busca en `Curso.Nombre`, `Curso.Codigo` y `Nrc`, con `ToLower()` (que EF traduce a `lower()` en SQL).

**Opciones evaluadas** (pregunta 2 de `SPEC-matricula` del frontend):

| Opción | Ventaja | Desventaja |
|---|---|---|
| a. `search` busca también en el código y el nombre del curso | Un solo buscador en `V-32`, como pide RFF-31; mismo criterio que la oferta | Cambia lo que encuentra `search` en los cuatro listados |
| b. Un selector de curso aparte en `V-32` (`cursoId`) | Sin cambios en la API | Dos campos en la ventana para elegir un grupo |
| c. Solo por NRC, y ajustar RFF-31 | Sin cambios | El administrador tiene que conocer el NRC |

**Decisión (aprobada por el usuario, 2026-12-07):** opción **a**.
- El filtro de `QueryPageAsync` compara el término, sin distinguir mayúsculas, con el NRC, el código del curso y su nombre: el mismo criterio de la oferta.
- Rige en los cuatro listados, porque comparten la consulta. En `GET /cursos/{id}/grupos` buscar por curso no agrega nada (todos son del mismo), pero tampoco quita: un NRC se sigue encontrando igual. Separar el filtro solo para `GET /grupos` dejaría dos significados para el mismo parámetro.
- **No cambian** los demás filtros, el orden, la paginación ni lo que ve cada rol (RN-18): la búsqueda se aplica sobre los grupos que el rol ya puede listar.
- **Tildes:** la comparación distingue tildes, como la oferta y los demás buscadores (`lower()` no las quita): `search=inglés` encuentra "Inglés conversacional", `search=ingles` no. Ignorarlas (`unaccent` o una collation) cambiaría el esquema y todos los buscadores; queda fuera de esta corrección.
- **Compatibilidad:** el parámetro y el contrato del OpenAPI no cambian; solo cambian las descripciones de los cuatro endpoints, que dicen qué busca `search`. Una búsqueda por NRC devuelve los mismos grupos que antes, más los de un curso cuyo código o nombre contenga el término (por ejemplo, `search=10` también encuentra el curso `ING-101`).

**Documentos afectados:** `GrupoService.cs`, los comentarios XML de `ListGruposRequest`, `ListGruposCursoRequest` y `ListGruposProfesorRequest`, los comentarios XML de los endpoints en `GruposController`, `CursosController`, `ProfesoresController` y `MeController`, `specs/SPEC-06-grupos.md` (alcance §2 e historial) y la decisión 14 de `specs/mapa-modulos.md`.

**Estado:** Completado.

---

## Pruebas

El filtro es una consulta de EF sobre la BD, y las pruebas de servicio o de integración están diferidas (`AGENTS.md`). No hay una regla pura nueva que probar. Se verifica a mano, como COR-05.

## Verificación manual

| Caso | Resultado esperado |
|---|---|
| `openapi/v1.json` | Parámetros y esquemas sin cambios; solo la descripción de los cuatro listados de grupos |
| `GET /grupos?search=1001` como administrador | El grupo 1001, como antes |
| `GET /grupos?search=ING-101` y `?search=INGLÉS` como administrador | Los grupos del curso, sin distinguir mayúsculas |
| `GET /grupos?search=ingles` como administrador | Sin los grupos de "Inglés …": la búsqueda distingue tildes, como la oferta |
| `GET /grupos?search=inglés&periodoId=<id>` | Solo los de ese periodo |
| `GET /grupos?search=inglés` como estudiante | Solo los `Abierto`, como antes (RN-18) |
| `GET /me/grupos?search=inglés` como profesor | Solo sus grupos de ese curso |
| `totalCount` y la paginación | Coinciden con los grupos encontrados |

## Implementación (2026-12-07)

- `GrupoService.QueryPageAsync`: el término, en minúsculas, se compara con `Nrc`, `Curso.Codigo` y `Curso.Nombre`, como en `OfertaAcademicaService.ListAsync`.
- `ListGruposRequest`, `ListGruposCursoRequest` y `ListGruposProfesorRequest`: los comentarios XML dicen qué busca `Search`.
- `GruposController`, `CursosController`, `ProfesoresController` y `MeController`: los comentarios XML de los listados de grupos (la descripción en Scalar y el OpenAPI).
- Documentación: `specs/SPEC-06-grupos.md` (alcance §2 e historial) y la decisión 14 de `specs/mapa-modulos.md`.

## Resultado de la verificación

`dotnet build` de la solución completa sin warnings ni errores (con la API detenida) y 1123 pruebas unitarias en verde.

**Verificado por el usuario** (con sesión, sobre la API reiniciada en `:5022`): ✅ los casos de la tabla de verificación manual.

## Fuera de la API

Cuando se cierre este documento, el SPA:
- Cierra la fila B-09 de `docs/requerimientos.md` (sección 8).
- Usa `search` en el buscador de grupos de `V-32` (decisión 2 de `specs/SPEC-matricula.md`). `schema.d.ts` no cambia.

---

## Historial

- 2026-12-07: documento creado a partir de la brecha B-09 del frontend, con la opción a aprobada por el usuario. C-01 queda implementado; falta la verificación manual con sesión.
- 2026-12-07: se actualizan los comentarios XML de los cuatro endpoints, que seguían diciendo "busca en el NRC". Se aclara que la búsqueda distingue tildes y se ajustan los casos de la verificación manual.
- 2026-12-07: el usuario verifica los listados con sesión y aprueba el cierre. C-01 queda completado. **Documento cerrado.**
