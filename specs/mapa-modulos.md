# Mapa de módulos — API Sistema de Matrícula

Índice de los módulos del sistema. Cada módulo tiene su spec en `specs/SPEC-<nn>-<id>.md`, su plan y sus tareas en `tasks/<nn>-<id>/plan.md` y `tasks/<nn>-<id>/todo.md`, donde `<nn>` es su número en el orden de construcción, y se construye en el orden indicado (Specify → Plan → Tasks → Implement). Los ids son estables: no se renombran.

| Id | Responsabilidad | RF | RN principales | Depende de |
|---|---|---|---|---|
| `fundacion` | Infraestructura transversal: mapeo de excepciones → `ProblemDetails`, CORS, convenciones de la API | — (RNF de validación e integridad) | RN-34/35 a nivel de esquema (`Restrict`) | — |
| `acceso` | `Usuario`, JWT + `SecurityStamp`, login/logout, contraseñas temporales, cambio obligatorio, olvido, cambio propio, perfil, reenvío, activar/desactivar cuentas, `Administrador` (registro, listado, detalle y edición de sus datos personales), seed del primer admin, rate limiting | RF-04…RF-14, RF-55 | RN-13, RN-20, RN-22…RN-33, RN-39 | fundacion |
| `estudiantes` | Registro público y por admin, CRUD, desactivar/reactivar/eliminar, edición de datos de contacto propios (`/api/me`) | RF-01, 02, 15…19 | RN-13, 19, 21, 31, 38, 39, 41 | acceso |
| `profesores` | Registro por admin, CRUD, desactivar/reactivar/eliminar | RF-03, 22…26 | RN-13, 31, 38, 39, 41 | acceso |
| `catalogos` | Cursos, periodos académicos (incluido el vigente) y aulas | RF-29…33, 35…40 | RN-13, 16, 39, 41 | acceso |
| `grupos` | Grupos, horarios, estados, oferta académica y consultas propias de grupos | RF-27, 28, 34, 41…48, 50 | RN-07…09, 14, 15, 17, 37 | catalogos, profesores |
| `matriculas` | Matricular, retirar, cambiar de grupo, concurrencia del cupo (`xmin`) y consultas que requieren matrículas | RF-20, 21, 49, 51…54 | RN-01…06, 10…12, 18, 36 | grupos, estudiantes |
| `auditoria` | Registro automático de cada creación, modificación y eliminación de datos (`registro_auditoria`) en el mismo guardado, con autor, fecha, cambios antes/después e identificador de operación; exclusión de secretos y datos técnicos; consulta paginada solo para el administrador, con filtros por entidad, registro, usuario, acción y rango de fechas (`GET /api/v1/auditoria`) | RF-56, RF-57 | RN-42…RN-46 | acceso (y audita las entidades de todos los módulos) |
| `errores` | Registro automático de los errores inesperados (`registro_error`): los `500` del manejador global y los envíos de correo fallidos, en un guardado aparte que nunca afecta la respuesta; sin datos secretos ni contenido de las peticiones; depuración automática a los 90 días (configurable); consulta paginada y detalle solo para el administrador (`GET /api/v1/errores`, `GET /api/v1/errores/{id}`) | RF-58, RF-59 | RN-47…RN-49 | acceso, auditoria (comparte el identificador de operación) |
| `datos-prueba` | Herramienta de desarrollo: al arrancar con `TestData:Enabled`, en cualquier entorno (desde `modo-demo`, decisión 19), siembra en una BD vacía cursos, aulas, 3 periodos (pasado, vigente, futuro), profesores, estudiantes con sus cuentas, grupos con horarios y matrículas, con Bogus, cantidades configurables y una semilla opcional; respeta las reglas del dominio y pasa por la auditoría | — | Respeta RN-03…RN-16, RN-26, RN-42 | acceso, estudiantes, profesores, catalogos, grupos, matriculas |
| `sesiones` | Renovación de la sesión con refresh token: access token de 15 minutos y sesión de 8 horas desde el ingreso, rotación del refresh token con detección de reuso (tabla `refresh_token`, solo hashes, sin auditoría), fin de las sesiones por el `SecurityStamp` (logout, cambio de contraseña, desactivación), borrado de las sesiones al eliminar a la persona y limpieza de las vencidas al iniciar sesión (`POST /api/v1/auth/refresh`) | RF-60 | RN-50…RN-52 (nuevas), RN-24, RN-29, RN-35, RN-46 | acceso, estudiantes, profesores (y la corrección `nombres`) |
| `cambios-estado` | Cambios de estado de los grupos de un periodo en lote, ejecutados a mano por el administrador: un proceso por transición (apertura, cierre, inicio, finalización), con vista previa de los grupos que cambian, se cancelan (sin matrículas al iniciar) o se excluyen, y aviso si todavía no llegó la fecha del periodo; sin cambios automáticos (`GET` y `POST /api/v1/periodos/{id}/cambios-estado/{proceso}`) | RF-61 (nuevo) | RF-47, RN-12, RN-42 | grupos, matriculas |
| `pruebas-integracion` | Pruebas de integración automáticas de los endpoints sobre PostgreSQL local (`matricula_tests`, recreada en cada corrida con las migraciones y vaciada con `TRUNCATE` antes de cada prueba, sin Docker), con `WebApplicationFactory` y correo y reloj falsos; cobertura de los 79 endpoints según una matriz de casos (camino feliz, `401`, `403`, `400`, `404`, `409` por regla, listados y efectos) y revisión de la cobertura de código. Incluye la alineación de la documentación viva con el código ([COR-08](../correcciones/COR-08-alineacion-documentacion.md)) | — (verifica los existentes) | — | todos los módulos |
| `modo-demo` | Preparación para publicar la demo: cuentas de demostración fijas (una por rol) que nadie puede modificar, cuenta del propietario protegida contra otros administradores (`usuario.proteccion`), logout de una sola sesión en las cuentas de demostración y topes diarios de correo configurables | RF-62 (nuevo) | RN-53, RN-54 (nuevas), ajuste de RN-52 | acceso, estudiantes, profesores, sesiones |
| `despliegue` | Publicación gratuita de la API y CI/CD: CI en GitHub Actions (compilación sin warnings y las dos suites, con PostgreSQL como *service container* del runner), imagen Docker que aplica las migraciones con un EF bundle al arrancar, API en Render, PostgreSQL en Neon y correo por SMTP de Brevo, encabezados reenviados del proxy (IP real para el rate limiting, `https` en `Location`) y CD que despliega en Render solo desde `main` con la CI en verde. Incluye la corrección de la documentación desfasada ([COR-10](../correcciones/COR-10-documentacion-desfasada.md)) | — (RNF de despliegue) | — | todos los módulos (en especial `modo-demo`) |

