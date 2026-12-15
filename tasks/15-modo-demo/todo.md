# Tareas: modo-demo

Módulo `modo-demo` del [mapa](../../specs/mapa-modulos.md). Spec: [`specs/SPEC-15-modo-demo.md`](../../specs/SPEC-15-modo-demo.md) · Plan: [`plan.md`](plan.md)

**Estado de la lista:** Aprobada (2026-12-14)

Cada tarea termina con:
- `dotnet build` sin warnings.
- `dotnet test tests/Matricula.UnitTests` y `dotnet test tests/Matricula.IntegrationTests` en verde.
- Cada prueba nueva con su `DisplayName`, sus traits y el `<summary>` de su clase, según la lista de verificación de `tests/Matricula.IntegrationTests/README.md`, y sus filas en `tasks/14-pruebas-integracion/cobertura.md`.
- Las peticiones nuevas en `src/Matricula.Api/Matricula.Api.http`.
- Un commit pequeño que cite el módulo y sus reglas (RF-62, RN-52, RN-53 o RN-54).

## Estado

| Tarea | Estado | Código | Unitarias | Integración | Verificación manual | Commit |
|---|---|:---:|:---:|:---:|:---:|:---:|
| T1. Dominio y migración `AgregaProteccionCuenta` | Completada | ✅ | ✅ | ➖ | ✅ | ✅ |
| T2. RN-53 sobre otras cuentas | Completada | ✅ | ➖ | ✅ | ➖ | ✅ |
| T3. RN-53 sobre la propia cuenta y `proteccion` en las respuestas | Completada | ✅ | ➖ | ✅ | ✅ | ✅ |
| T4. Logout por sesión en las cuentas demo (RN-52) | Completada | ✅ | ➖ | ✅ | ➖ | ✅ |
| T5. Propietario con `AdminSeed:Password` y datos de prueba sin `Development` | Completada | ✅ | ➖ | ✅ | ✅ | ✅ |
| T6. Cuentas de demostración (RF-62) | Completada | ✅ | ➖ | ✅ | ✅ | ✅ |
| T7. Topes de correo (RN-54) | Completada | ✅ | ✅ | ✅ | ✅ | ✅ |
| T8. Cierre del módulo | Completada | ✅ | ➖ | ➖ | ✅ | ✅ |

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

### T1. Dominio y migración `AgregaProteccionCuenta`
- Acceptance:
  - Enum `ProteccionCuenta { Ninguna, Propietario, Demo }` en `Domain/Enums`.
  - `Usuario.Proteccion` (con `private set`, `Ninguna` por defecto), `Usuario.Protect(ProteccionCuenta)` y `Usuario.CanBeChangedBy(int? usuarioActualId)`, según el plan.
  - En `UsuarioConfiguration`: conversión a texto, longitud 20 y valor por defecto `'Ninguna'`.
  - La migración `AgregaProteccionCuenta`, aplicada a la BD de desarrollo.
- Verify:
  - `UsuarioProteccionTests`: `CanBeChangedBy` con `Ninguna` (otro id, `null`), `Propietario` (el propio id, otro id, `null`) y `Demo` (el propio id, otro id, `null`).
  - El script de la migración (`dotnet ef migrations script`) solo agrega la columna `proteccion` con su valor por defecto.
  - En la BD de desarrollo, las cuentas existentes quedan con `Ninguna`.
- Files: `src/Matricula.Domain/Enums/ProteccionCuenta.cs`, `src/Matricula.Domain/Entities/Usuario.cs`, `src/Matricula.Infrastructure/Persistence/Configurations/UsuarioConfiguration.cs`, la migración, `tests/Matricula.UnitTests/Domain/UsuarioProteccionTests.cs`.

### T2. RN-53 sobre otras cuentas
- Acceptance:
  - `CuentaGuards.EnsureCanBeChanged(this Usuario, ICurrentUser)`, que lanza `409 RN-53` con un mensaje para `Demo` y otro para `Propietario`.
  - `UsuarioService` recibe `ICurrentUser`. Aplica la guarda, antes de cualquier otra verificación, en `DeactivateAsync`, `ReactivateAsync` y `ResendTemporaryPasswordAsync`.
  - La guarda también se aplica en `AdministradorService.UpdateAsync`, `EstudianteService.UpdateAsync` y `DeleteAsync`, y `ProfesorService.UpdateAsync` y `DeleteAsync`.
  - `TestDataBuilder` acepta `proteccion` al crear administradores, estudiantes y profesores.
