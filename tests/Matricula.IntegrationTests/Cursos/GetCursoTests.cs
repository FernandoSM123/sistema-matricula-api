using System.Net;

using Matricula.Application.Cursos;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Cursos;

/// <summary>
/// <c>GET /api/v1/cursos/{id}</c>: detalle de un curso (RF-31).
/// Pueden llamarlo: Administrador, Profesor y Estudiante. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 45.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetCursoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/cursos/{id}";

    [Fact(DisplayName = "Devuelve el detalle del curso")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_Existing_ReturnsDetail()
    {
        var curso = await Data.CreateCursoAsync(nombre: "Redes", codigo: "RED-201", nivel: NivelCurso.Avanzado);
        var profesor = await Auth.AsProfesorAsync();

        var detalle = await (await profesor.Client.GetPathAsync($"/api/v1/cursos/{curso.Id}")).ReadAsAsync<CursoResponse>();

        Assert.Equal((curso.Id, "RED-201", "Redes", NivelCurso.Avanzado, 40, 50000m), (detalle.Id, detalle.Codigo, detalle.Nombre, detalle.Nivel, detalle.DuracionHoras, detalle.Costo));
    }

    [Fact(DisplayName = "Un curso inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Get_Unknown_Returns404()
    {
        var profesor = await Auth.AsProfesorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await profesor.Client.GetPathAsync("/api/v1/cursos/999999"), HttpStatusCode.NotFound);
    }
}
