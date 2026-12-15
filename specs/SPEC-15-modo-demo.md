# Spec: modo-demo

Módulo `modo-demo` del [mapa de módulos](mapa-modulos.md): preparar la API para publicarla en internet como demostración. Hay cuentas fijas que cualquiera puede usar para probar el sistema, la cuenta del propietario está protegida contra otros administradores y los correos salientes tienen un tope. Depende de `acceso` (cuentas, login, logout, correo), `estudiantes`, `profesores` y `sesiones` (logout por sesión).

| Estado | Plan | Tareas | Avance |
|---|---|---|---|
| **Aprobada** | [Aprobado](../tasks/15-modo-demo/plan.md) | [Aprobadas](../tasks/15-modo-demo/todo.md) | 8/8 tareas |

**Historial:**
- 2026-12-14: v1 en revisión. El usuario quiere publicar el sistema (API y SPA en Angular) para que otras personas lo prueben. Propuso un rol de superadmin para que nadie pueda desactivar su cuenta. Se analizó y se descartó: el rol choca con RN-31 y con la matriz §2.2, y no aporta permisos nuevos, porque el administrador ya tiene control total. Además, un rol nuevo no cubre los otros riesgos de una demo pública: que alguien se quede con la cuenta del propietario cambiándole el correo y reenviando la temporal (RF-55 + RF-12), que deje fuera a los demás visitantes cambiando la contraseña de la cuenta compartida, que un logout cierre la sesión de todos (RN-52) y que se use el servidor de correo para enviar spam. Antes de redactar, el usuario decidió:
  1. Habrá cuentas fijas para probar (una por rol). Quien quiera su propia cuenta la registra, y el correo sale de verdad.
  2. En las cuentas de demostración, el logout cierra solo la sesión actual.
  3. Las cuentas de demostración no se pueden modificar de ninguna forma, ni siquiera desde la propia cuenta.
  4. Los datos se conservan. No hay reinicio periódico: si hace falta limpiar, el usuario reinicia la BD a mano.
  5. Los correos tienen un tope diario total y otro por destinatario (50 y 3 por defecto), configurables con variables de entorno.