- Verify, con `Cuentas/ProteccionCuentaTests`. Una prueba por ruta, contra una cuenta `Demo` y contra el propietario desde otro administrador:
  - `POST /usuarios/{id}/desactivar`, `…/reactivar` y `…/reenviar-temporal`.
  - `POST /estudiantes/{id}/desactivar` y `/profesores/{id}/desactivar`, que pasan por `UsuarioService`.
  - `PUT /administradores/{id}`, `PUT /estudiantes/{id}` y `PUT /profesores/{id}`.
  - `DELETE /estudiantes/{id}` y `DELETE /profesores/{id}` (solo `Demo`).
  - En cada caso, `409 RN-53` y la cuenta sin cambios en la BD (`Db`). En el reenvío, además, ningún correo en `Email`.
  - El propietario sobre sí mismo: `PUT /administradores/{suId}` con un correo nuevo responde `200`.
  - Una cuenta `Ninguna` sigue funcionando igual: las pruebas existentes en verde.
- Files: `src/Matricula.Application/Cuentas/CuentaGuards.cs`, `UsuarioService.cs`, `AdministradorService.cs`, `EstudianteService.cs`, `ProfesorService.cs`, `tests/…/Infrastructure/TestDataBuilder.cs`, `tests/…/Cuentas/ProteccionCuentaTests.cs`, `cobertura.md`.

### T3. RN-53 sobre la propia cuenta y `proteccion` en las respuestas
- Acceptance:
  - `AuthService.ChangePasswordAsync`: `409 RN-53` en una cuenta `Demo`.
  - `AuthService.ForgotPasswordAsync`: no hace nada en una cuenta `Demo` y responde el mensaje de siempre.
  - `EstudianteService.UpdateContactoAsync`: `409 RN-53` en una cuenta `Demo`.
  - `Proteccion` en `AdministradorResponse`, `EstudianteResponse`, `ProfesorResponse` y `ProfileResponse`, y en sus proyecciones.
- Verify:
  - `ProteccionCuentaTests`:
    - `POST /auth/cambiar-contrasena` con una cuenta `Demo` responde `409 RN-53`, y su contraseña sigue funcionando;
    - el propietario cambia la suya con `200`;
    - `POST /auth/olvido-contrasena` con el correo de una cuenta `Demo` responde `200` con el mensaje de siempre, sin correo y sin temporal en la cuenta;
    - `PUT /me/datos-contacto` con el estudiante demo responde `409 RN-53`.
  - `GetProfileTests`, `GetAdministradorTests`, `ListEstudiantesTests` y `GetProfesorTests` (o las que correspondan): `proteccion` sale como `"Ninguna"`, `"Propietario"` o `"Demo"`.
  - Manual: el OpenAPI (`/openapi/v1.json`) declara `proteccion` con sus tres valores en los cuatro esquemas.
- Files: `AuthService.cs`, `EstudianteService.cs`, los cuatro `…Response.cs` y sus proyecciones, `ProteccionCuentaTests.cs`, las pruebas de respuesta que se amplíen y `cobertura.md`.

### T4. Logout por sesión en las cuentas demo (RN-52)
- Acceptance:
  - `TokenData.SessionId`, el claim `sid` en `JwtTokenGenerator` y `TokenClaims`, y `ICurrentUser.SessionId` leído en `CurrentUser`.
  - `StartSession` devuelve la `FamilyId`. Login, cambio obligatorio, cambiar contraseña y refresh emiten el token con su `sid`. El login con temporal sale sin `sid`.
  - `LogoutAsync`: en una cuenta `Demo`, `RevokeFamilyAsync(sid)` sin `EndSessions`. En las demás, sin cambios.
- Verify, con `Auth/LogoutDemoTests`:
  - Dos logins de la misma cuenta `Demo` (A y B). Tras el logout de A, el refresh de A responde `401 RF-60`, el refresh de B responde `200` y el token de acceso de B sigue funcionando en `GET /me`.
  - La misma secuencia con una cuenta normal: los dos refresh responden `401 RF-60`, como hoy (`LogoutTests` existente en verde).
  - El token de acceso emitido por el login y por el refresh trae `sid` igual a la familia guardada en `refresh_token`.
