# Tareas: pruebas-integracion

Módulo `pruebas-integracion` del [mapa](../../specs/mapa-modulos.md). Spec: [`specs/SPEC-14-pruebas-integracion.md`](../../specs/SPEC-14-pruebas-integracion.md) · Plan: [`plan.md`](plan.md) · Matriz: [`cobertura.md`](cobertura.md)

**Estado de la lista:** Aprobada (2026-12-09)

Cada tarea termina con:
- `dotnet build` sin warnings.
- `dotnet test tests/Matricula.UnitTests` y `dotnet test tests/Matricula.IntegrationTests` en verde, con el tiempo de la suite de integración anotado en el detalle de la tarea.
- Sus filas de `cobertura.md` en ✅ o ➖ con motivo.
- Cada prueba nueva con su `DisplayName`, sus traits, el `<summary>` de su clase y el comentario de la precondición (spec, Code Style).
- Un commit pequeño que cite el módulo y, si aplica, las reglas.

En esta lista, la columna **Pruebas** es la de integración, y **Verificación manual** la de la tabla de la spec que le corresponde a la tarea.

## Estado

| Tarea | Estado | Código | Pruebas | Verificación manual | Commit |
|---|---|:---:|:---:|:---:|:---:|
| T1. Documentación de COR-08 | Completada | ✅ | ➖ | ✅ | ✅ |
| T2. Infraestructura base | Completada | ✅ | ✅ | ✅ | ✅ |
| T3. Helpers, contrato de errores y README | Completada | ✅ | ✅ | ✅ | ✅ |
| T4. Matriz de acceso | Completada | ✅ | ✅ | ➖ | ✅ |
| T5. Auth, sesiones y rate limiting | Completada | ✅ | ✅ | ➖ | ✅ |
| T6. Cuentas, administradores y perfil | Completada | ✅ | ✅ | ➖ | ✅ |
| T7. Estudiantes y profesores | Completada | ✅ | ✅ | ➖ | ✅ |
| T8. Catálogos: cursos, aulas y periodos | Completada | ✅ | ✅ | ➖ | ✅ |
| T9. Grupos y oferta | Completada | ✅ | ✅ | ➖ | ✅ |
| T10. Matrículas y concurrencia | Completada | ✅ | ✅ | ✅ | ✅ |
| T11. Cambios de estado, auditoría y errores | Completada | ✅ | ✅ | ➖ | ✅ |
| T12. Revisión de la cobertura de código | Completada | ✅ | ✅ | ✅ | ✅ |
| T13. Cierre del módulo | Completada | ✅ | ✅ | ✅ | ✅ |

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

### T1. Documentación de COR-08
- Acceptance:
  - C-01: `docs/arquitectura.md` §6 dice `Matricula.Withdraw(fecha, motivo)`.
  - C-02: los ejemplos de rutas de `docs/arquitectura.md` §3 llevan `/api/v1` y el perfil es `GET /api/v1/me`.
  - C-03: `orden=nombre` ya no aparece en §3.
  - C-04: `docs/requerimientos.md` §2.2 tiene la fila "Consultar el registro de errores (RF-59)", solo Administrador.
  - C-05: la fila `datos-prueba` del mapa dice `TestData:Enabled`; las decisiones 11, 12 y 14 y la verificación heredada de `grupos` T1 llevan el nombre actual entre paréntesis.
  - COR-08 con sus puntos en Completado, su sección de verificación, su historial y el estado **Cerrado**; el índice de `correcciones/README.md` actualizado.
- Verify: buscar en `src/` cada nombre nuevo (`Withdraw`, `TimestampsInterceptor`, `EmailDispatcher`, `ErrorLog:RetentionDays`, `JsonSettings`, `Grupo.Update`, `TestData:Enabled`) y la ruta de `MeController`; confirmar que `orden=` no queda en los documentos vivos.
- Files: `docs/arquitectura.md`, `docs/requerimientos.md`, `specs/mapa-modulos.md`, `correcciones/COR-08-alineacion-documentacion.md`, `correcciones/README.md`.
- Resultado (2026-12-09): los cinco puntos aplicados y verificados; el detalle está en COR-08 (Implementación y Verificación). Se agregó la decisión 13 del mapa, que no estaba en la lista. Sin pruebas: solo documentos; `dotnet build` sin cambios de código.

