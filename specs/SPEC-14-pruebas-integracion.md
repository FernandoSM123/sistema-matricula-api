# Spec: pruebas-integracion

Módulo `pruebas-integracion` del [mapa de módulos](mapa-modulos.md): retoma las pruebas de integración diferidas (decisión 5 del mapa, `docs/arquitectura.md` §1) para automatizar la verificación de los endpoints, sus validaciones y sus reglas de negocio sobre PostgreSQL real. Incluye además la alineación de la documentación viva con el código, registrada en detalle en [COR-08](../correcciones/COR-08-alineacion-documentacion.md). Depende de todos los módulos completados, porque los prueba; no cambia su comportamiento.

| Estado | Plan | Tareas | Avance |
|---|---|---|---|
| **Aprobada** | [Aprobado](../tasks/14-pruebas-integracion/plan.md) | [Aprobadas](../tasks/14-pruebas-integracion/todo.md) | 13/13 tareas · **Módulo completado** |

**Historial:**
- 2026-12-09: v1 en revisión. El usuario preguntó si las pruebas de integración servirían para automatizar la prueba de los endpoints y si requerían Docker. Antes de redactar decidió:
  - **Sin Docker:** PostgreSQL local, BD `matricula_tests`.
  - **Recrear la BD en cada corrida** con las migraciones, y vaciar las tablas con `TRUNCATE` antes de cada prueba.
  - **Incluir en esta spec la alineación de la documentación** con el código, y registrarla además como COR-08, para respetar la convención de `correcciones/README.md`.
