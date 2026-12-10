using System.Net;

using Matricula.Application.Errores;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Errores;

/// <summary>
/// <c>GET /api/v1/errores/{id}</c>: detalle técnico de un error, con la excepción completa (RF-60).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-registro-errores.md</c>. Matriz: sección B, fila 79.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetErrorTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/errores/{id}";

    [Fact(DisplayName = "Devuelve el detalle técnico con la excepción")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_Existing_ReturnsDetalle()
    {
        var error = await Data.CreateRegistroErrorAsync(DateTimeOffset.UtcNow, OrigenError.Peticion, "Fallo detallado", "/api/v1/cursos");
        var admin = await Auth.AsAdministradorAsync();

        var detalle = await (await admin.Client.GetPathAsync($"/api/v1/errores/{error.Id}")).ReadAsAsync<RegistroErrorDetailResponse>();

        Assert.Equal((error.Id, OrigenError.Peticion, "Fallo detallado", "GET", "/api/v1/cursos", error.TraceId),
            (detalle.Id, detalle.Origen, detalle.Mensaje, detalle.Metodo, detalle.Ruta, detalle.TraceId));
        Assert.Contains("InvalidOperationException: Fallo detallado", detalle.Detalle, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Un error inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Get_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.GetPathAsync("/api/v1/errores/999999"), HttpStatusCode.NotFound);
    }
}
