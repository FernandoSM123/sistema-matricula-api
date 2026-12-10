# Pruebas de integración

Levantan la API completa en memoria (`WebApplicationFactory<Program>`) sobre una BD PostgreSQL real, `matricula_tests`, y la prueban por HTTP: endpoints, validaciones, permisos, reglas de negocio y efectos (correos, auditoría, sesiones). Diseño en [`specs/SPEC-14-pruebas-integracion.md`](../../specs/SPEC-14-pruebas-integracion.md); qué cubre cada prueba, en la matriz [`tasks/14-pruebas-integracion/cobertura.md`](../../tasks/14-pruebas-integracion/cobertura.md).

## Requisitos

- **PostgreSQL local** corriendo (el mismo del desarrollo). No se usa Docker.
- Un usuario que pueda **crear y borrar bases de datos** (`CREATEDB`); `postgres` puede.
- La BD `matricula_tests` **no hace falta crearla**: cada corrida la borra y la vuelve a crear con las migraciones.

## Cadena de conexión

Se toma, en este orden:
1. La variable de entorno `ConnectionStrings__MatriculaTests`.
2. `ConnectionStrings:MatriculaTests` en los user-secrets de la API (el mismo `secrets.json` del desarrollo; ver `secrets.example.json` y el README de la raíz):
   ```json
   "ConnectionStrings:MatriculaTests": "Host=localhost;Port=5432;Database=matricula_tests;Username=postgres;Password=TU_CONTRASEÑA"
   ```
3. Si no hay ninguna: `Host=localhost;Port=5432;Database=matricula_tests;Username=postgres;Password=postgres`.

**Guarda:** el nombre de la BD debe terminar en `_tests`. Si no, la corrida se detiene antes de abrir ninguna conexión, para que nunca se borre la BD de desarrollo `matricula`.

## Correr

```bash
dotnet test tests/Matricula.IntegrationTests            # toda la suite
dotnet test                                             # unitarias + integración (también necesita PostgreSQL)
```

**Buscar y correr una parte** con los traits de cada prueba:

```bash
dotnet test tests/Matricula.IntegrationTests --filter "Rule=RN-03"                          # todo lo que verifica una regla
dotnet test tests/Matricula.IntegrationTests --filter "Endpoint=POST /api/v1/matriculas"    # todo lo de un endpoint
dotnet test tests/Matricula.IntegrationTests --filter "Case=Forbidden"                      # un tipo de caso
dotnet test tests/Matricula.IntegrationTests --filter "DisplayName~POST /api/v1/aulas"     # una fila de la matriz de acceso
dotnet test tests/Matricula.IntegrationTests --filter "FullyQualifiedName~Matriculas"       # una carpeta
dotnet test tests/Matricula.IntegrationTests --list-tests                                   # ver todas, con su descripción
```

| Trait | Valores |
|---|---|
| `Endpoint` | Método y ruta completa: `GET /api/v1/aulas/{id}`. En `Permisos/AuthorizationMatrixTests` el endpoint va en el nombre del caso, no en el trait (Ajustes de la matriz) |
| `Case` | `HappyPath`, `Unauthenticated`, `Forbidden`, `PasswordChangePending`, `Validation`, `NotFound`, `BusinessRule`, `Listing`, `SideEffect`, `Infrastructure` |
| `Rule` | Código de la regla: `RN-03`, `RF-53`, `COR-03`; puede repetirse |

## Cómo funciona