**Orden de construcción:** `fundacion` → `acceso` → (`estudiantes`, `profesores`, `catalogos` en cualquier orden) → `grupos` → `matriculas` → `auditoria` → `errores` → `datos-prueba` → corrección [`nombres`](SPEC-11-nombres.md) → `sesiones` → `cambios-estado` → `pruebas-integracion` → `modo-demo` → `despliegue`

## Estado de los módulos

| Módulo | Spec | Plan | Tareas | Avance | Estado del módulo |
|---|---|---|---|---|---|
| `fundacion` | [Aprobada](SPEC-01-fundacion.md) | [Aprobado](../tasks/01-fundacion/plan.md) | [Aprobadas](../tasks/01-fundacion/todo.md) | 6/6 | Completado |
| `acceso` | [Aprobada](SPEC-02-acceso.md) | [Aprobado](../tasks/02-acceso/plan.md) | [Aprobadas](../tasks/02-acceso/todo.md) | 13/13 | Completado |
| `estudiantes` | [Aprobada](SPEC-03-estudiantes.md) | [Aprobado](../tasks/03-estudiantes/plan.md) | [Aprobadas](../tasks/03-estudiantes/todo.md) | 9/9 | Completado |
| `profesores` | [Aprobada](SPEC-04-profesores.md) | [Aprobado](../tasks/04-profesores/plan.md) | [Aprobadas](../tasks/04-profesores/todo.md) | 7/7 | Completado |
| `catalogos` | [Aprobada](SPEC-05-catalogos.md) | [Aprobado](../tasks/05-catalogos/plan.md) | [Aprobadas](../tasks/05-catalogos/todo.md) | 10/10 | Completado |
| `grupos` | [Aprobada](SPEC-06-grupos.md) | [Aprobado](../tasks/06-grupos/plan.md) | [Aprobadas](../tasks/06-grupos/todo.md) | 13/13 | Completado |
| `matriculas` | [Aprobada](SPEC-07-matriculas.md) | [Aprobado](../tasks/07-matriculas/plan.md) | [Aprobadas](../tasks/07-matriculas/todo.md) | 13/13 | Completado |
| `auditoria` | [Aprobada](SPEC-08-auditoria.md) | [Aprobado](../tasks/08-auditoria/plan.md) | [Aprobadas](../tasks/08-auditoria/todo.md) | 5/5 | Completado |
| `errores` | [Aprobada](SPEC-09-errores.md) | [Aprobado](../tasks/09-errores/plan.md) | [Aprobadas](../tasks/09-errores/todo.md) | 6/6 | Completado |
| `datos-prueba` | [Aprobada](SPEC-10-datos-prueba.md) | [Aprobado](../tasks/10-datos-prueba/plan.md) | [Aprobadas](../tasks/10-datos-prueba/todo.md) | 6/6 | Completado |
| `sesiones` | [Aprobada](SPEC-12-sesiones.md) | [Aprobado](../tasks/12-sesiones/plan.md) | [Aprobadas](../tasks/12-sesiones/todo.md) | 6/6 | Completado |
| `cambios-estado` | [Aprobada](SPEC-13-cambios-estado.md) | [Aprobado](../tasks/13-cambios-estado/plan.md) | [Aprobadas](../tasks/13-cambios-estado/todo.md) | 4/4 | Completado |
| `pruebas-integracion` | [Aprobada](SPEC-14-pruebas-integracion.md) | [Aprobado](../tasks/14-pruebas-integracion/plan.md) | [Aprobadas](../tasks/14-pruebas-integracion/todo.md) | 13/13 | Completado |
| `modo-demo` | [Aprobada](SPEC-15-modo-demo.md) | [Aprobado](../tasks/15-modo-demo/plan.md) | [Aprobadas](../tasks/15-modo-demo/todo.md) | 8/8 | Completado |
| `despliegue` | [Aprobada](SPEC-16-despliegue.md) | [Aprobado](../tasks/16-despliegue/plan.md) | [Aprobadas](../tasks/16-despliegue/todo.md) | 7/7 | Completado |