- 2026-12-09: el usuario pidió que no quede nada sin probar. El alcance pasa de una primera batería de casos críticos a la cobertura de los 79 endpoints, con una matriz de cobertura y la medición de cobertura de código; los casos críticos se mantienen dentro de esa cobertura.
- 2026-12-09: el usuario pidió que cada caso quede bien documentado, para encontrarlo y entenderlo al modificarlo. Se agregan a Code Style los cinco mecanismos (`DisplayName`, traits filtrables, `<summary>` por clase, comentarios de la precondición y matriz de cobertura) y el README del proyecto de pruebas, con dos criterios de éxito nuevos.
- 2026-12-09: el usuario eligió los traits en inglés (decisión 3).
- 2026-12-09: v1 aprobada por el usuario, junto con COR-08. Plan, lista de 13 tareas y matriz de cobertura (`tasks/14-pruebas-integracion/cobertura.md`, 79 endpoints) en revisión. Al armar la matriz se precisó cómo se documenta: cada fila nombra la **clase** de prueba del endpoint y sus métodos se encuentran con el filtro `Endpoint`; los `401`, `403` por rol y `403` de RN-24 de los 79 endpoints van en una sola clase basada en datos (`Permisos/AuthorizationMatrixTests`, sección A de la matriz).
- 2026-12-09: plan, tareas y matriz aprobados por el usuario. T1 completada: COR-08 implementado y cerrado (C-01 a C-05). Sin cambios de alcance; la decisión 13 del mapa, que también tenía `DatosPrueba:Habilitado`, se sumó a C-05.
- 2026-12-09: en T2, a pedido del usuario, la cadena de conexión de pruebas también se lee de `ConnectionStrings:MatriculaTests` en los user-secrets de la API (el mismo `secrets.json` del desarrollo), además de la variable de entorno, que tiene prioridad. Sin paquetes nuevos. `secrets.example.json` incluye la clave.
- 2026-12-09: T2 completada: infraestructura base con 11 pruebas en verde. Supuestos 2 y 3 confirmados. Sin cambios en `src/`.
- 2026-12-09: T3 completada: helpers, contrato de errores y README, con 31 pruebas en verde. Las pruebas encontraron que los `400` de validación salían como `application/json`; el usuario aprobó corregirlo como [COR-09](../correcciones/COR-09-content-type-validacion.md). Es la única excepción a "sin cambios en `src/`" (criterio 9): cambia el encabezado de la respuesta, no el cuerpo ni las reglas.
- 2026-12-09: T4 completada: matriz de acceso de los 79 endpoints (372 casos) y una prueba que la compara con los endpoints registrados. La API la cumple fila por fila. Traits: un `[Theory]` por tipo de caso (Ajustes de la matriz).
- 2026-12-09: T5 completada: login, refresh, olvido, cambio obligatorio, cambio de contraseña, logout y rate limiting (57 pruebas). Sin bugs; notas en Ajustes de la matriz.
- 2026-12-09: T6 completada: cuentas, administradores y perfil propio (69 pruebas). Sin bugs. La carpeta de pruebas del perfil es `Perfil/` en lugar de `Me/` (CA1716).
- 2026-12-09: T7 completada: estudiantes y profesores (15 clases). Sin bugs; notas en Ajustes de la matriz.
- 2026-12-09: T8 completada: catálogos (cursos, aulas y periodos; 22 clases). Sin bugs; notas en Ajustes de la matriz.
- 2026-12-09: T9 completada: grupos, horarios y oferta académica (13 clases). Sin bugs; notas en Ajustes de la matriz.
- 2026-12-10: T10 completada: matrículas, horarios y concurrencia por el último cupo (10 clases). Sin bugs; verificación manual de RN-05 por mutación.
- 2026-12-10: T11 completada: cambios de estado en lote, auditoría y registro de errores (7 clases). Sin bugs; el 409 CONCURRENCIA del lote queda ➖ (nota 3).
- 2026-12-10: T12 completada: revisión de la cobertura de código (Application 99,8 %, Api 91,5 % sin el código generado). 8 pruebas nuevas; las líneas restantes quedan anotadas.
- 2026-12-10: a pedido del usuario, las specs y las carpetas de tareas se numeran por orden de construcción (`SPEC-14-pruebas-integracion.md`, `tasks/14-pruebas-integracion/`; decisión 18 del mapa). Se corrigieron de paso las referencias de las pruebas a specs inexistentes.
- 2026-12-10: T13 completada, **módulo cerrado**. `AGENTS.md`, `docs/arquitectura.md` §1 y §9, la decisión 5 del mapa y los README quedan con las dos suites. Resultado:
  - 1106 pruebas de integración en 90 clases y 1171 unitarias, en verde. La suite de integración tarda ~3 min (entre 2 min 36 s y 3 min 12 s en las últimas corridas; hasta 9 min con la máquina cargada).
  - Los 10 criterios de éxito se cumplen. Criterio 9: el único cambio de comportamiento en `src/` fue COR-09 (content type de los `400`), aprobado por el usuario como corrección aparte; la renumeración solo cambió rutas en comentarios.
  - Diferencias con el Alcance: el `500` del manejador global sí se prueba (T12, con un reloj local que falla en una API aparte); el `409 CONCURRENCIA` queda sin provocar de forma estable (nota 3 de la matriz), con pruebas de invariante en su lugar.
  - Sin bugs de la API en T4 a T13. El único problema encontrado por las pruebas fue el de COR-09.
- 2026-12-09: el usuario aprobó quitar `orden=nombre` de la arquitectura (C-03 de COR-08), porque nunca se implementó.

## Objetivo

Hoy solo las reglas puras del dominio tienen pruebas automáticas (1171 pruebas unitarias). Los servicios, donde vive la mayor parte de la lógica (cupo, traslapes, permisos, transacciones, auditoría, sesiones), se verifican a mano con Scalar y `Matricula.Api.http`, y cada corrección obliga a repetir esas verificaciones. Este módulo:

1. **Monta la infraestructura** para levantar la API completa en memoria (`WebApplicationFactory<Program>`) contra una BD de pruebas real, con correo, reloj e IP del cliente controlables.
2. **Prueba todos los endpoints** (79 en 14 controllers), con una matriz de cobertura que fija qué casos debe tener cada uno, para que no quede nada sin probar (ver Alcance, punto 3).
3. **Alinea la documentación viva con el código** (COR-08) y actualiza las reglas sobre pruebas en `AGENTS.md`, la arquitectura y el README.

**Usuarios:** el desarrollador y los agentes que trabajan en el repositorio.

### Alcance