- 2026-12-14: v1 sigue en revisión. El usuario decidió que la siembra de datos de prueba dependa solo de `TestData:Enabled`, sin exigir `Development`, para que la demo publicada tenga datos (punto 6). Se cierra la pregunta abierta sobre los datos de prueba.
- 2026-12-14: el usuario aprobó los nombres `Usuario.Proteccion` y `ProteccionCuenta` (decisión 3). No quedan preguntas abiertas.
- 2026-12-14: el usuario confirmó que el propietario es el administrador creado desde `AdminSeed`. Al revisar las siembras se agregaron al punto 2 tres ajustes: el propietario se busca por `Proteccion` y no por `CreadoPorId == null`, el orden de las siembras pasa a ser administrador inicial → datos de prueba → demostración, y la marca se asigna una sola vez en las BD que ya existen. Queda abierta la contraseña del propietario cuando se siembran los datos de prueba.
- 2026-12-14: el usuario decidió que el propietario use una contraseña **definitiva** desde la configuración (`AdminSeed:TemporaryPassword` se renombra a `AdminSeed:Password`), sin temporal ni cambio obligatorio, y que la siembra de datos de prueba no le asigne `TestData:Password`. Cada tipo de cuenta tiene su propia contraseña: el propietario `AdminSeed:Password`, las de demostración `Demo:Password` y las de prueba `TestData:Password`. Se cerró la pregunta anterior y se abrió otra: si `AdminSeed:Password` se aplica en cada arranque.
- 2026-12-14: el usuario decidió que `AdminSeed:Password` solo se aplique al crear la cuenta (decisión 4): el propietario puede cambiar su contraseña desde la app. No quedan preguntas abiertas.
- 2026-12-14: v1 aprobada por el usuario. Plan y tareas (8) en revisión.
- 2026-12-14: plan y tareas aprobados. Empieza T1.
- 2026-12-14: T1 completada: `ProteccionCuenta`, `Usuario.Proteccion`, `Protect` y `CanBeChangedBy`, con `UsuarioProteccionTests`, y la migración `AgregaProteccionCuenta` aplicada a la BD de desarrollo (las 99 cuentas existentes quedan con `Ninguna`). Detalle no previsto en el plan: la columna mide 30 caracteres, por la convención global de enums de `AppDbContext`, y el valor por defecto `Ninguna` está solo en la migración, no en el modelo, para evitar el aviso de EF sobre un default igual al valor CLR por defecto; EF siempre envía el valor al insertar.
- 2026-12-14: T2 completada: `CuentaGuards.EnsureCanBeChanged` (`409 RN-53`) en `UsuarioService` (desactivar, reactivar y reenviar la temporal, que también cubren las rutas de `estudiantes` y `profesores`), `AdministradorService.UpdateAsync`, y `UpdateAsync` y `DeleteAsync` de estudiantes y profesores. `Cuentas/ProteccionCuentaTests` (18 pruebas) cubre cada ruta contra una cuenta `Demo` y contra el propietario desde otro administrador, y al propietario sobre sí mismo. Además de lo previsto, se probaron la reactivación por `estudiantes` y `profesores` y la autodesactivación del propietario.
- 2026-12-14: T3 completada: `ChangePasswordAsync` y `UpdateContactoAsync` responden `409 RN-53` en una cuenta `Demo` (el propietario sí cambia su contraseña), `ForgotPasswordAsync` no hace nada en una cuenta `Demo` y responde el mensaje de siempre, y `proteccion` sale en `AdministradorResponse`, `EstudianteResponse`, `ProfesorResponse` y `ProfileResponse`. Ocho pruebas nuevas en `ProteccionCuentaTests` (26 en total); se agruparon ahí en lugar de en las clases de cada respuesta (ajuste anotado en `cobertura.md`). Verificado a mano: el OpenAPI declara `proteccion` como `ProteccionCuenta` (`Ninguna`, `Propietario`, `Demo`) en los cuatro esquemas.
- 2026-12-14: T4 completada: el token de acceso lleva el claim `sid` con la familia de su refresh token (`TokenData.SessionId`, `ICurrentUser.SessionId`), y `LogoutAsync` en una cuenta `Demo` anula solo esa familia con `RevokeFamilyAsync`, sin regenerar el stamp. `StartSession` devuelve un registro privado `IssuedSession` (token, fin de la sesión y familia) que recibe `IssueTokensAsync`. `Auth/LogoutDemoTests` (4 pruebas): la sesión B sigue tras el logout de A en una cuenta demo, una cuenta normal sigue cerrando todas, `sid` coincide con la familia en el login y tras renovar, y el ingreso con temporal no lleva `sid`. La prueba también deja constancia del supuesto 2: el token de acceso de A sirve hasta que vence.
- 2026-12-14: T5 completada: `AdminSeed:Password` reemplaza a `AdminSeed:TemporaryPassword` (también en `secrets.example.json` y la factory de pruebas); el administrador inicial se crea con contraseña definitiva y `Propietario`, y en una BD anterior se marca al primer administrador sin creador (con la contraseña de la clave si solo tenía temporal). Se eliminó la renovación de la temporal. `TestDataSeedService` ya no recibe el entorno y no toca la contraseña del propietario; lo busca por `Proteccion` solo como creador de las cuentas de prueba. `Seed/AdminSeedTests` (6 pruebas). Verificado a mano sobre una BD temporal (`matricula_demo_check`, borrada al terminar) con la API en `Production` y solo variables de entorno: se crearon el propietario y los datos de prueba (8 cursos, 30 estudiantes, 15 grupos); el propietario entra con `AdminSeed__Password` y no con `TestData__Password`, y un estudiante de prueba entra con la de prueba. El README se actualiza en T8.
- 2026-12-14: T6 completada: `DemoOptions` (sección `Demo`: `Enabled`, `Password` y una `DemoPersonaOptions` por rol, con correos `@demo.local` y cédulas que empiezan con 9 para no chocar con las de prueba) y `DemoSeedService`, que va después de los datos de prueba (`SeedDemoAsync` en `Program`). Crea las tres cuentas en un solo guardado, con el propietario como creador; si ya existen, solo vuelve a aplicar la contraseña cuando cambió (verificándola), para no dejar auditoría ni cerrar sesiones en cada arranque. Un correo de demo que ya usa una cuenta normal no se toca (aviso en el log). Falla al arrancar si `Demo:Password` falta o no cumple RN-26, o si la cédula ya existe. La factory deja `Demo:Enabled` en false. `Seed/DemoSeedTests` (8 pruebas). Verificado a mano con la API en `Production` sobre una BD temporal (borrada al terminar): propietario, datos de prueba y las 3 cuentas demo; las tres entran, `GET /me` muestra `proteccion: Demo` y `cambiar-contrasena` responde 409 RN-53.
- 2026-12-14: T7 completada: `IEmailQuota` (Application), `MemoryEmailQuota` (singleton, día local, total y por destinatario en mayúsculas sin espacios, con `Reset()` para las pruebas) y `EmailLimitOptions` (sección `EmailLimits`, 50 y 3 en `appsettings.json`). La validación al arrancar usa `.Validate(o => o.IsValid(), …)` en lugar de `ValidateDataAnnotations`, que pedía un paquete NuGet nuevo. `EmailDispatcher.SendAsync` consulta la cuota antes de enviar: sin cupo, `LogWarning` y `false`, sin `RegistroError`; un rechazo no consume cupo, un envío fallido sí. La factory usa topes altos y reinicia la cuota en `ResetAsync`. Pruebas: `Email/MemoryEmailQuotaTests` (11 unitarias) y `Correo/EmailQuotaTests` (4). Verificado a mano con smtp4dev y `EmailLimits__DailyTotal=3`, `EmailLimits__DailyPerRecipient=2` sobre una BD temporal (borrada al terminar): tres olvidos seguidos para el mismo correo responden 200, llegan 2 correos y el tercero deja el aviso del tope en el log.
- 2026-12-14: T8 (cierre) completada. Requerimientos (RF-04, §2.1, RF-62, RN-52 ajustada, RN-53, RN-54, *Protección* en §5.1 y §7), arquitectura (§7: cuentas protegidas, logout por sesión y topes; opciones y carpeta `Seed/`), README (claves `AdminSeed:Password`, `Demo:*` y `EmailLimits:*`, aviso del cambio de nombre, datos de prueba en cualquier entorno, nueva sección *Modo demo*), `AGENTS.md`, `Matricula.Api.http`, el historial de SPEC-02 y SPEC-10 y la decisión 19 del mapa (con el ajuste de la 13). Criterios de éxito: 1 a 4 y 6 cubiertos por las suites (1193 unitarias, 1154 de integración); 2 verificado en T1 y 7 en T7. Los criterios 5 y 8 se verificaron en vivo sobre una BD temporal (`matricula_demo_check`, borrada al terminar) y no sobre la BD de desarrollo, para no borrar los datos del usuario: dos sesiones de `estudiante.demo`, el logout de A deja su refresh en 401 y B sigue con `/me` 200 y refresh 200; un segundo arranque con datos escribe "La BD ya tiene datos" y no vuelve a crear las cuentas demo. Queda para el usuario renombrar `AdminSeed:TemporaryPassword` en sus user-secrets. Pendiente fuera de este módulo: la spec del SPA (credenciales demo en el login y acciones según `proteccion`). **Módulo completado.**
- 2026-12-15: [COR-12](../correcciones/COR-12-fallos-de-correo.md) C-02 ajusta el punto 5: el tope ya no se informa "como un envío fallido". Las respuestas con `correoEnviado` suman `topeCorreoAlcanzado`, `true` solo cuando el correo no se intentó por el tope, para que el cliente no invite a reintentar. Sigue sin crear un `RegistroError`. El olvido de contraseña no cambia.

