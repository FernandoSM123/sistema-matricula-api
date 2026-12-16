# Arquitectura y buenas prácticas — API Sistema de Matrícula

Este documento fija las pautas de arquitectura y las buenas prácticas para la API del sistema de matrícula (ver `requerimientos.md`). El objetivo es una arquitectura **simple, en capas y fácil de mantener**, sin sobreingeniería.

---

## 1. Stack recomendado
| Pieza | Elección | Por qué |
|---|---|---|
| Runtime | **.NET 10 (LTS)** | Soporte largo y la versión estable actual |
| ORM | **EF Core 10** + migraciones | Para acelerar el desarrollo, automatizar operaciones comunes (CRUD) y eliminar la necesidad de escribir código repetitivo |
| BD | **PostgreSQL** (proveedor `Npgsql.EntityFrameworkCore.PostgreSQL`) | Gratis y robusta; nombres en snake_case con `EFCore.NamingConventions` |
| API | **Controllers** (no Minimal APIs) | Más ordenado con ~15 recursos y fácil de leer |
| Docs API | `Microsoft.AspNetCore.OpenApi` (integrado) + **Scalar** como UI | Swashbuckle ya no viene en las plantillas |
| Validación | **FluentValidation** (solo para los DTO de entrada) | Mensajes claros por campo |
| Auth | **JWT Bearer** + `PasswordHasher<T>` de Identity, **sin** ASP.NET Identity completo | El flujo de contraseñas temporales (RN-22 a RN-33) es propio y no encaja bien con Identity |
| Correo | Interfaz `IEmailSender` + **MailKit**; en desarrollo **smtp4dev** instalado como dotnet tool | Se puede cambiar de proveedor sin tocar la lógica |
| Pruebas | xUnit en dos suites: **unitarias** de las reglas puras del dominio, sin BD (`tests/Matricula.UnitTests`), y de **integración** de todos los endpoints con `WebApplicationFactory` sobre una BD **PostgreSQL local de pruebas** (`matricula_tests`), recreada con las migraciones en cada corrida y vaciada con `TRUNCATE` antes de cada prueba, con correo y reloj falsos (`tests/Matricula.IntegrationTests`, módulo `pruebas-integracion`) | Unitarias: rápidas y sin configuración. Integración: el mismo motor que producción, sin Docker. **No** se usa InMemory ni SQLite: no validan índices filtrados, FK, transacciones ni `xmin` |
| Despliegue | **GitHub Actions** (CI en cada PR y CD en cada push a `main`), imagen **Docker** con un EF bundle que migra al arrancar, **Render** (API), **Neon** (PostgreSQL) y **Brevo** (SMTP), todo en planes gratuitos (módulo `despliegue`) | Gratis para un proyecto de aprendizaje; la CI corre lo mismo que en local y nada se despliega sin pasar las dos suites. Docker solo construye la imagen publicada: el desarrollo y las pruebas no lo usan |

**Lo que NO usaría (para mantenerlo simple):** MediatR/CQRS, AutoMapper, un repositorio genérico encima de EF, Clean Architecture completa ni DDD con agregados estrictos. `DbContext` ya cumple el papel de repositorio y de Unit of Work.

## 2. Arquitectura en capas

### 2.1 Resumen

| Capa | Propósito | Lógica de negocio | Acceso a la BD | Elementos |
|---|---|:---:|:---:|---|
| **Domain** | Modelo del negocio | ✔ (reglas sobre el propio objeto) | ✘ | Entidades (clases modelo), enums, excepciones de dominio |
| **Application** | Casos de uso | ✔ (la mayor parte) | ✔ vía `IAppDbContext` (LINQ) | Servicios, DTOs, validadores, interfaces |
| **Infrastructure** | Implementaciones técnicas | ✘ | ✔ (la implementa) | `AppDbContext`, configuraciones EF, migraciones, correo, seed |
| **Api** | Exposición HTTP | ✘ | ✘ | Controllers, `Program.cs`, middleware, filtros, auth |

**No hay capa de repositorios.** `DbContext` ya funciona como repositorio (`DbSet<T>`) y como Unit of Work (`SaveChangesAsync`). Los servicios lo usan directamente a través de la interfaz `IAppDbContext`.

### 2.2 Detalle por capa

**Matricula.Domain**: no depende de nada, ni siquiera de EF Core.
- `Entities/`: las clases modelo, mapeadas a tablas: `Estudiante`, `Profesor`, `Administrador`, `Curso`, `Periodo`, `Aula`, `Grupo`, `Horario`, `Matricula`, `Usuario`. Heredan de `EntidadBase`. `RegistroAuditoria` y `RegistroError` son la excepción: no heredan de `EntidadBase` porque nunca se modifican (RN-43, RN-49).
- `Enums/`: `EstadoGrupo`, `Modalidad`, `EstadoMatricula`, `Rol`, `NivelCurso`…
- `Exceptions/`: `BusinessRuleException(code, mensaje)`.
- Métodos con reglas que solo dependen del propio objeto, por ejemplo:
  - `Grupo.ChangeEstado()` (transiciones de RF-47)
  - `Horario.OverlapsWith()` (RN-14)
  - `Periodo.IsInMatriculaRange()`
  - `Matricula.Withdraw()`