1. **BD de pruebas.**
   - Cadena de conexión desde `ConnectionStrings__MatriculaTests` (variable de entorno, como indica `AGENTS.md`) o, si no está, desde `ConnectionStrings:MatriculaTests` en los user-secrets de la API. Si no existe ninguna, se usa `Host=localhost;Port=5432;Database=matricula_tests;Username=postgres;Password=postgres`, el mismo usuario por defecto de `appsettings.Development.json`.
   - **Guarda:** antes de tocar nada, la fixture verifica que el nombre de la BD termine en `_tests`. Si no, falla con un mensaje claro y no borra nada. Así nunca puede apuntar a `matricula`.
   - **Una vez por corrida:** `EnsureDeletedAsync` + `MigrateAsync` con un `AppDbContext` propio, **antes** de levantar la API (el seed del administrador consulta las tablas al arrancar). Nunca `EnsureCreated`.
   - **Antes de cada prueba:** `TRUNCATE` de todas las tablas del esquema `public` salvo `__EFMigrationsHistory`, con `RESTART IDENTITY CASCADE`. La lista de tablas se lee de `pg_tables`, para que una tabla nueva no se olvide.
   - Las pruebas corren **en serie** (una sola colección de xUnit), porque comparten la BD.

2. **API en memoria** (`MatriculaApiFactory`).
   - Entorno `Testing`: no siembra los datos de prueba (solo en Development), no expone Scalar y no carga user-secrets.
   - Configuración en memoria con `UseSetting`, para que la vea `AddInfrastructure`, que lee la cadena de conexión al registrar los servicios: `ConnectionStrings:Matricula` (la de pruebas), `Jwt:Key` (aleatoria por corrida), `AdminSeed:TemporaryPassword` y `Smtp:Host`. Ningún secreto real.
   - **Reemplazos en `ConfigureTestServices`:**
     - `IEmailSender` → `FakeEmailSender`: guarda los correos en memoria para leer las contraseñas temporales (RN-23), y se le puede pedir que falle para probar RF-58.
     - `TimeProvider` → `TestTimeProvider`: empieza en la hora real y se puede adelantar (vencimiento de temporales, RN-04, RN-10, fin de la sesión).
     - Se quita `ErrorLogPurgeService`, para que no borre en paralelo con las pruebas.
   - **Rate limiting sin cambiar la API:** un `IStartupFilter` de pruebas asigna a cada petición una IP aleatoria, así las particiones por IP no se agotan. Si la petición trae el encabezado `X-Test-Client-Ip`, usa esa IP, para probar el `429` a propósito.