## Objetivo

Que la API se pueda publicar como demostración sin que un visitante malintencionado pueda:
- quitarle el acceso al propietario;
- dejar inutilizables las cuentas de prueba para los demás visitantes;
- usar el sistema para enviar correos masivos.

Las funcionalidades actuales siguen iguales para el resto de las cuentas.

**Usuarios:**
- **Visitantes** que entran con una cuenta de demostración (administrador, profesor o estudiante), cuya contraseña publica el SPA.
- **Visitantes** que registran su propia cuenta: un estudiante por el registro público (RF-01, que no envía correo) o un administrador o profesor creado desde la cuenta de demostración de administrador (con una temporal que llega a su correo real).
- **El propietario**, que es el administrador inicial.

### Alcance

1. **Protección de la cuenta** (RN-53). El enum nuevo `ProteccionCuenta` (`Ninguna`, `Propietario`, `Demo`) se guarda en la propiedad `Usuario.Proteccion`, con la columna `proteccion` como texto y `Ninguna` por defecto. Se agrega con la migración `AgregaProteccionCuenta`. **Ningún endpoint la cambia**: solo la asignan las siembras (puntos 2 y 3). Como `Usuario` se audita, la asignación queda en la auditoría con autor Sistema.

   Regla pura en el dominio, `Usuario.CanBeChangedBy(int? usuarioActualId)`:
   - `Ninguna` → `true`.
   - `Propietario` → solo si `usuarioActualId == Id`. El propietario puede gestionar su propia cuenta; los demás administradores no.
   - `Demo` → `false`, para todos, incluido el propietario y la propia cuenta (decisión 3 del usuario).

   Los servicios la verifican antes de cada operación sobre la cuenta o sobre su persona. Si no se cumple, responden `409` con `code: "RN-53"`:

   | Operación | Dónde | Propietario (si es otro) | Demo |
   |---|---|:---:|:---:|
   | Desactivar y reactivar (RF-14, RF-19, RF-26, también desde `estudiantes` y `profesores`) | `UsuarioService.DeactivateAsync`, `ReactivateAsync` | 409 | 409 |
   | Reenviar la temporal (RF-12) | `UsuarioService.ResendTemporaryPasswordAsync` | 409 | 409 |
   | Modificar sus datos o su correo (RF-55, RF-18, RF-25) | `AdministradorService`, `EstudianteService`, `ProfesorService` `.UpdateAsync` | 409 | 409 |
   | Editar los datos de contacto propios | `EstudianteService.UpdateContactoAsync` | — | 409 |
   | Eliminar (RF-19, RF-26) | `EstudianteService`, `ProfesorService` `.DeleteAsync` | — (es admin) | 409 |
   | Cambiar la contraseña propia (RF-09) | `AuthService.ChangePasswordAsync` | — (es él mismo) | 409 |
   | Olvido de contraseña (RF-10) | `AuthService.ForgotPasswordAsync` | Funciona | No hace nada y responde el mensaje de siempre (RN-28) |
   | Cerrar sesión (RF-08) | `AuthService.LogoutAsync` | Normal | Solo la sesión actual (punto 4) |

   Los datos relacionados **no** se protegen: el administrador de demostración puede retirar las matrículas del estudiante de demostración o asignar grupos al profesor de demostración. Son datos de prueba, como los demás.

   Las respuestas de personas (`AdministradorResponse`, `EstudianteResponse`, `ProfesorResponse`, en el listado y en el detalle) y el perfil (`GET /api/v1/me`) agregan `proteccion`, para que el SPA oculte los botones que van a fallar.