**Matricula.Application**: aquí vive la lógica de negocio. Depende de Domain y del paquete EF Core, este último solo para usar LINQ asíncrono.
- `Abstractions/`: las interfaces que implementa Infrastructure: `IAppDbContext`, `IEmailSender`, `ICurrentUser`, `ILocalClock`, `IErrorRecorder`, `ITokenGenerator`, `IPasswordHashService`, `IPasswordGenerator`.
- `<Funcionalidad>/` (por ejemplo, `Matriculas/`), con:
  - `MatriculaService`: un método por caso de uso.
    - **Consulta y guarda** a través de `IAppDbContext`.
    - **Valida las reglas que necesitan datos** de la BD: cupo, traslapes, duplicados, permisos sobre el recurso.
    - Invoca los métodos del dominio.
    - Envía correos.
  - DTOs: `EnrollRequest`, `MatriculaResponse`…
  - Validadores de FluentValidation para el formato de los DTOs de entrada.
- `Common/`: excepciones de aplicación (`NotFoundException`, `ConflictException`, `ForbiddenException`) y paginación.
- `DependencyInjection.cs`: `AddApplication()` registra los servicios y validadores.

**Matricula.Infrastructure**: los detalles técnicos. Depende de Application y de Domain.
- `Persistence/AppDbContext.cs`: el `DbContext` de EF Core. Implementa `IAppDbContext`.
- `Persistence/Configurations/`: un `IEntityTypeConfiguration<T>` por entidad, con el mapeo (tablas, longitudes, índices únicos, relaciones, token de concurrencia `xmin`).
- `Persistence/Migrations/` e `Interceptors/` (fechas de creación y modificación).
- `Persistence/Audit/`: la captura de los cambios para la auditoría (RF-56), que usa `AppDbContext.SaveChangesAsync` (ver §5.1).
- `Persistence/ErrorLog/`: el registro de los errores inesperados (RF-58), con un `AppDbContext` de un scope aparte, y la depuración de los antiguos (RN-49) (ver §5.2).
- `Email/`: `SmtpEmailSender` (MailKit), que implementa `IEmailSender`, con un plazo propio por paso (`Smtp:TimeoutSeconds`, 15 s): un servidor que no responde cuenta como envío fallido y queda en el registro de errores, en lugar de esperar hasta que el proxy corte la petición (COR-12).
- `Security/` (generador de contraseñas temporales y hash), `Time/` (fecha local), `Seed/` (administrador inicial y cuentas de demostración) y `Seed/TestData/` (datos de prueba).
- `DependencyInjection.cs`: `AddInfrastructure()` registra el `DbContext`, el correo y las opciones.

**Matricula.Api**: entrada HTTP. Depende de Application, y de Infrastructure solo para el registro en `Program.cs`.
- `Controllers/`: reciben el DTO, llaman al servicio y devuelven el resultado HTTP. **No** tienen lógica ni usan el `DbContext`.
- `Common/`: `ApiControllerBase`, `GlobalExceptionHandler` (excepción → `ProblemDetails` con status 404/409/403…) y `ValidationFilter`.
- `Services/CurrentUser.cs`: implementa `ICurrentUser` leyendo los claims del JWT.
- `Program.cs`: inyección de dependencias, pipeline, autenticación y autorización, OpenAPI/Scalar.

### 2.3 Dependencias entre proyectos
```
Api ──► Application ──► Domain
 │           ▲
 └──► Infrastructure
```
Infrastructure implementa las interfaces definidas en Application (inversión de dependencias). Así la lógica de negocio no depende de la implementación concreta de la BD ni del correo.

### 2.4 Flujo de una petición (ej. matricular)
1. `MatriculasController` recibe el `POST`. `ValidationFilter` valida el formato del DTO y, si falla, responde `400`.
2. `MatriculaService.EnrollAsync()` carga el estudiante y el grupo con `IAppDbContext`, valida RN-01 a RN-06 y crea la `Matricula`.
3. `SaveChangesAsync()` persiste los cambios a través de `AppDbContext` en PostgreSQL.
4. Si una regla falla, se lanza una `BusinessRuleException`, que `GlobalExceptionHandler` convierte en un `409` con `"code": "RN-xx"`.

### 2.5 Convenciones
- Organizar **por funcionalidad** dentro de Application: `Estudiantes/`, `Grupos/`, `Matriculas/`, `Auth/`…
- Un servicio por funcionalidad: `EstudianteService`, `GrupoService`, `MatriculaService`, `AuthService`, `PeriodoService`…
- Las entidades nunca salen de Application: los controllers reciben y devuelven DTOs.

## 3. Diseño de la API (REST)
- **Recursos en plural**, en minúscula y con kebab-case: `/api/v1/estudiantes`, `/api/v1/profesores`, `/api/v1/cursos`, `/api/v1/periodos`, `/api/v1/aulas`, `/api/v1/grupos`, `/api/v1/matriculas`.
- **Subrecursos para las relaciones:** `GET /api/v1/grupos/{id}/estudiantes`, `GET /api/v1/estudiantes/{id}/matriculas?periodoId=`, `GET /api/v1/profesores/{id}/horario`, `POST /api/v1/grupos/{id}/horarios`, `DELETE /api/v1/grupos/{id}/horarios/{horarioId}`.
- **Acciones de negocio** que no son un CRUD se modelan como sub-recurso con POST:
  - `POST /api/v1/grupos/{id}/estado` con body `{ "estado": "Abierto" }`
  - `GET` y `POST /api/v1/periodos/{id}/cambios-estado/{proceso}` (RF-61): vista previa y ejecución de un cambio de estado en lote de los grupos del periodo
  - `POST /api/v1/estudiantes/{id}/desactivar` y `.../reactivar`
  - `POST /api/v1/matriculas` (matricular), `POST /api/v1/matriculas/{id}/retiro`, `POST /api/v1/matriculas/{id}/cambio-grupo`
  - `POST /api/v1/auth/login`, `/api/v1/auth/refresh` (RF-60), `/api/v1/auth/olvido-contrasena`, `/api/v1/auth/cambio-obligatorio` (RF-07), `/api/v1/auth/cambiar-contrasena` (RF-09), `/api/v1/auth/logout`; el perfil propio es `GET /api/v1/me` (RF-13)
  - `POST /api/v1/usuarios/{id}/reenviar-temporal`