3. **Cobertura completa de los endpoints.** Cada prueba prepara sus datos (builders sobre `AppDbContext`, con las entidades del dominio y `SaveChangesAsync`), actúa por HTTP y verifica el status, el cuerpo y, cuando aplica, la BD.

   **Matriz de cobertura.** Cada uno de los 79 endpoints debe tener, según le apliquen:

   | Tipo de caso | Qué se verifica |
   |---|---|
   | Camino feliz | El status (`200`, `201` con `Location` o `204`) y la forma del cuerpo; en las escrituras, el cambio en la BD |
   | Sin sesión | `401` (o, en los anónimos, que responden sin token) |
   | Rol o propiedad | `403` para cada rol que no tiene permiso según §2.2 de los requerimientos, y RN-18 donde aplica (lo propio frente a lo ajeno) |
   | Cambio obligatorio pendiente | `403` con un token de temporal (RN-24), salvo en `cambio-obligatorio` y `logout` |
   | Validación | `400` por cada regla de su validador (36 validadores); con `[Theory]` para agrupar los casos de un mismo campo |
   | No existe | `404` cuando el id no existe |
   | Reglas de negocio | Cada `code` de RN o RF que el endpoint puede devolver (`409`), con un caso que lo provoca y, si la regla tiene excepción (por ejemplo, el administrador en RN-11), otro que la cumple |
   | Listados | Paginación, búsqueda, cada filtro y el filtro `estado` (COR-07) |
   | Efectos | Correos enviados, auditoría registrada o sesiones anuladas, cuando el endpoint los produce |

   El plan arma la matriz completa (endpoint × caso) a partir de los controllers, los validadores y los `code` que lanza cada servicio, y la mantiene en `tasks/14-pruebas-integracion/cobertura.md`. Cada celda queda como probada o como "no aplica", con el motivo. Una tarea no se cierra si su parte de la matriz tiene celdas pendientes.

   **Casos críticos** que deben existir dentro de esa cobertura:

   | Área | Casos |
   |---|---|
   | Infraestructura | `/health` responde `200` (reemplaza a `HealthCheckTests`); la guarda rechaza una BD que no termina en `_tests` |
   | Contrato de errores | `400` de validación con `errors` y `traceId`; `409` con `code` (por ejemplo, cédula duplicada, RN-13); `404` con `ProblemDetails`; `201` con `Location` |
   | Acceso y contraseñas | Un admin registra un profesor → la temporal llega al correo falso → login con la temporal → cualquier otro endpoint da `403` (RN-24) → cambio obligatorio → correo de aviso (RN-33) → login con la nueva. Olvido de contraseña con un correo existente y uno inexistente: la misma respuesta (RN-28). Temporal de olvido vencida con el reloj +1 h: el login falla (RN-23) |
   | Sesiones | La renovación rota el refresh token; reusar uno ya rotado anula la familia (RN-51); después del logout no renueva (RN-52); con el reloj +8 h no renueva (RN-50) |
   | Permisos | Sin token `401`; estudiante en un endpoint de administrador `403`; un profesor no ve los estudiantes de un grupo ajeno (RN-18) |
   | Matrícula | RN-01 (estudiante inactivo), RN-02 (grupo no Abierto), RN-03 (sin cupo), RN-04 (fuera de fechas, con el reloj), RN-05 (mismo curso y periodo), RN-06 (traslape) |
   | Concurrencia | Dos matrículas simultáneas por el último cupo: una `201` y otra `409`, y `CuposOcupados` igual al cupo (`xmin`) |
   | Cambio de grupo y retiro | RF-53: si el grupo destino no cumple, la matrícula original queda intacta. El retiro después de la fecha límite da `409` (RN-10) |
   | Auditoría | Una matrícula deja su registro de `Creacion` con el autor y el `operacionId`; un cambio de contraseña guarda `"***"` (RN-44); una operación rechazada no deja registros (RN-42) |
   | Errores | Si el correo falla, la cuenta se crea igual, la respuesta no cambia y queda un `registro_error` con origen `Correo` (RN-48) |

   **Tiempo de la suite.** Se estiman entre 400 y 600 pruebas. Para que la corrida quede en pocos minutos:
   - El hash de la contraseña de prueba se calcula una vez por corrida y los builders lo reutilizan (`PasswordHasher` es lento a propósito).
   - Los helpers guardan en caché el token de cada cuenta durante la prueba, para no repetir el login.
   - Los datos se preparan con los builders, no con llamadas HTTP, salvo cuando la preparación es lo que se prueba.

   **Medición de cobertura de código**, como complemento de la matriz: `coverlet.collector`, que ya está en el proyecto, genera el informe con `--collect:"XPlat Code Coverage"`. La tarea final revisa las líneas de Application y Api que ninguna prueba ejecuta y, por cada una, agrega la prueba o anota por qué no aplica. No se fija un porcentaje mínimo.

