# COR-11: Paquetes NuGet con vulnerabilidades conocidas

| Estado | Fecha | Origen | Módulos afectados |
|---|---|---|---|
| **Cerrado** (implementado en la tarea T3 de [despliegue](../tasks/16-despliegue/todo.md)) | 2026-12-15 | La primera corrida de la CI ([PR #21](https://github.com/FernandoSM123/sistema-matricula-api/pull/21)) | Todos los proyectos (`*.csproj`) y el workflow de la CI |

## Contexto

La primera corrida de la CI falló al restaurar, antes de compilar. NuGet revisa las vulnerabilidades conocidas de los paquetes (*NuGet Audit*) y, con `TreatWarningsAsErrors`, las advertencias `NU1902` y `NU1903` son errores. En el equipo del usuario no aparecían porque la restauración estaba en caché y no se volvía a evaluar. La CI restaura desde cero y las detectó.

El usuario aprobó corregirlo dentro de T3.

| Punto | Tema | Decisión | Estado |
|---|---|---|---|
| C-01 | `Microsoft.Extensions.Identity.Core` 10.0.12 | Subir los paquetes de Microsoft al parche 10.0.16 | Completado |
| C-02 | `Microsoft.Bcl.Cryptography` 10.0.2 (transitivo) | Fijarlo en 10.0.16 con una referencia directa | Completado |
| C-03 | Acciones de GitHub con Node 20 | Usar las versiones con Node 24 | Completado |
| C-04 | Regla CA2026 del SDK de la CI | Usar `JsonElement.Parse` | Completado |

---

## C-01: `Microsoft.Extensions.Identity.Core` 10.0.12

**Problema.** Tiene dos vulnerabilidades conocidas, una moderada ([GHSA-47j5-f64q-w7xc](https://github.com/advisories/GHSA-47j5-f64q-w7xc)) y una alta ([GHSA-fq9x-gv3c-8fxr](https://github.com/advisories/GHSA-fq9x-gv3c-8fxr)). La API lo usa por `PasswordHasher<T>` (`docs/arquitectura.md` §1).

**Decisión.** Subir al último parche de .NET 10 (10.0.16) todos los paquetes 10.0.x de Microsoft, no solo el vulnerable, para que no queden versiones mezcladas del mismo *release*: `Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.AspNetCore.OpenApi`, `Microsoft.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.Design`, `Microsoft.Extensions.Hosting.Abstractions`, `Microsoft.Extensions.Identity.Core`, `System.Security.Cryptography.Pkcs` y `Microsoft.AspNetCore.Mvc.Testing`. Son parches de seguridad y corrección: no se pasa a .NET 11.

**Cambio.** `src/Matricula.Api/Matricula.Api.csproj`, `src/Matricula.Application/Matricula.Application.csproj`, `src/Matricula.Infrastructure/Matricula.Infrastructure.csproj`, `tests/Matricula.IntegrationTests/Matricula.IntegrationTests.csproj`.

## C-02: `Microsoft.Bcl.Cryptography` 10.0.2

**Problema.** Tiene una vulnerabilidad alta ([GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg)). Llega de forma transitiva: `JwtBearer` → `Microsoft.IdentityModel.Tokens` 8.19.2 → `Microsoft.Bcl.Cryptography` 10.0.2.

**Verificación.** Con `JwtBearer` 10.0.16 (C-01) la versión transitiva sigue siendo 10.0.2: la restauración con `--force-evaluate` sigue dando `NU1903`.

**Decisión.** Una referencia directa a `Microsoft.Bcl.Cryptography` 10.0.16 en `Matricula.Api`, con un comentario que explica por qué y cuándo quitarla. Es el mismo patrón que ya se usa con `System.Security.Cryptography.Pkcs` en Infrastructure, por MimeKit.

**Cambio.** `src/Matricula.Api/Matricula.Api.csproj`.

## C-03: Acciones de GitHub con Node 20

**Problema.** La corrida avisó que `actions/checkout@v4`, `actions/setup-dotnet@v4` y `actions/upload-artifact@v4` usan Node 20, que GitHub deprecó y ya fuerza a Node 24.

**Decisión.** Usar las últimas versiones mayores: `actions/checkout@v7`, `actions/setup-dotnet@v6` y `actions/upload-artifact@v7`.

**Cambio.** `.github/workflows/ci.yml`.

## C-04: Regla CA2026 del SDK de la CI

**Problema.** La segunda corrida pasó la restauración y falló al compilar con `CA2026` ("usar `JsonElement.Parse` en lugar de `JsonDocument.Parse(...).RootElement`"), en `ProblemDetailsAssertions` y `AuditRulesTests`. La CI instala el último SDK de .NET 10 (`dotnet-version: 10.0.x`), que trae esa regla; el SDK local (10.0.400) no la reporta. Con `AnalysisLevel` `latest-recommended` y las advertencias como errores, una regla nueva del SDK rompe la compilación.

**Decisión.** Corregir las dos líneas con `JsonElement.Parse`, que además no deja un `JsonDocument` sin liberar. Los demás usos de `JsonDocument.Parse` ya lo liberan con `using`. No se fija la versión del SDK con un `global.json`: que la CI use el SDK más nuevo sirve para detectar reglas nuevas antes de que lleguen al equipo del usuario.

**Cambio.** `tests/Matricula.IntegrationTests/Infrastructure/ProblemDetailsAssertions.cs`, `tests/Matricula.UnitTests/Domain/AuditRulesTests.cs`.

## Verificación

- `dotnet restore --force-evaluate` sin `NU19xx` y `dotnet list package --vulnerable --include-transitive` sin paquetes vulnerables.
- `dotnet build -c Release` sin advertencias; 1193 pruebas unitarias y 1158 de integración en verde (en `Release`, porque la API del usuario estaba corriendo y bloqueaba `bin/Debug`).
- La CI del PR #21 en verde (corrida 49596746339): 1193 unitarias y 1158 de integración en Linux.

## Historial

- 2026-12-15: detectado por la primera corrida de la CI. El usuario aprobó corregirlo en `despliegue` T3. Implementado y verificado en local.
- 2026-12-15: la segunda corrida de la CI falló al compilar por CA2026 (C-04). Corregido; build en Release sin advertencias y las dos suites en verde en local.
- 2026-12-15: la tercera corrida de la CI (49596746339) pasó en verde. Cerrado.