### T2. Infraestructura base
- Acceptance:
  - `Infrastructure/TestDatabase.cs`: cadena de conexión, guarda `_tests` (método estático), recreación y `TRUNCATE` según el plan; mensaje claro si PostgreSQL no responde.
  - `Infrastructure/MatriculaApiFactory.cs`, `IntegrationTestCollection.cs` (fixture que recrea la BD antes de crear la factory) e `IntegrationTestBase.cs` (reset antes de cada prueba).
  - `FakeEmailSender`, `TestTimeProvider`, `TestClientIpStartupFilter`, y la eliminación de `ErrorLogPurgeService` en las pruebas.
  - `TestTraits.cs` y `TestCases.cs` con las claves y los tipos de caso de la decisión 3 de la spec.
  - `HealthCheckTests.cs` movido a `Fundacion/`, con traits y `<summary>`.
  - `Fundacion/TestDatabaseGuardTests.cs`: la guarda acepta `matricula_tests` y rechaza `matricula`.
  - Pruebas de la propia infraestructura en `Fundacion/InfrastructureTests.cs`: la API usa la BD de pruebas (supuesto 3); una prueba no ve los datos de la anterior; el correo falso captura un mensaje; un token emitido con el reloj adelantado más de 1 minuto da `401` (supuesto 2).
- Verify:
  - La suite corre dos veces seguidas en verde.
  - Con `ConnectionStrings__MatriculaTests` apuntando a `matricula`, la corrida falla en la guarda y `matricula` queda intacta (conteo de filas de `usuario` antes y después).
  - Con PostgreSQL detenido, el mensaje dice que no hay conexión.
  - Se anotan aquí los resultados de los supuestos 2 y 3. Si alguno no se cumple, la tarea queda **Bloqueada** y se pregunta.
- Files: `tests/Matricula.IntegrationTests/Infrastructure/*` (9 archivos), `Fundacion/HealthCheckTests.cs`, `Fundacion/TestDatabaseGuardTests.cs`, `Fundacion/InfrastructureTests.cs`.
- Resultado (2026-12-09), 11 pruebas en verde en ~3 s (la primera corrida incluye recrear la BD):
  - **Supuesto 3 confirmado:** `UseSetting` llega a `AddInfrastructure`; la API usa `matricula_tests` (`Api_DbContext_UsesTestDatabase`).
  - **Supuesto 2 confirmado:** con el reloj adelantado 5 minutos, el token emitido da `401`; sin adelantarlo, `200` (`Token_IssuedWithClockAdvanced_IsRejected`). Las fechas del periodo se prueban con datos, como dice el plan.
  - Guarda: con la cadena apuntando a `matricula`, la corrida falla en el constructor de `TestDatabase`, antes de abrir cualquier conexión, así que `matricula` no se toca.
  - PostgreSQL inalcanzable (puerto 5999): "No se pudo conectar a PostgreSQL en localhost:5999…". Contraseña rechazada: mensaje que remite a la configuración.
  - Dos corridas seguidas en verde.
  - **Ajustes:** la cadena de conexión también se lee de los user-secrets de la API (pedido del usuario, historial de la spec); `NoCurrentUser` (para el `AppDbContext` que migra), `TestJson` (enums como texto al leer respuestas) y `AssemblyInfo.cs` (sin paralelismo) se sumaron a los archivos previstos; tipo de caso `Infrastructure` (Ajustes de `cobertura.md`).

### T3. Helpers, contrato de errores y README
- Acceptance:
  - `TestAuth`, `TestDataBuilder` (con el hash cacheado), `DbAssertions` y `ProblemDetailsAssertions` según el plan.
  - `Fundacion/ProblemDetailsTests.cs`: sección C, filas "Contrato de `ProblemDetails`" y "Unicidad en la BD".
  - `tests/Matricula.IntegrationTests/README.md`: requisitos (PostgreSQL local, `CREATEDB`), variable de la cadena de conexión, comandos, filtros por trait con ejemplos, convenciones de documentación y la lista de verificación para agregar una prueba.