4. **Documentación** (los puntos C-01 a C-05 son de COR-08):
   - C-01: `docs/arquitectura.md` §6 dice `Matricula.Retirar(fecha, motivo)`; el método es `Matricula.Withdraw`.
   - C-02: las rutas de `docs/arquitectura.md` §3 no llevan `/v1`, y el perfil aparece como `GET /api/auth/perfil (o /api/me)`; la ruta real es `GET /api/v1/me`.
   - C-03: `docs/arquitectura.md` §3 documenta un parámetro `orden=nombre` en la paginación estándar que ningún listado implementa. Se quita del documento.
   - C-04: la matriz de permisos de `docs/requerimientos.md` §2.2 no tiene una fila para consultar los errores (RF-59), que es solo del administrador.
   - C-05: `specs/mapa-modulos.md` usa nombres anteriores a la corrección `nombres` en partes vivas (`DatosPrueba:Habilitado` en la tabla de módulos) y en las decisiones 11, 12 y 14 (`AuditoriaInterceptor`/`FechasInterceptor`, `Errores:DiasRetencion`, `EnvioCorreos`, `OpcionesJson`) y en una verificación heredada (`Grupo.ActualizarDatos`). La tabla se corrige; en las decisiones y la verificación, que son registros fechados, se agrega el nombre actual entre paréntesis.
   - **Propios del módulo** (no van en COR-08, porque los provoca este módulo): `AGENTS.md` (quitar "Diferido", agregar el comando y la excepción del `TRUNCATE`), `docs/arquitectura.md` §1 y §9, decisión 5 del mapa y el README (cómo preparar y correr las pruebas de integración).

### Fuera de alcance

- Integración continua (GitHub Actions). La infraestructura funcionaría igual con PostgreSQL como `services:` del workflow, pero no se configura ahora.
- Probar el envío SMTP real (`SmtpEmailSender`) y el `500` del manejador global, que no tiene una forma estable de provocarse desde la API.
- Cambios de comportamiento de la API. Si una prueba revela un bug, se registra como un COR aparte y no se corrige dentro de este módulo sin aprobación.

## Tech Stack

- xUnit 2.9.3 y `Microsoft.AspNetCore.Mvc.Testing` 10.0.12, ya presentes en `tests/Matricula.IntegrationTests`.
- `Npgsql` y EF Core llegan por la referencia a `Matricula.Api`.
- **Sin paquetes nuevos:** el reloj falso es una clase propia (no `Microsoft.Extensions.TimeProvider.Testing`) y la limpieza es un `TRUNCATE` (no Respawn).
- **Sin cambios de esquema, sin migración y sin cambios en `src/`**, salvo que el plan encuentre algo imprescindible, y en ese caso se pregunta.

## Commands

```bash
dotnet build
dotnet test tests/Matricula.UnitTests            # unitarias, sin BD
dotnet test tests/Matricula.IntegrationTests     # integración: requiere PostgreSQL local; recrea matricula_tests

# Otra cadena de conexión (PowerShell)
$env:ConnectionStrings__MatriculaTests = "Host=localhost;Port=5432;Database=matricula_tests;Username=postgres;Password=..."
```

`dotnet test` sobre toda la solución corre ambos proyectos, así que también necesita PostgreSQL.

## Project Structure

```
tests/Matricula.IntegrationTests/
  Infrastructure/                       (piezas técnicas, en inglés)
    MatriculaApiFactory.cs              WebApplicationFactory<Program>: entorno Testing, configuración, reemplazos
    TestDatabase.cs                     cadena de conexión, guarda _tests, recreación y TRUNCATE
    IntegrationTestCollection.cs        colección única de xUnit (en serie) con la fixture
    IntegrationTestBase.cs              base de las pruebas: reset antes de cada una, acceso a helpers
    FakeEmailSender.cs                  IEmailSender en memoria, con modo de fallo
    TestTimeProvider.cs                 TimeProvider ajustable
    TestClientIpStartupFilter.cs        IP por petición para el rate limiting
    TestAuth.cs                         crea cuentas por rol y devuelve HttpClient con JWT
    TestDataBuilder.cs                  periodos, cursos, aulas, profesores, estudiantes, grupos con horario
    ProblemDetailsAssertions.cs         verifica status, code y traceId
    TestTraits.cs, TestCases.cs         claves de los traits y tipos de caso de la matriz
  README.md                             cómo correr, buscar y agregar pruebas
  Fundacion/          HealthCheckTests.cs, ProblemDetailsTests.cs
  Auth/               LoginTests.cs, TemporaryPasswordTests.cs, ForgotPasswordTests.cs, ChangePasswordTests.cs, ...
  Sesiones/           RefreshTokenTests.cs
  Permisos/           AccessMatrix.cs, AuthorizationMatrixTests.cs (401, 403 y RN-24 de los 79 endpoints)
  Administradores/    una clase por caso de uso (CreateAdministradorTests.cs, ListAdministradoresTests.cs, ...)
  Usuarios/  Estudiantes/  Profesores/  Cursos/  Periodos/  Aulas/
  Grupos/  OfertaAcademica/  Matriculas/  Perfil/  CambiosEstado/  Auditoria/  Errores/
tasks/14-pruebas-integracion/cobertura.md   matriz endpoint × caso, con su estado
```

