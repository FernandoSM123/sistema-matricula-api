# COR-07: Filtro por estado en los listados y ajustes a los datos de prueba

| Estado | Fecha | Origen | Módulos afectados |
|---|---|---|---|
| **Cerrado** | 2026-12-09 | Pedido del usuario, para el frontend | `acceso`, `estudiantes`, `profesores`, `catalogos`, `datos-prueba` |

## Contexto

Tres ajustes que pidió el usuario para trabajar el frontend:
- Filtrar los listados por un estado concreto (por ejemplo, solo los inactivos), no solo incluir o no los inactivos.
- Nombrar los periodos de prueba como los nombra el instituto.
- Tener errores de prueba para desarrollar la pantalla del registro de errores (RF-59).

| Punto | Tema | Decisión | Estado |
|---|---|---|---|
| C-01 | `incluirInactivos` no permite ver solo los inactivos | Reemplazarlo por `estado` = `Activos` \| `Inactivos` \| `Todos` | Completado |
| C-02 | Los periodos de prueba se llaman `2026-T3` | Formato `<año> - <romano> ciclo`, máximo III por año, solo en los datos de prueba | Completado |
| C-03 | `registro_error` queda vacío en desarrollo | Sembrar errores de prueba, marcados como tales | Completado |

---

## C-01: filtro `estado` en lugar de `incluirInactivos`

**Problema.** Los listados con estado activo/inactivo solo permiten "solo activos" (por defecto) o "todos" (`incluirInactivos=true`). El frontend no puede mostrar solo los inactivos, por ejemplo para buscar a quién reactivar.

**Verificación en el código.** Cinco listados tienen `bool IncluirInactivos`, con el mismo filtro `if (!request.IncluirInactivos) query = query.Where(x => x.Activo)`:

| Endpoint | Request | Servicio | Campo |
|---|---|---|---|
| `GET /administradores` | `ListAdministradoresRequest` | `AdministradorService` | `Usuario.Activo` |
| `GET /estudiantes` | `ListEstudiantesRequest` | `EstudianteService` | `Usuario.Activo` (decisión 2 del mapa) |
| `GET /profesores` | `ListProfesoresRequest` | `ProfesorService` | `Usuario.Activo` |
| `GET /cursos` | `ListCursosRequest` | `CursoService` | `Curso.Activo` |
| `GET /aulas` | `ListAulasRequest` | `AulaService` | `Aula.Activo` |

Ninguno de los cinco tiene validador de listado (solo los tienen auditoría y errores).

**Decisión (aprobada por el usuario, 2026-12-09):** el parámetro se llama **`estado`**.
- Valores: `Activos`, `Inactivos` y `Todos`. Por defecto, `Activos`: se sigue cumpliendo RN-41 (los listados muestran solo los activos por defecto).
- El enum es común a los cinco listados: **`EstadoFilter`** (§8.1: dominio primero, parte técnica después), en `Application/Common/Pagination/`. Nombre aprobado por el usuario (2026-12-09).
- Se agrega un validador a cada uno de los cinco requests con `IsInEnum()`: el model binding acepta números en el query string (`?estado=7`) y, sin validador, un valor fuera del enum devolvería una lista vacía en lugar de un `400`. Un texto inválido (`?estado=foo`) ya responde `400` por el model binding.
- **Compatibilidad: rompe el contrato.** `incluirInactivos` se elimina, sin período de convivencia: el SPA es el único cliente y se actualiza junto con este cambio. Un `?incluirInactivos=true` enviado después se ignora (ASP.NET no rechaza parámetros desconocidos) y devuelve solo los activos.
- **No cambian** la búsqueda, los demás filtros (`nivel` en cursos), el orden ni la paginación.

- **`nivel` de cursos** (aprobado por el usuario, 2026-12-09): `ListCursosRequest.Nivel` tampoco se valida hoy, así que `?nivel=7` devuelve una lista vacía. El validador nuevo de cursos también le aplica `IsInEnum()`, con el mismo mensaje que `CursoRules`.

**Documentos afectados:**
- Código: el enum nuevo, los cinco requests, sus cinco validadores nuevos, los cinco servicios y los comentarios XML de los cinco endpoints.
- `src/Matricula.Api/Matricula.Api.http` (líneas 163-164, 229-230, 338-340, 409-411 y 464-466).
- `docs/requerimientos.md`, RN-41: "con un filtro para incluir los inactivos" → "con un filtro por estado: activos, inactivos o todos".
- `docs/arquitectura.md`: §3 (`incluirInactivos=false` → `estado=Activos`) y el ejemplo de §8.1.
- Historial de `SPEC-02-acceso`, `SPEC-03-estudiantes`, `SPEC-04-profesores` y `SPEC-05-catalogos`, y la decisión 14 del mapa.