2. **El propietario** es el administrador inicial, el que `AdminSeedService` crea con los datos de `AdminSeed` cuando no hay ningún administrador. Se crea con `Proteccion = Propietario` y con la **contraseña definitiva** de `AdminSeed:Password` (decisión del usuario, 2026-12-14). Ya no se crea con una temporal ni pasa por el cambio obligatorio.
   - La clave `AdminSeed:TemporaryPassword` se renombra a `AdminSeed:Password` (variable `AdminSeed__Password`). La API no arranca si falta y no hay ningún administrador, como hoy.
   - Se elimina `RenewTemporaryPasswordIfNoPasswordAsync`, que renovaba la temporal mientras el administrador inicial no tuviera contraseña: ya no hace falta.
   - Cambian los requerimientos: RF-04 (el primer administrador se crea con la contraseña de la configuración), §2.1 (la fila de Administrador) y §7 *Datos iniciales* (sin temporal ni cambio obligatorio).
   - **Solo se aplica al crear la cuenta** (decisión 4). Después, el propietario la cambia desde la app (RF-09) o la recupera con el olvido de contraseña (RF-10), como cualquier usuario, y los arranques siguientes no la tocan. Si se reinicia la BD, la cuenta se vuelve a crear con el valor de la variable. Sigue siendo un `Administrador` normal: no hay rol nuevo (RN-31).
   - **BD que ya existe:** si no hay ningún `Propietario`, `AdminSeedService` marca una sola vez al administrador con `CreadoPorId == null` y `Proteccion = Ninguna`.
   - **Identificación:** a partir de este módulo, el propietario se busca por `Proteccion == Propietario` y no por `CreadoPorId == null`, porque el administrador de demostración también se crea sin creador. `TestDataSeedService` busca al propietario (hoy con `FirstAsync` sin orden) solo para usarlo como `CreadoPorId` de las cuentas de prueba, y **ya no le asigna `TestData:Password`**: el propietario conserva la contraseña de `AdminSeed:Password` (cambia el punto 6 de SPEC-10).
   - **Orden de las siembras en `Program.cs`:** administrador inicial → datos de prueba → cuentas de demostración. Los datos de prueba solo se siembran sin profesores ni estudiantes (`HasBusinessDataAsync`). Si las cuentas de demostración fueran antes, crearían un profesor y un estudiante y los datos de prueba nunca se sembrarían.