Una carpeta por funcionalidad, en español, como en Application, y una clase por caso de uso o endpoint (`EnrollTests`, `CupoConcurrencyTests`); la carpeta técnica y las clases, en inglés (§8.1). `HealthCheckTests.cs` se mueve de la raíz a `Fundacion/`.

## Code Style

```csharp
// tests/Matricula.IntegrationTests/Matriculas/EnrollTests.cs

/// <summary>
/// <c>POST /api/v1/me/matriculas</c>: un estudiante se matricula a sí mismo (RF-51).
/// Puede llamarlo: Estudiante. Reglas: RN-01 a RN-06 y RN-11.
/// Spec: <c>specs/SPEC-07-matriculas.md</c>. Matriz: <c>tasks/14-pruebas-integracion/cobertura.md</c>, fila "POST /me/matriculas".
/// </summary>
public class EnrollTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/me/matriculas";

    [Fact(DisplayName = "No se puede matricular en un grupo sin cupo (RN-03)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-03")]
    public async Task Enroll_GrupoWithoutCupo_Returns409()
    {
        // Cupo 1 y otra estudiante ya matriculada: el grupo queda lleno antes de la petición.
        var grupo = await Data.CreateGrupoAbiertoAsync(cupo: 1);
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);
        var estudiante = await Auth.AsEstudianteAsync();

        var response = await estudiante.PostAsJsonAsync("/api/v1/me/matriculas", new { grupoId = grupo.Id });

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-03");
        // El rechazo no debe tocar el contador: sigue en 1.
        Assert.Equal(1, await Db.CuposOcupadosAsync(grupo.Id));
    }
}
```

### Documentación de cada caso

Cada prueba se documenta con cinco mecanismos complementarios. Así se puede llegar a una prueba desde la regla, el endpoint o el tipo de caso, y entender qué verifica sin leer todo su código.

| Mecanismo | Dónde | Qué dice | Para qué sirve |
|---|---|---|---|
| **`DisplayName`** | Cada `[Fact]` o `[Theory]` | Una oración en español con lo que se espera, sin punto final y con la regla entre paréntesis (COR-04) | Es lo que se lee en el resultado de `dotnet test` y en el explorador de pruebas |
| **Traits** de xUnit | Cada `[Fact]` o `[Theory]` | `Endpoint` (método y ruta), `Case` (tipo de caso de la matriz) y `Rule` (cada RN o RF que verifica; puede repetirse) | Filtrar: `dotnet test --filter "Rule=RN-03"`, `--filter "Endpoint=POST /api/v1/me/matriculas"` o `--filter "Case=Forbidden"`. Ya viene con xUnit, sin paquetes |
| **`<summary>` de la clase** | Cada clase de prueba | El endpoint o caso de uso, los roles que pueden llamarlo, las reglas que cubre, la spec del módulo y la fila de la matriz | Entender el contexto de la clase antes de leer sus pruebas |
| **Comentarios** | Dentro de la prueba | Por qué los datos preparados provocan el caso (la precondición de la regla) y qué protege una verificación que no es obvia. En los `InlineData`, qué representa cada fila, como en las unitarias | Modificar una prueba sin romper la condición que la hace válida |
| **Matriz de cobertura** | `tasks/14-pruebas-integracion/cobertura.md` | Por cada endpoint, la clase de prueba que lo cubre y el estado de cada tipo de caso (probado o "no aplica" con su motivo); los métodos se encuentran con el filtro `Endpoint` | Ver de un vistazo qué está probado y qué falta, y saber qué pruebas revisar cuando cambia un endpoint o una regla |

