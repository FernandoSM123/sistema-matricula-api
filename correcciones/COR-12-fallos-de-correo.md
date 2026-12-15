# COR-12: Fallos de correo que no se registran y un tope que parece un fallo

| Estado | Fecha | Origen | Módulos afectados |
|---|---|---|---|
| **Cerrado** | 2026-12-15 | El primer despliegue en Render ([SPEC-16-despliegue](../specs/SPEC-16-despliegue.md), T5) | `acceso` (correo), `modo-demo` (RN-54), `estudiantes`, `profesores`, `errores` |

## Contexto

En el primer despliegue, los correos de las contraseñas temporales no llegaban. La causa era el plan gratuito de Render, que bloquea la salida a los puertos SMTP 25, 465 y 587; se resolvió con el puerto 2525 de Brevo, sin cambiar código. Pero el diagnóstico costó más de lo que debía, por dos fallas de la API:

1. **El fallo de conexión no quedó en el registro de errores.** Ningún `RegistroError` de origen `Correo`, aunque RF-58 lo pide, y nada que explicara el fallo desde el SPA.
2. **El tope por destinatario (RN-54) respondía igual que un fallo.** Después de tres intentos, cada "Intentar de nuevo" devolvía `correoEnviado: false` al instante sin intentar enviar, y el SPA seguía invitando a reintentar.

El usuario pidió redactar el plan de esta corrección sin implementarlo todavía.

| Punto | Tema | Decisión | Estado |
|---|---|---|---|
| C-01 | Un servidor SMTP que no responde deja la petición colgada y el fallo no se registra | Tiempo de espera propio en `SmtpEmailSender` (`Smtp:TimeoutSeconds`, 15 s) | Completado |
| C-02 | El tope de correos no se distingue de un fallo de envío | Campo nuevo `topeCorreoAlcanzado` en las respuestas que ya traen `correoEnviado` | Completado |

---

## C-01: Un servidor SMTP que no responde no se registra

