# Plan: pruebas-integracion

Módulo `pruebas-integracion` del [mapa](../../specs/mapa-modulos.md). Spec: [`specs/SPEC-14-pruebas-integracion.md`](../../specs/SPEC-14-pruebas-integracion.md) · Tareas: [`todo.md`](todo.md) · Matriz: [`cobertura.md`](cobertura.md)

**Estado del plan:** Aprobado (2026-12-09)

## Enfoque

1. **Primero la documentación (COR-08):** es independiente, corta y cierra los desfases antes de que las pruebas los citen.
2. **Después la infraestructura, en dos capas:** la base (BD, API en memoria, reemplazos) y los helpers (cuentas, datos, aserciones). Ninguna prueba funcional se escribe hasta que las dos estén verificadas, porque todas dependen de ellas y un error ahí se multiplica por cientos de pruebas.
3. **La matriz de acceso de una vez** (sección A de `cobertura.md`): los `401`, los `403` por rol y los de RN-24 de los 79 endpoints en una sola clase basada en datos, en lugar de repetirlos en cada clase.
4. **Las pruebas funcionales por área**, en el orden de dependencia de los datos: acceso → cuentas → personas → catálogos → grupos → matrículas → cambios de estado, auditoría y errores. Cada tarea cierra sus filas de la sección B de la matriz.
5. **La revisión de la cobertura de código** al final, cuando ya existen todas las pruebas, para encontrar lo que la matriz no previó.
6. **El cierre:** documentos y verificación completa.

Sin paquetes nuevos, sin migración y sin cambios en `src/`. Cada tarea termina con `dotnet build` sin warnings, las pruebas unitarias y de integración en verde, sus filas de `cobertura.md` actualizadas y un commit.

## Componentes y orden

| # | Componente | Depende de | Notas |
|---|---|---|---|
| 1 | **Documentación de COR-08** (C-01 a C-05) | — | Solo documentos |
| 2 | **Infraestructura base:** `TestDatabase`, `MatriculaApiFactory`, colección, `IntegrationTestBase`, `FakeEmailSender`, `TestTimeProvider`, `TestClientIpStartupFilter`, `TestTraits`/`TestCases` | — | Confirma los supuestos 2 y 3 de la spec |
| 3 | **Helpers y contrato:** `TestAuth`, `TestDataBuilder`, `DbAssertions`, `ProblemDetailsAssertions`, README del proyecto de pruebas, `ProblemDetailsTests` | 2 | |
| 4 | **Matriz de acceso:** `AuthorizationMatrixTests` | 3 | Sección A completa |
| 5 | **Auth, sesiones y rate limiting** | 3 | Filas 1–6 y `RateLimitTests` |
| 6 | **Cuentas, administradores y perfil** | 3 | Filas 7–15 |
| 7 | **Estudiantes y profesores** | 3 | Filas 22–36 |
| 8 | **Catálogos:** cursos, aulas y periodos | 3 | Filas 39–60 |
| 9 | **Grupos y oferta** | 3 | Filas 18, 37, 38 y 63–72 |
| 10 | **Matrículas y concurrencia** | 3 | Filas 16, 17, 19–21 y 73–76 |
| 11 | **Cambios de estado, auditoría y errores** | 3 | Filas 61, 62 y 77–79, captura de la auditoría y registro de errores |
| 12 | **Revisión de la cobertura de código** | 4–11 | Informe de `coverlet` y pruebas para los huecos |
| 13 | **Cierre** | 1–12 | `AGENTS.md`, arquitectura, mapa, README, verificación final |

Las tareas 5 a 11 solo dependen de la 3, así que su orden se puede cambiar; se sigue el de la tabla porque cada área prepara datos que la siguiente reutiliza en sus builders.

## Decisiones de implementación

### BD de pruebas (`TestDatabase`)
- Lee `ConnectionStrings__MatriculaTests`; sin ella, usa el valor por defecto de la spec. Con `NpgsqlConnectionStringBuilder` comprueba que `Database` termine en `_tests` y, si no, lanza `InvalidOperationException` con un mensaje que nombra la BD. La guarda es un método estático puro, así que `TestDatabaseGuardTests` la prueba sin tocar ninguna BD.
- La recreación (`EnsureDeletedAsync` + `MigrateAsync`) se hace en la fixture de la colección (`IAsyncLifetime`), antes de crear el `MatriculaApiFactory`, con un `AppDbContext` construido con las mismas opciones que la API (`UseNpgsql` + `UseSnakeCaseNamingConvention`).
- **Reset antes de cada prueba:** `IntegrationTestBase.InitializeAsync` ejecuta un solo `TRUNCATE ... RESTART IDENTITY CASCADE` con las tablas de `pg_tables` (esquema `public`, salvo `__EFMigrationsHistory`). La lista se lee una vez por corrida. También vacía el correo falso y devuelve el reloj a la hora real.
- Si PostgreSQL no responde, la fixture captura la excepción de conexión y relanza una con un mensaje claro ("No se pudo conectar a PostgreSQL en … Verifique que el servicio esté corriendo").