Reglas:
- Las claves de los traits y los tipos de caso son constantes de `Infrastructure/TestTraits.cs` y `Infrastructure/TestCases.cs`, nunca texto suelto, para que un error de tipeo no rompa los filtros. Los tipos de caso son los de la matriz: `HappyPath`, `Unauthenticated`, `Forbidden`, `PasswordChangePending`, `Validation`, `NotFound`, `BusinessRule`, `Listing` y `SideEffect`.
- Los comentarios explican el **porqué**, en español (§8.1), no repiten el código. No se usan etiquetas genéricas como `// Arrange`: las tres partes se separan con una línea en blanco, como en las pruebas unitarias.
- Cuando una prueba se agrega, se mueve o se elimina, se actualiza su celda de la matriz en el mismo commit.
- **`tests/Matricula.IntegrationTests/README.md`** explica cómo preparar la BD, correr la suite, buscar pruebas con los filtros, y trae una lista de verificación para agregar una prueba nueva (`DisplayName`, traits, `<summary>`, comentario de la precondición y celda de la matriz).

### Otras convenciones

- Método en inglés (`Metodo_Escenario_Resultado`) y `DisplayName` en español, sin punto final y con la regla entre paréntesis (COR-04).
- **Arrange** con los builders (dominio + `SaveChangesAsync`, auditado como Sistema); **Act** siempre por HTTP; **Assert** sobre la respuesta y, si la regla lo exige, sobre la BD con un `AppDbContext` de un scope nuevo y `AsNoTracking`.
- Las rutas se escriben literales en la prueba, para que un cambio de contrato rompa la prueba.

## Testing Strategy

- **Unitarias:** sin cambios.
- **Integración:** el proyecto `tests/Matricula.IntegrationTests`, con la batería del Alcance, punto 3. Cada prueba parte de la BD vacía: no depende del orden ni de otra prueba.
- **Verificación manual del módulo:**

  | Caso | Resultado esperado | Resultado |
  |---|---|---|
  | Correr la suite dos veces seguidas | Verde las dos veces; la BD se recrea en cada corrida | ✅ En cada tarea desde T2; en el cierre, 1106 en verde dos veces |
  | `ConnectionStrings__MatriculaTests` apuntando a `matricula` | La corrida falla en la guarda y `matricula` queda intacta (se verifica contando sus filas antes y después) | ✅ T2: falla en el constructor de `TestDatabase`, antes de abrir una conexión |
  | PostgreSQL detenido | La corrida falla con un mensaje que dice que no hay conexión, no con un error confuso | ✅ T2: "No se pudo conectar a PostgreSQL en localhost:5999…" |
  | Romper a propósito una regla (por ejemplo, comentar la validación de RN-05) | Falla la prueba de RN-05, y se revierte el cambio | ✅ T10: fallaron sus 4 casos que rechazan; revertido |
  | Una prueba que deja datos y la siguiente que lista | La segunda no ve los datos de la primera | ✅ T2: `InfrastructureTests` |
  | Documentación (C-01 a C-05) | Cada punto revisado contra el código | ✅ T1: COR-08 cerrado |

## Boundaries

- **Siempre:**
  - Verificar la guarda `_tests` antes de cualquier borrado.
  - Actuar por HTTP; no llamar a los servicios directamente desde las pruebas.
  - Usar las entidades del dominio en los builders, para que los datos de prueba cumplan las mismas reglas que los reales.
  - `dotnet build` sin warnings y las dos suites en verde antes de cerrar cada tarea.
  - Commit por tarea.
- **Preguntar antes:**
  - Agregar paquetes (por ejemplo, Respawn o `Microsoft.Extensions.TimeProvider.Testing`).
  - Cambiar código de `src/` para hacerlo testeable.
  - Corregir un bug que revele una prueba: va en un COR aparte.