**Correcciones transversales** (no son módulos: cambian una regla de la arquitectura y renombran lo construido):

| Corrección | Spec | Plan | Tareas | Avance | Estado |
|---|---|---|---|---|---|
| `nombres` | [Aprobada](SPEC-11-nombres.md) | [Aprobado](../tasks/11-nombres/plan.md) | [Aprobadas](../tasks/11-nombres/todo.md) | 7/7 | Completado |

**Estados de un documento** (spec, plan o lista de tareas):
- **Borrador:** se está escribiendo.
- **En revisión:** espera la aprobación del usuario.
- **Aprobado/a:** aprobado y vigente.
- **Obsoleto/a:** reemplazado; queda solo como historial.

**Estados de un módulo:**
- **Sin empezar.**
- **Planificación:** spec, plan o tareas sin aprobar.
- **En implementación:** tareas aprobadas y al menos una iniciada.
- **Completado:** todas las tareas completadas y los criterios de éxito de la spec cumplidos.

**Avance** = tareas completadas / total de tareas del `todo.md` del módulo.

## Verificaciones heredadas

Verificaciones que un módulo no pudo hacer por falta de datos o endpoints. Se copian al `todo.md` del módulo destino cuando se crea.

| Origen | Destino | Verificación |
|---|---|---|
| `fundacion` T1 | `acceso` | Un dato duplicado que llegue a la BD (por ejemplo, el correo de `usuario`) responde `409` con `code: "RN-13"`, sin el nombre de la restricción — ✅ cumplida en `acceso` T10 (2026-10-19) |
| `fundacion` T1 | `acceso` | El `400` de validación (primer DTO con validador, por ejemplo el login) incluye `traceId` — ✅ cumplida en `acceso` T5 (2026-10-19) |
| `fundacion` T3 | primer módulo con un controller de nombre compuesto | Su ruta sale en kebab-case (por ejemplo, `/api/v1/cambio-grupo`) — ✅ cumplida en `grupos` T8 (2026-11-05): `/api/v1/oferta-academica` |
| `acceso` T10 | `estudiantes` | Un endpoint de administrador (por ejemplo, `POST /api/v1/administradores`) con el token de un estudiante responde `403`, no `401` ni `200` — ✅ cumplida en `estudiantes` T3 (2026-10-27) |
| `grupos` T1 | `matriculas` | Una prueba unitaria de que `Grupo.ActualizarDatos` (hoy `Grupo.Update`) rechaza un cupo menor que `CuposOcupados` (`409 RF-45`), cuando exista el método que incrementa `CuposOcupados` — ✅ cumplida en `matriculas` T1 (2026-11-10) |
| `grupos` T8 | `matriculas` | La oferta académica incluye los grupos `Abierto` sin cupos disponibles (`cuposDisponibles = 0`) — ✅ cumplida en `matriculas` T3 (2026-11-10) |

