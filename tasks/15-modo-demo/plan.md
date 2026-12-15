# Plan: modo-demo

Módulo `modo-demo` del [mapa](../../specs/mapa-modulos.md). Spec: [`specs/SPEC-15-modo-demo.md`](../../specs/SPEC-15-modo-demo.md) · Tareas: [`todo.md`](todo.md)

**Estado del plan:** Aprobado (2026-12-14)

## Enfoque

Se construye de adentro hacia afuera, con una pieza verificable en cada paso:
1. **El dato y la regla pura.** La columna `usuario.proteccion` y `Usuario.CanBeChangedBy`, con sus pruebas unitarias. Todo lo demás depende de esto.
2. **Las guardas de RN-53.** Se prueban con cuentas protegidas que prepara `TestDataBuilder`, sin esperar a las siembras. Van en dos tareas: las acciones de un administrador sobre otra cuenta, y las acciones de la propia cuenta junto con el campo `proteccion` en las respuestas.
3. **El logout por sesión** de las cuentas `Demo`, que necesita el claim `sid`.
4. **Las siembras:** primero el propietario y los datos de prueba, que cambian el comportamiento actual, y después las cuentas de demostración, que son nuevas.
5. **Los topes de correo**, independientes del resto.
6. **El cierre:** documentos, mapa y verificación completa.

Cada tarea termina con:
- `dotnet build` sin warnings;
- las dos suites en verde;
- sus pruebas de integración nuevas y sus filas en `tasks/14-pruebas-integracion/cobertura.md`;
- las peticiones nuevas en `Matricula.Api.http`;
- un commit que cite RF-62, RN-52, RN-53 o RN-54, según corresponda.

Hay una sola migración (`AgregaProteccionCuenta`) y ningún paquete nuevo.

## Componentes y orden

| # | Componente | Depende de | Notas |
|---|---|---|---|
| 1 | **Dominio y esquema:** `ProteccionCuenta`, `Usuario.Proteccion`, `Protect`, `CanBeChangedBy`, configuración EF y migración | — | Pruebas unitarias |
| 2 | **RN-53 sobre otras cuentas:** `CuentaGuards`, `UsuarioService`, `AdministradorService`, `EstudianteService` y `ProfesorService` | 1 | `409 RN-53` |
| 3 | **RN-53 sobre la propia cuenta y `proteccion` en las respuestas:** `ChangePassword`, `ForgotPassword`, `UpdateContacto`, DTOs y proyecciones | 1, 2 | |
| 4 | **Logout por sesión (RN-52):** claim `sid`, `ICurrentUser.SessionId`, `LogoutAsync` | 1 | |
| 5 | **Propietario y datos de prueba:** `AdminSeed:Password`, marca `Propietario`, `TestData` sin `Development` | 1 | Cambia el comportamiento actual |
| 6 | **Cuentas de demostración (RF-62):** `DemoOptions`, `DemoSeedService`, orden de las siembras | 1, 5 | |
| 7 | **Topes de correo (RN-54):** `IEmailQuota`, `MemoryEmailQuota`, `EmailLimitOptions`, `EmailDispatcher` | — | Pruebas unitarias e integración |
| 8 | **Cierre:** requerimientos, arquitectura, README, `AGENTS.md`, mapa, SPEC-10, verificación completa | 1–7 | |

Las tareas 4, 5 y 7 no dependen entre sí, pero se hacen en orden, una por commit.

## Decisiones de implementación

### Dominio (T1)
- `ProteccionCuenta { Ninguna, Propietario, Demo }` va en `Domain/Enums`. Es un enum de dominio y se nombra en español (decisión 3 de la spec).
- `Usuario.Proteccion { get; private set; } = ProteccionCuenta.Ninguna`, y `Usuario.Protect(ProteccionCuenta proteccion)`, que solo llaman las siembras. No hay método para quitar la protección.
- `Usuario.CanBeChangedBy(int? usuarioActualId)`, como en el Code Style de la spec.
- En `UsuarioConfiguration`: `HasConversion<string>()`, `HasMaxLength(20)` y valor por defecto `'Ninguna'` en la columna, para que la migración rellene las filas existentes.
- La auditoría ya excluye `PasswordHash`. `Proteccion` **sí** se audita: su asignación por las siembras queda registrada con autor Sistema.

