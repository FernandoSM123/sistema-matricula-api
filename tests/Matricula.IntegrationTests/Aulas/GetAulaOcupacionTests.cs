using System.Net;

using Matricula.Application.Grupos.Queries;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Aulas;

/// <summary>
/// <c>GET /api/v1/aulas/{id}/ocupacion</c>: bloques semanales que ocupan el aula en un periodo (RF-38). Sin
/// <c>periodoId</c> usa el periodo vigente. Puede llamarlo: Administrador. Spec: <c>specs/SPEC-06-grupos.md</c>.
/// Matriz: sección B, fila 54.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetAulaOcupacionTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/aulas/{id}/ocupacion";

    private static readonly HorarioData MiercolesTarde = new(DiaSemana.Miercoles, new TimeOnly(14, 0), new TimeOnly(16, 0));
    private static readonly HorarioData LunesTarde = new(DiaSemana.Lunes, new TimeOnly(13, 0), new TimeOnly(15, 0));
    private static readonly HorarioData MartesNoche = new(DiaSemana.Martes, new TimeOnly(18, 0), new TimeOnly(20, 0));

    [Fact(DisplayName = "Sin periodoId devuelve los bloques del periodo vigente, sin cancelados, ordenados por día y hora")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_Vigente_ReturnsSortedBlocksWithoutCancelled()
    {
        var aula = await Data.CreateAulaAsync();
        var vigente = await Data.CreatePeriodoAsync();
        var futuro = await Data.CreatePeriodoAsync(inicioMatricula: 100, finMatricula: 110, inicioClases: 111, finClases: 200, limiteRetiro: 150);
        var grupo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: vigente.Id, aulaId: aula.Id, horarios: [MiercolesTarde, LunesTarde]);
        var otro = await Data.CreateGrupoAsync(EstadoGrupo.Planificado, periodoId: vigente.Id, aulaId: aula.Id, horarios: [HorarioData.LunesTemprano]);
        await Data.CreateGrupoAsync(EstadoGrupo.Cancelado, periodoId: vigente.Id, aulaId: aula.Id, horarios: [MartesNoche]);
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: futuro.Id, aulaId: aula.Id, horarios: [MartesNoche]);
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: vigente.Id, horarios: [MartesNoche]);   // otra aula
        var admin = await Auth.AsAdministradorAsync();

        var bloques = await (await admin.Client.GetPathAsync($"/api/v1/aulas/{aula.Id}/ocupacion")).ReadAsAsync<List<BloqueHorarioResponse>>();

        Assert.Equal(
            [(DiaSemana.Lunes, new TimeOnly(8, 0), otro.Id), (DiaSemana.Lunes, new TimeOnly(13, 0), grupo.Id), (DiaSemana.Miercoles, new TimeOnly(14, 0), grupo.Id)],
            bloques.Select(b => (b.Dia, b.HoraInicio, b.GrupoId)));
        Assert.All(bloques, b => Assert.Equal(aula.Codigo, b.AulaCodigo));
    }

    [Fact(DisplayName = "Con periodoId devuelve los bloques de ese periodo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_WithPeriodoId_ReturnsThatPeriodo()
    {
        var aula = await Data.CreateAulaAsync();
        var vigente = await Data.CreatePeriodoAsync();
        var futuro = await Data.CreatePeriodoAsync(inicioMatricula: 100, finMatricula: 110, inicioClases: 111, finClases: 200, limiteRetiro: 150);
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: vigente.Id, aulaId: aula.Id);
        var grupo = await Data.CreateGrupoAsync(EstadoGrupo.Planificado, periodoId: futuro.Id, aulaId: aula.Id, horarios: [MartesNoche]);
        var admin = await Auth.AsAdministradorAsync();

        var bloques = await (await admin.Client.GetPathAsync($"/api/v1/aulas/{aula.Id}/ocupacion?periodoId={futuro.Id}")).ReadAsAsync<List<BloqueHorarioResponse>>();

        Assert.Equal(grupo.Id, Assert.Single(bloques).GrupoId);
    }

    [Fact(DisplayName = "Un aula sin grupos en el periodo devuelve una lista vacía")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_NoGrupos_ReturnsEmpty()
    {
        var aula = await Data.CreateAulaAsync();
        await Data.CreatePeriodoAsync();
        var admin = await Auth.AsAdministradorAsync();

        Assert.Empty(await (await admin.Client.GetPathAsync($"/api/v1/aulas/{aula.Id}/ocupacion")).ReadAsAsync<List<BloqueHorarioResponse>>());
    }

    [Theory(DisplayName = "Un aula inexistente, un periodo inexistente o la falta de periodo vigente responden 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    [InlineData("aula")]
    [InlineData("periodo")]
    [InlineData("sin-vigente")]   // solo hay un periodo futuro y no se indica periodoId
    public async Task Get_Missing_Returns404(string caso)
    {
        var aula = await Data.CreateAulaAsync();
        await Data.CreatePeriodoAsync(inicioMatricula: 100, finMatricula: 110, inicioClases: 111, finClases: 200, limiteRetiro: 150);
        var admin = await Auth.AsAdministradorAsync();
        var path = caso switch
        {
            "aula" => "/api/v1/aulas/999999/ocupacion",
            "periodo" => $"/api/v1/aulas/{aula.Id}/ocupacion?periodoId=999999",
            _ => $"/api/v1/aulas/{aula.Id}/ocupacion",
        };

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.GetPathAsync(path), HttpStatusCode.NotFound);
    }
}