## Decisiones aprobadas

1. **Esquema por módulo.** Cada módulo define sus propias entidades, configuraciones EF y migración. `fundacion` no crea entidades. (Se aparta del paso 2 de `docs/arquitectura.md` §9, que es un orden sugerido.)
2. **Estado activo único en `Usuario` (RN-38).** `Estudiante`, `Profesor` y `Administrador` no guardan su propio `Activo`: su estado se lee del `Usuario` asociado. Desactivar a la persona o a su cuenta es la misma operación, sin sincronización. La API sigue exponiendo el estado del estudiante o profesor (§5.2 y §5.3 de los requerimientos) como un dato derivado. Así `acceso` no depende de `estudiantes` ni de `profesores`.
3. **Consultas en el módulo dueño de los datos.** No hay un módulo de "consultas" al final. Las consultas de la sección 6 se reparten así: 1 → estudiantes; 4, 5, 7, 8, 9 → grupos; 2, 3, 6, 10 → matriculas.
4. **Guardas que dependen de módulos posteriores las añade el módulo dependiente:**
   - `grupos` añade RN-37 y "eliminar solo si nunca tuvo grupos" a profesores, cursos y aulas, y RF-37 a periodos. También impide reducir la capacidad de un aula por debajo del cupo de sus grupos (RN-09).
   - `matriculas` añade RN-36 y la eliminación de RF-19 a estudiantes, la de RF-46 a grupos y RN-12 a la cancelación de grupos.