### Guardas RN-53 (T2, T3)
- `Application/Cuentas/CuentaGuards.EnsureCanBeChanged(this Usuario, ICurrentUser)` lanza `BusinessRuleException("RN-53", …)` con un mensaje distinto para `Demo` y para `Propietario`.
- **La guarda va antes de cualquier otra verificación**, incluido el "ya está inactiva, no hago nada" de `DeactivateAsync`, para que el `409` no dependa del estado de la cuenta.
- `UsuarioService` recibe `ICurrentUser`, que hoy no recibe. `DeactivateAsync`, `ReactivateAsync` y `ResendTemporaryPasswordAsync` llaman a la guarda después de cargar la cuenta.
- `estudiantes` y `profesores` ya delegan la desactivación y la reactivación en `UsuarioService` (RN-38), así que quedan cubiertos sin repetir la guarda. Sus `UpdateAsync` y `DeleteAsync` cargan la persona con `Include(Usuario)` y llaman a la guarda.
- `AdministradorService.UpdateAsync`: guarda antes de `ChangeCorreoAsync`.
- **Propia cuenta (T3):**
  - `ChangePasswordAsync`: si la cuenta es `Demo`, `409 RN-53` antes de verificar la contraseña actual. El propietario sí puede cambiarla (decisión 4 de la spec).
  - `ForgotPasswordAsync`: la condición pasa a `usuario is { Activo: true } && usuario.Proteccion != ProteccionCuenta.Demo`. La respuesta no cambia (RN-28).
  - `UpdateContactoAsync`: carga el estudiante con su `Usuario` y aplica la guarda. Para una cuenta `Demo` responde `409`; para cualquier otra, la guarda no aplica, porque el estudiante se edita a sí mismo.
- **Respuestas (T3):** la propiedad `Proteccion` (`ProteccionCuenta`) se agrega a `AdministradorResponse`, `EstudianteResponse`, `ProfesorResponse` y `ProfileResponse`, leída en las proyecciones como `x.Usuario.Proteccion`. Sale como texto por `JsonStringEnumConverter`. Las respuestas `…CreatedResponse` no cambian, porque una cuenta recién creada nunca está protegida.

### Logout por sesión (T4)
- `TokenData` agrega `Guid? SessionId`. `JwtTokenGenerator` emite el claim `sid` cuando no es `null`, con el nombre en `TokenClaims.SessionId = "sid"`. `CurrentUser` lo lee como `Guid?` en `ICurrentUser.SessionId`.
- `StartSession` devuelve también la `FamilyId`, que se pasa a `IssueTokensAsync`. `RefreshAsync` pasa la `FamilyId` del token rotado. El login con una temporal sigue sin refresh token y, por lo tanto, sin `sid`.
- `LogoutAsync`:
  - Si la cuenta es `Demo`, reutiliza `RevokeFamilyAsync(sessionId, ahora, ct)` y no llama a `EndSessions()`. Sin `sid` (un token emitido antes de este cambio), no anula nada y responde `204` igual: el token vence en 15 minutos.
  - Para cualquier otra cuenta, sigue igual.

### Siembras (T5, T6)
- **`AdminSeedOptions.Password`** reemplaza a `TemporaryPassword`.
  - Si no hay ningún administrador, crea el inicial con `SetPassword` y `Protect(Propietario)`.
  - Si ya hay administradores y ninguno es `Propietario`, marca al primero (por `Id`) con `CreadoPorId == null` y `Proteccion == Ninguna`. Si además no tiene contraseña definitiva (una BD de antes del cambio, con la temporal pendiente), le asigna la de `AdminSeed:Password`, como hacía la renovación de la temporal que se elimina.
- **`TestDataSeedService`:**
  - `RunAsync(CancellationToken)` deja de recibir `esDesarrollo`, y se borra `LogNotDevelopment`.
  - El propietario se busca con `SingleAsync(u => u.Proteccion == ProteccionCuenta.Propietario)` solo para usarlo como `CreadoPorId`. Ya no se le llama a `SetPassword`.
  - `SeedExtensions.SeedTestDataAsync` y `Program.cs` pierden el argumento del entorno.
- **`DemoOptions`** (sección `Demo`): `Enabled` (`false` por defecto), `Password` y tres bloques `DemoPersonaOptions` (`Correo`, `Cedula`, `Nombre`, `Apellidos`, `Telefono`): `Administrador`, `Profesor` y `Estudiante`, con valores por defecto `admin.demo@demo.local`, `profesor.demo@demo.local` y `estudiante.demo@demo.local`.
  - Las cédulas por defecto no deben coincidir con el formato que genera `PersonGenerator`, para que no choquen con los datos de prueba. Se confirma al implementar.
  - `Password` se valida contra la política de RN-26 al arrancar. Si no la cumple o falta con `Enabled = true`, la API no arranca y el mensaje dice qué clave definir.
- **`DemoSeedService.RunAsync`:** por cada persona:
  - si no existe ninguna cuenta con ese correo, crea la cuenta (`OrigenRegistro.Administrador`, `CreadoPorId` = propietario, contraseña definitiva, `Protect(Demo)`) y su persona;
  - si existe con `Demo` y `hasher.Verify` falla contra `Demo:Password`, llama a `SetPassword`;
  - si existe con otra protección, escribe un `LogWarning` y la salta.

  Todo se guarda con un solo `SaveChangesAsync`, así que la auditoría lo registra con autor Sistema.
- **Orden en `Program.cs`:** `SeedInitialAdministradorAsync` → `SeedTestDataAsync` → `SeedDemoAsync`.

### Topes de correo (T7)
- `IEmailQuota.TryConsume(string destinatario)` va en `Application/Abstractions`.
- `MemoryEmailQuota` va en `Infrastructure/Email`, como singleton.
  - Guarda el día actual (`ILocalClock.Today()`), el total y un `Dictionary<string, int>` por destinatario en mayúsculas sin espacios, todo bajo un `lock`. Al cambiar el día, reinicia los contadores.
  - Tiene un `Reset()` público, que usan las pruebas.
