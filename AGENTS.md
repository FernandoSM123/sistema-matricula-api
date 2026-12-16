# AGENTS.md — API Sistema de Matrícula

API REST en .NET 10 + EF Core 10 + PostgreSQL para la matrícula de un instituto de cursos.

## Fuentes de verdad
- **Qué construir:** `docs/requerimientos.md` (RF-01..RF-62, reglas RN-01..RN-54).
- **Cómo construirlo:** `docs/arquitectura.md` (stack, capas, convenciones REST, EF Core, seguridad, orden de implementación).
- **Mapa de módulos:** `specs/mapa-modulos.md` (ids, dependencias, orden y decisiones aprobadas).
- **Specs por módulo:** `specs/SPEC-<nn>-<modulo>.md` · **Plan y tareas por módulo:** `tasks/<nn>-<modulo>/plan.md`, `tasks/<nn>-<modulo>/todo.md`. `<nn>` es el número de dos cifras del módulo en el orden de construcción de `specs/mapa-modulos.md` (empieza en 01 `fundacion`); un módulo nuevo toma el siguiente.
- **Correcciones posteriores al cierre de los módulos:** `correcciones/COR-<nn>-<tema>.md`, con su índice en `correcciones/README.md`.

Si algo de una spec contradice estos documentos, detente y pregunta; no elijas por tu cuenta.

## Comandos
```bash
smtp4dev --smtpport=2525 --urls=http://localhost:5080   # correos de desarrollo (dotnet tool)
dotnet build                         # warnings = errores
dotnet test tests/Matricula.UnitTests          # unitarias: reglas puras del dominio, sin BD
dotnet test tests/Matricula.IntegrationTests   # integración: PostgreSQL local; recrea matricula_tests en cada corrida (~3 min)
# Otra BD de pruebas: variable ConnectionStrings__MatriculaTests (o ConnectionStrings:MatriculaTests en user-secrets); su nombre debe terminar en _tests
dotnet run --project src/Matricula.Api   # Scalar: http://localhost:5022/scalar
dotnet ef migrations add <Nombre> --project src/Matricula.Infrastructure --startup-project src/Matricula.Api --output-dir Persistence/Migrations

# Reiniciar la BD de desarrollo `matricula` (borra todo); al arrancar, siembra el admin y, con el flag, los datos de prueba
dotnet ef database drop --force --project src/Matricula.Infrastructure --startup-project src/Matricula.Api
dotnet ef database update --project src/Matricula.Infrastructure --startup-project src/Matricula.Api
```

Datos de prueba (en cualquier entorno): `TestData:Enabled` y `TestData:Password` en user-secrets o variables de entorno; solo siembran sobre una BD sin datos de negocio. Detalle en `README.md` y `specs/SPEC-10-datos-prueba.md`. Modo demo: `AdminSeed:Password` (propietario), `Demo:Enabled` y `Demo:Password` (cuentas de demostración) y `EmailLimits:*` (topes de correo); detalle en `README.md` y `specs/SPEC-15-modo-demo.md`.

Entorno: PostgreSQL y smtp4dev instalados localmente; **no se usa Docker** (el `docker-compose.yml` es solo una alternativa opcional, y el `Dockerfile` solo construye la imagen que se publica en Render).

CI/CD (`.github/workflows/ci.yml`, `specs/SPEC-16-despliegue.md`): en cada pull request hacia `main` corre lo mismo que `dotnet build` y las dos suites (en Linux, `-c Release`) y prueba la imagen Docker; al mezclar a `main`, despliega en Render. Detalle en `README.md` § Despliegue.

## Estructura
`src/Matricula.Domain` → entidades, enums, reglas puras · `src/Matricula.Application` → servicios por funcionalidad, DTOs, validadores · `src/Matricula.Infrastructure` → EF Core, correo, seed (`Seed/`: administrador inicial; `Seed/TestData/`: datos de prueba con Bogus) · `src/Matricula.Api` → controllers, middleware. Dependencias: `Api → Application → Domain`, `Infrastructure → Application`.

## Límites
**Siempre**
- Seguir `docs/arquitectura.md`.
- Nombres (§8.1 de la arquitectura), siempre sin tildes ni ñ:
  - En español, el dominio del instituto: entidades y sus propiedades (columnas y JSON), enums y sus valores, rutas, controllers (dan la ruta), carpetas de funcionalidad, mensajes, comentarios y descripciones de las pruebas.
  - En inglés, todo lo demás: clases técnicas, métodos, constantes, carpetas técnicas, opciones y sus claves.
  - Combinados, primero el dominio y después lo técnico (`CursoService`, `GrupoDetailResponse`, `CreateCursoRequest`); verbos en inglés (`EnrollAsync`, `ChangeGrupoAsync`).
  - Pruebas: el método en inglés, `Metodo_Escenario_Resultado` (`Rotate_AlreadyRotatedToken_Throws`), y su descripción en español en el `DisplayName` del `[Fact]` o `[Theory]` (COR-04).