5. **Pruebas.** Dos suites: unitarias de las reglas puras del dominio, y de integración de los 79 endpoints sobre `matricula_tests` (PostgreSQL local, sin Docker), retomadas y completadas en el módulo [`pruebas-integracion`](SPEC-14-pruebas-integracion.md) (2026-12-10). Las dos se exigen en verde para cerrar una tarea (ver `AGENTS.md` y `docs/arquitectura.md` §1). Hasta ese módulo, las pruebas de integración estuvieron diferidas y los servicios se verificaban a mano.
6. **Datos personales de los administradores** (2026-10-19). Los administradores tienen su propia entidad `Administrador` (cédula, nombre, apellidos, teléfono), igual que `Estudiante` y `Profesor`, ligada 1:1 a su `Usuario` (§5.4 y RF-55 de los requerimientos). La cédula es única dentro de cada tabla (`estudiante`, `profesor`, `administrador`), no entre ellas.
7. **El correo vive solo en `Usuario`** (2026-10-19, RN-31). `Estudiante`, `Profesor` y `Administrador` no tienen columna de correo: lo leen de su cuenta, y editar el correo de la persona actualiza su `Usuario`. Así no hay que sincronizar dos copias.
8. **El rol de una cuenta no cambia** (2026-10-19, RN-31). No hay cambio de rol en ningún módulo. Si una persona pasa a cumplir otro rol, se le crea una cuenta nueva (con otro correo) y el registro de persona de ese rol; la cuenta anterior se desactiva si deja de cumplirlo. RN-20 y RN-30 ya no mencionan el cambio de rol.
9. **"Hoy" es la fecha local del instituto** (2026-11-02). Las comparaciones con fechas sin hora (periodo vigente, RN-04, RN-10, fecha de registro, fecha de nacimiento) usan `ILocalClock.Today()` (antes `IFechaLocal.Hoy()`), que aplica la zona de `Institute:TimeZone` (`America/Costa_Rica`). Ningún módulo calcula la fecha de hoy desde UTC. Las marcas de tiempo siguen en UTC. Se implementa en `catalogos`.
10. **Eliminar un estudiante o profesor elimina también su cuenta** (2026-11-05, RN-35). Solo cuando la persona se puede eliminar por no tener datos relacionados (sin matrículas o sin grupos), y en el mismo guardado, sin cascada. Una cuenta nunca se elimina por sí sola, y la de un administrador nunca. Así no quedan cuentas sin persona (RN-31) y el correo se puede volver a registrar. Se corrigieron RF-14, RF-19, RF-26, RN-35 y la tabla de §4.2. Lo implementa `grupos` para profesores y `matriculas` para estudiantes.
11. **Auditoría de cambios de datos** (2026-11-10, RF-56, RF-57, RN-42 a RN-46). El punto "Auditoría detallada de cambios" sale de "Fuera del alcance" y pasa a ser el módulo `auditoria`, con estas decisiones:
    - **Solo cambios de datos.** Los eventos que no cambian datos (logins fallidos, logout, envío de correos) quedan fuera del alcance.
    - **Captura genérica** en `AppDbContext.SaveChangesAsync`, con la auditoría y el cambio en la misma transacción (`docs/arquitectura.md` §5.1). Ningún servicio registra la auditoría a mano, y queda prohibido escribir con `ExecuteUpdate`, `ExecuteDelete` o SQL manual.
    - **Sin FK** desde `registro_auditoria`, para no bloquear las eliminaciones de RN-35. Los registros se conservan después de eliminar el dato y nunca se depuran.
    - **Un único endpoint de consulta** para el administrador, con filtros combinables por entidad, registro, usuario, acción y rango de fechas.
    - El interceptor actual `AuditoriaInterceptor`, que solo asigna fechas, se renombra (por ejemplo, a `FechasInterceptor`; hoy `TimestampsInterceptor`) para no confundirlo con la auditoría.
    - No requiere paquetes NuGet nuevos.
    - **Inmutable solo en la aplicación** (RN-43): Application lee los registros como `IQueryable` y no hay endpoints que los modifiquen. La BD no los protege; se acepta que alguien con acceso directo pueda alterarlos.
