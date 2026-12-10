using System.Net;

using Matricula.Application.Periodos;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Periodos;

/// <summary>
/// <c>GET /api/v1/periodos/{id}</c>: detalle de un periodo (RF-40).
/// Pueden llamarlo: Administrador, Profesor y Estudiante. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 58.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetPeriodoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/periodos/{id}";

    [Fact(DisplayName = "Devuelve el periodo con sus cinco fechas")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_Existing_ReturnsDetail()
    {
        var periodo = await Data.CreatePeriodoAsync(nombre: "2027-I");
        var estudiante = await Auth.AsEstudianteAsync();

        var detalle = await (await estudiante.Client.GetPathAsync($"/api/v1/periodos/{periodo.Id}")).ReadAsAsync<PeriodoResponse>();

        Assert.Equal(
            (periodo.Id, "2027-I", periodo.InicioMatricula, periodo.FinMatricula, periodo.InicioClases, periodo.FinClases, periodo.FechaLimiteRetiro),
            (detalle.Id, detalle.Nombre, detalle.InicioMatricula, detalle.FinMatricula, detalle.InicioClases, detalle.FinClases, detalle.FechaLimiteRetiro));
    }

    [Fact(DisplayName = "Un periodo inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Get_Unknown_Returns404()
    {
        var estudiante = await Auth.AsEstudianteAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await estudiante.Client.GetPathAsync("/api/v1/periodos/999999"), HttpStatusCode.NotFound);
    }
}