- `EmailLimitOptions` (sección `EmailLimits`): `DailyTotal = 50` y `DailyPerRecipient = 3`, validadas al arrancar con `ValidateOnStart`.
- `EmailDispatcher.SendAsync` llama a `TryConsume` antes del `try`. Si devuelve `false`, escribe un `LogWarning` "Tope de correos alcanzado: no se envió el correo de {Tipo} a {Destinatario}" y devuelve `false`, sin llamar a `IErrorRecorder`.
- Un intento que el servidor rechaza también consume cupo. Así, un servidor caído no permite reintentos sin límite.

### Pruebas
- **`TestDataBuilder`:** las creaciones de administrador, estudiante y profesor aceptan `proteccion` (por defecto `Ninguna`) y llaman a `Protect`.
- **`MatriculaApiFactory`:**
  - pasa a usar `AdminSeed:Password`;
  - define `Demo:Password`, con `Demo:Enabled = false` al arrancar;
  - pone topes altos (`EmailLimits:DailyTotal = 100000`, `DailyPerRecipient = 100000`);
  - en `ResetAsync`, reinicia la cuota.
- **Las siembras se prueban llamando al servicio desde un scope**, después del `TRUNCATE`, porque la siembra de arranque ocurre una sola vez por corrida y el `TRUNCATE` la borra. Se usa `ActivatorUtilities.CreateInstance<DemoSeedService>(scope.ServiceProvider, Options.Create(…))` para pasar las opciones de cada caso.
- **Los topes bajos** se prueban con `Factory.WithWebHostBuilder(b => b.UseSetting("EmailLimits:DailyTotal", "3"))`. Es otro host sobre la misma BD de pruebas, con su propia cuota.
- **Clases nuevas:**
  - `Cuentas/ProteccionCuentaTests` (RN-53, una fila por operación);
  - `Auth/LogoutDemoTests` (RN-52);
  - `Seed/AdminSeedTests`, `Seed/DemoSeedTests` y `Seed/TestDataSeedTests` (si la siembra de datos de prueba no es demasiado lenta para la suite; si lo es, se verifica a mano y se anota);
  - `Correo/EmailQuotaTests` (RN-54).
- **Unitarias:** `UsuarioProteccionTests` y `MemoryEmailQuotaTests` (el proyecto de unitarias ya referencia Infrastructure).

## Riesgos y mitigación

| Riesgo | Mitigación |
|---|---|
| Queda una ruta sin guarda (por ejemplo, desactivar un profesor por `/profesores/{id}/desactivar`) | La guarda vive en `UsuarioService`, por donde pasan las tres rutas de desactivación. `ProteccionCuentaTests` tiene una fila por cada ruta de la tabla de la spec, no por servicio |
| Las pruebas existentes que entran como administrador inicial con la temporal | Ninguna depende de él: `TestAuth` crea sus propias cuentas con `Data`, y el `TRUNCATE` borra al inicial. Solo cambia la clave en la factory. Se confirma corriendo la suite en T5 |
| Las cuentas demo hacen que la siembra de datos de prueba no corra | El orden de las siembras (T6) y una verificación manual con la BD recreada y los dos flags activos |
| Las cédulas demo chocan con las generadas por los datos de prueba | Cédulas por defecto fuera del formato de `PersonGenerator`. Si el índice único falla, la API no arranca y el mensaje lo dice |
| La cuota se comparte entre pruebas y una prueba deja el contador lleno | `Factory.ResetAsync` la reinicia, y los topes de la factory son altos |
| Un `LogoutAsync` de una cuenta `Demo` sin `sid` deja la sesión viva | Solo pasa con tokens emitidos antes de T4, que vencen en 15 minutos. Se documenta en el comentario del método |
| La BD de desarrollo del usuario tiene `AdminSeed:TemporaryPassword` en los user-secrets | Sin la clave nueva, la API no arranca solo si no hay administradores. El README avisa del cambio de nombre, y se le recuerda al usuario al cerrar T5 |

## Puntos de verificación

- **Después de T1:** la migración solo agrega `usuario.proteccion`, con `Ninguna` en las filas existentes de la BD de desarrollo.
- **Después de T3:** toda la tabla del punto 1 de la spec en `ProteccionCuentaTests`.
- **Después de T4:** dos sesiones de una cuenta `Demo` son independientes al cerrar sesión, y las de una cuenta normal no.
- **Después de T6:** con la BD de desarrollo recreada y `TestData:Enabled` y `Demo:Enabled` activos, quedan el propietario, los datos de prueba y las tres cuentas demo, y se puede entrar con cada contraseña.
- **Después de T8:** los 9 criterios de éxito de la spec.

## Fuera de este plan

- Los cambios del SPA (mostrar las credenciales demo y ocultar botones según `proteccion`). Van en una spec del SPA.
- El despliegue: hosting, variables de entorno del servidor, dominio y SPF/DKIM del proveedor de correo.