**Problema.** Con el puerto bloqueado, Render no rechaza la conexión: la deja colgada hasta que el cliente se cansa ([documentación de Render](https://render.com/articles/can-i-send-email-over-smtp-from-render)). La cadena probable, deducida del código y de esa documentación, porque no quedó ningún log que la confirme:

1. `SmtpEmailSender` no fija un tiempo de espera, así que MailKit usa el suyo: 2 minutos.
2. Antes, Cloudflare (delante de Render) corta la petición a los 100 segundos, o el usuario se va de la página.
3. La API recibe la cancelación de la petición y MailKit lanza `OperationCanceledException`.
4. `EmailDispatcher.SendAsync` excluye a propósito `OperationCanceledException` del registro, porque normalmente es un usuario que abandonó la petición y no un error. El fallo real queda oculto como una cancelación.

**Verificación en el código.**
- `src/Matricula.Infrastructure/Email/SmtpEmailSender.cs`: crea el `SmtpClient` sin asignar `Timeout`.
- `src/Matricula.Application/Email/EmailDispatcher.cs`: `catch (Exception e) when (e is not OperationCanceledException)`.
- `src/Matricula.Infrastructure/Email/SmtpOptions.cs`: no tiene ninguna opción de tiempo.

**Decisión propuesta.**
- Una opción nueva `Smtp:TimeoutSeconds`, con **15** por defecto, validada al arrancar (mayor que cero). `SmtpEmailSender` la asigna a `SmtpClient.Timeout`, que MailKit aplica a la conexión y a cada operación.
- Con el tiempo agotado, MailKit lanza `TimeoutException` o `IOException`, y no una cancelación. `EmailDispatcher` ya los trata como un fallo: se registra el `RegistroError` de origen `Correo` y se responde `correoEnviado: false`. No cambia `EmailDispatcher`.
- **No** se usa un `CancellationTokenSource` con plazo para lo mismo: su vencimiento llegaría como `OperationCanceledException` y volvería a quedar fuera del registro.
- 15 segundos alcanzan para un servidor sano (la conexión, STARTTLS, la autenticación y el envío tardan segundos) y quedan muy por debajo de los 100 segundos de Cloudflare.
- Afecta a todos los correos: las temporales (cuenta nueva, reenvío y olvido) y el aviso de cambio de contraseña. El olvido sigue respondiendo el mensaje de siempre, solo que en 15 segundos como máximo y con el fallo registrado.

**Cambio.** `src/Matricula.Infrastructure/Email/SmtpOptions.cs`, `SmtpEmailSender.cs` y su validación al arrancar (en `DependencyInjection.cs`, junto a la de `Smtp`), `src/Matricula.Api/appsettings.json` (`"TimeoutSeconds": 15`).

**Pruebas.** En `tests/Matricula.IntegrationTests`, una clase nueva para el envío real con un servidor que no responde:
- Un `TcpListener` en `127.0.0.1`, con un puerto libre, que acepta la conexión y nunca envía el saludo SMTP. No usa Docker ni servicios externos.
- La factory reemplaza el `FakeEmailSender` por el `SmtpEmailSender` real apuntando a ese puerto, con `Smtp:TimeoutSeconds = 1`.
- Crear un estudiante: responde `201` con `correoEnviado: false` en segundos (MailKit aplica `Timeout` también a las operaciones asíncronas), y queda un `RegistroError` de origen `Correo` con el destinatario en la descripción y sin el contenido del correo (RN-47).
- Una prueba de la validación: `Smtp:TimeoutSeconds = 0` impide arrancar.

**Documentos afectados.** `README.md` (tabla de claves: `Smtp:TimeoutSeconds`), `docs/arquitectura.md` (la sección del correo), `tasks/14-pruebas-integracion/cobertura.md` y el historial de `specs/SPEC-16-despliegue.md`.

## C-02: El tope de correos parece un fallo

**Problema.** Con el tope agotado (RN-54), `EmailDispatcher` no intenta enviar y devuelve `false`, igual que con un fallo del servidor. La respuesta solo trae `correoEnviado: false`, así que el SPA no puede distinguir los dos casos y muestra "No se pudo enviar el correo... Intente de nuevo". Reintentar con el tope agotado no sirve hasta el día siguiente, y además cada intento antes de llegar al tope consume cupo.

**Verificación en el código.**
- `EmailDispatcher.SendAsync` devuelve `bool`: `false` tanto si `emailQuota.TryConsume` falla como si el envío lanza una excepción.
- Las respuestas con `correoEnviado`: `AdministradorCreatedResponse`, `EstudianteCreatedResponse`, `ProfesorCreatedResponse` y `ResendTemporaryPasswordResponse`.
- SPEC-15 (punto 5) decidió a propósito informar el tope "como un envío fallido" y no registrarlo como error. Esta corrección mantiene lo segundo y cambia lo primero.

**Decisión propuesta.**
- `EmailDispatcher` devuelve un resultado de tres valores en lugar de `bool`: enviado, fallido o tope alcanzado. Es un enum técnico de Application (`EmailSendResult`: `Sent`, `Failed`, `QuotaExceeded`), que no sale en el JSON.
- Las cuatro respuestas suman un campo `topeCorreoAlcanzado` (`bool`): `true` solo si el correo no salió por el tope. `correoEnviado` no cambia.
  - Es un cambio **aditivo**: el SPA actual sigue funcionando sin tocarlo.
  - El SPA, cuando lo adopte, muestra para `topeCorreoAlcanzado: true` un mensaje como "Se alcanzó el límite diario de correos para este destinatario. Intente mañana." y no ofrece reintentar.
- El tope sigue sin crear un `RegistroError` y con su `LogWarning`.
- El olvido de contraseña no cambia: responde siempre el mismo mensaje, para no revelar si el correo existe ni el estado del tope.
- Revelar el tope no es un riesgo: esas respuestas solo las ve un administrador autenticado.

**Decisión del usuario (2026-12-15): opción A.** La forma del contrato:
- **A. Campo booleano nuevo `topeCorreoAlcanzado`** (elegida): aditivo, no rompe el SPA y es fácil de leer.
- **B. Reemplazar `correoEnviado` por un enum `estadoCorreo`** (`Enviado`, `Fallido`, `TopeAlcanzado`): más expresivo, pero rompe el contrato y obliga a cambiar el SPA a la vez.

**Cambio.** `src/Matricula.Application/Email/EmailDispatcher.cs`, un `EmailSendResult` nuevo en `Application/Email`, `CuentaService`, `UsuarioService`, `AdministradorService`, `EstudianteService`, `ProfesorService` y los cuatro *responses*. `AuthService` (olvido y aviso de cambio) ignora el resultado como hoy.

**Pruebas.** En `tests/Matricula.IntegrationTests`:
- Las pruebas de RN-54 existentes (SPEC-15) suman `topeCorreoAlcanzado: true` en la respuesta.
- Con el `FakeEmailSender` forzado a fallar: `correoEnviado: false` y `topeCorreoAlcanzado: false`.
- En el envío correcto: `correoEnviado: true` y `topeCorreoAlcanzado: false`, en la creación de las tres cuentas y en el reenvío.

**Documentos afectados.** `docs/requerimientos.md` (RN-54: la respuesta indica que el correo no salió por el tope), el historial de `specs/SPEC-15-modo-demo.md`, `tasks/14-pruebas-integracion/cobertura.md` y el contrato del SPA, que vive en su propio repositorio.

## Plan de implementación (cuando se apruebe)

1. **C-01** en un commit: opción, validación, `SmtpEmailSender`, prueba con el `TcpListener` y documentación.
2. **C-02** en otro commit: `EmailSendResult`, servicios, *responses*, pruebas y documentación.
3. En cada paso: `dotnet build -c Release` sin advertencias y las dos suites en verde.
4. Se suben a la rama `despliegue` (PR #21), la CI en verde, y se despliega en Render para verificar en producción:
   - C-01: con `Smtp__Port=587` (bloqueado) por un momento, crear un profesor da `correoEnviado: false` en unos 15 segundos y aparece el `RegistroError` de origen `Correo`. Después se vuelve a `2525`.
   - C-02: cuatro reenvíos a un mismo destinatario; el cuarto trae `topeCorreoAlcanzado: true`.

No hace falta ningún paquete NuGet nuevo ni cambiar el esquema de la BD.

## Historial

- 2026-12-15: redactada a partir de lo encontrado en el primer despliegue (SPEC-16, T5). Plan en revisión; el usuario pidió no implementarla todavía.
- 2026-12-15: el usuario aprobó el plan y eligió la opción A para C-02 (campo nuevo `topeCorreoAlcanzado`). Puntos en Pendiente.
- 2026-12-15: C-01 implementado (`6bcf5c8`): `Smtp:TimeoutSeconds` (15, validado entre 1 y 300) en `SmtpOptions` y `SmtpClient.Timeout`; `Correo/SmtpTimeoutTests` con un `TcpListener` local que no responde (falla en ~1 s con el plazo de 1 s y deja el `RegistroError`) y la validación al arrancar. No hizo falta un `CancellationTokenSource`: MailKit respeta `Timeout` en las operaciones asíncronas.
- 2026-12-15: C-02 implementado (`30c8254`): `EmailSendResult` (`Sent`, `Failed`, `QuotaExceeded`) en `EmailDispatcher` y `topeCorreoAlcanzado` en las cuatro respuestas. Prueba nueva en `Correo/EmailQuotaTests` (creación con el tope total agotado) y las pruebas existentes de creación y reenvío comprueban `topeCorreoAlcanzado: false`. Build sin advertencias; 1193 unitarias y 1162 de integración en verde. Falta la verificación en Render.
- 2026-12-15: verificado por el usuario en Render: con `Smtp__Port=587` el envío falla en unos 15 s y queda el `RegistroError` de origen `Correo`; el cuarto reenvío al mismo usuario trae `topeCorreoAlcanzado: true`. Se volvió al puerto 2525. Cerrado.