**Estado:** Completado.

---

## C-02: nombre de los periodos de prueba

**Problema.** Los periodos de prueba se llaman `<año>-T<trimestre>` (`2026-T3`). El instituto los nombra por ciclo: `2026 - II ciclo`.

**Verificación en el código.** `TestDates.PeriodoNombre(inicioClases)` en `src/Matricula.Infrastructure/Seed/TestData/TestDates.cs`, probado en `tests/Matricula.UnitTests/Seed/TestDatesTests.cs` (línea 71). El formato está en el punto 5 de `SPEC-10-datos-prueba` (línea 98).

**Decisión (aprobada por el usuario, 2026-12-09):**
- Formato **`<año> - <número romano> ciclo`**, por ejemplo `2026 - II ciclo`, con un máximo de tres ciclos por año.
- El ciclo sale del **cuatrimestre** del inicio de clases: de enero a abril, I; de mayo a agosto, II; de septiembre a diciembre, III.
- **Solo en los datos de prueba.** La API no valida el formato del nombre de los periodos que crea el administrador.
- **Sigue siendo único (RN-13):** los inicios de clases de los tres periodos de prueba están a −180, +15 y +150 días de hoy, separados por 135 días o más, y un cuatrimestre dura como mucho 123 días: dos inicios nunca caen en el mismo ciclo.
- Largo máximo: 15 caracteres, dentro de los 50 de la columna.

**Documentos afectados:** `TestDates.cs`, `TestDatesTests.cs` (el `[Theory]` del nombre, con casos en los límites de cada cuatrimestre), `specs/SPEC-10-datos-prueba.md` (punto 5 e historial) y el README si muestra un nombre de ejemplo.

**Estado:** Completado. El nombre se guarda en mayúsculas (`2026 - II CICLO`) por la normalización de `Periodo`; el usuario lo aceptó (2026-12-09).

---

## C-03: errores de prueba en la siembra

**Problema.** `registro_error` solo se llena con errores reales, así que en desarrollo está vacío y el listado de errores del frontend (RF-59) no se puede probar. `SPEC-10-datos-prueba` lo deja fuera del alcance a propósito (línea 172: "Sembrar `registro_error`: solo se llena con errores reales").

**Verificación en el código:**
- `TestDataSeedService` recibe el `AppDbContext` concreto, así que puede agregar `RegistroError` con `Set<RegistroError>()`. `IAppDbContext` solo los expone para leer (RN-49), y eso no cambia.
- `RegistroError` no hereda de `EntidadBase`: no pasa por la auditoría.
- Su constructor exige un `Exception`, del que toma el tipo, el mensaje y el detalle (`ToString()`, con el stack trace).
- `ErrorLogPurgeService` corre al arrancar, después de la siembra, y borra los registros con más de `ErrorLog:RetentionDays` (90) días.

**Decisión (aprobada por el usuario, 2026-12-09):**
- **Marcados como prueba.** La `Descripcion` empieza con `[DATO DE PRUEBA]` y aclara que no es un error real, por ejemplo: *"[DATO DE PRUEBA] No es un error real. Error no controlado en GET /api/v1/grupos"*. El `Mensaje` también empieza con `[DATO DE PRUEBA]`, porque el listado lo muestra.
- **Cantidad configurable** con `TestData:Errores`, 40 por defecto, para probar la paginación.
- **Variedad para probar los filtros de RF-59:**
  - Origen `Peticion` (unos dos tercios) y `Correo`.
  - En los de petición: métodos y rutas reales de la API, sin query string (RN-47).
  - En los de correo: sin método ni ruta, con una descripción como la de `EmailDispatcher` y el correo de una cuenta de prueba.
  - Usuario y rol de una cuenta de prueba en la mayoría; sin usuario en algunos (peticiones anónimas).
  - Tipos de excepción variados (`InvalidOperationException`, `TimeoutException`, `DbUpdateException` con una `NpgsqlException` interna, `NpgsqlException`, `SmtpCommandException`, `AuthenticationException` e `IOException` con una `SocketException` interna), lanzadas y capturadas para que el detalle traiga un stack trace. `SocketException` va solo como interna: su mensaje lo pone el sistema operativo y no se puede marcar como dato de prueba.
  - `traceId` de 32 caracteres hexadecimales, generado con el `Faker` para que la semilla los reproduzca. No coinciden con ninguna operación de la auditoría.
