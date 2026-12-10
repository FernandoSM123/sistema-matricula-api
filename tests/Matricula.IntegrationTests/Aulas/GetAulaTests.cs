using System.Net;

using Matricula.Application.Aulas;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Aulas;

/// <summary>
/// <c>GET /api/v1/aulas/{id}</c>: detalle de un aula (RF-35).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 53.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetAulaTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/aulas/{id}";

    [Fact(DisplayName = "Devuelve el detalle del aula, también inactiva")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_Existing_ReturnsDetail()
    {
        var aula = await Data.CreateAulaAsync(capacidad: 18, activo: false, codigo: "LAB-7", ubicacion: "Anexo");
        var admin = await Auth.AsAdministradorAsync();

        var detalle = await (await admin.Client.GetPathAsync($"/api/v1/aulas/{aula.Id}")).ReadAsAsync<AulaResponse>();

        Assert.Equal((aula.Id, "LAB-7", "Anexo", 18, false), (detalle.Id, detalle.Codigo, detalle.Ubicacion, detalle.Capacidad, detalle.Activo));
    }

    [Fact(DisplayName = "Un aula inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Get_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.GetPathAsync("/api/v1/aulas/999999"), HttpStatusCode.NotFound);
    }
}