| Pieza | Qué hace |
|---|---|
| `Infrastructure/TestDatabase` | Guarda `_tests`, recreación con las migraciones (una vez por corrida) y `TRUNCATE` de todas las tablas antes de cada prueba |
| `Infrastructure/MatriculaApiFactory` | La API en el entorno `Testing`, con la BD de pruebas, el correo y el reloj falsos, sin la depuración de errores y con una IP por petición |
| `Infrastructure/IntegrationTestBase` | Base de cada clase: vacía la BD, el correo y el reloj antes de cada prueba; da acceso a `Data`, `Auth`, `Db`, `Email` y `Clock` |
| `Data` (`TestDataBuilder`) | Prepara datos con las entidades del dominio: personas, cursos, aulas, periodos relativos a hoy, grupos en cualquier estado, matrículas, registros de error y hashes de contraseña. **Toda escritura fuera de la API va aquí** |
| `Auth` (`TestAuth`) | Cuentas con sesión por rol (`AsAdministradorAsync`, `NewEstudianteAsync`, `AsTemporalAsync`…), con un login real |
| `Db` (`DbAssertions`) | Lee lo que quedó guardado, con un contexto nuevo **sin seguimiento de cambios**: un `SaveChangesAsync` dentro de `Db.QueryAsync` no guarda nada (T12) |
| `Email` (`FakeEmailSender`) | Los correos enviados; `LastTemporaryPasswordFor(correo)` da la temporal; `FailAll = true` simula un servidor caído, y `Failed` guarda esos intentos para revisar que su contenido no llegue al registro de errores |
| `Clock` (`TestTimeProvider`) | Adelanta el reloj de la API (`Clock.Advance(...)`) |
| `ProblemDetailsAssertions` | Verifica status, `application/problem+json`, `traceId`, `code` y los campos de `errors` |

**Fechas:** el token de acceso se valida con el reloj real, así que adelantar `Clock` más de 1 minuto invalida los tokens que se emitan después. Las reglas de fechas del periodo (RN-04, RN-10) se prueban con datos: `Data.CreatePeriodoAsync(limiteRetiro: -1)` crea un periodo cuya fecha límite de retiro fue ayer. `Clock` solo se adelanta para lo que no necesita un token vigente: el vencimiento de las temporales y el fin de la sesión.

## Cómo se escribe una prueba

```csharp
/// <summary>
/// <c>POST /api/v1/me/matriculas</c>: un estudiante se matricula a sí mismo (RF-51).
/// Puede llamarlo: Estudiante. Reglas: RN-02 a RN-06 y RN-11.
/// Spec: <c>specs/SPEC-07-matriculas.md</c>. Matriz: fila 17.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class EnrollMeTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/me/matriculas";

    [Fact(DisplayName = "No se puede matricular en un grupo sin cupo (RN-03)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-03")]
    public async Task EnrollMe_GrupoWithoutCupo_Returns409()
    {
        // Cupo 1 y otra estudiante ya matriculada: el grupo queda lleno antes de la petición.
        var grupo = await Data.CreateGrupoAbiertoAsync(cupo: 1);
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);
        var estudiante = await Auth.AsEstudianteAsync();

        var response = await estudiante.Client.PostAsJsonAsync(new Uri("/api/v1/me/matriculas", UriKind.Relative), new { grupoId = grupo.Id });

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-03");
        // El rechazo no debe tocar el contador: sigue en 1.
        Assert.Equal(1, await Db.CuposOcupadosAsync(grupo.Id));
    }
}
```

### Lista de verificación para una prueba nueva

- [ ] La clase está en la carpeta de su funcionalidad (en español), lleva `[Collection(IntegrationTestCollection.Name)]` y hereda de `IntegrationTestBase`.
- [ ] La clase tiene su `<summary>`: endpoint, roles que pueden llamarlo, reglas que cubre, spec del módulo y fila de la matriz.
- [ ] El método se llama `Metodo_Escenario_Resultado`, en inglés.
- [ ] `DisplayName` en español, sin punto final y con la regla entre paréntesis (COR-04).
- [ ] Traits `Endpoint` y `Case`, y `Rule` por cada regla que verifica, con las constantes de `TestTraits` y `TestCases`.
- [ ] Un comentario que explica por qué los datos preparados provocan el caso, y otro en cada verificación que no sea obvia. En los `InlineData`, qué representa cada fila.
- [ ] Preparar con `Data`, actuar por HTTP, verificar la respuesta (y la BD con `Db` si la regla lo exige). Las rutas, literales.
- [ ] La fila de la matriz (`cobertura.md`) actualizada en el mismo commit.

## Reglas

- **Nunca** apuntar a la BD de desarrollo, ni usar InMemory, SQLite o Docker.
- El `TRUNCATE` de `TestDatabase` es el único SQL manual permitido, y solo aquí: limpia entre pruebas.
- Si una prueba revela un bug, no se adapta la prueba al bug: se registra como un COR y se corrige aparte.
