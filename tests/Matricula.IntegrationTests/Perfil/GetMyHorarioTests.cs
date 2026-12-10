using System.Net;

using Matricula.Application.Grupos.Queries;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Perfil;

/// <summary>
/// <c>GET /api/v1/me/horario</c>: el horario semanal de quien inició sesión (RF-25, RF-55). Al profesor, los bloques de
/// sus grupos; al estudiante, los de sus matrículas activas; en los dos casos sin grupos cancelados.
/// Pueden llamarlo: Profesor y Estudiante. Spec: <c>specs/SPEC-06-grupos.md</c> y <c>specs/SPEC-07-matriculas.md</c>. Matriz: sección B, fila 19.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetMyHorarioTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/me/horario";

    private static readonly HorarioData ViernesTarde = new(DiaSemana.Viernes, new TimeOnly(13, 0), new TimeOnly(15, 0));
    private static readonly HorarioData MartesNoche = new(DiaSemana.Martes, new TimeOnly(18, 0), new TimeOnly(20, 0));

    [Fact(DisplayName = "Al profesor le devuelve los bloques de sus grupos, sin cancelados, ordenados")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_Profesor_ReturnsOwnBlocks()
    {
        var profesor = await Auth.AsProfesorAsync();
        var vigente = await Data.CreatePeriodoAsync();
        var grupo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, profesorId: profesor.PersonaId, periodoId: vigente.Id, horarios: [ViernesTarde, HorarioData.LunesTemprano]);
        await Data.CreateGrupoAsync(EstadoGrupo.Cancelado, profesorId: profesor.PersonaId, periodoId: vigente.Id, horarios: [MartesNoche]);
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: vigente.Id, horarios: [MartesNoche]);   // de otro profesor

        var bloques = await (await profesor.Client.GetPathAsync("/api/v1/me/horario")).ReadAsAsync<List<BloqueHorarioResponse>>();

        Assert.Equal([DiaSemana.Lunes, DiaSemana.Viernes], bloques.Select(b => b.Dia));
        Assert.All(bloques, b => Assert.Equal(grupo.Id, b.GrupoId));
    }

    [Fact(DisplayName = "Al estudiante le devuelve los bloques de sus matrículas activas, y con periodoId los de ese periodo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_Estudiante_ReturnsActiveMatriculaBlocks()
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var vigente = await Data.CreatePeriodoAsync();
        var futuro = await Data.CreatePeriodoAsync(inicioMatricula: 100, finMatricula: 110, inicioClases: 111, finClases: 200, limiteRetiro: 150);
        var activo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: vigente.Id);
        await Data.CreateMatriculaAsync(estudiante.PersonaId, activo);
        var retirada = await Data.CreateMatriculaAsync(estudiante.PersonaId, await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: vigente.Id, horarios: [MartesNoche]));
        await Data.WithdrawMatriculaAsync(retirada);
        var delFuturo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: futuro.Id, horarios: [ViernesTarde]);
        await Data.CreateMatriculaAsync(estudiante.PersonaId, delFuturo);
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: vigente.Id, horarios: [ViernesTarde]));

        var bloques = await (await estudiante.Client.GetPathAsync("/api/v1/me/horario")).ReadAsAsync<List<BloqueHorarioResponse>>();
        var futuros = await (await estudiante.Client.GetPathAsync($"/api/v1/me/horario?periodoId={futuro.Id}")).ReadAsAsync<List<BloqueHorarioResponse>>();

        Assert.Equal(activo.Id, Assert.Single(bloques).GrupoId);
        Assert.Equal(delFuturo.Id, Assert.Single(futuros).GrupoId);
    }

    [Theory(DisplayName = "Sin periodo vigente ni periodoId, o con un periodo inexistente, responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    [InlineData("")]
    [InlineData("?periodoId=999999")]
    public async Task Get_NoPeriodo_Returns404(string query)
    {
        var estudiante = await Auth.AsEstudianteAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await estudiante.Client.GetPathAsync($"/api/v1/me/horario{query}"), HttpStatusCode.NotFound);
    }
}