12. **Registro de errores inesperados** (2026-11-13, RF-58, RF-59, RN-47 a RN-49). Nuevo módulo `errores`, que amplía el alcance de §1.3 de los requerimientos. Diseño en `docs/arquitectura.md` §5.2. Se decidió:
    - **Qué se registra:** los `500` no controlados (rama final de `GlobalExceptionHandler`) y los fallos de envío de correo (`EnvioCorreos`, hoy `EmailDispatcher`). No se registran los `4xx` ni los errores al arrancar (seed, migraciones), que quedan solo en el log de consola.
    - **Un registro por ocurrencia**, sin agrupar errores iguales, para conservar el identificador de operación de cada uno y poder buscar el error que reporta un usuario.
    - **Sin estado** (`Pendiente`/`Revisado`): el módulo solo permite ver los errores.
    - **Conservación de 90 días**, configurable con `Errores:DiasRetencion` (hoy `ErrorLog:RetentionDays`). Un `BackgroundService` depura al arrancar y cada 24 horas. A diferencia de la auditoría, estos registros sí se eliminan.
    - **La depuración usa `ExecuteDeleteAsync`**, como única excepción a la prohibición de escribir fuera del change tracker: la tabla no se audita y así no se cargan los registros en memoria. Queda acotada a `registro_error` en la arquitectura (§5) y, al implementar el módulo, en AGENTS.md.
    - **Guardado aparte** en un scope y un `AppDbContext` nuevos, nunca en la transacción de la petición, y sin lanzar excepciones: si el registro falla, queda solo el log (RN-48).
    - Un solo paquete NuGet nuevo, aprobado por el usuario en T4 (2026-11-13): `Microsoft.Extensions.Hosting.Abstractions` 10.0.12 en Infrastructure, para el `BackgroundService` de la depuración. Es de Microsoft y ya forma parte del framework con el que corre la API.
13. **Datos de prueba** (2026-11-13). Nuevo módulo `datos-prueba`, una herramienta de desarrollo sin RF ni RN nuevos. Se decidió:
    - **Siembra al arrancar**, después del administrador inicial, solo con `DatosPrueba:Habilitado = true` (hoy `TestData:Enabled`) y en `Development`. *Ajuste (2026-12-14, decisión 19): ya no exige `Development`, y el administrador inicial conserva su contraseña.*
    - **Solo en una BD sin datos de negocio.** Para volver a sembrar, se borra la BD y se recrea con las migraciones (`dotnet ef database drop` + `update`).
    - **Datos variados con Bogus** (35.6.5, paquete nuevo aprobado por el usuario) y una semilla opcional para reproducirlos. Las cantidades se configuran en `appsettings`.
    - **Las entidades se crean con su dominio** y se guardan con el change tracker y `SaveChangesAsync`, en una transacción: la auditoría las registra con autor Sistema. No se usa `HasData` ni SQL.
    - **Una contraseña común** para las cuentas de prueba, en user-secrets. No se envían correos.
