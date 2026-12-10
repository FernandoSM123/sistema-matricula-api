using System.Net;

using Matricula.Application.Aulas;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Aulas;

/// <summary>
/// <c>POST /api/v1/aulas/{id}/desactivar</c>: retira el aula (RF-37).
/// Puede llamarlo: Administrador. Reglas: RN-37. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 50.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class DeactivateAulaTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/aulas/{id}/desactivar";

    private static string Path(int id) => $"/api/v1/aulas/{id}/desactivar";

    [Fact(DisplayName = "Desactiva el aula y repetirlo responde igual")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-37")]
    public async Task Deactivate_Aula_IsIdempotent()
    {
        var aula = await Data.CreateAulaAsync();
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(aula.Id), null)).ShouldBeAsync(HttpStatusCode.NoContent);
        await (await admin.Client.PostJsonAsync(Path(aula.Id), null)).ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.False((await (await admin.Client.GetPathAsync($"/api/v1/aulas/{aula.Id}")).ReadAsAsync<AulaResponse>()).Activo);
    }

    [Fact(DisplayName = "Con un grupo que todavía la usa responde 409 (RN-37)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-37")]
    public async Task Deactivate_WithActiveGrupo_Returns409()
    {
        var aula = await Data.CreateAulaAsync();
        await Data.CreateGrupoAsync(EstadoGrupo.Cerrado, aulaId: aula.Id);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(await admin.Client.PostJsonAsync(Path(aula.Id), null), HttpStatusCode.Conflict, "RN-37");
    }

    [Fact(DisplayName = "Con grupos solo finalizados o cancelados sí se desactiva (RN-37)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-37")]
    public async Task Deactivate_WithFinishedGrupos_Returns204()
    {
        var aula = await Data.CreateAulaAsync();
        await Data.CreateGrupoAsync(EstadoGrupo.Finalizado, aulaId: aula.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.Cancelado, aulaId: aula.Id);
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(aula.Id), null)).ShouldBeAsync(HttpStatusCode.NoContent);
    }

    [Fact(DisplayName = "Un aula inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Deactivate_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.PostJsonAsync(Path(999999), null), HttpStatusCode.NotFound);
    }
}
