using System.Net;

using Matricula.Application.Cursos;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Cursos;

/// <summary>
/// <c>POST /api/v1/cursos/{id}/reactivar</c>: el curso vuelve al catálogo (RF-33, RN-39).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 43.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ReactivateCursoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/cursos/{id}/reactivar";

    [Fact(DisplayName = "Reactiva el curso y repetirlo responde igual (RN-39)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-39")]
    public async Task Reactivate_Inactive_IsActiveAndIdempotent()
    {
        var curso = await Data.CreateCursoAsync(activo: false);
        var admin = await Auth.AsAdministradorAsync();
        var path = $"/api/v1/cursos/{curso.Id}/reactivar";

        await (await admin.Client.PostJsonAsync(path, null)).ShouldBeAsync(HttpStatusCode.NoContent);
        await (await admin.Client.PostJsonAsync(path, null)).ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.True((await (await admin.Client.GetPathAsync($"/api/v1/cursos/{curso.Id}")).ReadAsAsync<CursoResponse>()).Activo);
    }

    [Fact(DisplayName = "Un curso inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Reactivate_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.PostJsonAsync("/api/v1/cursos/999999/reactivar", null), HttpStatusCode.NotFound);
    }
}