- **Auditoría (RF-57):** un único endpoint de solo lectura, `GET /api/v1/auditoria?entidad=&entidadId=&usuarioId=&accion=&desde=&hasta=`, con la paginación estándar. No existen endpoints para crear, modificar ni eliminar registros de auditoría (RN-43).
- **Errores (RF-59):** dos endpoints de solo lectura para el administrador, `GET /api/v1/errores?desde=&hasta=&origen=&traceId=&search=` (paginado, sin el detalle técnico) y `GET /api/v1/errores/{id}` (con el detalle). No hay endpoints para crearlos, modificarlos ni eliminarlos (RN-49).
- **"Lo mío":** usa `/api/v1/me/matriculas`, `/api/v1/me/horario` y `/api/v1/me/grupos`, en lugar de que el cliente envíe su propio id.
- **Códigos HTTP coherentes:** `200` · `201` + `Location` al crear · `204` sin contenido · `400` validación · `401` sin sesión · `403` sin permiso o con cambio de contraseña pendiente · `404` · `409` choque con una regla de negocio, un dato duplicado o concurrencia.
- **Errores con `ProblemDetails` (RFC 9457)** en todas las respuestas, con una extensión `code` que referencie la regla, por ejemplo `"code": "RN-05"`, más un mensaje legible. Esto cubre el requisito de "mensajes claros".
- **Paginación estándar:** `?page=1&pageSize=20&search=...&estado=Activos` (`estado`: `Activos`, `Inactivos` o `Todos`, COR-07). La respuesta es `{ items, page, pageSize, totalCount }`. Pon un `pageSize` máximo (por ejemplo, 100).
- **DTOs separados** para entrada y salida (`CreateGrupoRequest`, `GrupoResponse`, `GrupoDetailResponse`). **Nunca expongas las entidades.** Haz el mapeo a mano o con métodos de extensión.
- **Tipos:** `DateOnly` para fechas, `TimeOnly` para las horas del horario, `DateTimeOffset`/UTC para marcas de tiempo. Serializa los enums como string (`JsonStringEnumConverter`) y lee los números en modo estricto (`JsonNumberHandling.Strict`). La configuración vive en `JsonSettings` y se aplica a las opciones de MVC y a las HTTP (`ConfigureHttpJsonOptions`), porque el generador del OpenAPI lee estas últimas; si difieren, el contrato no coincide con la API (COR-03).
- Versionado: basta con el prefijo `/api/v1` desde el inicio; no hace falta una librería de versionado.

### 3.1 Documentación de la API: OpenAPI y Scalar
Son dos piezas distintas que trabajan juntas.

| Pieza | Qué es | Dónde se ve |
|---|---|---|
| **OpenAPI** | Especificación estándar que describe la API en JSON: endpoints, parámetros, DTOs de entrada y salida con sus tipos, códigos de respuesta y autenticación. La genera automáticamente el paquete `Microsoft.AspNetCore.OpenApi` a partir de los controllers y DTOs. Es un contrato pensado para máquinas. | `http://localhost:5022/openapi/v1.json` |
| **Scalar** | Interfaz web que lee el JSON de OpenAPI y lo muestra de forma navegable. Permite **probar los endpoints desde el navegador** (incluido el token JWT) y ver ejemplos de llamada en curl, JavaScript, C#, etc. Cumple el mismo papel que Swagger UI. | `http://localhost:5022/scalar` |

**Por qué Scalar y no Swagger:** desde .NET 9, Microsoft dejó de incluir Swashbuckle en las plantillas y genera el OpenAPI con su propio paquete. Scalar es la interfaz más usada con ese paquete. Swagger UI también funcionaría con el mismo JSON.

**Para qué sirve:**
- **Documentación siempre actualizada:** se genera del código, así que no puede quedar desfasada.
- **Probar durante el desarrollo** sin necesitar Postman.
- **Integración con el frontend:** a partir de `openapi/v1.json` se pueden generar los tipos o clientes TypeScript (por ejemplo, con `openapi-typescript` o NSwag).

**Pautas:**
- Ambos se habilitan **solo en Development** (`Program.cs`), para no exponer la estructura de la API en producción.
- Para que la documentación sea útil:
  - Declara los tipos de respuesta en los controllers (`[ProducesResponseType]` o `ActionResult<T>`).
  - Usa DTOs con nombres claros.
  - Agrega comentarios XML `///` en los endpoints que lo ameriten.

