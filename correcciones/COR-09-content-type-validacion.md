# COR-09: Los 400 de validación salen como `application/json`

| Estado | Fecha | Origen | Módulos afectados |
|---|---|---|---|
| **Cerrado** (implementado en la tarea T3 de [pruebas-integracion](../tasks/14-pruebas-integracion/todo.md)) | 2026-12-09 | Las pruebas de integración de T3 (`Fundacion/ProblemDetailsTests`) | fundacion (`src/Matricula.Api/Common`) |

## Contexto

`docs/arquitectura.md` §3 pide que todos los errores sigan RFC 9457 (`ProblemDetails`). Las pruebas del contrato de errores verifican además el `Content-Type`: los `401`, `403`, `404` y `409` salen como `application/problem+json`, pero los `400` de validación salían como `application/json`. El cuerpo ya era un `ValidationProblemDetails` completo, con `errors` y `traceId`; solo difería el encabezado.

El usuario decidió registrarlo como COR-09 y corregirlo de inmediato, dentro de T3.

| Punto | Tema | Decisión | Estado |
|---|---|---|---|
| C-01 | `Content-Type` de los `400` de validación | Responder `application/problem+json`, como el resto de los errores | Completado |

---

## C-01: `Content-Type` de los `400` de validación

**Problema.** Tres caminos producen un `400`: FluentValidation (`ValidationFilter`), un cuerpo ausente o un JSON inválido, y un valor del tipo equivocado. Los dos últimos pasan por `InvalidModelStateResponse`. Los tres respondían con `Content-Type: application/json`.

**Verificación en el código.** Los dos construían un `BadRequestObjectResult`. `ApiControllerBase` lleva `[Produces("application/json")]`, un filtro de resultado que fija el tipo de contenido de toda `ObjectResult` y reemplaza cualquier `ContentTypes` que traiga. Por eso no alcanza con declarar `application/problem+json` en el `BadRequestObjectResult`, como se probó primero. Los demás errores no pasan por ese filtro: los escriben `GlobalExceptionHandler` y `AuthorizationResultHandler` con `IProblemDetailsService`, y el middleware de autenticación con el escritor por defecto.

**Decisión.** Devolver un `JsonResult` con `StatusCode = 400` y `ContentType = "application/problem+json"`. `JsonResult` no es una `ObjectResult`, así que `[Produces]` no lo toca, y serializa con las mismas opciones JSON de MVC (`JsonSettings`). Se descartó quitar `[Produces]`, porque también documenta el OpenAPI.

**Cambio.**
- `src/Matricula.Api/Common/ValidationFilter.cs`
- `src/Matricula.Api/Common/InvalidModelStateResponse.cs`

**Efecto en los clientes.** Ninguno esperado. El cuerpo no cambia y el SPA lo lee como JSON igual que antes. El OpenAPI no cambia: lo declaran los `ProducesResponseType`.

**Documentos afectados:** ninguno. La arquitectura ya pedía RFC 9457.

## Verificación

- `Fundacion/ProblemDetailsTests`, que antes fallaba, pasa ahora con estos casos:
  - `Validation_InvalidField_Returns400WithFieldAndTraceId` (FluentValidation).
  - `Validation_MissingOrBrokenBody_Returns400`, con el cuerpo vacío y con un JSON roto.
  - `Validation_NumberAsString_Returns400` (COR-03).
- `dotnet build` sin advertencias, las pruebas unitarias en verde y la suite de integración en verde.

**Nota.** Cuando el JSON no se puede leer, la clave de `errors` es la ruta JSON del framework (`$.capacidad`); cuando falla FluentValidation, es el nombre de la propiedad (`Capacidad`). Es el comportamiento que ya tenía la API, y no se cambia aquí. `ProblemDetailsAssertions.AssertValidationAsync` acepta las dos formas.

## Historial

- 2026-12-09: detectado por las pruebas de T3. El usuario decidió corregirlo de inmediato. Implementado, verificado y cerrado.