- Verify: las pruebas de `ProblemDetailsTests` usan todos los helpers; seguir el README desde cero (con la BD de pruebas borrada) deja la suite en verde.
- Files: `Infrastructure/TestAuth.cs`, `Infrastructure/TestDataBuilder.cs`, `Infrastructure/DbAssertions.cs`, `Infrastructure/ProblemDetailsAssertions.cs`, `Fundacion/ProblemDetailsTests.cs`, `README.md`.
- Resultado (2026-12-09), 31 pruebas en verde, ~7 s, dos corridas seguidas (cada una borra y recrea `matricula_tests`, que equivale a seguir el README desde cero):
  - **COR-09:** las pruebas del contrato encontraron que los `400` de validación salían como `application/json`. El usuario decidió corregirlo ya: `ValidationFilter` e `InvalidModelStateResponse` responden ahora con un `JsonResult` `application/problem+json` (`[Produces]` de `ApiControllerBase` pisaba el tipo de un `BadRequestObjectResult`).
  - La clave de `errors` de un JSON ilegible es `$.campo`; `AssertValidationAsync` lo acepta (nota en COR-09).
  - **Ajustes:** `Fundacion/TestHelpersTests` (10 pruebas de los helpers) se sumó a los archivos previstos; `ProblemDetailsTests` usa `Data`, `Auth` y `Db`, y `TestHelpersTests` cubre lo demás de `Data` y `Auth`.

### T4. Matriz de acceso
- Acceptance:
  - `Permisos/AccessMatrix.cs` con las 79 filas de la sección A de `cobertura.md` (y sus notas como comentarios).
  - `Permisos/AuthorizationMatrixTests.cs` con la forma de los traits decidida según el plan; la decisión se anota en Ajustes de `cobertura.md`.
  - Nota 1 de la sección A confirmada contra `AuthService.RequiredPasswordChangeAsync`.
  - Sección A completa en ✅.
- Verify: `--filter "Case=Forbidden"` y `--filter "Case=PasswordChangePending"` listan las pruebas esperadas; cambiar a propósito una política (por ejemplo, quitar `[Authorize(Policy = Policies.Administrador)]` de una acción, sin commit) hace fallar su fila, y se revierte.
- Files: `Permisos/AccessMatrix.cs`, `Permisos/AuthorizationMatrixTests.cs`, `cobertura.md`.
- Resultado (2026-12-09): 372 casos de la matriz más la prueba que la compara con los endpoints registrados; suite completa de 403 pruebas en verde, dos veces seguidas, en ~1 min 10 s (la matriz ocupa ~1 min: cada caso vacía la BD y hace un login real).
  - Nota 1 confirmada: `cambio-obligatorio` con un token sin cambio pendiente da `403` desde `AuthService.RequiredPasswordChangeAsync`, con un cuerpo válido.
  - Filtros: `Case=Forbidden` 121 (120 de la matriz y 1 del contrato), `Case=PasswordChangePending` 73 (71 rechazos RN-24 y 2 permitidos), `Case=Unauthenticated` 80.
  - Mutación: sin `[Authorize(Policy = Policies.Administrador)]` en `POST /aulas` fallan exactamente sus filas de Profesor y Estudiante; revertido (`git diff src/` vacío).
  - La API cumple la sección A fila por fila; no se encontraron bugs. **Ajustes:** forma de los traits y `Matrix_ListsEveryApiEndpoint` (Ajustes de `cobertura.md`); README con el filtro por `DisplayName`.

### T5. Auth, sesiones y rate limiting
- Acceptance: filas 1 a 6 de la sección B y la fila "Rate limiting" de la sección C, con las clases indicadas en `Auth/` y `Sesiones/`.
- Verify: `--filter "Rule=RN-51"` y `--filter "Rule=RN-28"` encuentran sus pruebas; el flujo completo de la temporal (crear cuenta → correo → login → `403` RN-24 → cambio obligatorio → aviso → login con la nueva) está en una sola prueba documentada paso a paso.
- Files: `Auth/LoginTests.cs`, `Auth/ForgotPasswordTests.cs`, `Auth/RequiredPasswordChangeTests.cs`, `Auth/ChangePasswordTests.cs`, `Auth/LogoutTests.cs`, `Auth/RateLimitTests.cs`, `Sesiones/RefreshTokenTests.cs`, `cobertura.md`.
- Resultado (2026-12-09): 57 pruebas nuevas, tres corridas seguidas en verde; suite completa de 460 en verde dos veces seguidas.
  - `--filter "Rule=RN-51"` encuentra 3 pruebas y `--filter "Rule=RN-28"` 1. El flujo completo de la temporal está en `RequiredChange_NewAccountFullFlow_Works`, en siete pasos comentados.
  - Sin bugs. Notas en Ajustes de `cobertura.md`: `403 RN-29` en el login, el rate limiting sin `Rule` y la precisión de `RefreshExpiraEn`.
  - **Ajustes:** `Infrastructure/HttpExtensions.cs` (atajos HTTP con rutas literales) y, en `TestAuth`, `ClientWithToken` y `Anonymous`.
  - Tiempo: la suite tardó ~3 min 20 s porque la máquina tenía otro proceso pesado; la matriz sola subió de 1 min 15 s a 3 min sin cambios en su código. Se vuelve a medir en T12.

