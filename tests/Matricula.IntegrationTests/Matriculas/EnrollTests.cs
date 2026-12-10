using System.Net;

using Matricula.Application.Matriculas;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Matriculas;

/// <summary>
/// <c>POST /api/v1/matriculas</c>: el administrador matricula a un estudiante (RF-51). A diferencia del estudiante, puede
/// hacerlo en un grupo que no está Abierto (salvo Finalizado o Cancelado) y fuera de las fechas de matrícula.
/// Puede llamarlo: Administrador. Reglas: RN-01, RN-03, RN-05, RN-06, RN-11, RN-42. Spec: <c>specs/SPEC-07-matriculas.md</c>.
/// Matriz: sección B, fila 73. La concurrencia por el último cupo está en <c>CupoConcurrencyTests</c>.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class EnrollTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/matriculas";
    private const string Matriculas = "/api/v1/matriculas";

    private static readonly HorarioData MartesNoche = new(DiaSemana.Martes, new TimeOnly(18, 0), new TimeOnly(20, 0));

    [Fact(DisplayName = "Matricula y responde 201 con Location; ocupa un cupo y queda en la auditoría (RN-42)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-42")]
    public async Task Enroll_Valid_Returns201()
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var grupo = await Data.CreateGrupoAbiertoAsync(cupo: 5);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Matriculas, new EnrollRequest(estudiante.Id, grupo.Id));

        var matricula = await response.ReadAsAsync<MatriculaResponse>(HttpStatusCode.Created);
        Assert.Equal((estudiante.Id, grupo.Id, EstadoMatricula.Activa, Data.Today), (matricula.EstudianteId, matricula.GrupoId, matricula.Estado, matricula.FechaMatricula));
        Assert.Null(matricula.MotivoRetiro);
        await (await admin.Client.GetAsync(response.Headers.Location)).ShouldBeAsync(HttpStatusCode.OK);
        Assert.Equal(1, await Db.CuposOcupadosAsync(grupo.Id));
        var registro = await Db.QueryAsync(db => db.Set<RegistroAuditoria>().SingleAsync(r => r.Entidad == "Matricula" && r.EntidadId == matricula.Id));
        Assert.Equal((AccionAuditoria.Creacion, (int?)admin.UsuarioId), (registro.Accion, registro.UsuarioId));
    }

    [Theory(DisplayName = "El administrador matricula en un grupo Planificado, Cerrado o En curso, y fuera de las fechas de matrícula")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [InlineData(EstadoGrupo.Planificado)]
    [InlineData(EstadoGrupo.Cerrado)]
    [InlineData(EstadoGrupo.EnCurso)]
    public async Task Enroll_AdministradorOutsideRules_Returns201(EstadoGrupo estado)
    {
        // La matrícula del periodo cerró hace 5 días.
        var periodo = await Data.CreatePeriodoAsync(inicioMatricula: -30, finMatricula: -5, inicioClases: -4, finClases: 80, limiteRetiro: 10);
        var grupo = await Data.CreateGrupoAsync(estado, periodoId: periodo.Id);
        var estudiante = await Data.CreateEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Matriculas, new EnrollRequest(estudiante.Id, grupo.Id))).ShouldBeAsync(HttpStatusCode.Created);
    }

    [Theory(DisplayName = "Un grupo Finalizado o Cancelado no admite matrículas, ni del administrador (RN-11)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-11")]
    [InlineData(EstadoGrupo.Finalizado)]
    [InlineData(EstadoGrupo.Cancelado)]
    public async Task Enroll_ClosedGrupo_Returns409(EstadoGrupo estado)
    {
        var grupo = await Data.CreateGrupoAsync(estado);
        var estudiante = await Data.CreateEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PostJsonAsync(Matriculas, new EnrollRequest(estudiante.Id, grupo.Id)), HttpStatusCode.Conflict, "RN-11");
    }

    [Fact(DisplayName = "Un estudiante inactivo no se matricula (RN-01)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-01")]
    public async Task Enroll_InactiveEstudiante_Returns409()
    {
        var estudiante = await Data.CreateEstudianteAsync(activo: false);
        var grupo = await Data.CreateGrupoAbiertoAsync();
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PostJsonAsync(Matriculas, new EnrollRequest(estudiante.Id, grupo.Id)), HttpStatusCode.Conflict, "RN-01");
    }

    [Fact(DisplayName = "Un grupo lleno responde 409 y no cambia los cupos (RN-03)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-03")]
    public async Task Enroll_FullGrupo_Returns409()
    {
        var grupo = await Data.CreateGrupoAbiertoAsync(cupo: 1);
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);
        var estudiante = await Data.CreateEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PostJsonAsync(Matriculas, new EnrollRequest(estudiante.Id, grupo.Id)), HttpStatusCode.Conflict, "RN-03");
        Assert.Equal(1, await Db.CuposOcupadosAsync(grupo.Id));
    }

    [Theory(DisplayName = "Una matrícula activa en el mismo curso y periodo responde 409, aun con el grupo lleno; una retirada no cuenta (RN-05)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-05")]
    [InlineData("mismo-grupo", false)]
    [InlineData("otro-grupo", false)]
    [InlineData("otro-grupo-lleno", false)]   // RN-05 se informa antes que RN-03
    [InlineData("retirada", true)]
    public async Task Enroll_SameCurso(string caso, bool permitido)
    {
        var periodo = await Data.CreatePeriodoAsync();
        var curso = await Data.CreateCursoAsync();
        var estudiante = await Data.CreateEstudianteAsync();
        var previo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cursoId: curso.Id, periodoId: periodo.Id);
        var matricula = await Data.CreateMatriculaAsync(estudiante, previo);
        if (caso == "retirada")
        {
            await Data.WithdrawMatriculaAsync(matricula);
        }
        var destino = caso == "mismo-grupo"
            ? previo
            : await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cupo: caso == "otro-grupo-lleno" ? 1 : 20, cursoId: curso.Id, periodoId: periodo.Id, horarios: [MartesNoche]);
        if (caso == "otro-grupo-lleno")
        {
            await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), destino);
        }
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Matriculas, new EnrollRequest(estudiante.Id, destino.Id));

        if (permitido)
        {
            await response.ShouldBeAsync(HttpStatusCode.Created);
        }
        else
        {
            await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-05");
        }
    }

    [Theory(DisplayName = "Un choque de horario con otra matrícula activa responde 409; no chocan las retiradas, los grupos cancelados o finalizados ni los periodos sin días en común (RN-06)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-06")]
    [InlineData("activa", false)]
    [InlineData("periodo-traslapado", false)]   // otro periodo cuyas clases comparten días
    [InlineData("retirada", true)]
    [InlineData("cancelado", true)]
    [InlineData("finalizado", true)]
    [InlineData("periodo-separado", true)]
    public async Task Enroll_ScheduleConflict(string caso, bool permitido)
    {
        // Los dos grupos tienen el lunes de 8 a 10.
        var periodo = await Data.CreatePeriodoAsync();
        var otroPeriodo = caso switch
        {
            "periodo-traslapado" => await Data.CreatePeriodoAsync(inicioMatricula: -5, finMatricula: 20, inicioClases: 40, finClases: 150, limiteRetiro: 50),
            "periodo-separado" => await Data.CreatePeriodoAsync(inicioMatricula: 100, finMatricula: 110, inicioClases: 111, finClases: 200, limiteRetiro: 150),
            _ => periodo,
        };
        var estadoPrevio = caso switch
        {
            "cancelado" => EstadoGrupo.Cancelado,
            "finalizado" => EstadoGrupo.Finalizado,
            _ => EstadoGrupo.Abierto,
        };
        var estudiante = await Data.CreateEstudianteAsync();
        var previo = await Data.CreateGrupoAsync(estadoPrevio, periodoId: otroPeriodo.Id);
        var matricula = await Data.CreateMatriculaAsync(estudiante, previo);
        if (caso == "retirada")
        {
            await Data.WithdrawMatriculaAsync(matricula);
        }
        var grupo = await Data.CreateGrupoAbiertoAsync(periodoId: periodo.Id);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Matriculas, new EnrollRequest(estudiante.Id, grupo.Id));

        if (permitido)
        {
            await response.ShouldBeAsync(HttpStatusCode.Created);
        }
        else
        {
            await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-06");
        }
    }

    [Theory(DisplayName = "Falta el estudiante o el grupo: 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData(true, "GrupoId")]
    [InlineData(false, "EstudianteId")]
    public async Task Enroll_MissingField_Returns400(bool conEstudiante, string campo)
    {
        var admin = await Auth.AsAdministradorAsync();

        var request = conEstudiante ? new EnrollRequest(1, null) : new EnrollRequest(null, 1);

        await ProblemDetailsAssertions.AssertValidationAsync(await admin.Client.PostJsonAsync(Matriculas, request), campo);
    }

    [Theory(DisplayName = "Un estudiante o un grupo inexistentes responden 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Enroll_Unknown_Returns404(bool estudianteInexistente)
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var grupo = await Data.CreateGrupoAbiertoAsync();
        var admin = await Auth.AsAdministradorAsync();

        var request = estudianteInexistente ? new EnrollRequest(999999, grupo.Id) : new EnrollRequest(estudiante.Id, 999999);

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.PostJsonAsync(Matriculas, request), HttpStatusCode.NotFound);
    }
}
