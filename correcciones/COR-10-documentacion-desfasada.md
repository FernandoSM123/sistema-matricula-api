# COR-10: Frases desfasadas en la documentación viva

| Estado | Fecha | Origen | Módulos afectados |
|---|---|---|---|
| **Cerrado** (implementado en la tarea T1 de [despliegue](../tasks/16-despliegue/todo.md)) | 2026-12-15 | Análisis general del proyecto, antes de planear el despliegue | Ninguno en el código; solo `AGENTS.md`, `specs/mapa-modulos.md` y `docs/arquitectura.md` |

## Contexto

Al analizar el proyecto completo después de cerrar `modo-demo`, aparecieron tres frases de la documentación viva que ya no describen el código ni las decisiones vigentes. Ninguna afecta el comportamiento de la API. Las specs, planes y tareas de los módulos cerrados no se corrigen: son históricos (decisión 15 del mapa).

El usuario decidió registrarlo como COR-10 y corregirlo como la primera tarea del módulo `despliegue`.

| Punto | Tema | Decisión | Estado |
|---|---|---|---|
| C-01 | Numeración de los módulos en `AGENTS.md` | Dejar de nombrar el último módulo | Completado |
| C-02 | Fila de `datos-prueba` en el mapa | Decir que siembra en cualquier entorno | Completado |
| C-03 | Correo del autor en la auditoría (`docs/arquitectura.md` §5.1) | Describir lo que decidió SPEC-08 | Completado |

---

## C-01: Numeración de los módulos en `AGENTS.md`

**Problema.** *Fuentes de verdad* dice que `<nn>` va de "01 `fundacion` … 14 `pruebas-integracion`", pero ya existe el módulo 15 `modo-demo`, y `despliegue` será el 16.

**Verificación en el código.** `specs/` tiene `SPEC-15-modo-demo.md` y `tasks/` tiene `15-modo-demo/`.

**Decisión.** Que la frase no nombre el último módulo, para que no vuelva a quedar desfasada: "`<nn>` es el número de dos cifras del módulo en el orden de construcción de `specs/mapa-modulos.md` (empieza en 01 `fundacion`); un módulo nuevo toma el siguiente".

**Documentos afectados:** `AGENTS.md`.

## C-02: Fila de `datos-prueba` en el mapa

**Problema.** La tabla de módulos de `specs/mapa-modulos.md` dice que `datos-prueba` siembra "al arrancar en `Development` con `TestData:Enabled`". Desde `modo-demo` T5 ya no exige `Development` (decisión 19, que ajustó la 13). La decisión 13 ya tiene la nota del ajuste; la fila de la tabla no.

**Verificación en el código.** `TestDataSeedService.RunAsync` no recibe el entorno, y `Program.cs` llama a `SeedTestDataAsync` sin él.

**Decisión.** La fila dice "al arrancar con `TestData:Enabled`, en cualquier entorno (desde `modo-demo`), siembra en una BD vacía…". El resto de la fila no cambia.

**Documentos afectados:** `specs/mapa-modulos.md`.

## C-03: Correo del autor en la auditoría

**Problema.** `docs/arquitectura.md` §5.1 dice: "Hoy `ICurrentUser` no expone el correo; la spec del módulo decide si se agrega como claim del token o si se lee de la cuenta al guardar". La spec ya lo decidió.

**Verificación en el código.** SPEC-08, supuesto 3: `UsuarioCorreo` se lee de la cuenta en la BD al guardar, con una consulta por clave primaria sin seguimiento, solo si hay registros que escribir y hay un usuario. `ICurrentUser` sigue sin exponer el correo. Confirmado en `AuditCapture.GetAuthorAsync` (`src/Matricula.Infrastructure/Persistence/Audit/AuditCapture.cs`), que consulta `Usuario.Correo` por id con `AsNoTracking`.

**Decisión.** Reemplazar la frase por lo que hace el código, citando SPEC-08.

**Documentos afectados:** `docs/arquitectura.md`.

## Verificación

- Cada frase nueva se contrasta con el código citado en su punto.
- Una búsqueda de las frases viejas no las encuentra en la documentación viva.

## Historial

- 2026-12-15: detectado al analizar el proyecto. El usuario decidió registrarlo como COR-10 y hacerlo en `despliegue` T1.
- 2026-12-15: implementado en `despliegue` T1. Verificado: `TestDataSeedService.RunAsync(CancellationToken)` no recibe el entorno, `AuditCapture.GetAuthorAsync` lee el correo de la cuenta, y una búsqueda de las tres frases viejas en `AGENTS.md`, `README.md`, `docs/` y el mapa no encuentra ninguna. Sin cambios de código, así que no se corrieron las suites. Cerrado.