- Files: `TokenData.cs`, `JwtTokenGenerator.cs`, `TokenClaims.cs`, `ICurrentUser.cs`, `CurrentUser.cs`, `AuthService.cs`, `tests/…/Auth/LogoutDemoTests.cs`, `cobertura.md`.

### T5. Propietario con `AdminSeed:Password` y datos de prueba sin `Development`
- Acceptance:
  - `AdminSeedOptions.Password` reemplaza a `TemporaryPassword`, con el mensaje de error que nombra `AdminSeed:Password` y `AdminSeed__Password`.
  - `AdminSeedService`:
    - crea el inicial con la contraseña definitiva y `Propietario`;
    - en una BD que ya existe, marca al propietario si falta y le asigna la contraseña si no tiene una definitiva;
    - se elimina `RenewTemporaryPasswordIfNoPasswordAsync` y sus logs.
  - `TestDataSeedService`:
    - sin el parámetro `esDesarrollo` ni `LogNotDevelopment`;
    - busca al propietario por `Proteccion`;
    - no le cambia la contraseña.
  - `SeedExtensions` y `Program.cs` actualizados.
  - `MatriculaApiFactory` usa `AdminSeed:Password`.
- Verify:
  - `Seed/AdminSeedTests`, ejecutando el servicio desde un scope sobre la BD vacía:
    - sin administradores, crea uno con `proteccion = Propietario` que entra con `AdminSeed:Password` sin cambio obligatorio (`debeCambiarContrasena: false`);
    - con un administrador sin creador y sin marca, lo marca;
    - con un propietario ya marcado, no cambia nada (ningún registro de auditoría nuevo).
  - `Seed/TestDataSeedTests` (o manual, si es muy lenta): con el flag activo en el entorno `Testing`, siembra datos, y el propietario conserva su contraseña.
  - Manual, con la BD de desarrollo recreada y `TestData:Enabled` en los user-secrets:
    - el propietario entra con `AdminSeed:Password`;
    - un estudiante de prueba entra con `TestData:Password`;
    - con `ASPNETCORE_ENVIRONMENT=Production`, la siembra también corre.
  - Aviso al usuario: renombrar `AdminSeed:TemporaryPassword` a `AdminSeed:Password` en sus user-secrets.
- Files: `AdminSeedOptions.cs`, `AdminSeedService.cs`, `TestDataSeedService.cs`, `SeedExtensions.cs`, `Program.cs`, `MatriculaApiFactory.cs`, `tests/…/Seed/AdminSeedTests.cs`, `cobertura.md`.

### T6. Cuentas de demostración (RF-62)
- Acceptance:
  - `DemoOptions` y `DemoPersonaOptions` (sección `Demo`), con valores por defecto en `appsettings.json` salvo `Password`.
  - `DemoSeedService`:
    - crea, actualiza la contraseña o salta cada cuenta, según el plan, con `Protect(Demo)` y `CreadoPorId` = propietario;
    - no arranca si `Enabled` y falta `Password` o no cumple RN-26.
  - `SeedExtensions.SeedDemoAsync`, el registro en `AddInfrastructure()` y el orden en `Program.cs`: inicial → datos de prueba → demo.
  - La factory define `Demo:Password` y deja `Demo:Enabled = false`.
- Verify:
  - `Seed/DemoSeedTests`, ejecutando el servicio desde un scope con opciones propias:
    - crea las tres cuentas con su persona y `proteccion = Demo`, y cada una entra con `Demo:Password`;
    - una segunda ejecución no crea ni cambia nada;
    - con otra `Password`, la siguiente ejecución la actualiza y la nueva entra;
    - un correo demo ya usado por una cuenta normal no se toca;
    - con `Enabled = false`, no hace nada.
  - Manual, con la BD recreada y `TestData:Enabled` y `Demo:Enabled` activos:
    - quedan los datos de prueba (la siembra no se saltó) y las tres cuentas demo;
    - el SPA o Scalar entra con cada una;
    - `GET /auditoria` muestra su creación con autor Sistema.
  - Sin `Demo:Password` y con `Demo:Enabled`, la API no arranca y el mensaje dice qué definir.