3. **Cuentas de demostración** (RF-62). La clase nueva `DemoSeedService` corre al arrancar, después del administrador inicial y en cualquier entorno, cuando `Demo:Enabled = true`. Crea tres cuentas con `Proteccion = Demo`, una por rol, cada una con su persona (`Administrador`, `Profesor`, `Estudiante`) y con la **contraseña definitiva** de `Demo:Password`, sin temporal ni cambio obligatorio. Los datos personales y los correos salen de la configuración, con valores por defecto como `admin.demo@demo.local`. El dominio `.local` no recibe correo, pero ningún flujo les envía correos (punto 1).

   Es idempotente:
   - Si la cuenta no existe, la crea.
   - Si existe con otro valor de `Proteccion`, no la toca y escribe un `LogWarning` (por ejemplo, si alguien registró ese correo antes).
   - Si existe con `Proteccion = Demo` y su contraseña no coincide con `Demo:Password`, actualiza el hash. Así el propietario puede cambiar la contraseña publicada con una variable de entorno.

   Con `Demo:Enabled = true` y sin `Demo:Password`, la API no arranca (mismo patrón que `AdminSeed:TemporaryPassword`).

4. **Logout de una sola sesión** (ajuste de RN-52 para las cuentas `Demo`). Hoy el logout regenera el `SecurityStamp` y termina todas las sesiones de la cuenta. En una cuenta compartida, eso saca a todos los visitantes. Cambios:
   - El token de acceso que se emite junto a un refresh token lleva el claim `sid` con la `FamilyId` de su sesión. `ICurrentUser` agrega `SessionId` (`Guid?`).
   - En una cuenta `Demo`, `LogoutAsync` no regenera el stamp. Anula con `Revoke` los `RefreshToken` activos de la familia `sid` y guarda.
   - El token de acceso de esa sesión sigue sirviendo hasta que vence, como máximo 15 minutos (supuesto 2).
   - Las demás cuentas no cambian: su logout sigue cerrando todas sus sesiones.

5. **Topes de correo** (RN-54). Aplican a todas las cuentas, con o sin modo demo:
   - `IEmailQuota` (Application/Abstractions), con `bool TryConsume(string destinatario)`.
   - `MemoryEmailQuota` (Infrastructure/Email), registrado como singleton. Cuenta los envíos del día local (`ILocalClock.Today()`), en total y por destinatario normalizado, con un `lock`.
   - `EmailDispatcher.SendAsync` consulta la cuota antes de enviar. Si se agotó, no envía, escribe un `LogWarning` (sin el contenido del correo) y devuelve `false`, como un envío fallido. **No** crea un `RegistroError`, porque no es un error inesperado y así un abuso no llena esa tabla.
   - La operación no cambia. La cuenta se crea igual, y la respuesta trae `correoEnviado: false` donde ya existe. El olvido responde el mensaje de siempre.

   Opciones `EmailLimitOptions`, sección `EmailLimits`: `DailyTotal` (50) y `DailyPerRecipient` (3). Se validan al arrancar: mayores que cero y `DailyPerRecipient <= DailyTotal`. Se configuran por variable de entorno (`EmailLimits__DailyTotal`, `EmailLimits__DailyPerRecipient`), por user-secrets o por `appsettings`, porque el Options pattern ya lee las tres fuentes.

6. **Datos de prueba fuera de `Development`** (decisión del usuario, 2026-12-14). `TestDataSeedService.RunAsync` deja de recibir y comprobar el entorno: siembra siempre que `TestData:Enabled = true` y la BD no tenga datos de negocio. Se quitan el parámetro `esDesarrollo`, el log `LogNotDevelopment` y el argumento de `SeedTestDataAsync` en `Program.cs`. `TestData:Enabled` sigue en `false` por defecto. En producción, `TestData:Password` va por variable de entorno (`TestData__Password`).

   Los registros de error de prueba (`RegistroErrorSeeder`, COR-07) también se siembran fuera de `Development`, y van marcados como "No es un error real". Para no crearlos, se configura `TestData__Errores=0`. La excepción de `AGENTS.md` ("solo en Development") pasa a decir "solo en la siembra de datos de prueba".

