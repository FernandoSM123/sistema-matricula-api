using System.Net;

using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Aulas;

/// <summary>
/// <c>DELETE /api/v1/aulas/{id}</c>: elimina un aula que nunca tuvo grupos (RF-37).
/// Puede llamarlo: Administrador. Reglas: RN-34. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 52.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class DeleteAulaTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "DELETE /api/v1/aulas/{id}";

    [Fact(DisplayName = "Elimina un aula sin grupos")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Delete_WithoutGrupos_Returns204()
    {
        var aula = await Data.CreateAulaAsync();
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.DeletePathAsync($"/api/v1/aulas/{aula.Id}")).ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.False(await Db.QueryAsync(db => db.Aulas.AnyAsync(a => a.Id == aula.Id)));
    }

    [Fact(DisplayName = "Un aula que tuvo grupos, aunque estén cancelados, no se elimina (RN-34)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-34")]
    public async Task Delete_WithCancelledGrupo_Returns409()
    {
        var aula = await Data.CreateAulaAsync();
        await Data.CreateGrupoAsync(EstadoGrupo.Cancelado, aulaId: aula.Id);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.DeletePathAsync($"/api/v1/aulas/{aula.Id}"), HttpStatusCode.Conflict, "RN-34");
    }

    [Fact(DisplayName = "Un aula inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Delete_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.DeletePathAsync("/api/v1/aulas/999999"), HttpStatusCode.NotFound);
    }
}
