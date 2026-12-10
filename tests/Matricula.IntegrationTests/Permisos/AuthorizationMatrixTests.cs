using System.Net;
using System.Text;
using System.Text.RegularExpressions;

using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Matricula.IntegrationTests.Permisos;

/// <summary>
/// Quién puede llamar a cada uno de los 79 endpoints (RF-13 a RF-15 y §2.2 de los requerimientos): sin token
/// (<c>401</c>), con un rol sin permiso (<c>403</c>), con una contraseña temporal pendiente de cambiar (<c>403 RN-24</c>)
/// y, en lo permitido, que la autorización deje pasar. Recorre <see cref="AccessMatrix"/>, que es la sección A de
/// <c>tasks/14-pruebas-integracion/cobertura.md</c>. Los <c>403</c> que dependen del recurso (lo propio frente a lo ajeno,
/// RN-18) los prueba la clase de cada endpoint.
/// <para>
/// Un <c>[Theory]</c> por tipo de caso, con el trait <c>Case</c> fijo, y el endpoint y la cuenta en los parámetros
/// (se ven en el nombre de cada caso). Los traits de xUnit son por método, así que <c>Endpoint</c> no se puede
/// filtrar por fila: para un endpoint, <c>--filter "DisplayName~GET /api/v1/aulas"</c>.
/// </para>
/// Spec: <c>specs/SPEC-14-pruebas-integracion.md</c>. Matriz: sección A.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class AuthorizationMatrixTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    public static TheoryData<string, Cuenta> Cases(Cuenta[] cuentas, params string[] esperados)
    {
        var data = new TheoryData<string, Cuenta>();
        foreach (var fila in AccessMatrix.Rows)
        {
            foreach (var cuenta in cuentas.Where(c => esperados.Contains(fila.Expected(c))))
            {
                data.Add(fila.Endpoint, cuenta);
            }
        }

        return data;
    }

    private static readonly Cuenta[] Roles = [Cuenta.Administrador, Cuenta.Profesor, Cuenta.Estudiante];

    public static TheoryData<string, Cuenta> AnonymousRejected => Cases([Cuenta.Anonimo], AccessMatrix.Unauthorized);

    public static TheoryData<string, Cuenta> AnonymousAllowed => Cases([Cuenta.Anonimo], AccessMatrix.Ok);

    public static TheoryData<string, Cuenta> RoleRejected => Cases(Roles, AccessMatrix.Forbidden);

    public static TheoryData<string, Cuenta> RoleAllowed => Cases(Roles, AccessMatrix.Ok);

    public static TheoryData<string, Cuenta> TemporalRejected => Cases([Cuenta.Temporal], AccessMatrix.Forbidden);

    public static TheoryData<string, Cuenta> TemporalAllowed => Cases([Cuenta.Temporal], AccessMatrix.Ok);

    [Theory(DisplayName = "Sin token, un endpoint protegido responde 401")]
    [MemberData(nameof(AnonymousRejected))]
    [Trait(TestTraits.Case, TestCases.Unauthenticated)]
    public async Task Anonymous_ProtectedEndpoint_Returns401(string endpoint, Cuenta cuenta)
    {
        var response = await SendAsync(endpoint, cuenta);

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    [Theory(DisplayName = "Sin token, un endpoint anónimo no exige sesión")]
    [MemberData(nameof(AnonymousAllowed))]
    [Trait(TestTraits.Case, TestCases.Unauthenticated)]
    public async Task Anonymous_PublicEndpoint_IsNotRejected(string endpoint, Cuenta cuenta)
    {
        var response = await SendAsync(endpoint, cuenta);

        await AssertNotRejectedAsync(response);
    }

    [Theory(DisplayName = "Con un rol sin permiso responde 403")]
    [MemberData(nameof(RoleRejected))]
    [Trait(TestTraits.Case, TestCases.Forbidden)]
    public async Task Role_WithoutPermission_Returns403(string endpoint, Cuenta cuenta)
    {
        var response = await SendAsync(endpoint, cuenta);

        var problem = await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.Forbidden);
        // Un 403 por rol no es el del cambio de contraseña pendiente: la cuenta ya tiene contraseña definitiva.
        Assert.False(problem.TryGetProperty("code", out var code) && code.GetString() == "RN-24");
    }

    [Theory(DisplayName = "Con un rol con permiso la autorización deja pasar")]
    [MemberData(nameof(RoleAllowed))]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Role_WithPermission_IsNotRejected(string endpoint, Cuenta cuenta)
    {
        var response = await SendAsync(endpoint, cuenta);

        await AssertNotRejectedAsync(response);
    }

    [Theory(DisplayName = "Con la contraseña temporal sin cambiar responde 403 (RN-24)")]
    [MemberData(nameof(TemporalRejected))]
    [Trait(TestTraits.Case, TestCases.PasswordChangePending)]
    [Trait(TestTraits.Rule, "RN-24")]
    public async Task Temporal_ProtectedEndpoint_Returns403Rn24(string endpoint, Cuenta cuenta)
    {
        var response = await SendAsync(endpoint, cuenta);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Forbidden, "RN-24");
    }

    [Theory(DisplayName = "Con la contraseña temporal sin cambiar se puede hacer el cambio obligatorio y cerrar sesión (RN-24)")]
    [MemberData(nameof(TemporalAllowed))]
    [Trait(TestTraits.Case, TestCases.PasswordChangePending)]
    [Trait(TestTraits.Rule, "RN-24")]
    public async Task Temporal_AllowedEndpoint_IsNotRejected(string endpoint, Cuenta cuenta)
    {
        var response = await SendAsync(endpoint, cuenta);

        await AssertNotRejectedAsync(response);
    }

    [Fact(DisplayName = "La matriz de acceso tiene exactamente los endpoints que expone la API")]
    [Trait(TestTraits.Case, TestCases.Infrastructure)]
    public void Matrix_ListsEveryApiEndpoint()
    {
        // Si se agrega, quita o renombra un endpoint, esta prueba falla hasta que se actualicen AccessMatrix y la
        // sección A de cobertura.md: ningún endpoint queda sin su fila de acceso.
        var expuestos = Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [])
                .Select(m => $"{m} /{RemoveConstraints(e.RoutePattern.RawText ?? "")}"))
            .Where(e => e.Contains(" /api/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();
        var enLaMatriz = AccessMatrix.Rows.Select(r => r.Endpoint).Order(StringComparer.Ordinal).ToList();

        Assert.Equal(79, enLaMatriz.Count);
        Assert.Equal(enLaMatriz.Count, enLaMatriz.Distinct().Count());
        Assert.Equal(enLaMatriz, expuestos);
    }

    // {id:int} → {id}, como se escriben las rutas en la matriz y en los traits.
    private static string RemoveConstraints(string template) => Regex.Replace(template, @"\{(\w+):[^}]+\}", "{$1}");

    private async Task<HttpResponseMessage> SendAsync(string endpoint, Cuenta cuenta)
    {
        var fila = AccessMatrix.Find(endpoint);
        var client = cuenta switch
        {
            Cuenta.Administrador => (await Auth.AsAdministradorAsync()).Client,
            Cuenta.Profesor => (await Auth.AsProfesorAsync()).Client,
            Cuenta.Estudiante => (await Auth.AsEstudianteAsync()).Client,
            Cuenta.Temporal => (await Auth.AsTemporalAsync(Rol.Estudiante)).Client,
            _ => Anonymous()
        };

        using var request = new HttpRequestMessage(new HttpMethod(fila.Method), new Uri(fila.Path, UriKind.Relative));
        if (fila.Method is "POST" or "PUT")
        {
            request.Content = new StringContent(fila.Body ?? "{}", Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(request);
    }

    private HttpClient? _anonymous;

    private HttpClient Anonymous() => _anonymous ??= CreateAnonymousClient();

    public override Task DisposeAsync()
    {
        _anonymous?.Dispose();
        return base.DisposeAsync();
    }

    /// <summary>
    /// La autorización dejó pasar: la respuesta no es un 401 ni un 403. Lo que sigue (400 por el cuerpo vacío, 404 por
    /// el id de ejemplo, 200) es del endpoint y lo prueba su clase.
    /// </summary>
    private static async Task AssertNotRejectedAsync(HttpResponseMessage response)
    {
        Assert.True(
            response.StatusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden),
            $"Se esperaba que la autorización dejara pasar y llegó {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }
}