## 4. Buenas prácticas de .NET
- `<Nullable>enable</Nullable>`, `ImplicitUsings`, y advertencias como errores en un `Directory.Build.props` común. Añade un `.editorconfig`.
- **Async en todo** y propaga `CancellationToken` desde el controller hasta EF.
- **Options pattern** para la configuración tipada: `JwtOptions`, `SmtpOptions`, `AdminSeedOptions`, `InstituteOptions`, `ErrorLogOptions`, `TestDataOptions`, `DemoOptions`, `EmailLimitOptions`. Los secretos van en **user-secrets** o en variables de entorno, nunca en `appsettings.json`.
- **Manejo global de errores** con `IExceptionHandler` + `AddProblemDetails()`. Excepciones propias y pocas: `NotFoundException`, `BusinessRuleException(code, mensaje)`, `ConflictException` y `ForbiddenException`. Cada una se mapea a un status. *(Alternativa: un `Result<T>`. Las excepciones son más simples para este tamaño.)*
- **Validación en dos niveles:**
  - FluentValidation revisa el formato del DTO: obligatorios, longitudes, política de contraseña RN-26, `HoraFin > HoraInicio` RN-15 y fechas RN-16.
  - El **servicio** revisa las reglas que necesitan la BD: cupo, traslapes y duplicados.
- **Tiempo testeable:** inyecta `TimeProvider` en lugar de usar `DateTime.Now`. Lo necesitan los vencimientos de las temporales y las marcas de tiempo, que van en UTC.
- **Fecha de hoy:** las comparaciones con fechas sin hora (RN-04, RN-10, periodo vigente) usan `ILocalClock.Today()`, que convierte la hora de `TimeProvider` a la zona de `Institute:TimeZone` (`America/Costa_Rica`). Nunca calcules la fecha de hoy desde UTC: desde las 18:00 en Costa Rica ya sería el día siguiente.
- Logging con `ILogger<T>` y mensajes estructurados. Serilog es opcional. **Nunca registres contraseñas ni temporales.** El log sigue siendo el respaldo del registro de errores (§5.2): todo error inesperado se escribe primero en el log y después en la tabla.
- Ciclos de vida en la inyección de dependencias: el `DbContext` y los servicios son `Scoped`; `TimeProvider` y el generador de contraseñas, `Singleton`.
- Health check (`/health`), CORS configurado para el front y **rate limiting** integrado en `login`, `olvido-contrasena`, el registro público y `refresh`. La política CORS expone `Retry-After` (del `429`) y `Location` (del `201`), porque el navegador no deja leerlos desde otro origen si no se declaran (COR-02).
- **Detrás de un proxy** (Render, con Cloudflare delante), `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` activa los encabezados reenviados: `X-Forwarded-Proto` hace que el `Location` de un `201` use `https`, y la IP del cliente para el rate limiting sale de `ForwardedHeaders:ClientIpHeader` (`CF-Connecting-IP` en Render), porque la última IP de `X-Forwarded-For` es la de Cloudflare. Vacíos por defecto: en desarrollo y en las pruebas no cambia nada (SPEC-16-despliegue).

## 5. Buenas prácticas de EF Core
- **Fluent API** en una clase `IEntityTypeConfiguration<T>` por entidad, cargadas con `ApplyConfigurationsFromAssembly`. No uses data annotations en el dominio.
- **Solo migraciones.** Nunca uses `EnsureCreated`. En producción, aplica las migraciones con un script o bundle.
- **Sin cascadas** (sección 4.2): configura `DeleteBehavior.Restrict` de forma global en `OnModelCreating` para todas las FK.
- **Índices únicos** para RN-13: cédula, correo, código de curso, NRC, código de aula y nombre de periodo. Captura la violación de unicidad y devuelve `409`, pero valida antes en el servicio para dar un mensaje bonito.
- Guarda los **enums como string** (`HasConversion<string>()`) para que la BD sea legible.
- Fija la longitud máxima de los strings y la precisión de `Costo` (`decimal(10,2)`).
- **Lecturas:** usa `AsNoTracking()` y **proyecta a DTO con `Select`**. No cargues entidades completas para listar. No actives lazy loading, y usa `Include` solo cuando vayas a modificar.
- **Paginación** con `OrderBy` + `Skip/Take` y un `CountAsync` aparte.
- **No uses un filtro global para "Activo".** RN-40 exige que el historial muestre registros inactivos, así que filtra explícitamente en los listados (RN-41).
- **Atomicidad:** un solo `SaveChangesAsync` ya es transaccional. Con eso alcanza para el cambio de grupo (RF-53) y para cancelar un grupo y retirar sus matrículas (RN-12). Usa `BeginTransactionAsync` solo si necesitas varios `SaveChanges`.
- **Concurrencia del último cupo:** usa la columna de sistema `xmin` de PostgreSQL como token de concurrencia en `Grupo` (propiedad `uint Version` con `.IsRowVersion()`; Npgsql la mapea a `xmin`) y un contador `CuposOcupados` que se actualiza al matricular o retirar. Si dos estudiantes compiten, uno recibe `DbUpdateConcurrencyException`, que se convierte en `409` con el mensaje "El grupo ya no tiene cupo, intenta de nuevo".
- **Unicidad de matrícula activa:** un índice único filtrado `(EstudianteId, GrupoId) WHERE estado = 'Activa'` (en EF: `.HasFilter("estado = 'Activa'")`; el filtro usa SQL de PostgreSQL y los nombres en snake_case). RN-05 (mismo curso y periodo) se valida en el servicio.
- **Fechas de creación y modificación:** `FechaCreacion` y `FechaModificacion` se asignan en un `SaveChangesInterceptor`. No es la auditoría: solo indica cuándo cambió un registro por última vez (ver §5.1).
- **Todas las escrituras pasan por el change tracker** (`Add`, modificar entidades rastreadas, `Remove`) y `SaveChangesAsync`. **No uses `ExecuteUpdate`, `ExecuteDelete` ni SQL manual para escribir**: se saltan la auditoría (RN-42). **Única excepción:** la depuración de `registro_error` (RN-49) usa `ExecuteDeleteAsync`, porque esa tabla no se audita y borrar fila por fila con el change tracker cargaría en memoria cada registro con su detalle técnico (§5.2). La excepción no se extiende a ninguna otra tabla.
- **Seed del primer administrador** al arrancar (`IHostedService` o al inicio de `Program`), leyendo `AdminSeedOptions`. No uses `HasData`, porque la contraseña viene de la configuración.

