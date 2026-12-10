using System.Net;

using Matricula.Application.Grupos.Queries;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Profesores;

/// <summary>
/// <c>GET /api/v1/profesores/{id}/horario</c>: bloques semanales de un profesor en un periodo, sin grupos cancelados
/// (RF-25). Sin <c>periodoId</c> usa el vigente. Puede llamarlo: Administrador. Spec: <c>specs/SPEC-06-grupos.md</c>.
/// Matriz: sección B, fila 38.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetProfesorHorarioTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/profesores/{id}/horario";

    private static readonly HorarioData ViernesTarde = new(DiaSemana.Viernes, new TimeOnly(13, 0), new TimeOnly(15, 0));
    private static readonly HorarioData MartesNoche = new(DiaSemana.Martes, new TimeOnly(18, 0), new TimeOnly(20, 0));

    [Fact(DisplayName = "Devuelve sus bloques del periodo vigente, sin cancelados, ordenados por día y hora")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_Vigente_ReturnsSortedBlocks()
    {
        var profesor = await Data.CreateProfesorAsync();
        var vigente = await Data.CreatePeriodoAsync();
        var futuro = await Data.CreatePeriodoAsync(inicioMatricula: 100, finMatricula: 110, inicioClases: 111, finClases: 200, limiteRetiro: 150);
        var grupo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, profesorId: profesor.Id, periodoId: vigente.Id, horarios: [ViernesTarde, HorarioData.LunesTemprano]);
        await Data.CreateGrupoAsync(EstadoGrupo.Cancelado, profesorId: profesor.Id, periodoId: vigente.Id, horarios: [MartesNoche]);
        var delFuturo = await Data.CreateGrupoAsync(profesorId: profesor.Id, periodoId: futuro.Id, horarios: [MartesNoche]);
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: vigente.Id, horarios: [MartesNoche]);   // de otro profesor
        var admin = await Auth.AsAdministradorAsync();

        var bloques = await (await admin.Client.GetPathAsync($"/api/v1/profesores/{profesor.Id}/horario")).ReadAsAsync<List<BloqueHorarioResponse>>();
        var futuros = await (await admin.Client.GetPathAsync($"/api/v1/profesores/{profesor.Id}/horario?periodoId={futuro.Id}")).ReadAsAsync<List<BloqueHorarioResponse>>();

        Assert.Equal([DiaSemana.Lunes, DiaSemana.Viernes], bloques.Select(b => b.Dia));
        Assert.All(bloques, b => Assert.Equal((grupo.Id, profesor.Id), (b.GrupoId, b.ProfesorId)));
        Assert.Equal(delFuturo.Id, Assert.Single(futuros).GrupoId);
    }

    [Theory(DisplayName = "Un profesor o periodo inexistentes, o la falta de periodo vigente, responden 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    [InlineData("profesor")]
    [InlineData("periodo")]
    [InlineData("sin-vigente")]
    public async Task Get_Missing_Returns404(string caso)
    {
        var profesor = await Data.CreateProfesorAsync();
        var admin = await Auth.AsAdministradorAsync();
        var path = caso switch
        {
            "profesor" => "/api/v1/profesores/999999/horario",
            "periodo" => $"/api/v1/profesores/{profesor.Id}/horario?periodoId=999999",
            _ => $"/api/v1/profesores/{profesor.Id}/horario",
        };

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.GetPathAsync(path), HttpStatusCode.NotFound);
    }
}
