using System.Net;

using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Grupos;

/// <summary>
/// <c>DELETE /api/v1/grupos/{id}</c>: elimina un grupo sin matrículas, en cualquier estado, con sus horarios (RF-44).
/// Puede llamarlo: Administrador. Reglas: RN-34. Spec: <c>specs/SPEC-06-grupos.md</c>. Matriz: sección B, fila 70.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class DeleteGrupoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "DELETE /api/v1/grupos/{id}";

    private static string Path(int id) => $"/api/v1/grupos/{id}";

    [Theory(DisplayName = "Elimina el grupo sin matrículas en cualquier estado, con sus horarios")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [InlineData(EstadoGrupo.Planificado)]
    [InlineData(EstadoGrupo.Abierto)]
    [InlineData(EstadoGrupo.Finalizado)]
    [InlineData(EstadoGrupo.Cancelado)]
    public async Task Delete_WithoutMatriculas_RemovesGrupoAndHorarios(EstadoGrupo estado)
    {
        var grupo = await Data.CreateGrupoAsync(estado);
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.DeletePathAsync(Path(grupo.Id))).ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.False(await Db.QueryAsync(db => db.Grupos.AnyAsync(g => g.Id == grupo.Id)));
        Assert.False(await Db.QueryAsync(db => db.Horarios.AnyAsync(h => h.GrupoId == grupo.Id)));
    }

    [Theory(DisplayName = "Un grupo que tuvo matrículas, aunque estén retiradas, no se elimina (RN-34)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-34")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Delete_WithMatriculas_Returns409(bool retirada)
    {
        var grupo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto);
        var matricula = await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);
        if (retirada)
        {
            await Data.WithdrawMatriculaAsync(matricula);
        }
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(await admin.Client.DeletePathAsync(Path(grupo.Id)), HttpStatusCode.Conflict, "RN-34");
    }

    [Fact(DisplayName = "Un grupo inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Delete_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.DeletePathAsync(Path(999999)), HttpStatusCode.NotFound);
    }
}