### 5.1 Auditoría de cambios (RF-56, RN-42 a RN-46)
La auditoría es **genérica**: se captura en un solo punto, al guardar, y no en cada servicio. Como todas las escrituras pasan por `SaveChangesAsync`, ningún cambio se escapa y ningún servicio tiene que acordarse de registrar nada.

**Por qué así y no de otra forma:**
| Alternativa | Por qué no |
|---|---|
| Triggers de PostgreSQL | No conocen al usuario de la aplicación y dejan lógica fuera del código y de las migraciones |
| Llamadas explícitas en cada servicio | Hay que tocar todos los servicios, es fácil olvidar un caso y repite lo que EF ya sabe |
| Librerías como Audit.NET | Es un paquete más para algo que se resuelve con poco código propio |
| Tablas temporales | EF Core solo las soporta en SQL Server |
| Logs | No se consultan desde la API ni son un registro confiable |

**Cómo funciona:** `AppDbContext` sobrescribe `SaveChangesAsync`:
1. Recorre el `ChangeTracker` y arma un `RegistroAuditoria` por cada entidad `Added`, `Modified` o `Deleted`.
2. Abre una transacción si no hay una en curso.
3. Llama a `base.SaveChangesAsync()`. Las entidades nuevas reciben aquí su `Id`, que genera PostgreSQL.
4. Completa el `EntidadId` de los registros de creación, inserta los registros de auditoría con un segundo `base.SaveChangesAsync()` y confirma la transacción.

Así la auditoría y el cambio se guardan juntos o no se guarda ninguno (RN-42). Si el primer guardado falla, por ejemplo por la concurrencia de `xmin`, se revierte todo. Se hace en `SaveChangesAsync` y no en un interceptor porque la transacción abarca los dos guardados, y repartirla entre dos eventos del interceptor es más frágil.

**Qué se guarda** (tabla `registro_auditoria`, §5.12 de los requerimientos):
- `Id` (`long`), `Fecha` (UTC, de `TimeProvider`), `Accion` (enum `AccionAuditoria`: `Creacion`, `Modificacion`, `Eliminacion`), `Entidad` (nombre de la clase, por ejemplo `Matricula`) y `EntidadId`.
- `Cambios`: JSON en una columna `jsonb`, serializado con `System.Text.Json`, sin paquetes nuevos. En una modificación guarda solo las propiedades que cambiaron, como `{ "Estado": { "antes": "Activa", "despues": "Retirada" } }`. En una creación o eliminación guarda todos los valores.
- `UsuarioId`, `UsuarioCorreo` y `UsuarioRol`: se guarda una copia del momento (RN-45). El id y el rol salen de `ICurrentUser` (claims del token). El correo se lee de la cuenta en la BD al guardar, con una consulta por clave primaria sin seguimiento (`AuditCapture.GetAuthorAsync`), porque el del token puede estar desactualizado después de un cambio de correo (SPEC-08, supuesto 3). Si no hay usuario, el autor es el Sistema.
- `OperacionId`: el `TraceId` de `Activity.Current`, el mismo que aparece en el `traceId` de los `ProblemDetails`. Agrupa los registros de una operación compuesta.

**Reglas de implementación:**
- **Sin FK** hacia ninguna tabla. Como todas las FK son `Restrict`, una FK a `usuario` o a la entidad auditada impediría eliminar estudiantes o profesores (RN-35). Por eso los registros quedan después de eliminar el dato (RN-43).
- **Propiedades excluidas** en una lista de Infrastructure, no con atributos en el dominio:
  - Secretos (RN-44): `PasswordHash` y `TempPasswordHash` se registran como `"***"`, solo para dejar constancia del cambio. `SecurityStamp` no se registra.
  - Ruido (RN-46): `FechaModificacion`, `UltimoIngreso` y `Version` (`xmin`).
  - Si después de excluirlas una modificación queda sin cambios, no se escribe ningún registro. Así un login normal o un logout no generan auditoría.
- `RegistroAuditoria` no se audita a sí mismo.
- **Inmutable (RN-43) a nivel de aplicación:** `IAppDbContext` expone los registros solo como `IQueryable` y no hay endpoints que los modifiquen o eliminen. La base de datos no los protege (ni `REVOKE` ni triggers): en desarrollo la API se conecta como superusuario, que ignora los permisos, y por ahora se acepta que alguien con acceso directo a la BD pueda alterarlos (decisión 11 del mapa).
- **Índices** para los filtros de RF-57: `(entidad, entidad_id)`, `(usuario_id)` y `(fecha)`.
- **Consulta:** `AuditoriaService` en Application lee la tabla con `IAppDbContext`, proyecta a un DTO y pagina como los demás listados. El JSON de `Cambios` se devuelve como un objeto, no como texto.
- **Fechas del filtro:** `desde` y `hasta` son `DateOnly` en la fecha local del instituto (decisión 9 del mapa). El servicio las convierte a un rango UTC `[desde 00:00, hasta + 1 día 00:00)` en la zona de `Institute:TimeZone`.

