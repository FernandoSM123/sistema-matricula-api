using System.Net;

using Matricula.Application.Matriculas;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Matriculas;

/// <summary>
/// <c>POST /api/v1/matriculas/{id}/cambio-grupo</c>: pasa la matrícula a otro grupo del mismo curso y periodo, en una
/// sola operación: la original queda Retirada con motivo <c>CambioGrupo</c> y se crea la nueva (RF-53).
/// Pueden llamarlo: Administrador y Estudiante. Reglas: RF-53, RN-02, RN-03, RN-06, RN-10, RN-11, RN-18.
/// Spec: <c>specs/SPEC-07-matriculas.md</c>. Matriz: sección B, fila 76.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ChangeGrupoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/matriculas/{id}/cambio-grupo";

    private static readonly HorarioData MartesNoche = new(DiaSemana.Martes, new TimeOnly(18, 0), new TimeOnly(20, 0));

    private static string Path(int id) => $"/api/v1/matriculas/{id}/cambio-grupo";

    // Un estudiante con sesión y su matrícula en un grupo Abierto, más un grupo destino del mismo curso y periodo.
    private async Task<(TestAccount Estudiante, Matricula.Domain.Entities.Matricula Origen, Grupo Destino)> SeedAsync(
        EstadoGrupo estadoDestino = EstadoGrupo.Abierto, int cupoDestino = 20, int limiteRetiro = 30)
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var periodo = await Data.CreatePeriodoAsync(limiteRetiro: limiteRetiro);
        var curso = await Data.CreateCursoAsync();
        var origen = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cursoId: curso.Id, periodoId: periodo.Id);
        var destino = await Data.CreateGrupoAsync(estadoDestino, cupo: cupoDestino, cursoId: curso.Id, periodoId: periodo.Id);
        return (estudiante, await Data.CreateMatriculaAsync(estudiante.PersonaId, origen), destino);
    }

    [Fact(DisplayName = "Cambia de grupo: 201 con Location a la nueva, la original Retirada con motivo CambioGrupo y los cupos movidos")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-53")]
    public async Task Change_Valid_Returns201()
    {
        // Los dos grupos tienen el mismo horario: la matrícula que se deja no cuenta como choque (RN-06).
        var (estudiante, origen, destino) = await SeedAsync();

        var response = await estudiante.Client.PostJsonAsync(Path(origen.Id), new ChangeGrupoRequest(destino.Id));

        var nueva = await response.ReadAsAsync<MatriculaResponse>(HttpStatusCode.Created);
        Assert.Equal((destino.Id, EstadoMatricula.Activa), (nueva.GrupoId, nueva.Estado));
        Assert.EndsWith($"/api/v1/matriculas/{nueva.Id}", response.Headers.Location!.ToString(), StringComparison.Ordinal);
        var original = await Db.QueryAsync(db => db.Matriculas.SingleAsync(m => m.Id == origen.Id));
        Assert.Equal((EstadoMatricula.Retirada, (MotivoRetiro?)MotivoRetiro.CambioGrupo, (DateOnly?)Data.Today),
            (original.Estado, original.MotivoRetiro, original.FechaRetiro));
        Assert.Equal((0, 1), (await Db.CuposOcupadosAsync(origen.GrupoId), await Db.CuposOcupadosAsync(destino.Id)));
    }

    [Fact(DisplayName = "Las dos matrículas quedan en la auditoría con el mismo operacionId (RN-42)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-42")]
    public async Task Change_Valid_AuditsBothWithSameOperacion()
    {
        var (estudiante, origen, destino) = await SeedAsync();

        var nueva = await (await estudiante.Client.PostJsonAsync(Path(origen.Id), new ChangeGrupoRequest(destino.Id)))
            .ReadAsAsync<MatriculaResponse>(HttpStatusCode.Created);

        var registros = await Db.QueryAsync(db => db.Set<RegistroAuditoria>()
            .Where(r => r.Entidad == "Matricula" && (r.EntidadId == origen.Id || r.EntidadId == nueva.Id) && r.UsuarioId == estudiante.UsuarioId)
            .ToListAsync());
        Assert.Contains(registros, r => r.EntidadId == origen.Id && r.Accion == AccionAuditoria.Modificacion);
        Assert.Contains(registros, r => r.EntidadId == nueva.Id && r.Accion == AccionAuditoria.Creacion);
        Assert.Single(registros.Select(r => r.OperacionId).Distinct());
    }

    [Fact(DisplayName = "Si el destino rechaza el cambio, la matrícula original queda intacta (atomicidad)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-03")]
    public async Task Change_DestinoFull_LeavesOriginalIntact()
    {
        var (estudiante, origen, destino) = await SeedAsync(cupoDestino: 1);
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), destino);

        await ProblemDetailsAssertions.AssertCodeAsync(
            await estudiante.Client.PostJsonAsync(Path(origen.Id), new ChangeGrupoRequest(destino.Id)), HttpStatusCode.Conflict, "RN-03");

        var original = await Db.QueryAsync(db => db.Matriculas.SingleAsync(m => m.Id == origen.Id));
        Assert.Equal(EstadoMatricula.Activa, original.Estado);
        Assert.Equal((1, 1), (await Db.CuposOcupadosAsync(origen.GrupoId), await Db.CuposOcupadosAsync(destino.Id)));
        Assert.Equal(1, await Db.QueryAsync(db => db.Matriculas.CountAsync(m => m.EstudianteId == estudiante.PersonaId)));
    }

    [Theory(DisplayName = "Un destino de otro curso, de otro periodo o el mismo grupo responde 409 (RF-53)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RF-53")]
    [InlineData("curso")]
    [InlineData("periodo")]
    [InlineData("mismo")]
    public async Task Change_InvalidDestino_Returns409(string caso)
    {
        var (estudiante, origen, destino) = await SeedAsync();
        var destinoId = caso switch
        {
            "curso" => (await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: destino.PeriodoId, horarios: [MartesNoche])).Id,
            "periodo" => (await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cursoId: destino.CursoId)).Id,
            _ => origen.GrupoId,
        };

        await ProblemDetailsAssertions.AssertCodeAsync(
            await estudiante.Client.PostJsonAsync(Path(origen.Id), new ChangeGrupoRequest(destinoId)), HttpStatusCode.Conflict, "RF-53");
    }

    [Theory(DisplayName = "Un destino Planificado responde RN-02 y uno Cerrado, RN-11")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-02")]
    [Trait(TestTraits.Rule, "RN-11")]
    [InlineData(EstadoGrupo.Planificado, "RN-02")]
    [InlineData(EstadoGrupo.Cerrado, "RN-11")]
    public async Task Change_DestinoNotOpen_Returns409(EstadoGrupo estado, string codigo)
    {
        var (estudiante, origen, destino) = await SeedAsync(estadoDestino: estado);

        await ProblemDetailsAssertions.AssertCodeAsync(
            await estudiante.Client.PostJsonAsync(Path(origen.Id), new ChangeGrupoRequest(destino.Id)), HttpStatusCode.Conflict, codigo);
    }

    [Fact(DisplayName = "Un destino que choca con otra matrícula activa responde 409 (RN-06)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-06")]
    public async Task Change_DestinoConflict_Returns409()
    {
        // El estudiante también lleva otro curso el martes de 18 a 20, la misma hora del destino.
        var estudiante = await Auth.AsEstudianteAsync();
        var periodo = await Data.CreatePeriodoAsync();
        var curso = await Data.CreateCursoAsync();
        var origen = await Data.CreateMatriculaAsync(estudiante.PersonaId, await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cursoId: curso.Id, periodoId: periodo.Id));
        await Data.CreateMatriculaAsync(estudiante.PersonaId, await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: periodo.Id, horarios: [MartesNoche]));
        var destino = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cursoId: curso.Id, periodoId: periodo.Id, horarios: [MartesNoche]);

        await ProblemDetailsAssertions.AssertCodeAsync(
            await estudiante.Client.PostJsonAsync(Path(origen.Id), new ChangeGrupoRequest(destino.Id)), HttpStatusCode.Conflict, "RN-06");
    }

    [Fact(DisplayName = "Pasada la fecha límite el estudiante no cambia de grupo (RN-10); el administrador sí")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-10")]
    public async Task Change_AfterFechaLimite()
    {
        var (estudiante, origen, destino) = await SeedAsync(limiteRetiro: 5);
        var admin = await Auth.AsAdministradorAsync();
        Clock.Advance(TimeSpan.FromDays(6));

        await ProblemDetailsAssertions.AssertCodeAsync(
            await estudiante.Client.PostJsonAsync(Path(origen.Id), new ChangeGrupoRequest(destino.Id)), HttpStatusCode.Conflict, "RN-10");
        await (await admin.Client.PostJsonAsync(Path(origen.Id), new ChangeGrupoRequest(destino.Id))).ShouldBeAsync(HttpStatusCode.Created);
    }

    [Fact(DisplayName = "Un origen que ya no está Abierto responde 409 para el estudiante (RN-11)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-11")]
    public async Task Change_OrigenNotOpen_Returns409()
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var periodo = await Data.CreatePeriodoAsync();
        var curso = await Data.CreateCursoAsync();
        var origen = await Data.CreateMatriculaAsync(estudiante.PersonaId, await Data.CreateGrupoAsync(EstadoGrupo.EnCurso, cursoId: curso.Id, periodoId: periodo.Id));
        var destino = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cursoId: curso.Id, periodoId: periodo.Id);

        await ProblemDetailsAssertions.AssertCodeAsync(
            await estudiante.Client.PostJsonAsync(Path(origen.Id), new ChangeGrupoRequest(destino.Id)), HttpStatusCode.Conflict, "RN-11");
    }

    [Fact(DisplayName = "El estudiante no cambia la matrícula de otro (RN-18)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Forbidden)]
    [Trait(TestTraits.Rule, "RN-18")]
    public async Task Change_OtherEstudiante_Returns403()
    {
        var (_, origen, destino) = await SeedAsync();
        var otro = await Auth.NewEstudianteAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await otro.Client.PostJsonAsync(Path(origen.Id), new ChangeGrupoRequest(destino.Id)), HttpStatusCode.Forbidden, "RN-18");
    }

    [Fact(DisplayName = "Falta el grupo destino: 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    public async Task Change_MissingDestino_Returns400()
    {
        var (estudiante, origen, _) = await SeedAsync();

        await ProblemDetailsAssertions.AssertValidationAsync(await estudiante.Client.PostJsonAsync(Path(origen.Id), null), "GrupoDestinoId");
    }

    [Theory(DisplayName = "Una matrícula o un grupo destino inexistentes responden 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Change_Unknown_Returns404(bool matriculaInexistente)
    {
        var (estudiante, origen, destino) = await SeedAsync();

        var response = matriculaInexistente
            ? await estudiante.Client.PostJsonAsync(Path(999999), new ChangeGrupoRequest(destino.Id))
            : await estudiante.Client.PostJsonAsync(Path(origen.Id), new ChangeGrupoRequest(999999));

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.NotFound);
    }
}