### T6. Cuentas, administradores y perfil
- Acceptance: filas 7 a 15 de la sección B.
- Verify: `--filter "Rule=RN-30"` encuentra la prueba del último administrador; el reenvío con el correo fallando deja `correoEnviado = false` y un `registro_error`.
- Files: `Usuarios/*Tests.cs` (3), `Administradores/*Tests.cs` (4), `Perfil/GetProfileTests.cs`, `Perfil/UpdateContactoTests.cs`, `cobertura.md`.
- Resultado (2026-12-09): 69 pruebas nuevas, en verde a la primera; suite completa de 529 en verde dos veces seguidas.
  - `--filter "Rule=RN-30"` encuentra 2 pruebas (el rechazo y el caso permitido). El reenvío con el correo fallando responde `correoEnviado = false` y deja un `registro_error` de origen `Correo`, sin el cuerpo del correo.
  - Sin bugs. **Ajustes:** la carpeta `Me/` pasa a `Perfil/` (CA1716). `TestDataBuilder.CreateAdministradorAsync` acepta nombre, apellidos y cédula para el listado.
  - Tiempo: ~4 min 30 s, con la máquina cargada como en T5. Se vuelve a medir en T12.

### T7. Estudiantes y profesores
- Acceptance: filas 22 a 36 de la sección B.
- Verify: eliminar un estudiante o profesor borra su cuenta y sus refresh tokens, y su correo se puede volver a registrar; RN-19 con un body que trae `rol`.
- Files: `Estudiantes/*Tests.cs` (8), `Profesores/*Tests.cs` (7), `cobertura.md`.
- Resultado (2026-12-09): 15 clases nuevas, con el bloque de estudiantes, profesores y administradores en verde (178 pruebas).
  - Eliminar un estudiante o un profesor borra su cuenta y sus refresh tokens, y su correo se vuelve a registrar (`DeleteEstudianteTests`, `DeleteProfesorTests`). RN-19 se prueba con un cuerpo que trae `rol: Administrador` (`SignUp_BodyWithRol_CreatesEstudiante`).
  - Suite completa de 662 en verde dos veces seguidas (~6 min, máquina cargada). Sin bugs. Una prueba falló por un dato mal calculado (una fecha supuestamente anterior a 1900 que caía en 1900) y se corrigió con la fecha límite exacta.
  - **Ajustes:** `DatosPersonalesData` compartido; `TestDataBuilder` admite nombre, apellidos y cédula para estudiantes y profesores, y suma `WithdrawMatriculaAsync`. Notas en Ajustes de `cobertura.md`.

### T8. Catálogos: cursos, aulas y periodos
- Acceptance: filas 39 a 60 de la sección B.
- Verify: `--filter "Rule=RN-39"` lista las pruebas de cursos y aulas (y las de personas de T6 y T7); el periodo vigente se calcula con la fecha local (un periodo que empieza "hoy" en Costa Rica es vigente).
- Files: `Cursos/*Tests.cs` (8), `Aulas/*Tests.cs` (8), `Periodos/*Tests.cs` (6), `cobertura.md`.
- Resultado (2026-12-09): 22 clases nuevas, 137 pruebas de catálogos en verde.
  - `--filter "Rule=RN-39"` incluye `CreateCursoTests`, `CreateAulaTests` y las de personas. El periodo vigente usa la fecha de Costa Rica: `GetPeriodoVigenteTests.Get_UsesLocalDate` lleva el reloj a las 20:00 locales, cuando en UTC ya es el día siguiente.
  - Suite completa de 799 en verde dos veces seguidas (~7 min). Sin bugs.
  - **Ajustes:** los atajos HTTP envían los cuerpos con los enums como texto; el builder admite código, ubicación y nombre. Notas en Ajustes de `cobertura.md`.