7. **Documentos:**
   - `docs/requerimientos.md`:
     - RF-62 en §3.3;
     - RN-53 y RN-54 en §4.1, y el ajuste de RN-52;
     - el dato *Protección* en §5.1;
     - una línea en §7 (correo con topes y cuentas de demostración);
     - RF-04, la fila de Administrador de §2.1 y §7 *Datos iniciales*: el administrador inicial se crea con la contraseña definitiva de la configuración.
   - README: la clave `AdminSeed:TemporaryPassword` pasa a `AdminSeed:Password`, con un aviso para renombrarla en los user-secrets existentes.
   - `docs/arquitectura.md` §7, sobre la protección de cuentas y el logout por sesión en las cuentas `Demo`.
   - El README, con las claves `Demo:*` y `EmailLimits:*` y sus variables de entorno.
   - `Matricula.Api.http`.
   - `specs/mapa-modulos.md`: el estado del módulo, una decisión nueva y el ajuste de la decisión 13 (los datos de prueba ya no exigen `Development`).
   - `AGENTS.md` (la línea de datos de prueba y la excepción de `RegistroErrorSeeder`) y una línea en el historial de `SPEC-10-datos-prueba`.
   - La matriz `tasks/14-pruebas-integracion/cobertura.md`.

**Reglas nuevas** (para `docs/requerimientos.md`):

| Código | Regla |
|---|---|
| RF-62 | **Cuentas de demostración:** el sistema puede incluir una cuenta fija por rol (administrador, profesor y estudiante), con una contraseña conocida, para que cualquier persona lo pruebe. Se habilita en la configuración. |
| RN-53 | Las cuentas de demostración no se pueden modificar, desactivar, reactivar ni eliminar, y no pueden cambiar su contraseña ni recibir contraseñas temporales; nadie puede hacerlo, ni siquiera desde la propia cuenta. La cuenta del propietario (el administrador inicial) solo la puede modificar, desactivar o reactivar, o recibir una temporal reenviada, ella misma. |
| RN-54 | El sistema envía como máximo una cantidad configurable de correos al día (50 por defecto) y al mismo destinatario (3 por defecto). Los que pasan el tope no se envían, y la operación que los pidió se completa igual. |
| RN-52 (ajuste) | Se agrega: en una cuenta de demostración, cerrar sesión termina solo la sesión actual. |

### Fuera de alcance
- **Un rol de superadmin** (ver el historial).
- **Reiniciar los datos periódicamente** (decisión 4 del usuario). Para limpiar se usan `dotnet ef database drop` y `update`.
- **Proteger los datos relacionados** con las cuentas de demostración (matrículas, grupos).
- **Cambiar la protección desde la API**, o tener más de un propietario.
- **El despliegue** (hosting, HTTPS, dominio, SPF/DKIM del proveedor de correo, CORS del dominio del SPA) y **los cambios del SPA** (mostrar las credenciales de demostración y ocultar botones según `proteccion`). Esto último va en una spec del SPA.
- **Un CAPTCHA en el registro público.** Ya tiene rate limiting y no envía correo.

## Tech Stack

Sin cambios ni paquetes nuevos.

## Commands

```bash
dotnet build
dotnet test tests/Matricula.UnitTests
dotnet test tests/Matricula.IntegrationTests
dotnet ef migrations add AgregaProteccionCuenta --project src/Matricula.Infrastructure --startup-project src/Matricula.Api --output-dir Persistence/Migrations
dotnet ef database update --project src/Matricula.Infrastructure --startup-project src/Matricula.Api
dotnet user-secrets set "Demo:Enabled" "true" --project src/Matricula.Api
dotnet user-secrets set "Demo:Password" "<contraseña que cumpla RN-26>" --project src/Matricula.Api
dotnet run --project src/Matricula.Api
```

## Project Structure

