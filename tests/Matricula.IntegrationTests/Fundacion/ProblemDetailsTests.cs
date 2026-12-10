using System.Net;
using System.Net.Http.Json;
using System.Text;

using Matricula.Application.Aulas;
using Matricula.Application.Auth;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Fundacion;

/// <summary>
/// El contrato de los errores, común a todos los endpoints (módulo fundacion, docs/arquitectura.md §3): cada error
/// llega como <c>ProblemDetails</c> con su status y <c>traceId</c>, y los de reglas con su <c>code</c>. Usa endpoints de
/// ejemplo (login y aulas); cada endpoint prueba sus propios casos en su clase.
/// Matriz: sección C, filas "Contrato de ProblemDetails" y "Unicidad en la BD".
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ProblemDetailsTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private static readonly Uri Aulas = new("/api/v1/aulas", UriKind.Relative);
    private static readonly Uri Login = new("/api/v1/auth/login", UriKind.Relative);

    [Fact(DisplayName = "Un dato inválido responde 400 con el campo en errors y el traceId")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/auth/login")]
    [Trait(TestTraits.Case, TestCases.Validation)]
    public async Task Validation_InvalidField_Returns400WithFieldAndTraceId()
    {
        using var client = CreateAnonymousClient();

        // El correo vacío lo rechaza FluentValidation, antes de llegar al servicio.
        var response = await client.PostAsJsonAsync(Login, new LoginRequest("", "Prueba2026"));

        await ProblemDetailsAssertions.AssertValidationAsync(response, "Correo");
    }

    [Theory(DisplayName = "Un cuerpo ausente o que no es JSON responde 400 con ProblemDetails")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/auth/login")]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("")]               // sin cuerpo
    [InlineData("{ correo: ")]     // JSON roto
    public async Task Validation_MissingOrBrokenBody_Returns400(string cuerpo)
    {
        using var client = CreateAnonymousClient();
        using var contenido = new StringContent(cuerpo, Encoding.UTF8, "application/json");

        var response = await client.PostAsync(Login, contenido);

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact(DisplayName = "Un número enviado como texto responde 400 (COR-03)")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/aulas")]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [Trait(TestTraits.Rule, "COR-03")]
    public async Task Validation_NumberAsString_Returns400()
    {
        var admin = await Auth.AsAdministradorAsync();
        using var contenido = new StringContent(
            """{ "codigo": "LAB-1", "ubicacion": null, "capacidad": "30" }""", Encoding.UTF8, "application/json");

        // JsonNumberHandling.Strict: "30" no se acepta como número, aunque sea convertible.
        var response = await admin.Client.PostAsync(Aulas, contenido);

        await ProblemDetailsAssertions.AssertValidationAsync(response, "capacidad");
    }

    [Fact(DisplayName = "Una regla incumplida responde 409 con su code y un mensaje legible")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/aulas")]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task BusinessRule_DuplicateCodigo_Returns409WithCode()
    {
        var admin = await Auth.AsAdministradorAsync();
        var existente = await Data.CreateAulaAsync();

        // El servicio detecta el código repetido antes de guardar.
        var response = await admin.Client.PostAsJsonAsync(Aulas, new CreateAulaRequest(existente.Codigo, null, 25));

        var problem = await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-13");
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("detail").GetString()));
    }

    [Fact(DisplayName = "Un recurso inexistente responde 404 con ProblemDetails")]
    [Trait(TestTraits.Endpoint, "GET /api/v1/aulas/{id}")]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task NotFound_UnknownId_Returns404Problem()
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.GetAsync(new Uri("/api/v1/aulas/999999", UriKind.Relative));

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Sin token responde 401 con ProblemDetails")]
    [Trait(TestTraits.Endpoint, "GET /api/v1/aulas")]
    [Trait(TestTraits.Case, TestCases.Unauthenticated)]
    public async Task Unauthenticated_NoToken_Returns401Problem()
    {
        using var client = CreateAnonymousClient();

        var response = await client.GetAsync(Aulas);

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Un rol sin permiso responde 403 con ProblemDetails")]
    [Trait(TestTraits.Endpoint, "GET /api/v1/aulas")]
    [Trait(TestTraits.Case, TestCases.Forbidden)]
    public async Task Forbidden_RoleWithoutPermission_Returns403Problem()
    {
        // Las aulas son solo para administradores y profesores.
        var estudiante = await Auth.AsEstudianteAsync();

        var response = await estudiante.Client.GetAsync(Aulas);

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.Forbidden);
    }

    [Fact(DisplayName = "Crear responde 201 con un Location que lleva al recurso creado")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/aulas")]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Create_Valid_Returns201WithWorkingLocation()
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostAsJsonAsync(Aulas, new CreateAulaRequest("LAB-2", "Edificio A", 25));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var creado = await admin.Client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, creado.StatusCode);
    }

    [Fact(DisplayName = "Varios duplicados simultáneos responden 409 RN-13 sin exponer la restricción de la BD")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/aulas")]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task UniqueViolation_ConcurrentDuplicates_Return409WithoutConstraintName()
    {
        // Peticiones simultáneas con el mismo código pueden pasar todas la validación del servicio; entonces el índice
        // único de la BD rechaza las demás y el manejador global responde RN-13. Cuál camino toma cada una depende del
        // orden, pero ninguna puede dar 500 ni nombrar la restricción (ix_…).
        var admin = await Auth.AsAdministradorAsync();
        var peticiones = Enumerable.Range(0, 6)
            .Select(_ => admin.Client.PostAsJsonAsync(Aulas, new CreateAulaRequest("LAB-DUP", null, 25)));

        var respuestas = await Task.WhenAll(peticiones);

        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Created);
        foreach (var rechazo in respuestas.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            var problem = await ProblemDetailsAssertions.AssertCodeAsync(rechazo, HttpStatusCode.Conflict, "RN-13");
            Assert.DoesNotContain("ix_", problem.GetRawText(), StringComparison.OrdinalIgnoreCase);
        }

        // Y en la BD quedó una sola aula con ese código.
        Assert.Equal(1, await Db.QueryAsync(db => db.Aulas.CountAsync(a => a.Codigo == "LAB-DUP")));
    }
}