### 5.2 Registro de errores (RF-58, RF-59, RN-47 a RN-49)
Complementa el log, no lo reemplaza: los errores inesperados quedan en una tabla que el administrador consulta desde la API y que se relaciona con la auditoría por el identificador de operación. A diferencia de la auditoría, **no** se guarda en la misma transacción que la operación, porque esa transacción es justamente la que falló.

**Por qué así y no de otra forma:**
| Alternativa | Por qué no |
|---|---|
| Serilog con salida a archivo o a PostgreSQL | Paquetes nuevos y no se consulta desde la API. Se puede sumar en producción sin tocar este diseño |
| OpenTelemetry + un servicio externo (Sentry, Application Insights) | Lo correcto en producción, pero agrega un servicio externo y los datos salen del servidor. Excesivo para el tamaño actual |
| Un `ILoggerProvider` propio que guarde en la BD todo lo de nivel `Error` | Frágil: si la BD falla, EF registra un error que vuelve a intentar escribir en la BD. La API de logging además es síncrona |
| Guardar con el `DbContext` de la petición | Volvería a intentar guardar las entidades que causaron el fallo, y su transacción puede estar revertida |
| Agrupar errores iguales con un contador | Perdería el identificador de operación de cada ocurrencia, que es lo que permite encontrar el error que reporta un usuario |

**Cómo funciona:**
1. Dos puntos de captura, explícitos:
   - `GlobalExceptionHandler`, en la rama `500`, después del `LogError` que ya existe.
   - `EmailDispatcher`, en el `catch` del envío, después de su `LogError`.
2. Ambos llaman a `IErrorRecorder.RecordAsync(...)`, una interfaz de Application que implementa Infrastructure.
3. La implementación abre un **scope nuevo** con un `AppDbContext` propio, agrega el `RegistroError` y guarda. Como `RegistroError` no hereda de `EntidadBase`, la auditoría no lo captura.
4. **Nunca lanza excepciones (RN-48):** usa un timeout corto en lugar del token de la petición, y si algo falla escribe un `LogWarning` y sigue. La respuesta al usuario no cambia.

**Qué se guarda** (tabla `registro_error`, §5.13 de los requerimientos):
- `Id` (`long`), `Fecha` (UTC, de `TimeProvider`), `Origen` (enum `OrigenError`: `Peticion`, `Correo`), `Descripcion`, `TipoExcepcion`, `Mensaje` y `Detalle` (`exception.ToString()`, truncado).
- `Metodo` y `Ruta` de la petición, **sin query string ni body** (RN-47).
- `UsuarioId` y `UsuarioRol` de `ICurrentUser`, sin consultar la BD: puede ser la causa del error.
- `TraceId`: el mismo valor que `OperacionId` en la auditoría y que forma parte del `traceId` de los `ProblemDetails`.

**Reglas de implementación:**
- **Sin FK**, como la auditoría.
- **Nunca** se guardan el body, los headers (en especial `Authorization`) ni el query string (RN-47). La cadena de conexión no activa `Include Error Detail`, para que los mensajes de PostgreSQL no traigan valores de las filas.
- Solo se registran los `500` y los fallos de correo. Los `4xx` son respuestas esperadas y no se registran. Una petición cancelada por el cliente tampoco.
- `IAppDbContext` expone los registros solo como `IQueryable` (RN-49): Application no puede agregarlos, modificarlos ni eliminarlos.
- **Depuración (RN-49):** un `BackgroundService` de Infrastructure (`ErrorLogPurgeService`) se ejecuta al arrancar y luego cada 24 horas. Elimina con `ExecuteDeleteAsync` los registros con `Fecha` anterior a hoy − `ErrorLog:RetentionDays` (90 por defecto). Captura sus propias excepciones y solo las registra en el log, para no detener la aplicación.
- **Índices:** `(fecha)` para el orden, el filtro por fechas y la depuración, y `(trace_id)` para la búsqueda por operación.
- Los errores al arrancar (seed, migraciones sin aplicar) quedan solo en el log.

## 6. Modelo de dominio (nivel de "inteligencia")
Entidades mayormente simples, con **un poco de comportamiento donde aporta**:
- `Grupo.ChangeEstado(nuevo)` valida las transiciones de RF-47 (Planificado → Abierto → Cerrado → En curso → Finalizado, y Cancelado desde cualquier estado salvo Finalizado).
- `Horario.OverlapsWith(otro)` implementa RN-14: mismo día y `a.Inicio < b.Fin && b.Inicio < a.Fin`.
- `Periodo` con métodos `IsInMatriculaRange(fecha)` y `AllowsRetiro(fecha)`.
- `Matricula.Withdraw(fecha, motivo)`.

Así las reglas puras se prueban con tests unitarios sin BD, y los servicios orquestan.

## 7. Seguridad (lo específico de este sistema)
- `Usuario` tiene: `PasswordHash?`, `TempPasswordHash?`, `TempPasswordExpira`, `TempPasswordMotivo`, `Rol`, `Activo` y `SecurityStamp`. Ambos hashes se calculan con `PasswordHasher<Usuario>`.
- **El rol es inmutable (RN-31):** `Usuario.Rol` se fija al crear la cuenta (propiedad `init`) y no existe ningún endpoint ni método de servicio para cambiarlo. Una persona con otro rol recibe otra cuenta, con otro correo, y su registro de `Estudiante`, `Profesor` o `Administrador` correspondiente; la misma cédula puede repetirse entre tablas. Así el rol del token, los permisos y el historial de cada cuenta nunca se desfasan.
- **Login:**
  - Si la contraseña coincide con la definitiva, limpia la temporal (RN-11/RN-27).
  - Si coincide con la temporal vigente, emite un JWT con el claim `must_change_password=true`.