- **Fechas:** repartidas en los últimos 85 días, dentro de la retención. Además, **3 con más de 90 días**, que la depuración borra al arrancar: así se verifica RN-49 en desarrollo.
- **Se siembran con el resto de los datos de prueba**, en la misma transacción y solo sobre una BD sin datos de negocio. `registro_error` no cuenta como dato de negocio en la guarda: un error real ocurrido antes no impide sembrar.
- **Excepción acotada:** es la única forma de crear un `RegistroError` fuera de `IErrorRecorder`. Rige solo en `Development` con `TestData:Enabled`, como el resto de la siembra, y se registra como decisión en `SPEC-10-datos-prueba`.

**Documentos afectados:**
- Código: `TestDataOptions` (`Errores`, con su validación), un generador nuevo en `Seed/TestData/` (por ejemplo, `RegistroErrorSeeder`), `TestDataSeedService` y el log de resumen de la siembra.
- `appsettings.Development.json` (la cantidad, sin secretos).
- `specs/SPEC-10-datos-prueba.md` (punto 9 del alcance, la línea de "fuera del alcance" e historial), README, `AGENTS.md` (la regla de `IErrorRecorder` menciona esta excepción) y la decisión 14 del mapa.

**Estado:** Completado.

---

## Pruebas

- **C-01:** no hay una regla pura nueva; el filtro es una consulta de EF y los validadores se verifican a mano, como COR-05 y COR-06.
- **C-02:** pruebas unitarias del nombre en `TestDatesTests`: los límites de cada cuatrimestre (31 de abril/1 de mayo, 31 de agosto/1 de septiembre, 1 de enero y 31 de diciembre) y que los tres nombres de `Compute` son distintos.
- **C-03:** si la generación de los datos del error queda en una clase pura (sin BD), una prueba unitaria de que todas las descripciones y mensajes empiezan con `[DATO DE PRUEBA]`, que los de correo no tienen método ni ruta y que ninguna ruta tiene query string.

## Verificación manual

| Caso | Resultado esperado |
|---|---|
| `openapi/v1.json` | Los cinco listados tienen `estado` con los valores `Activos`, `Inactivos` y `Todos`, y ya no tienen `incluirInactivos` |
| `GET /estudiantes` sin `estado` | Solo los activos, como antes (RN-41) |
| `GET /estudiantes?estado=Inactivos` | Solo los desactivados por la siembra (~10 %) |
| `GET /estudiantes?estado=Todos` | Activos e inactivos; `totalCount` = suma de los dos anteriores |
| `GET /profesores?estado=inactivos` | Igual que `Inactivos`: sin distinguir mayúsculas |
| `GET /cursos?estado=7` y `?estado=foo` | `400` con el error en `estado` |
| `GET /cursos?nivel=7` | `400` con el error en `nivel` |
| Lo mismo en administradores y aulas | Mismo comportamiento |
| BD recreada con la siembra | Periodos `<año> - <romano> ciclo`, distintos entre sí |
| `GET /errores` como administrador | `TestData:Errores` registros, todos con `[DATO DE PRUEBA]` |
| Log al arrancar | "Errores de prueba: 43, 3 de ellos vencidos…" y luego "Depuración de errores: 3 registros … eliminados" |
| Filtros de `GET /errores` (origen, fechas, `traceId`, `search`) y `GET /errores/{id}` | Funcionan sobre los errores sembrados; el detalle trae el stack trace |

## Implementación (2026-12-09)

- **C-01:**
  - `EstadoFilter` y `EstadoFilterExtensions` en `Application/Common/Pagination/`: `WhereEstado(estado, activo)` arma el filtro de inactivos negando la misma expresión del activo, y `ValidEstado()` es la regla de FluentValidation compartida.
  - Los cinco requests cambian `IncluirInactivos` por `Estado` y los cinco servicios usan `WhereEstado`. Un validador nuevo por request (`List…RequestValidator`); el de cursos valida también `Nivel`.
  - Comentarios XML de los cinco endpoints, `Matricula.Api.http`, RN-41 en los requerimientos, §3 y §8.1 de la arquitectura, el historial de las cuatro specs y la decisión 14 del mapa.
- **C-02:** `TestDates.PeriodoNombre` y su `[Theory]`, con los límites de los tres cuatrimestres. La prueba existente que recorre los 366 días de 2028 confirma que los tres nombres siempre son distintos. `SPEC-10-datos-prueba` (punto 5 e historial).
- **C-03:**
  - `RegistroErrorSeeder` (sin BD) y `SeedAccount` en `Seed/TestData/`. `TestDataSeedService` lo llama en un cuarto guardado con las cuentas de profesores y estudiantes, y escribe un resumen en el log.
  - `TestDataOptions.Errores` (40, de 0 a 500), en `appsettings.json` y en el README.
  - Pruebas unitarias: `RegistroErrorSeederTests` (marca de prueba, fechas, rutas sin query string, usuarios, `traceId`, stack trace y reproducibilidad con la semilla) y los casos de `Errores` en `TestDataOptionsTests`.
  - `SPEC-10-datos-prueba` (punto 9 e historial), README y `AGENTS.md`.

