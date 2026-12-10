using System.Net;

using Matricula.Application.Grupos.Queries;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Estudiantes;

/// <summary>
/// <c>GET /api/v1/estudiantes/{id}/horario</c>: bloques semanales de las matrículas activas de un estudiante, sin grupos
/// cancelados (RF-55). Sin <c>periodoId</c> usa el vigente. Puede llamarlo: Administrador.
/// Spec: <c>specs/SPEC-07-matriculas.md</c>. Matriz: sección B, fila 20.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetEstudianteHorarioTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/estudiantes/{id}/horario";

    private static readonly HorarioData MiercolesTarde = new(DiaSemana.Miercoles, new TimeOnly(14, 0), new TimeOnly(16, 0));
    private static readonly HorarioData MartesNoche = new(DiaSemana.Martes, new TimeOnly(18, 0), new TimeOnly(20, 0));
    private static readonly HorarioData JuevesNoche = new(DiaSemana.Jueves, new TimeOnly(18, 0), new TimeOnly(20, 0));

    [Fact(DisplayName = "Devuelve los bloques de sus matrículas activas del periodo, sin retiradas ni cancelados, ordenados")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_ReturnsActiveBlocksSorted()
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var vigente = await Data.CreatePeriodoAsync();
        var futuro = await Data.CreatePeriodoAsync(inicioMatricula: 100, finMatricula: 110, inicioClases: 111, finClases: 200, limiteRetiro: 150);
        var activo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: vigente.Id, horarios: [MiercolesTarde, HorarioData.LunesTemprano]);
        await Data.CreateMatriculaAsync(estudiante, activo);
        var retirada = await Data.CreateMatriculaAsync(estudiante, await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: vigente.Id, horarios: [MartesNoche]));
        await Data.WithdrawMatriculaAsync(retirada);
        await Data.CreateMatriculaAsync(estudiante, await Data.CreateGrupoAsync(EstadoGrupo.Cancelado, periodoId: vigente.Id, horarios: [JuevesNoche]));
        var delFuturo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: futuro.Id, horarios: [MartesNoche]);
        await Data.CreateMatriculaAsync(estudiante, delFuturo);
        var admin = await Auth.AsAdministradorAsync();

        var bloques = await (await admin.Client.GetPathAsync($"/api/v1/estudiantes/{estudiante.Id}/horario")).ReadAsAsync<List<BloqueHorarioResponse>>();
        var futuros = await (await admin.Client.GetPathAsync($"/api/v1/estudiantes/{estudiante.Id}/horario?periodoId={futuro.Id}")).ReadAsAsync<List<BloqueHorarioResponse>>();

        Assert.Equal([DiaSemana.Lunes, DiaSemana.Miercoles], bloques.Select(b => b.Dia));
        Assert.All(bloques, b => Assert.Equal(activo.Id, b.GrupoId));
        Assert.Equal(delFuturo.Id, Assert.Single(futuros).GrupoId);
    }

    [Theory(DisplayName = "Un estudiante o periodo inexistentes, o la falta de periodo vigente, responden 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    [InlineData("estudiante")]
    [InlineData("periodo")]
    [InlineData("sin-vigente")]
    public async Task Get_Missing_Returns404(string caso)
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();
        var path = caso switch
        {
            "estudiante" => "/api/v1/estudiantes/999999/horario",
            "periodo" => $"/api/v1/estudiantes/{estudiante.Id}/horario?periodoId=999999",
            _ => $"/api/v1/estudiantes/{estudiante.Id}/horario",
        };

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.GetPathAsync(path), HttpStatusCode.NotFound);
    }
}