14. **Correcciones posteriores al cierre** (2026-11-17). Los ajustes a módulos ya completados se registran en `correcciones/COR-<nn>-<tema>.md`, y en el historial de la spec afectada. [COR-01](../correcciones/COR-01-brechas-frontend.md), sobre las brechas detectadas al planear el frontend:
    - `GET /api/v1/periodos/vigente` pasa a ser público, junto con la oferta académica (§2, §2.2, RF-38 y §7 de los requerimientos).
    - `GET /api/v1/me` incluye `personaId`.
    - El mensaje del olvido de contraseña trata de usted.
    - No se expone la lista de entidades auditadas.

    [COR-02](../correcciones/COR-02-encabezados-cors.md) (2026-11-23): la política CORS expone `Retry-After` y `Location`, para que el frontend lea la espera de un `429` y la ruta del recurso creado en un `201`.

    [COR-03](../correcciones/COR-03-contrato-openapi.md) (2026-11-24): las opciones JSON de MVC y de HTTP se configuran en un solo lugar (`OpcionesJson`, hoy `JsonSettings`), con enums como texto y números estrictos, para que el OpenAPI declare `integer` y los valores de cada enum.

    [COR-04](../correcciones/COR-04-nombres-pruebas.md) (2026-11-26): los métodos de prueba pasan a inglés con su descripción en español en el `DisplayName`, y §8.1 de la arquitectura describe la regla de nombres como propia de la API, sin remitir al SPA. Reemplaza §2.8 (métodos) y el supuesto 4 de SPEC-11-nombres.

    [COR-05](../correcciones/COR-05-horarios-listados-grupos.md) (2026-11-30): `GrupoResponse` trae los bloques de horario de cada grupo, así que los cuatro listados de grupos los devuelven (brecha B-08 del frontend). El orden de los bloques (de lunes a domingo y por hora de inicio) vive en un solo helper, `GrupoProjections.SortHorarios`, que comparten el detalle, los listados y la oferta.

    [COR-06](../correcciones/COR-06-busqueda-grupos-curso.md) (2026-12-07): `search` de los cuatro listados de grupos busca también en el código y el nombre del curso, como la oferta (brecha B-09 del frontend).

    [COR-07](../correcciones/COR-07-filtro-estado-y-datos-prueba.md) (2026-12-09): `incluirInactivos` de los cinco listados con estado (administradores, estudiantes, profesores, cursos y aulas) se reemplaza por `estado` = `Activos` (por defecto), `Inactivos` o `Todos` (`EstadoFilter`), validado; el listado de cursos valida también `nivel`. Los periodos de prueba se llaman `<año> - <romano> ciclo` y la siembra agrega errores de prueba marcados como tales.

15. **Idioma de los nombres** (2026-11-26, corrección `nombres`). El dominio del instituto se nombra en español (entidades y sus propiedades, enums y sus valores, rutas, controllers, carpetas de funcionalidad, mensajes y comentarios) y todo lo técnico en inglés (clases técnicas, métodos, constantes, carpetas técnicas, opciones y sus claves). Los nombres combinados van primero con el dominio (`CursoService`, `CreateCursoRequest`) y los verbos en inglés (`EnrollAsync`). La regla está en `docs/arquitectura.md` §8.1 y las tablas completas de los renombres en [SPEC-11-nombres](SPEC-11-nombres.md). No cambian las tablas, el JSON ni las rutas; sí los nombres de los esquemas del OpenAPI y las claves de configuración (ver el README).

    **Los documentos históricos conservan los nombres viejos:** las specs, planes y tareas de los módulos ya cerrados y las correcciones COR-01 a COR-03 describen el código como era cuando se escribieron y no se reescriben. Para el nombre actual de algo, ver las tablas de SPEC-11-nombres.
16. **Renovación de la sesión** (2026-11-26, módulo `sesiones`, RF-60, RN-50 a RN-52). El refresh token, que estaba fuera del alcance de `acceso`, pasa a ser el módulo [`sesiones`](SPEC-12-sesiones.md). Se decidió:
    - El token de acceso dura 15 minutos y la sesión 8 horas desde el ingreso, sin extenderse al renovar (`Jwt:AccessTokenMinutes`, `Jwt:RefreshTokenMinutes`).
    - El refresh token viaja en el body (el SPA lo guarda en `sessionStorage`), nunca en una cookie; en la BD (`refresh_token`) solo se guarda su hash. La entidad técnica `RefreshToken` se nombra en inglés y no se audita (RN-46).
    - Rotación en cada renovación y anulación de la familia ante un reuso, sin margen de gracia. Todos los rechazos dan el mismo `401` con `code: "RF-60"`.
    - El fin de las sesiones se apoya en el `SecurityStamp`: logout (cierra todas las sesiones de la cuenta), cambio de contraseña y desactivación. Eliminar a un estudiante o profesor borra sus sesiones en el mismo guardado; las vencidas se limpian al iniciar sesión.
    - La ruta `POST /api/v1/auth/refresh` es anónima y aparece en el OpenAPI con el candado de Bearer, como las demás rutas anónimas, porque el esquema se declara para todo el documento (decisión del usuario).