### T9. Grupos y oferta
- Acceptance: filas 18, 37, 38 y 63 a 72 de la sección B.
- Verify: `--filter "Rule=RN-18"` incluye las pruebas de `GetGrupoTests` y `ListGrupoEstudiantesTests`; cancelar un grupo con matrículas retira todas con motivo `CancelacionGrupo` (RN-12).
- Files: `Grupos/*Tests.cs` (9), `OfertaAcademica/ListOfertaAcademicaTests.cs`, `Profesores/ListProfesorGruposTests.cs`, `Profesores/GetProfesorHorarioTests.cs`, `Perfil/ListMyGruposTests.cs`, `cobertura.md`.
- Resultado (2026-12-09): 13 clases nuevas, 149 pruebas de grupos y oferta en verde.
  - `--filter "Rule=RN-18"` incluye `GetGrupoTests`, `ListGrupoEstudiantesTests` y `ListGruposTests`. `ChangeEstado_Cancel_WithdrawsActiveMatriculas` comprueba que cancelar retira las matrículas activas con motivo `CancelacionGrupo` y libera los cupos, aun pasada la fecha límite (RN-12).
  - Suite completa de 948 en verde dos veces seguidas (~8 min). Sin bugs. Una prueba falló por datos mal preparados (dos estudiantes con la misma cédula) y se corrigió.
  - **Ajustes:** agregar un bloque responde 201; el builder matricula por id de estudiante. Notas en Ajustes de `cobertura.md`.

### T10. Matrículas y concurrencia
- Acceptance: filas 16, 17, 19 a 21 y 73 a 76 de la sección B, incluida `CupoConcurrencyTests`.
- Verify (manual de la spec): comentar a propósito la validación de RN-05 en `MatriculasGuards` (sin commit) hace fallar su prueba, y se revierte. Correr `CupoConcurrencyTests` diez veces seguidas sin fallos.
- Files: `Matriculas/*Tests.cs` (5), `Perfil/ListMyMatriculasTests.cs`, `Perfil/EnrollMeTests.cs`, `Perfil/GetMyHorarioTests.cs`, `Estudiantes/GetEstudianteHorarioTests.cs`, `Estudiantes/ListEstudianteMatriculasTests.cs`, `cobertura.md`.
- Resultado (2026-12-10): 10 clases nuevas, 90 pruebas de matrículas y horarios en verde.
  - Verificación manual: anular RN-05 en `MatriculasGuards` hizo fallar sus 4 casos que rechazan (el de la matrícula retirada siguió en verde); se revirtió con `git checkout`. `CupoConcurrencyTests` corrió 10 veces seguidas sin fallos.
  - Suite completa de 1038 en verde dos veces (9 min con la máquina cargada; 3 min sin carga). Sin bugs.
  - **Ajustes:** notas en Ajustes de `cobertura.md`.

### T11. Cambios de estado, auditoría y errores
- Acceptance: filas 61, 62 y 77 a 79 de la sección B, y las filas "Captura de la auditoría" y "Registro de errores" de la sección C. Se intenta provocar el `409 CONCURRENCIA` de la fila 62; si no se logra, queda ➖ con la nota 3.
- Verify: `--filter "Rule=RN-42"` encuentra la prueba de una operación rechazada sin registro; el registro de error de un correo fallido no contiene el cuerpo del correo.
- Files: `CambiosEstado/*Tests.cs` (2), `Auditoria/ListAuditoriaTests.cs`, `Auditoria/AuditoriaCaptureTests.cs`, `Errores/ListErroresTests.cs`, `Errores/GetErrorTests.cs`, `Errores/ErrorRecordingTests.cs`, `cobertura.md`.
- Resultado (2026-12-10): 7 clases nuevas, 60 pruebas en verde a la primera.
  - `--filter "Rule=RN-42"` incluye `Capture_RejectedOperation_NoRecord` (operación rechazada sin registro). `ErrorRecordingTests` comprueba que el registro de un correo fallido no contiene la temporal ni el HTML del correo.
  - El `409 CONCURRENCIA` de la ejecución en lote no se provocó: queda ➖ con la nota 3, y una prueba de invariante cubre las ejecuciones simultáneas.
  - Suite completa de 1098 en verde dos veces seguidas (~4 min). Sin bugs.
  - **Ajustes:** `FakeEmailSender.Failed` y `TestDataBuilder.CreateRegistroErrorAsync`. Notas en Ajustes de `cobertura.md`.

