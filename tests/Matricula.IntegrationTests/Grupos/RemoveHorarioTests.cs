using System.Net;

using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Grupos;

/// <summary>
/// <c>DELETE /api/v1/grupos/{id}/horarios/{horarioId}</c>: quita un bloque mientras el grupo está Planificado (RF-48).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-06-grupos.md</c>. Matriz: sección B, fila 67.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class RemoveHorarioTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "DELETE /api/v1/grupos/{id}/horarios/{horarioId}";

    [Fact(DisplayName = "Quita el bloque de un grupo Planificado")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-48")]
    public async Task Remove_Planificado_Returns204()
    {
        var grupo = await Data.CreateGrupoAsync();
        var horarioId = grupo.Horarios.Single().Id;
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.DeletePathAsync($"/api/v1/grupos/{grupo.Id}/horarios/{horarioId}")).ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.False(await Db.QueryAsync(db => db.Horarios.AnyAsync(h => h.Id == horarioId)));
    }

    [Theory(DisplayName = "Fuera de Planificado responde 409 (RF-48)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RF-48")]
    [InlineData(EstadoGrupo.Abierto)]
    [InlineData(EstadoGrupo.Cancelado)]
    public async Task Remove_NotPlanificado_Returns409(EstadoGrupo estado)
    {
        var grupo = await Data.CreateGrupoAsync(estado);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.DeletePathAsync($"/api/v1/grupos/{grupo.Id}/horarios/{grupo.Horarios.Single().Id}"), HttpStatusCode.Conflict, "RF-48");
    }

    [Theory(DisplayName = "Un grupo inexistente, un bloque inexistente o el bloque de otro grupo responden 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    [InlineData("grupo")]
    [InlineData("bloque")]
    [InlineData("ajeno")]
    public async Task Remove_Missing_Returns404(string caso)
    {
        var grupo = await Data.CreateGrupoAsync();
        var otro = await Data.CreateGrupoAsync();
        var admin = await Auth.AsAdministradorAsync();
        var path = caso switch
        {
            "grupo" => $"/api/v1/grupos/999999/horarios/{grupo.Horarios.Single().Id}",
            "bloque" => $"/api/v1/grupos/{grupo.Id}/horarios/999999",
            _ => $"/api/v1/grupos/{grupo.Id}/horarios/{otro.Horarios.Single().Id}",
        };

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.DeletePathAsync(path), HttpStatusCode.NotFound);
    }
}