```
src/Matricula.Domain/Enums/ProteccionCuenta.cs
src/Matricula.Domain/Entities/Usuario.cs                         (+ Proteccion, Protect, CanBeChangedBy)
src/Matricula.Application/Abstractions/IEmailQuota.cs
src/Matricula.Application/Abstractions/ICurrentUser.cs           (+ SessionId)
src/Matricula.Application/Cuentas/CuentaGuards.cs                (EnsureCanBeChanged → 409 RN-53)
src/Matricula.Application/Cuentas/UsuarioService.cs              (guardas)
src/Matricula.Application/Administradores/AdministradorService.cs (guarda en UpdateAsync)
src/Matricula.Application/Estudiantes/EstudianteService.cs        (guardas en Update, UpdateContacto, Delete)
src/Matricula.Application/Profesores/ProfesorService.cs           (guardas en Update, Delete)
src/Matricula.Application/Auth/AuthService.cs                     (ChangePassword, ForgotPassword, Logout)
src/Matricula.Application/Email/EmailDispatcher.cs                (cuota)
src/Matricula.Application/**/…Response.cs, …Projections.cs        (+ proteccion)
src/Matricula.Infrastructure/Email/MemoryEmailQuota.cs, EmailLimitOptions.cs
src/Matricula.Infrastructure/Seed/DemoSeedService.cs, DemoOptions.cs, AdminSeedService.cs, SeedExtensions.cs
src/Matricula.Infrastructure/Persistence/Configurations/UsuarioConfiguration.cs
src/Matricula.Infrastructure/Persistence/Migrations/<fecha>_AgregaProteccionCuenta.cs
src/Matricula.Api/Security/JwtTokenGenerator.cs, TokenClaims.cs   (claim sid)
src/Matricula.Api/Services/CurrentUser.cs                         (SessionId)
src/Matricula.Api/Program.cs                                      (siembra demo)
tests/Matricula.UnitTests/Domain/UsuarioProteccionTests.cs
tests/Matricula.IntegrationTests/…/ModoDemoTests.cs (+ casos RN-53 en las clases existentes)
```

## Code Style

```csharp
// Domain/Entities/Usuario.cs
/// <summary>
/// RN-53: una cuenta de demostración no la cambia nadie; la del propietario, solo ella misma.
/// </summary>
public bool CanBeChangedBy(int? usuarioActualId) => Proteccion switch
{
    ProteccionCuenta.Ninguna => true,
    ProteccionCuenta.Propietario => usuarioActualId == Id,
    _ => false,
};

// Application/Cuentas/CuentaGuards.cs
public static void EnsureCanBeChanged(this Usuario usuario, ICurrentUser currentUser)
{
    if (!usuario.CanBeChangedBy(currentUser.UsuarioId))
    {
        throw new BusinessRuleException("RN-53", usuario.Proteccion == ProteccionCuenta.Demo
            ? "Las cuentas de demostración no se pueden modificar."
            : "La cuenta del propietario solo la puede modificar él mismo.");
    }
}
```

## Testing Strategy

- **Unitarias** (`UsuarioProteccionTests`): `CanBeChangedBy` con los tres valores, con el propio id, con otro id y sin usuario (`null`).
- **Integración** (suite `Matricula.IntegrationTests`, siguiendo la lista de verificación de su README). Cada caso entra en `cobertura.md`:
  - **RN-53, una fila por operación de la tabla del punto 1:** `409` sobre una cuenta `Demo` y sobre el propietario desde otro administrador; `200`/`204` del propietario sobre sí mismo.
  - **Olvido con una cuenta `Demo`:** `200` con el mensaje de siempre, sin correo en el `FakeEmailSender` y sin cambios en la cuenta.
  - **Logout `Demo`:** dos logins con la misma cuenta; el logout de uno anula su refresh token (`401 RF-60`) y el del otro sigue renovando. El logout de una cuenta normal sigue cerrando las dos sesiones.
  - **Siembra:** con `Demo:Enabled`, existen las tres cuentas con `proteccion: "Demo"` y entran con `Demo:Password`. Si se cambia `Demo:Password` y se vuelve a sembrar, entra la nueva. El administrador inicial tiene `proteccion: "Propietario"`.
  - **RN-54:** con topes pequeños (por ejemplo, 3 y 2), el correo que pasa el tope no llega al `FakeEmailSender`, la cuenta se crea con `correoEnviado: false` y no se crea ningún `RegistroError`. Al avanzar el reloj falso al día siguiente, se vuelve a enviar.
  - **Propietario:** la factory pasa de `AdminSeed:TemporaryPassword` a `AdminSeed:Password`. Las pruebas que hoy entran como administrador inicial con la temporal y hacen el cambio obligatorio se ajustan para entrar directamente. El cambio obligatorio se sigue probando con cuentas creadas por un administrador.
  - La factory configura topes altos por defecto, y la cuota se reinicia antes de cada prueba (junto al `TRUNCATE`), para que las pruebas existentes no se afecten entre sí.