- **RN-24:** una **política de autorización por defecto** exige que **no** exista ese claim. Solo `cambio-obligatorio` y `logout` permiten tenerlo (`[Authorize(Policy="PasswordChangePending")]`).
- **Roles:** `[Authorize(Roles = "Administrador")]` o políticas con nombre.
- **Propiedad (RN-18):** se verifica en el servicio usando `ICurrentUser` (Id, Rol, EstudianteId, ProfesorId leídos de los claims), no solo con atributos.
- **Logout, desactivación y cambio de contraseña con JWT:** el token de acceso dura poco (`Jwt:AccessTokenMinutes`, 15 min, RN-50) y lleva un claim con el `SecurityStamp`. Al cambiar la contraseña, desactivar la cuenta o cerrar sesión, se regenera el stamp, y un evento `OnTokenValidated` lo compara contra la BD. Es simple y cumple RN-29.
- **Refresh token (RF-60, RN-50 a RN-52):** la sesión se renueva con `POST /api/v1/auth/refresh`, sin pedir la contraseña.
  - Se entrega en el body junto al token de acceso (login con la definitiva, cambio obligatorio y cambiar contraseña), nunca en una cookie ni en la URL. El login con una temporal no lo recibe (RN-24).
  - Son 32 bytes de `RandomNumberGenerator` en Base64Url. En la tabla `refresh_token` solo se guarda su SHA-256, con el `SecurityStamp` de la cuenta al emitirlo, una `FamilyId` por inicio de sesión y el fin de la sesión (`Jwt:RefreshTokenMinutes`, 8 horas).
  - **Rotación:** cada renovación marca el token usado y emite otro de la misma familia con el mismo `ExpiresAt`: la sesión no se extiende. **Reuso:** presentar un token ya usado anula toda su familia (posible robo). Dos renovaciones simultáneas del mismo token chocan con el token de concurrencia `xmin` y una recibe el `401`.
  - **Relación con el stamp:** el token copia el stamp al emitirse; si la cuenta lo regenera (logout, cambio de contraseña, desactivación), la familia ya no renueva. El logout no recibe el refresh token y cierra todas las sesiones de la cuenta.
  - Todos los rechazos dan el mismo `401` con `code: "RF-60"`, sin decir por qué. El endpoint es anónimo y tiene su propio rate limiting.
  - `RefreshToken` no hereda de `EntidadBase`: no se audita (RN-46). Las vencidas de una cuenta se borran al iniciar sesión y todas al eliminar a su estudiante o profesor, con el change tracker, sin `BackgroundService` ni `ExecuteDelete`.
- Contraseñas temporales con `RandomNumberGenerator` que cumplan RN-26. Los correos se envían **después** de un `SaveChanges` exitoso.
- RN-28: el endpoint de olvido de contraseña siempre responde `200` con el mismo mensaje.
- **Cuentas protegidas (RN-53, RF-62; módulo `modo-demo`):** `Usuario.Proteccion` (`ProteccionCuenta`: `Ninguna`, `Propietario`, `Demo`) se asigna solo en las siembras y no existe endpoint para cambiarla.
  - `Usuario.CanBeChangedBy(usuarioActualId)` decide: `Ninguna` lo permite a cualquiera, `Propietario` solo a la propia cuenta y `Demo` a nadie. Los servicios lo aplican con `CuentaGuards.EnsureCanBeChanged(usuario, currentUser)` justo después de cargar la cuenta, antes de cualquier retorno idempotente, y responde `409` con `code: "RN-53"`.
  - Lo usan las operaciones de cuenta (desactivar, reactivar, reenviar la temporal), las modificaciones y eliminaciones de administradores, estudiantes y profesores, `cambiar-contrasena` y `datos-contacto`. El olvido de contraseña no hace nada en una cuenta `Demo` y responde lo mismo (RN-28).
  - Las respuestas de administrador, estudiante, profesor y perfil incluyen `proteccion`, para que el SPA oculte las acciones bloqueadas.
  - El propietario es el administrador inicial (`AdminSeed:Password`, contraseña definitiva que solo se usa al crearlo). Las cuentas `Demo` las crea `DemoSeedService` con `Demo:Password`, después de los datos de prueba.
- **Logout por sesión en las cuentas `Demo` (RN-52):** el token de acceso lleva el claim `sid` con la `FamilyId` de su refresh token (`ICurrentUser.SessionId`). En una cuenta `Demo`, el logout anula solo esa familia y no regenera el stamp, para no cerrar las sesiones de los demás visitantes; su token de acceso sirve hasta que vence. En las demás cuentas, el logout sigue cerrando todas las sesiones.
- **Topes de correo (RN-54):** `EmailDispatcher` consulta `IEmailQuota` antes de cada envío. `MemoryEmailQuota` (singleton, en memoria) cuenta por día local en total y por destinatario, con `EmailLimits:DailyTotal` (50) y `EmailLimits:DailyPerRecipient` (3), validados al arrancar. Sin cupo, no envía, escribe un `LogWarning` y devuelve `false`, sin `RegistroError`. Un envío fallido consume cupo; uno rechazado por el tope, no.

## 8. Convenciones

### 8.1 Idioma de los nombres
**El dominio del instituto en español y lo técnico en inglés.** Siempre sin tildes ni ñ.