- **Nunca:**
  - Apuntar a la BD de desarrollo `matricula`, ni usar InMemory, SQLite o Docker/Testcontainers.
  - SQL manual en `src/`. El `TRUNCATE` vive solo en `tests/Matricula.IntegrationTests/Infrastructure/TestDatabase.cs`, para limpiar entre pruebas, y se documenta como tal en `AGENTS.md`.
  - Poner secretos reales en el proyecto de pruebas.
  - Saltar o desactivar una prueba que falla sin aprobación.

## Success Criteria

1. `dotnet build` sin warnings; `dotnet test tests/Matricula.UnitTests` y `dotnet test tests/Matricula.IntegrationTests` en verde.
2. La BD `matricula_tests` se recrea en cada corrida, y ninguna prueba depende de otra.
3. La guarda impide correr contra una BD que no termine en `_tests`.
4. La matriz `tasks/14-pruebas-integracion/cobertura.md` cubre los 79 endpoints y no tiene celdas pendientes: cada una está probada o marcada como "no aplica" con su motivo. Los casos críticos del Alcance, punto 3, existen.
5. El informe de cobertura de código fue revisado, y cada línea de Application y Api que no se ejecuta tiene una prueba nueva o un motivo anotado.
6. La suite completa corre en pocos minutos; el tiempo real queda anotado en el cierre.
7. Cada prueba tiene su `DisplayName`, sus traits `Endpoint`, `Case` y `Rule` (si verifica una regla) y, cuando prepara la condición de una regla, el comentario que la explica. Cada clase tiene su `<summary>`. Se verifica filtrando por un trait de ejemplo (`--filter "Rule=RN-03"`) y revisando que cada celda de la matriz apunte a una prueba que existe.
8. `tests/Matricula.IntegrationTests/README.md` existe, con los comandos, los filtros y la lista de verificación para agregar una prueba.
9. Sin paquetes nuevos, sin migración y sin cambios de comportamiento en `src/`.
10. COR-08 cerrado (C-01 a C-05 completados) y `AGENTS.md`, `docs/arquitectura.md` §1 y §9, la decisión 5 del mapa y el README actualizados.

## Supuestos

1. **El usuario de PostgreSQL local puede crear y borrar bases de datos** (`CREATEDB`). Es el caso de `postgres`.
2. **La validación del JWT usa el reloj real, no `TimeProvider`.** Por eso el reloj falso empieza en la hora real, y las pruebas que lo adelantan verifican reglas de negocio (vencimientos, fechas del periodo, fin de la sesión) sin depender de que el token de acceso siga siendo válido. T1 lo confirma.
3. **`UseSetting` llega a tiempo a `AddInfrastructure`**, que lee la cadena de conexión al registrar los servicios. T1 lo confirma con la guarda: si la API arrancara con otra BD, la corrida falla.
4. **El administrador inicial se siembra al arrancar** en `matricula_tests` y el primer `TRUNCATE` lo borra. Las pruebas crean sus propios administradores con `TestAuth`.
5. **Los tokens de los helpers se obtienen con un login real** (`POST /api/v1/auth/login`), para probar el mismo camino que el SPA. El rate limiting no lo impide por el `IStartupFilter` de IPs.
6. **La alineación de la documentación no cambia código ni contratos:** solo corrige los documentos vivos. Las specs, planes y tareas de los módulos cerrados siguen sin reescribirse (decisión 15 del mapa).

## Decisiones

Se aplican las decisiones del usuario del 2026-12-09 (historial) y las decisiones 5 y 15 del mapa. Además:

1. **Id del módulo `pruebas-integracion`**, en español como los demás ids.
2. **`orden=nombre` se quita de la arquitectura** (C-03) en lugar de implementarse: nunca se implementó, cada listado tiene un orden fijo y ningún cliente lo pidió. Aprobado por el usuario (2026-12-09).

3. **Traits en inglés**, como constantes técnicas (§8.1): claves `Endpoint`, `Case` y `Rule`, y tipos de caso `HappyPath`, `Unauthenticated`, `Forbidden`, `PasswordChangePending`, `Validation`, `NotFound`, `BusinessRule`, `Listing` y `SideEffect`. Los valores de las reglas van como en el código (`RN-03`). Aprobado por el usuario (2026-12-09).

## Preguntas abiertas

Ninguna.