### API en memoria (`MatriculaApiFactory`)
- `UseEnvironment("Testing")` y `UseSetting` para `ConnectionStrings:Matricula`, `Jwt:Key` (32 bytes aleatorios en Base64 por corrida), `AdminSeed:TemporaryPassword` y `Smtp:Host`.
- `ConfigureTestServices`:
  - Quita el `IEmailSender` registrado y agrega `FakeEmailSender` como singleton (`ConcurrentQueue` de mensajes, `Clear()`, `FailNext`/`FailAll` para RF-58). Tiene un método que extrae la contraseña temporal del cuerpo del último correo de un destinatario.
  - Reemplaza `TimeProvider` por `TestTimeProvider` (singleton): `GetUtcNow()` devuelve la hora real más un desfase ajustable con `Advance(TimeSpan)`; `Reset()` lo vuelve a cero.
  - Quita el `IHostedService` de `ErrorLogPurgeService`.
  - Agrega `TestClientIpStartupFilter`: un middleware al inicio del pipeline que asigna `RemoteIpAddress` desde el encabezado `X-Test-Client-Ip` o, si no viene, una IP aleatoria por petición.
- **Confirmación del supuesto 3:** una prueba de la tarea 2 lee el nombre de la BD desde el `AppDbContext` del contenedor de la API y comprueba que es el de pruebas.

### Reloj y fechas
- **Las reglas de fechas del periodo se prueban con datos, no moviendo el reloj:** los builders crean periodos relativos a hoy (`ILocalClock.Today()`), por ejemplo con la fecha límite de retiro ayer para RN-10, o la matrícula que empieza mañana para RN-04. Así el token de acceso, que se valida con el reloj real (supuesto 2), sigue siendo válido.
- **El reloj solo se adelanta** para lo que no necesita un token vigente después: el vencimiento de las temporales (el login es anónimo) y el fin de la sesión de 8 horas (el refresh es anónimo).
- La tarea 2 confirma el supuesto 2: un token emitido con el reloj adelantado más de 1 minuto (el `ClockSkew`) es rechazado.

### Cuentas y datos (`TestAuth`, `TestDataBuilder`)
- `TestDataBuilder` crea entidades con el dominio y las guarda con `SaveChangesAsync` en un scope nuevo. Los valores únicos (cédula, correo, código, NRC, nombre de periodo) salen de un contador, así una prueba puede crear varios sin choques. Los parámetros opcionales cubren lo que cada prueba necesita variar (`cupo`, `estado`, `modalidad`, fechas, `activo`).
- El hash de la contraseña de prueba (`Test1234`) se calcula una vez por corrida con `IPasswordHashService` y se reutiliza.
- `TestAuth.AsAdministradorAsync()`, `AsProfesorAsync()`, `AsEstudianteAsync()` y `AsTemporalAsync(rol)`: crean la cuenta con su persona, hacen `POST /auth/login` y devuelven un `HttpClient` con el token, más el id de la persona y de la cuenta. Dentro de una prueba se guardan en caché por rol; con `NewXxxAsync()` se obtiene otra cuenta del mismo rol (para RN-18).
- `DbAssertions`: consultas `AsNoTracking` en un scope nuevo para verificar la BD (`CuposOcupadosAsync`, `GetMatriculaAsync`, `AuditoriaAsync`, …).

### Matriz de acceso (`AuthorizationMatrixTests`)
- Un `[Theory]` con `MemberData` que lee una tabla en código (`AccessMatrix`): una fila por endpoint con su método, ruta (con ids de ejemplo) y el status esperado por tipo de cuenta, igual a la sección A de `cobertura.md`, con un comentario por fila cuando hay una nota.
- La autorización corre antes del model binding y de la acción, así que la prueba no necesita datos ni cuerpos válidos: se comprueba que un `401`/`403` esperado se cumpla y que un ✔ **no** sea ni `401` ni `403` (puede ser `400` o `404`).
- El `DisplayName` de cada fila incluye el endpoint y el tipo de cuenta, por ejemplo *"GET /api/v1/aulas con token de Estudiante responde 403"*, y cada fila lleva sus traits (`Endpoint`, `Case = Unauthenticated | Forbidden | PasswordChangePending`). Los traits por fila se agregan con un `ITraitAttribute`/discoverer propio solo si `MemberData` no permite filtrarlos; si no, se usa un `[Theory]` por tipo de cuenta con el trait `Case` fijo y el endpoint en el `DisplayName`. Se decide en la tarea 4 y se anota en Ajustes de la matriz.
- La fila 4 (cambio obligatorio con token normal) se confirma contra `AuthService.RequiredPasswordChangeAsync`.

