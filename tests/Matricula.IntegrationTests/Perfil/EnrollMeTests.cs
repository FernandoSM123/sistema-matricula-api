using System.Net;

using Matricula.Application.Matriculas;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Perfil;

/// <summary>
/// <c>POST /api/v1/me/matriculas</c>: el estudiante se matricula en un grupo Abierto dentro de las fechas (RF-51).
/// Puede llamarlo: Estudiante. Reglas: RN-02, RN-03, RN-04, RN-05, RN-06, RN-11. Spec: <c>specs/SPEC-07-matriculas.md</c>.
/// Matriz: sección B, fila 17.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class EnrollMeTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/me/matriculas";
    private const string MisMatriculas = "/api/v1/me/matriculas";

    [Fact(DisplayName = "Se matricula y responde 201 con Location a /matriculas/{id}; ocupa un cupo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task EnrollMe_Valid_Returns201()
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var grupo = await Data.CreateGrupoAbiertoAsync();

        var response = await estudiante.Client.PostJsonAsync(MisMatriculas, new EnrollMeRequest(grupo.Id));

        var matricula = await response.ReadAsAsync<MatriculaResponse>(HttpStatusCode.Created);
        Assert.Equal((estudiante.PersonaId, grupo.Id), (matricula.EstudianteId, matricula.GrupoId));
        Assert.EndsWith($"/api/v1/matriculas/{matricula.Id}", response.Headers.Location!.ToString(), StringComparison.Ordinal);
        await (await estudiante.Client.GetAsync(response.Headers.Location)).ShouldBeAsync(HttpStatusCode.OK);
        Assert.Equal(1, await Db.CuposOcupadosAsync(grupo.Id));
    }

    [Theory(DisplayName = "Un grupo Planificado responde RN-02; Cerrado, En curso, Finalizado o Cancelado, RN-11")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-02")]
    [Trait(TestTraits.Rule, "RN-11")]
    [InlineData(EstadoGrupo.Planificado, "RN-02")]
    [InlineData(EstadoGrupo.Cerrado, "RN-11")]
    [InlineData(EstadoGrupo.EnCurso, "RN-11")]
    [InlineData(EstadoGrupo.Finalizado, "RN-11")]
    [InlineData(EstadoGrupo.Cancelado, "RN-11")]
    public async Task EnrollMe_GrupoNotOpen_Returns409(EstadoGrupo estado, string codigo)
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var grupo = await Data.CreateGrupoAsync(estado);

        await ProblemDetailsAssertions.AssertCodeAsync(
            await estudiante.Client.PostJsonAsync(MisMatriculas, new EnrollMeRequest(grupo.Id)), HttpStatusCode.Conflict, codigo);
    }

    [Theory(DisplayName = "Fuera de las fechas de matrícula responde 409; el primer y el último día se permiten (RN-04)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-04")]
    [InlineData(0, 10, 0, true)]     // abre hoy
    [InlineData(-10, 0, 0, true)]    // cierra hoy
    [InlineData(1, 10, 0, false)]    // abre mañana
    [InlineData(-10, 5, 6, false)]   // con el reloj: cerró ayer
    public async Task EnrollMe_MatriculaDates(int inicioMatricula, int finMatricula, int diasAdelante, bool permitido)
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var periodo = await Data.CreatePeriodoAsync(inicioMatricula: inicioMatricula, finMatricula: finMatricula, inicioClases: finMatricula + 1, finClases: 120, limiteRetiro: finMatricula + 1);
        var grupo = await Data.CreateGrupoAbiertoAsync(periodoId: periodo.Id);
        Clock.Advance(TimeSpan.FromDays(diasAdelante));

        var response = await estudiante.Client.PostJsonAsync(MisMatriculas, new EnrollMeRequest(grupo.Id));

        if (permitido)
        {
            await response.ShouldBeAsync(HttpStatusCode.Created);
        }
        else
        {
            await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-04");
        }
    }

    [Fact(DisplayName = "Un grupo lleno responde 409 (RN-03)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-03")]
    public async Task EnrollMe_FullGrupo_Returns409()
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var grupo = await Data.CreateGrupoAbiertoAsync(cupo: 1);
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);

        await ProblemDetailsAssertions.AssertCodeAsync(
            await estudiante.Client.PostJsonAsync(MisMatriculas, new EnrollMeRequest(grupo.Id)), HttpStatusCode.Conflict, "RN-03");
    }

    [Fact(DisplayName = "Ya matriculado en otro grupo del mismo curso y periodo responde 409 (RN-05)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-05")]
    public async Task EnrollMe_SameCurso_Returns409()
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var periodo = await Data.CreatePeriodoAsync();
        var curso = await Data.CreateCursoAsync();
        await Data.CreateMatriculaAsync(estudiante.PersonaId, await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cursoId: curso.Id, periodoId: periodo.Id));
        var otro = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cursoId: curso.Id, periodoId: periodo.Id,
            horarios: [new HorarioData(DiaSemana.Viernes, new TimeOnly(8, 0), new TimeOnly(10, 0))]);

        await ProblemDetailsAssertions.AssertCodeAsync(
            await estudiante.Client.PostJsonAsync(MisMatriculas, new EnrollMeRequest(otro.Id)), HttpStatusCode.Conflict, "RN-05");
    }

    [Fact(DisplayName = "Un choque de horario con otra matrícula activa responde 409 (RN-06)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-06")]
    public async Task EnrollMe_ScheduleConflict_Returns409()
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var periodo = await Data.CreatePeriodoAsync();
        await Data.CreateMatriculaAsync(estudiante.PersonaId, await Data.CreateGrupoAbiertoAsync(periodoId: periodo.Id));
        var grupo = await Data.CreateGrupoAbiertoAsync(periodoId: periodo.Id);

        await ProblemDetailsAssertions.AssertCodeAsync(
            await estudiante.Client.PostJsonAsync(MisMatriculas, new EnrollMeRequest(grupo.Id)), HttpStatusCode.Conflict, "RN-06");
    }

    [Fact(DisplayName = "Falta el grupo: 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    public async Task EnrollMe_MissingGrupo_Returns400()
    {
        var estudiante = await Auth.AsEstudianteAsync();

        await ProblemDetailsAssertions.AssertValidationAsync(await estudiante.Client.PostJsonAsync(MisMatriculas, null), "GrupoId");
    }

    [Fact(DisplayName = "Un grupo inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task EnrollMe_UnknownGrupo_Returns404()
    {
        var estudiante = await Auth.AsEstudianteAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(
            await estudiante.Client.PostJsonAsync(MisMatriculas, new EnrollMeRequest(999999)), HttpStatusCode.NotFound);
    }
}
