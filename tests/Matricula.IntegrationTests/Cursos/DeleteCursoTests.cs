using System.Net;

using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Cursos;

/// <summary>
/// <c>DELETE /api/v1/cursos/{id}</c>: elimina un curso que nunca tuvo grupos (RF-33).
/// Puede llamarlo: Administrador. Reglas: RN-34. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 44.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class DeleteCursoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "DELETE /api/v1/cursos/{id}";

    [Fact(DisplayName = "Elimina un curso sin grupos")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Delete_WithoutGrupos_Returns204()
    {
        var curso = await Data.CreateCursoAsync();
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.DeletePathAsync($"/api/v1/cursos/{curso.Id}")).ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.False(await Db.QueryAsync(db => db.Cursos.AnyAsync(c => c.Id == curso.Id)));
    }

    [Fact(DisplayName = "Un curso que tuvo grupos, aunque estén cancelados, no se elimina (RN-34)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-34")]
    public async Task Delete_WithCancelledGrupo_Returns409()
    {
        var curso = await Data.CreateCursoAsync();
        await Data.CreateGrupoAsync(EstadoGrupo.Cancelado, cursoId: curso.Id);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.DeletePathAsync($"/api/v1/cursos/{curso.Id}"), HttpStatusCode.Conflict, "RN-34");
    }

    [Fact(DisplayName = "Un curso inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Delete_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.DeletePathAsync("/api/v1/cursos/999999"), HttpStatusCode.NotFound);
    }
}