### Pruebas funcionales
- Una clase por endpoint (columna Clase de `cobertura.md`), en la carpeta de su funcionalidad, con el `<summary>` de la spec (endpoint, roles, reglas, spec del módulo, fila de la matriz).
- Validación: un `[Theory]` por campo con `InlineData` comentados, que verifica `400` y que `errors` contenga ese campo.
- Reglas: un `[Fact]` por `code`, con el comentario de la precondición y, cuando la regla tiene excepción (el administrador en RN-02, RN-04, RN-10 y RN-11), otro `[Fact]` con el caso permitido.
- Efectos: se verifican en la misma prueba del camino feliz cuando son parte del resultado (por ejemplo, `CuposOcupados`), o en una prueba propia con `Case = SideEffect` cuando son una regla aparte (por ejemplo, RN-33).
- **Concurrencia:** `CupoConcurrencyTests` lanza dos `POST /matriculas` por el último cupo con `Task.WhenAll`, con dos estudiantes distintos. Se espera exactamente un `201`, el otro `409` (`CONCURRENCIA` o `RN-03`, según cómo se ordenen) y `CuposOcupados` igual al cupo. Se repite unas veces dentro de la prueba para aumentar la probabilidad de que choquen de verdad.

### Cobertura de código
- `dotnet test tests/Matricula.IntegrationTests --collect:"XPlat Code Coverage"` (y lo mismo con las unitarias) deja un `coverage.cobertura.xml` por proyecto. Sin ReportGenerator: un script de PowerShell en el scratchpad lista, por archivo de Application y Api, las líneas con `hits="0"`.
- Cada línea no cubierta termina en una prueba nueva o en una nota en `cobertura.md` (sección Ajustes) con su motivo, por ejemplo código defensivo inalcanzable desde HTTP.

## Riesgos y mitigación

| Riesgo | Mitigación |
|---|---|
| La API arranca con la BD de desarrollo (`UseSetting` no llega a tiempo) | La guarda solo valida la cadena de pruebas; por eso la tarea 2 además lee el nombre de la BD desde el contenedor de la API, y falla si no es la de pruebas. Si falla, se pregunta antes de cambiar `src/` |
| El reloj adelantado invalida los tokens | Las fechas del periodo se prueban con datos; el reloj solo se adelanta para logins y refresh anónimos |
| Pruebas que pasan solas y fallan juntas | `TRUNCATE` antes de cada una y reset del correo y del reloj; la tarea 2 verifica que una prueba no ve los datos de la anterior |
| La suite se vuelve lenta | Hash cacheado, tokens cacheados por prueba, datos con builders; el tiempo se mide al cerrar cada tarea y se anota |
| La concurrencia no se reproduce | Varias rondas dentro de la prueba y una aserción que acepta las dos formas válidas del perdedor (`CONCURRENCIA` o `RN-03`), con el contador como prueba final |
| Una prueba revela un bug | Se detiene la tarea, se registra en un COR nuevo y se pregunta; la prueba no se adapta al bug |
| La matriz y las pruebas se desfasan | Cada tarea actualiza sus filas en el mismo commit; la tarea 13 compara cada clase de la matriz con las que existen |
| `AuthorizationMatrixTests` desfasada de §2.2 | Sus filas reproducen la sección A, que se armó desde los controllers; una diferencia con §2.2 se anota y se pregunta |

## Puntos de verificación

- **Después de T1:** cada nombre corregido existe en `src/` y COR-08 queda cerrado.
- **Después de T2:** la suite corre dos veces seguidas en verde, recrea la BD, la guarda rechaza `matricula` y los supuestos 2 y 3 están confirmados.
- **Después de T3:** una prueba de ejemplo usa todos los helpers; el README del proyecto de pruebas existe.
- **Después de T4:** la sección A de `cobertura.md` está completa.
- **Después de T5 a T11:** sus filas de la sección B y de la sección C quedan en ✅ o ➖ con motivo.
- **Después de T12:** el informe de cobertura no tiene líneas sin prueba ni motivo.
- **Después de T13:** los 10 criterios de éxito de la spec.

## Fuera de este plan

- Integración continua.
- Corregir bugs que aparezcan: cada uno va en su propio COR.
