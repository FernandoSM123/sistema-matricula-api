using System.Net;

using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Periodos;

/// <summary>
/// <c>DELETE /api/v1/periodos/{id}</c>: elimina un periodo sin grupos (RF-39).
/// Puede llamarlo: Administrador. Reglas: RN-34. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 60.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class DeletePeriodoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "DELETE /api/v1/periodos/{id}";

    [Fact(DisplayName = "Elimina un periodo sin grupos")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Delete_WithoutGrupos_Returns204()
    {
        var periodo = await Data.CreatePeriodoAsync();
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.DeletePathAsync($"/api/v1/periodos/{periodo.Id}")).ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.False(await Db.QueryAsync(db => db.Periodos.AnyAsync(p => p.Id == periodo.Id)));
    }

    [Fact(DisplayName = "Un periodo con grupos, aunque estén cancelados, no se elimina (RN-34)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-34")]
    public async Task Delete_WithCancelledGrupo_Returns409()
    {
        var periodo = await Data.CreatePeriodoAsync();
        await Data.CreateGrupoAsync(EstadoGrupo.Cancelado, periodoId: periodo.Id);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.DeletePathAsync($"/api/v1/periodos/{periodo.Id}"), HttpStatusCode.Conflict, "RN-34");
    }

    [Fact(DisplayName = "Un periodo inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Delete_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.DeletePathAsync("/api/v1/periodos/999999"), HttpStatusCode.NotFound);
    }
}