### T12. Revisión de la cobertura de código
- Acceptance:
  - Informe de cobertura de las dos suites con `--collect:"XPlat Code Coverage"`.
  - Lista de las líneas de Application y Api sin ejecutar, generada con un script en el scratchpad (no se agrega al repositorio).
  - Cada línea con una prueba nueva o una nota en Ajustes de `cobertura.md` con su motivo.
  - El porcentaje de líneas cubiertas de Application y Api, anotado aquí como referencia (sin mínimo).
- Verify: volver a generar el informe muestra solo las líneas con nota.
- Files: las clases de prueba que haga falta completar y `cobertura.md`.
- Resultado (2026-12-10): informe de las dos suites unidas con un script de Node en el scratchpad (Python no está instalado), que suma los hits por línea de los dos `coverage.cobertura.xml`.
  - Cobertura de líneas: **Application 99,8 %** (2855/2862). **Api 56,8 %** (571/1005), o 91,5 % sin el código generado de OpenAPI (385 líneas, solo Development). Como referencia: Domain 98,8 % e Infrastructure 48,1 %, sin revisar porque la tarea solo cubre Application y Api.
  - 8 pruebas nuevas en 5 clases (una nueva, `Sesiones/AccessTokenTests`) para las líneas alcanzables: rehash de la contraseña al ingresar, grupo sin horarios, bloque sin choque con matrículas, token sin los datos de la sesión, y error no controlado con su 500 y su registro sin el query string.
  - La prueba del rehash pasó la primera vez sin ejecutar el rehash: preparaba el hash con `Db.QueryAsync`, que no sigue cambios. Se corrigió con `TestDataBuilder.SetPasswordHashAsync`, y no hay otra escritura de ese tipo en las pruebas.
  - Verify: el informe regenerado muestra solo las líneas con nota en Ajustes de `cobertura.md` (Development, carreras, código sin uso y ramas defensivas). Suite de 1106 en verde dos veces (~3 min), 1171 unitarias en verde y compilación sin advertencias.
  - Sin bugs. Código sin uso en `src`, que se informa y no se cambia: `ConflictException` y `ICurrentUser.IsAuthenticated`.

### T13. Cierre del módulo
- Acceptance:
  - `AGENTS.md`: sin el bloque "Diferido"; el comando de las pruebas de integración y la variable `ConnectionStrings__MatriculaTests`; la regla "Tests" con las dos suites; el `TRUNCATE` de `TestDatabase` como única excepción al SQL manual, solo en las pruebas; "`dotnet build` sin warnings y las dos suites en verde".
  - `docs/arquitectura.md` §1 (fila Pruebas) y §9 (paso 1) sin "diferido".
  - Decisión 5 del mapa actualizada; módulo en Completado.
  - README: cómo preparar `matricula_tests` y correr las pruebas, remitiendo al README del proyecto de pruebas.
  - Spec con su historial de cierre.
- Verify:
  - Los 10 criterios de éxito de la spec.
  - Cada clase de la columna Clase de `cobertura.md` existe, y cada clase de prueba aparece en la matriz.
  - La tabla de verificación manual de la spec completa.
  - Tiempo total de la suite anotado.
- Files: `AGENTS.md`, `docs/arquitectura.md`, `specs/mapa-modulos.md`, `specs/SPEC-14-pruebas-integracion.md`, `README.md`.
- Resultado (2026-12-10): documentación cerrada:
  - `AGENTS.md` sin el bloque "Diferido"; con el comando y la variable de las pruebas de integración, la regla "Tests" con las dos suites y el `TRUNCATE` como única excepción al SQL manual.
  - `docs/arquitectura.md` §1 y §9, la decisión 5 del mapa y el README de la raíz, que remite al de las pruebas.
  - Verify:
    - Los 10 criterios de éxito se cumplen (detalle en el historial de la spec).
    - Las 90 clases de prueba aparecen en la matriz y cada clase de la matriz existe. Se agregó la fila "Validación del token" (`AccessTokenTests`, de T12), y la del `500` pasó de ➖ a ✅.
    - La tabla de verificación manual de la spec tiene su columna de resultados.
    - `--filter "Rule=RN-03"` encuentra sus 3 pruebas.
    - Las dos suites en verde (1171 unitarias; 1106 de integración, dos veces, en 3 min 6 s y 2 min 34 s), compilación sin advertencias.
  - Antes del cierre, y a pedido del usuario, las specs y las carpetas de tareas se numeraron por orden de construcción (commit aparte; decisión 18 del mapa).