## Resultado de la verificación

`dotnet build -c Release` sin warnings ni errores y 1137 pruebas unitarias en verde. Se compiló en Release porque la API estaba en marcha en Debug y bloqueaba sus archivos.

**Verificación manual** (2026-12-09, con la BD de desarrollo recreada con `drop` + `update` y la siembra con la semilla 975024477, autorizada por el usuario):
- **C-01:** ✅
  - En los cinco listados, sin `estado` = `Activos`, y `Activos` + `Inactivos` = `Todos` (estudiantes 27 + 3 = 30, profesores 5 + 1 = 6, administradores 1 + 0 = 1). `estado=inactivos` da lo mismo que `Inactivos`.
  - Cursos y aulas no tienen inactivos en la siembra: se desactivó el curso 3 (7 + 1 = 8) y se reactivó, y se creó, desactivó y eliminó el aula `TMP-COR07` (5 + 1 = 6), porque ninguna aula sembrada se puede desactivar (RN-37).
  - `?estado=7`, `?estado=foo` y `?nivel=7` responden `400`. Observación: `?estado=7` lo rechaza ya el model binding ("El valor enviado no tiene el formato esperado"), antes del validador; un número válido (`?estado=1`) se acepta como `Inactivos`.
  - OpenAPI: el parámetro `Estado` (en mayúscula, como `Search` y los demás del query) con el esquema `EstadoFilter` = `Activos`, `Inactivos`, `Todos`; ningún `incluirInactivos`.
- **C-02:** ✅ con una observación. Los tres periodos tienen nombres distintos, pero se guardan **en mayúsculas**: `2026 - II CICLO`, `2026 - III CICLO` y `2027 - II CICLO`. `Periodo.NormalizeNombre` pasa el nombre a mayúsculas (supuesto 1 de `SPEC-05-catalogos`, para la unicidad), igual que con los periodos que crea el administrador. El usuario lo aceptó (opción a, 2026-12-09): no se cambia la normalización.
- **C-03:** ✅
  - Log al arrancar: "Errores de prueba: 43, 3 de ellos vencidos para la depuración (RN-49)" y luego "Depuración de errores: 3 registros anteriores a 09/10/2026 … eliminados".
  - `GET /errores`: 40 registros, todos con `[DATO DE PRUEBA]` en la descripción; 26 de petición y 14 de correo; del 18/09 al 09/12.
  - Los filtros funcionan: `search=login` (4), `search=Npgsql` (9), los últimos 30 días (14) y un `traceId` (1). `GET /errores/{id}` trae el detalle con el stack trace.
  - Los errores no pasan por la auditoría: `RegistroError` ni siquiera es una entidad auditada (`GET /auditoria?entidad=RegistroError` responde `400`).

## Fuera de la API

Cuando se cierre este documento, el SPA:
- Reemplaza `incluirInactivos` por `estado` en los cinco listados (con un selector Activos / Inactivos / Todos) y regenera `schema.d.ts`.
- Puede probar su pantalla de errores con los datos sembrados.

---

## Historial

- 2026-12-09: documento creado a partir de los pedidos del usuario. Decisiones aprobadas: el parámetro se llama `estado` (C-01) y el formato del nombre aplica solo a los datos de prueba (C-02). Quedan en revisión el nombre del enum (`EstadoFilter`) y el detalle de C-03.
- 2026-12-09: el usuario aprueba el nombre `EstadoFilter`, el detalle de C-03 y que C-01 valide también `nivel` en el listado de cursos. Los tres puntos quedan pendientes de implementar.
- 2026-12-09: C-01, C-02 y C-03 implementados, en tres commits de la rama `cambios-estado`. `SocketException` no se usa como excepción principal de los errores de prueba (su mensaje no se puede marcar), solo como interna de una `IOException`. Falta la verificación manual.
- 2026-12-09: verificación manual con la BD recreada (autorizada por el usuario). C-01 y C-03 completados. C-02 funciona, pero los nombres se guardan en mayúsculas (`2026 - II CICLO`) por la normalización de `Periodo`; queda implementado hasta que el usuario decida.
- 2026-12-09: el usuario acepta que los periodos se guarden en mayúsculas (`2026 - II CICLO`), como los demás nombres de periodo. C-02 queda completado. **Documento cerrado.**