- DTOs de entrada/salida; las entidades nunca salen de Application.
- Errores como `ProblemDetails` con `code` de la regla (`"RN-05"`); `BusinessRuleException` → 409.
- `async` + `CancellationToken` de punta a punta; `TimeProvider` en lugar de `DateTime.Now`; `ILocalClock.Today()` para la fecha de hoy (zona de `Institute:TimeZone`), nunca la fecha UTC.
- Tests, en dos suites:
  - `tests/Matricula.UnitTests`: las reglas puras del dominio, sin BD.
- `main` está protegida: los cambios llegan por pull request, con los checks `build-test` y `docker` en verde. Una mezcla a `main` se despliega sola en la API publicada.
  - `tests/Matricula.IntegrationTests`: los endpoints por HTTP con `WebApplicationFactory` sobre PostgreSQL real (`matricula_tests`), con correo y reloj falsos. Cada endpoint nuevo o regla nueva se agrega a la matriz `tasks/14-pruebas-integracion/cobertura.md` y a su clase de prueba, siguiendo la lista de verificación de `tests/Matricula.IntegrationTests/README.md`.
- `dotnet build` sin warnings y las dos suites en verde antes de dar una tarea por terminada.

**Preguntar antes**
- Añadir paquetes NuGet o servicios nuevos.
- Cambiar el esquema de BD fuera de lo que define una spec aprobada.
- Cambiar una regla de negocio o interpretar un requerimiento ambiguo.
- El nombre o el idioma de algo, cuando la regla de nombres no lo deja claro.

**Nunca**
- Exponer entidades en controllers ni usar `DbContext` desde controllers.
- `EnsureCreated`, eliminación en cascada, filtros globales de "Activo", proveedor InMemory o SQLite en tests.
- Apuntar las pruebas a la BD de desarrollo `matricula`, ni agregar dependencias que requieran Docker (Testcontainers).
- MediatR, AutoMapper, repositorios genéricos o Clean Architecture/DDD completos.
- Escribir con `ExecuteUpdate`, `ExecuteDelete`, SQL manual o el `SaveChanges` síncrono: se saltan la auditoría (RN-42). Toda escritura pasa por el change tracker y `SaveChangesAsync`. **Única excepción:** `ExecuteDeleteAsync` en `ErrorLogPurgeService`, para depurar `registro_error` (RN-49), que no se audita. No se extiende a ninguna otra tabla ni operación. **En las pruebas**, el `TRUNCATE` de `tests/Matricula.IntegrationTests/Infrastructure/TestDatabase.cs` vacía la BD de pruebas antes de cada prueba; es el único SQL manual del repositorio y no se usa fuera de esa clase.
- Registrar la auditoría a mano desde un servicio, o modificar o eliminar registros de auditoría (RN-43): la captura es automática en `AppDbContext.SaveChangesAsync`.
- Guardar en el registro de errores el body, los headers (en especial `Authorization`) o el query string de una petición (RN-47); registrar errores con el `AppDbContext` de la petición, en lugar de uno de un scope aparte; o dejar que una excepción del registro o de la depuración llegue al usuario o detenga la API (RN-48). Los errores se registran solo con `IErrorRecorder`, desde `GlobalExceptionHandler` y `EmailDispatcher`; la única excepción son los errores de prueba de la siembra (`RegistroErrorSeeder`, solo en la siembra de datos de prueba, COR-07).
- Guardar o registrar en logs contraseñas o temporales; poner secretos en `appsettings*.json` (usar user-secrets). Los secretos de producción viven solo en las variables de entorno de Render y en los secretos de GitHub: el repositorio es público.

## Flujo de trabajo
Usar la skill **spec-driven-development**: mapa de capacidades → `specs/SPEC-<nn>-<modulo>.md` → `tasks/<nn>-<modulo>/plan.md` → `tasks/<nn>-<modulo>/todo.md` → implementación tarea por tarea, con aprobación en cada fase. Commits pequeños que citen RF/RN cuando aplique.

**Estados (mantenerlos al día):**
- Cada spec lleva en su cabecera su estado, el de su plan y sus tareas, el avance y un historial de cambios.
- Cada `todo.md` lleva una tabla con el estado de cada tarea (Pendiente, En progreso, Implementada, Bloqueada o Completada) y columnas de código, pruebas unitarias, verificación manual y commit.
- `specs/mapa-modulos.md` resume el estado de todos los módulos.
- Al empezar o terminar una tarea, se actualizan los tres. Las leyendas de los estados están en el mapa y en cada `todo.md`.
