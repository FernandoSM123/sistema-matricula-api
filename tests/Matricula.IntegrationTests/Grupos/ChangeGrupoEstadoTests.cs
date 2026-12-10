using System.Net;

using Matricula.Application.Grupos;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Grupos;

/// <summary>
/// <c>POST /api/v1/grupos/{id}/estado</c>: avanza el grupo por su flujo Planificado → Abierto → Cerrado → En curso →
/// Finalizado, o lo cancela (RF-47). Cancelar retira las matrículas activas (RN-12).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-06-grupos.md</c>. Matriz: sección B, fila 65.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ChangeGrupoEstadoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/grupos/{id}/estado";

    private static string Path(int id) => $"/api/v1/grupos/{id}/estado";

    private async Task<EstadoGrupo> EstadoAsync(int grupoId) =>
        await Db.QueryAsync(db => db.Grupos.Where(g => g.Id == grupoId).Select(g => g.Estado).SingleAsync());

    [Fact(DisplayName = "Recorre todo el flujo, y repetir el estado actual responde igual (RF-47)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-47")]
    public async Task ChangeEstado_FullFlow_Returns204()
    {
        var grupo = await Data.CreateGrupoAsync();
        var admin = await Auth.AsAdministradorAsync();

        foreach (var estado in new[] { EstadoGrupo.Abierto, EstadoGrupo.Abierto, EstadoGrupo.Cerrado, EstadoGrupo.EnCurso, EstadoGrupo.Finalizado, EstadoGrupo.Finalizado })
        {
            await (await admin.Client.PostJsonAsync(Path(grupo.Id), new ChangeEstadoRequest(estado))).ShouldBeAsync(HttpStatusCode.NoContent);
            Assert.Equal(estado, await EstadoAsync(grupo.Id));
        }
    }

    [Theory(DisplayName = "Se cancela desde cualquier estado menos Finalizado (RF-47)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-47")]
    [InlineData(EstadoGrupo.Planificado)]
    [InlineData(EstadoGrupo.Abierto)]
    [InlineData(EstadoGrupo.Cerrado)]
    [InlineData(EstadoGrupo.EnCurso)]
    [InlineData(EstadoGrupo.Cancelado)]   // repetir
    public async Task ChangeEstado_Cancel_Returns204(EstadoGrupo desde)
    {
        var grupo = await Data.CreateGrupoAsync(desde);
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(grupo.Id), new ChangeEstadoRequest(EstadoGrupo.Cancelado))).ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.Equal(EstadoGrupo.Cancelado, await EstadoAsync(grupo.Id));
    }

    [Theory(DisplayName = "Una transición fuera del flujo responde 409 y no cambia el estado (RF-47)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RF-47")]
    [InlineData(EstadoGrupo.Planificado, EstadoGrupo.Cerrado)]     // saltarse un paso
    [InlineData(EstadoGrupo.Planificado, EstadoGrupo.Finalizado)]
    [InlineData(EstadoGrupo.Abierto, EstadoGrupo.Planificado)]     // retroceder
    [InlineData(EstadoGrupo.EnCurso, EstadoGrupo.Cerrado)]
    [InlineData(EstadoGrupo.Finalizado, EstadoGrupo.Cancelado)]    // un finalizado no se cancela
    [InlineData(EstadoGrupo.Cancelado, EstadoGrupo.Abierto)]       // un cancelado no se reabre
    public async Task ChangeEstado_InvalidTransition_Returns409(EstadoGrupo desde, EstadoGrupo hacia)
    {
        var grupo = await Data.CreateGrupoAsync(desde);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PostJsonAsync(Path(grupo.Id), new ChangeEstadoRequest(hacia)), HttpStatusCode.Conflict, "RF-47");
        Assert.Equal(desde, await EstadoAsync(grupo.Id));
    }

    [Fact(DisplayName = "Abrir un grupo sin horarios responde 409 (RF-47)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RF-47")]
    public async Task ChangeEstado_OpenWithoutHorarios_Returns409()
    {
        var grupo = await Data.CreateGrupoAsync(horarios: []);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PostJsonAsync(Path(grupo.Id), new ChangeEstadoRequest(EstadoGrupo.Abierto)), HttpStatusCode.Conflict, "RF-47");
    }

    [Fact(DisplayName = "Cancelar retira las matrículas activas con motivo CancelacionGrupo y libera los cupos, aun pasada la fecha límite (RN-12)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-12")]
    public async Task ChangeEstado_Cancel_WithdrawsActiveMatriculas()
    {
        // La fecha límite de retiro fue hace 10 días y el grupo ya está En curso.
        var periodo = await Data.CreatePeriodoAsync(inicioMatricula: -40, finMatricula: -30, inicioClases: -29, finClases: 60, limiteRetiro: -10);
        var grupo = await Data.CreateGrupoAsync(EstadoGrupo.EnCurso, periodoId: periodo.Id);
        var activa1 = await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);
        var activa2 = await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);
        var retirada = await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);
        await Data.WithdrawMatriculaAsync(retirada, MotivoRetiro.RetiroVoluntario);
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(grupo.Id), new ChangeEstadoRequest(EstadoGrupo.Cancelado))).ShouldBeAsync(HttpStatusCode.NoContent);

        var matriculas = await Db.QueryAsync(db => db.Matriculas.Where(m => m.GrupoId == grupo.Id).ToDictionaryAsync(m => m.Id));
        foreach (var id in new[] { activa1.Id, activa2.Id })
        {
            Assert.Equal((EstadoMatricula.Retirada, MotivoRetiro.CancelacionGrupo, Data.Today),
                (matriculas[id].Estado, matriculas[id].MotivoRetiro, matriculas[id].FechaRetiro));
        }
        Assert.Equal(MotivoRetiro.RetiroVoluntario, matriculas[retirada.Id].MotivoRetiro);
        Assert.Equal(0, await Db.CuposOcupadosAsync(grupo.Id));
    }

    [Theory(DisplayName = "Un estado que falta o no existe responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("{}", "Estado")]
    [InlineData("""{ "estado": "Archivado" }""", "estado")]
    public async Task ChangeEstado_InvalidEstado_Returns400(string cuerpo, string campo)
    {
        var grupo = await Data.CreateGrupoAsync();
        var admin = await Auth.AsAdministradorAsync();
        using var contenido = new StringContent(cuerpo, System.Text.Encoding.UTF8, "application/json");

        await ProblemDetailsAssertions.AssertValidationAsync(await admin.Client.PostAsync(new Uri(Path(grupo.Id), UriKind.Relative), contenido), campo);
    }

    [Fact(DisplayName = "Un grupo inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task ChangeEstado_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(
            await admin.Client.PostJsonAsync(Path(999999), new ChangeEstadoRequest(EstadoGrupo.Abierto)), HttpStatusCode.NotFound);
    }
}