- Files: `DemoOptions.cs`, `DemoPersonaOptions.cs`, `DemoSeedService.cs`, `SeedExtensions.cs`, `Infrastructure/DependencyInjection.cs`, `Program.cs`, `appsettings.json`, `MatriculaApiFactory.cs`, `tests/…/Seed/DemoSeedTests.cs`, `cobertura.md`.

### T7. Topes de correo (RN-54)
- Acceptance:
  - `IEmailQuota` en Application/Abstractions.
  - `MemoryEmailQuota` (singleton, con `Reset()`) y `EmailLimitOptions` con validación al arrancar, en `Infrastructure/Email`.
  - `EmailDispatcher` consulta la cuota antes de enviar. Si se agotó, escribe un `LogWarning` y devuelve `false`, sin crear un `RegistroError`.
  - `EmailLimits` en `appsettings.json` con 50 y 3.
  - La factory pone topes altos y reinicia la cuota en `ResetAsync`.
- Verify:
  - `MemoryEmailQuotaTests` (unitarias, con un `ILocalClock` falso):
    - el tope total;
    - el tope por destinatario, sin distinguir mayúsculas;
    - el reinicio al cambiar el día.
  - `Correo/EmailQuotaTests`, con `WithWebHostBuilder` y topes de 3 y 2:
    - el tercer reenvío al mismo destinatario no llega a `Email` y responde `correoEnviado: false`;
    - el cuarto correo del día, a otro destinatario, tampoco llega;
    - no hay registros nuevos en `registro_error`;
    - tras `Clock.Advance` al día siguiente, vuelve a enviar.
  - Manual: con `EmailLimits__DailyTotal=1` como variable de entorno, el segundo correo no llega a smtp4dev y el log muestra el aviso. Con `EmailLimits__DailyTotal=0`, la API no arranca.
- Files: `IEmailQuota.cs`, `MemoryEmailQuota.cs`, `EmailLimitOptions.cs`, `Infrastructure/DependencyInjection.cs`, `EmailDispatcher.cs`, `appsettings.json`, `MatriculaApiFactory.cs`, `tests/Matricula.UnitTests/…/MemoryEmailQuotaTests.cs`, `tests/…/Correo/EmailQuotaTests.cs`, `cobertura.md`.

### T8. Cierre del módulo
- Acceptance:
  - `docs/requerimientos.md`:
    - RF-62 en §3.3;
    - RN-53 y RN-54 en §4.1, y el ajuste de RN-52;
    - el dato *Protección* en §5.1;
    - RF-04, §2.1 y §7 *Datos iniciales* con la contraseña definitiva del administrador inicial;
    - una línea en §7 sobre los topes de correo y las cuentas de demostración.
  - `docs/arquitectura.md` §7: la protección de cuentas y el logout por sesión.
  - `README.md`:
    - las claves `AdminSeed:Password`, `Demo:*`, `EmailLimits:*` y sus variables de entorno;
    - el aviso del cambio de nombre de `AdminSeed:TemporaryPassword`;
    - los datos de prueba fuera de `Development`.
  - `AGENTS.md`:
    - los rangos RF-01..RF-62 y RN-01..RN-54;
    - la línea de datos de prueba;
    - la excepción de `RegistroErrorSeeder`.
  - `specs/SPEC-10-datos-prueba.md` y `specs/SPEC-02-acceso.md`: una línea en el historial que remite a este módulo.
  - `specs/mapa-modulos.md`: la decisión nueva, el ajuste de la decisión 13 y el estado del módulo.
  - La spec con su historial y avance, y esta lista con todas las columnas.
- Verify:
  - Las dos suites en verde.
  - Con la BD de desarrollo recreada, los 9 criterios de éxito de la spec.
  - Aviso al usuario: el SPA necesita su spec (credenciales demo en el login y botones según `proteccion`).
- Files: `docs/requerimientos.md`, `docs/arquitectura.md`, `README.md`, `AGENTS.md`, `specs/SPEC-02-acceso.md`, `specs/SPEC-10-datos-prueba.md`, `specs/mapa-modulos.md`, `specs/SPEC-15-modo-demo.md`, este `todo.md`.