- **En español:**
  - Las entidades y conceptos del instituto: `Curso`, `Matricula`, `Periodo`, `Estudiante`, `Grupo`, `Aula`, `Horario`, `Rol`, `Usuario`, `Cuenta`, `RegistroAuditoria`, `RegistroError`, `DatosPersonales`, `BloqueHorario`, `OfertaAcademica`…, también dentro de un nombre técnico.
  - Las propiedades de las entidades y de los DTO, es decir, las columnas de la BD y el JSON (`Nombre`, `FechaMatricula`, `debeCambiarContrasena`, `fechaRegistro`), aunque estén dentro de una pieza con nombre en inglés.
  - Los enums de dominio y sus valores (`EstadoGrupo.EnCurso`, `MotivoRetiro.CambioGrupo`).
  - Las rutas y sus parámetros, y por eso el nombre de los controllers, del que sale la ruta (`CursosController` → `/api/v1/cursos`).
  - Las carpetas de funcionalidad de Application (`Estudiantes/`, `Matriculas/`, `Auditoria/`…), los ids de módulo y los códigos `RF`/`RN`.
  - Los mensajes al usuario y del log, los comentarios, las descripciones de las pruebas (su `DisplayName`) y los documentos.
- **En inglés:** todo lo demás: clases e interfaces técnicas, métodos, constantes, carpetas técnicas, opciones de configuración y sus claves, y las piezas de ASP.NET y EF (handlers, filtros, transformers, interceptores, extensiones).
- **Combinados:** primero el nombre de dominio, en español, y después la parte técnica, en inglés: `CursoService`, `GrupoDetailResponse`, `EstudianteCreatedResponse`, `GruposGuards`, `HorarioRules`.
- **Verbos en inglés**, también en las acciones del negocio: `List`, `Get`, `Create`, `Update`, `Delete`, `Deactivate`, `Reactivate`, `Enroll`, `Withdraw`, `ChangeGrupo`.
- **Ante la duda, se pregunta** qué nombre o qué idioma le toca a algo, en lugar de elegir.

| Pieza | Ejemplo |
|---|---|
| Entidad y sus propiedades | `Grupo.CuposOcupados`, `Periodo.FechaLimiteRetiro` |
| Método de una entidad | `Grupo.ChangeEstado(EstadoGrupo nuevo)`, `Horario.OverlapsWith(otro)`, `Matricula.Withdraw(...)` |
| Servicio y sus métodos | `MatriculaService.EnrollAsync`, `GrupoService.ListByProfesorAsync` |
| DTO de entrada y de salida | `CreateCursoRequest`, `UpdateCursoRequest`, `EnrollRequest`, `CursoResponse`, `GrupoDetailResponse` |
| Validador | `CreateCursoRequestValidator` |
| Reglas puras | `Domain/Rules/HorarioRules`, `PasswordPolicy` |
| Interfaz técnica e implementación | `ILocalClock` / `LocalClock`, `IErrorRecorder` / `DbErrorRecorder` |
| Opciones y sus claves | `InstituteOptions` → `Institute:TimeZone`; los datos de una entidad, en español: `AdminSeed:Nombre` |
| Controller y acción | `CursosController.Create` (la ruta sale del controller y de la plantilla, no de la acción) |
| Prueba unitaria | `[Fact(DisplayName = "Un traslape parcial se detecta (RN-14)")]` sobre `HorarioTests.OverlapsWith_PartialOverlap_ReturnsTrue`: el nombre, `Metodo_Escenario_Resultado`, en inglés, con los nombres del dominio como en el código (`CanEnroll_SameCurso_Rejects`); el `DisplayName`, una oración en español sin punto final ([COR-04](../correcciones/COR-04-nombres-pruebas.md)) |
| Migración | Nombre descriptivo en español, como un commit: `AgregaRefreshToken` |

Las columnas que ya mezclan idiomas (`TempPasswordExpira`, `TempPasswordMotivo` en `usuario`) se quedan así para no migrar la BD.

### 8.2 Otras convenciones
- Rutas en minúscula y JSON en camelCase (el valor por defecto).
- Un archivo por clase. Pocos comentarios: solo para explicar *por qué* se hace algo.
- Usa Git desde el día uno, con commits pequeños, y añade un `README` con los pasos para levantar el proyecto. En desarrollo, PostgreSQL y smtp4dev se instalan localmente; el `docker-compose.yml` queda como alternativa opcional. El `Dockerfile` es solo para publicar (módulo `despliegue`).

## 9. Orden sugerido de implementación
1. Esqueleto de la solución, `Directory.Build.props`, `.editorconfig`, BD local de desarrollo, smtp4dev y la BD de pruebas `matricula_tests` (la crea la propia suite de integración; ver `tests/Matricula.IntegrationTests/README.md`).
2. Dominio + `AppDbContext` + configuraciones + primera migración.
3. Infraestructura transversal: ProblemDetails, manejo de excepciones, paginación, OpenAPI/Scalar.
4. Auth completo (login, temporales, cambio obligatorio, olvido, seed del admin, correo).
5. Catálogos: cursos, periodos, aulas, profesores, estudiantes (CRUD + desactivar).
6. Grupos + horarios + validación de traslapes (RN-07/08/09).
7. Matrícula, retiro y cambio de grupo + concurrencia.
8. Consultas y listados de la sección 6.
9. Auditoría de cambios (§5.1): captura en `SaveChangesAsync` y consulta para el administrador.
10. Registro de errores (§5.2): captura en el manejador global y en el envío de correos, depuración y consulta para el administrador.
11. Despliegue: CI en GitHub Actions, imagen Docker con migraciones al arrancar y CD a Render con Neon y Brevo (módulo `despliegue`, `README.md` § Despliegue).