- **Manual** con `Matricula.Api.http` y smtp4dev: las tres cuentas de demostración desde el SPA o Scalar, un tope de correo alcanzado y la variable de entorno `EmailLimits__DailyTotal` aplicada.

## Boundaries

- **Siempre:**
  - Verificar RN-53 en el servicio, en cada operación de la tabla del punto 1, y no solo en el controller.
  - Asignar `Proteccion` únicamente desde las siembras.
  - Escribir con el change tracker y `SaveChangesAsync`.
  - Nunca registrar `Demo:Password` en logs ni en la auditoría (el hash ya sale como `"***"`, RN-44).
- **Preguntar antes:**
  - Cambiar los topes por defecto.
  - Proteger datos relacionados.
  - Cualquier cambio de esquema fuera de la columna `usuario.proteccion`.
- **Nunca:**
  - Agregar un rol nuevo ni un endpoint que cambie `Proteccion`.
  - Poner `Demo:Password` en `appsettings*.json`.
  - Registrar en `registro_error` los correos que no se envían por el tope.

## Success Criteria

1. `dotnet build` sin warnings y las dos suites en verde, con las pruebas nuevas.
2. La migración `AgregaProteccionCuenta` solo agrega la columna `usuario.proteccion`, con `Ninguna` en las filas existentes.
3. Ningún administrador, incluido el de demostración, puede desactivar, modificar, cambiar el correo ni reenviar la temporal al propietario. El propietario sí puede hacerlo sobre su propia cuenta.
4. Ninguna operación de la tabla del punto 1 cambia una cuenta de demostración.
5. Varios visitantes usan a la vez la misma cuenta de demostración, y el logout de uno no cierra la sesión de los demás.
6. Con los topes alcanzados, no sale ningún correo más ese día, las operaciones se completan y no se crean registros de error.
7. Los topes se cambian con variables de entorno sin recompilar.
8. Con `TestData:Enabled = true` en un entorno que no es `Development` y sobre una BD vacía, se siembran los datos de prueba. Con el flag apagado o con la BD con datos, no se siembra nada.
9. Los requerimientos, la arquitectura, el README, `AGENTS.md`, el mapa y `cobertura.md` están actualizados.

## Supuestos

1. **El propietario es el administrador inicial.** Es quien instala el sistema. Si alguna vez se quiere otro propietario, se cambia en la BD a mano (fuera de alcance).
2. **Tras el logout de una cuenta `Demo`, su token de acceso sirve hasta 15 minutos más.** Revocarlo exigiría una lista de tokens anulados. El SPA lo descarta al cerrar sesión, así que solo lo podría usar quien lo copió.
3. **La cuota vive en memoria.** Se reinicia a medianoche (hora local) y al reiniciar la API, y supone una sola instancia de la API, que es lo esperado para una demo. Un reinicio permite enviar otro lote como máximo.
4. **La protección `Demo` también aplica sin `Demo:Enabled`.** Apagar el modo demo deja de sembrar, pero no desprotege las cuentas que ya existen. Para quitarlas se reinicia la BD.
5. **Las cuentas `Demo` usan el dominio `.local`**, que no recibe correo. Como ningún flujo les envía correos, no consumen la cuota.

## Decisiones

Las del usuario del 2026-12-14 (historial). Además:

1. **Protección por columna y no por configuración.** Una lista de correos en la configuración dejaría de proteger al propietario si este cambia su correo, y no se vería en la API ni en la auditoría.
2. **`409` con `code: "RN-53"`**, como RN-30 (no desactivar al último administrador): es una regla de negocio sobre el registro, no una falta de permisos del rol.

3. **Nombres** (2026-12-14, aprobados por el usuario): la propiedad `Usuario.Proteccion` (columna `proteccion`) y el enum `ProteccionCuenta { Ninguna, Propietario, Demo }`.

4. **`AdminSeed:Password` solo se aplica al crear la cuenta** (2026-12-14, decidido por el usuario). Así el propietario puede cambiar su contraseña desde la app, y la variable deja de importar hasta que se reinicie la BD. A diferencia de `Demo:Password`, que se vuelve a aplicar en cada arranque porque las cuentas de demostración no pueden cambiarla.

## Preguntas abiertas

Ninguna.