17. **Cambios de estado en lote** (2026-12-09, módulo [`cambios-estado`](SPEC-13-cambios-estado.md), RF-61). El usuario preguntó si los grupos pasan solos a En curso y Finalizado; hoy no, y se decidió que **siga sin haber cambios automáticos** (ni `BackgroundService` ni Hangfire). En su lugar:
    - Cuatro procesos por periodo, que el administrador ejecuta por separado desde el SPA: apertura, cierre, inicio y finalización. Cada uno avanza un solo paso de RF-47; los estados intermedios se respetan.
    - Una **vista previa** (`GET /api/v1/periodos/{id}/cambios-estado/{proceso}`) con los grupos que cambian, los que se cancelan y los excluidos con su motivo, y un aviso (que no bloquea) si todavía no llegó la fecha del periodo.
    - Una **ejecución** (`POST` en la misma ruta) con los grupos que el administrador confirmó; cada uno se reevalúa y los que ya no cumplen se omiten. Un solo guardado, auditado con el mismo identificador de operación.
    - En la apertura se excluyen los grupos sin horarios; en el inicio, los grupos sin matrículas se cancelan.
18. **Numeración de specs y tareas** (2026-12-10, a pedido del usuario). Los archivos de spec y las carpetas de tareas llevan el número de dos cifras del módulo en el orden de construcción (`specs/SPEC-01-fundacion.md` … `specs/SPEC-14-pruebas-integracion.md`, `tasks/01-fundacion/` … `tasks/14-pruebas-integracion/`), para que se listen en ese orden. La corrección `nombres` lleva el 11, su lugar en el orden. Los ids de los módulos no cambian; un módulo nuevo toma el siguiente número.

19. **Modo demo** (2026-12-14, módulo [`modo-demo`](SPEC-15-modo-demo.md), RF-62, RN-53, RN-54, ajuste de RN-52). Para publicar la API y que otros la prueben, en lugar de un rol de superadmin:
    - **Cuentas protegidas:** `Usuario.Proteccion` (`Ninguna`, `Propietario`, `Demo`). Las cuentas de demostración no las cambia nadie; la del propietario (el administrador inicial), solo ella misma.
    - **Una cuenta de demostración por rol**, con una contraseña conocida (`Demo:Password`), creada al arrancar con `Demo:Enabled`. Su logout termina solo la sesión actual. Los datos de los visitantes se conservan; para limpiar se reinicia la BD.
    - **El propietario** se crea con la contraseña definitiva de `AdminSeed:Password` (antes una temporal); la puede cambiar desde la API, y vuelve al valor de la clave si se reinicia la BD.
    - **Topes de correo** configurables (50 al día y 3 por destinatario), para todas las cuentas.
    - **Los datos de prueba ya no exigen `Development`** (ajuste de la decisión 13).
20. **Despliegue** (2026-12-15, módulo [`despliegue`](SPEC-16-despliegue.md)). Publicar la API gratis y automatizar su verificación y su despliegue:
    - **CI en GitHub Actions** en cada PR hacia `main` (compilación sin warnings, las dos suites con PostgreSQL como *service container* del runner y una prueba de humo de la imagen) y **CD** en cada push a `main` con todo en verde. `main` está protegida.
    - **Render** (API, en Docker), **Neon** (PostgreSQL) y **Brevo** (SMTP por el puerto 2525, porque Render gratis bloquea 25, 465 y 587). Las migraciones las aplica un EF bundle al arrancar el contenedor.
    - **Scalar y el OpenAPI siguen solo en `Development`.** La demo publicada siembra los datos de prueba y las cuentas de demostración.
    - **Encabezados reenviados** con la variable integrada de ASP.NET Core, y la IP del cliente desde `CF-Connecting-IP`, porque delante de Render está Cloudflare.
    - Docker solo construye la imagen publicada: el desarrollo y las pruebas siguen sin Docker.
