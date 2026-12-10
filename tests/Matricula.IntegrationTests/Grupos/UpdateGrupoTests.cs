using System.Net;

using Matricula.Application.Grupos;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Grupos;

/// <summary>
/// <c>PUT /api/v1/grupos/{id}</c>: modifica un grupo (RF-45). En Planificado se cambia todo; de Abierto a En curso,
/// solo el profesor, el aula, la modalidad y el cupo; Finalizado y Cancelado no se modifican.
/// Puede llamarlo: Administrador. Reglas: RF-45, RN-07, RN-08, RN-09, RN-13, RN-17. Spec: <c>specs/SPEC-06-grupos.md</c>.
/// Matriz: sección B, fila 64.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class UpdateGrupoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "PUT /api/v1/grupos/{id}";

    private static string Path(int id) => $"/api/v1/grupos/{id}";

    // La petición que deja el grupo como está; cada prueba cambia lo que necesita con "with".
    private static UpdateGrupoRequest Same(Grupo g) => new(g.Nrc, g.CursoId, g.ProfesorId, g.PeriodoId, g.AulaId, g.Cupo, g.Modalidad);

    [Fact(DisplayName = "En Planificado cambia todos los datos")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-45")]
    public async Task Update_Planificado_ChangesEverything()
    {
        var grupo = await Data.CreateGrupoAsync();
        var curso = await Data.CreateCursoAsync();
        var profesor = await Data.CreateProfesorAsync();
        var periodo = await Data.CreatePeriodoAsync();
        var aula = await Data.CreateAulaAsync(capacidad: 40);
        var admin = await Auth.AsAdministradorAsync();

        var actualizado = await (await admin.Client.PutJsonAsync(Path(grupo.Id),
                new UpdateGrupoRequest("nuevo-1", curso.Id, profesor.Id, periodo.Id, aula.Id, 40, Modalidad.Hibrida)))
            .ReadAsAsync<GrupoDetailResponse>();

        Assert.Equal(("NUEVO-1", curso.Id, profesor.Id, periodo.Id, (int?)aula.Id, 40, Modalidad.Hibrida),
            (actualizado.Nrc, actualizado.CursoId, actualizado.ProfesorId, actualizado.PeriodoId, actualizado.AulaId, actualizado.Cupo, actualizado.Modalidad));
    }

    [Fact(DisplayName = "Un grupo sin horarios se modifica sin revisar choques de profesor ni de aula")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-07")]
    public async Task Update_WithoutHorarios_Succeeds()
    {
        // El otro grupo ocupa al profesor el lunes de 8 a 10; el editado no tiene bloques, así que no choca.
        var periodo = await Data.CreatePeriodoAsync();
        var grupo = await Data.CreateGrupoAsync(periodoId: periodo.Id, horarios: []);
        var otro = await Data.CreateGrupoAsync(periodoId: periodo.Id);
        var admin = await Auth.AsAdministradorAsync();

        var actualizado = await (await admin.Client.PutJsonAsync(Path(grupo.Id),
                new UpdateGrupoRequest(grupo.Nrc, grupo.CursoId, otro.ProfesorId, periodo.Id, grupo.AulaId, grupo.Cupo, grupo.Modalidad)))
            .ReadAsAsync<GrupoDetailResponse>();

        Assert.Equal(otro.ProfesorId, actualizado.ProfesorId);
    }

    [Theory(DisplayName = "De Abierto a En curso cambia el profesor, el aula, la modalidad y el cupo (RF-45)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-45")]
    [InlineData(EstadoGrupo.Abierto)]
    [InlineData(EstadoGrupo.Cerrado)]
    [InlineData(EstadoGrupo.EnCurso)]
    public async Task Update_AfterPlanificado_ChangesAllowedFields(EstadoGrupo estado)
    {
        var grupo = await Data.CreateGrupoAsync(estado);
        var profesor = await Data.CreateProfesorAsync();
        var admin = await Auth.AsAdministradorAsync();

        var actualizado = await (await admin.Client.PutJsonAsync(Path(grupo.Id),
                Same(grupo) with { ProfesorId = profesor.Id, AulaId = null, Modalidad = Modalidad.Virtual, Cupo = 60 }))
            .ReadAsAsync<GrupoDetailResponse>();

        Assert.Equal((profesor.Id, (int?)null, Modalidad.Virtual, 60, estado),
            (actualizado.ProfesorId, actualizado.AulaId, actualizado.Modalidad, actualizado.Cupo, actualizado.Estado));
    }

    [Theory(DisplayName = "Fuera de Planificado, cambiar el NRC, el curso o el periodo responde 409 (RF-45)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RF-45")]
    [InlineData("nrc")]
    [InlineData("curso")]
    [InlineData("periodo")]
    public async Task Update_LockedFieldAfterPlanificado_Returns409(string campo)
    {
        var grupo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto);
        var admin = await Auth.AsAdministradorAsync();
        var request = campo switch
        {
            "nrc" => Same(grupo) with { Nrc = "OTRO-NRC" },
            "curso" => Same(grupo) with { CursoId = (await Data.CreateCursoAsync()).Id },
            _ => Same(grupo) with { PeriodoId = (await Data.CreatePeriodoAsync()).Id },
        };

        await ProblemDetailsAssertions.AssertCodeAsync(await admin.Client.PutJsonAsync(Path(grupo.Id), request), HttpStatusCode.Conflict, "RF-45");
    }

    [Theory(DisplayName = "Un grupo Finalizado o Cancelado no se modifica (RF-45)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RF-45")]
    [InlineData(EstadoGrupo.Finalizado)]
    [InlineData(EstadoGrupo.Cancelado)]
    public async Task Update_ClosedGrupo_Returns409(EstadoGrupo estado)
    {
        var grupo = await Data.CreateGrupoAsync(estado);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PutJsonAsync(Path(grupo.Id), Same(grupo) with { Cupo = grupo.Cupo + 1 }), HttpStatusCode.Conflict, "RF-45");
    }

    [Theory(DisplayName = "El cupo no baja de los cupos ocupados; igualarlos se permite (RF-45)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RF-45")]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public async Task Update_CupoVsOcupados(int cupo, bool permitido)
    {
        var grupo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto);
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync(Path(grupo.Id), Same(grupo) with { Cupo = cupo });

        if (permitido)
        {
            Assert.Equal(0, (await response.ReadAsAsync<GrupoDetailResponse>()).CuposDisponibles);
        }
        else
        {
            await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RF-45");
        }
    }

    [Fact(DisplayName = "Asignar un profesor inactivo responde 409 (RN-17)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-17")]
    public async Task Update_NewInactiveProfesor_Returns409()
    {
        var grupo = await Data.CreateGrupoAsync();
        var inactivo = await Data.CreateProfesorAsync(activo: false);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PutJsonAsync(Path(grupo.Id), Same(grupo) with { ProfesorId = inactivo.Id }), HttpStatusCode.Conflict, "RN-17");
    }

    [Fact(DisplayName = "Conservar un curso, profesor o aula que ya tenía y quedaron inactivos se permite (RN-17)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-17")]
    public async Task Update_KeepingInactiveReferences_Returns200()
    {
        var curso = await Data.CreateCursoAsync(activo: false);
        var profesor = await Data.CreateProfesorAsync(activo: false);
        var aula = await Data.CreateAulaAsync(activo: false);
        var grupo = await Data.CreateGrupoAsync(cursoId: curso.Id, profesorId: profesor.Id, aulaId: aula.Id);
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PutJsonAsync(Path(grupo.Id), Same(grupo) with { Cupo = 10 })).ShouldBeAsync(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "Un cupo mayor que la capacidad del aula responde 409 (RN-09)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-09")]
    public async Task Update_CupoOverCapacidad_Returns409()
    {
        var aula = await Data.CreateAulaAsync(capacidad: 20);
        var grupo = await Data.CreateGrupoAsync(cupo: 20, aulaId: aula.Id);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PutJsonAsync(Path(grupo.Id), Same(grupo) with { Cupo = 21 }), HttpStatusCode.Conflict, "RN-09");
    }

    [Fact(DisplayName = "El NRC de otro grupo responde 409 (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task Update_NrcOfAnother_Returns409()
    {
        var grupo = await Data.CreateGrupoAsync();
        var otro = await Data.CreateGrupoAsync();
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PutJsonAsync(Path(grupo.Id), Same(grupo) with { Nrc = otro.Nrc }), HttpStatusCode.Conflict, "RN-13");
    }

    [Theory(DisplayName = "Un profesor o un aula ocupados a la misma hora en el periodo responden 409 (RN-07, RN-08)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-07")]
    [Trait(TestTraits.Rule, "RN-08")]
    [InlineData("profesor", "RN-07")]
    [InlineData("aula", "RN-08")]
    public async Task Update_OccupiedProfesorOrAula_Returns409(string cambio, string codigo)
    {
        // Los dos grupos tienen el bloque del lunes de 8 a 10 en el mismo periodo.
        var periodo = await Data.CreatePeriodoAsync();
        var grupo = await Data.CreateGrupoAsync(periodoId: periodo.Id);
        var otro = await Data.CreateGrupoAsync(periodoId: periodo.Id);
        var admin = await Auth.AsAdministradorAsync();
        var request = cambio == "profesor" ? Same(grupo) with { ProfesorId = otro.ProfesorId } : Same(grupo) with { AulaId = otro.AulaId };

        await ProblemDetailsAssertions.AssertCodeAsync(await admin.Client.PutJsonAsync(Path(grupo.Id), request), HttpStatusCode.Conflict, codigo);
    }

    [Theory(DisplayName = "No chocan un grupo cancelado ni uno de otro periodo (RN-07, RN-08)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-07")]
    [InlineData(true)]    // el otro está cancelado
    [InlineData(false)]   // el otro es de otro periodo
    public async Task Update_NonCompetingGrupo_Returns200(bool cancelado)
    {
        var periodo = await Data.CreatePeriodoAsync();
        var grupo = await Data.CreateGrupoAsync(periodoId: periodo.Id);
        var otro = cancelado
            ? await Data.CreateGrupoAsync(EstadoGrupo.Cancelado, periodoId: periodo.Id)
            : await Data.CreateGrupoAsync();
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PutJsonAsync(Path(grupo.Id), Same(grupo) with { ProfesorId = otro.ProfesorId, AulaId = otro.AulaId }))
            .ShouldBeAsync(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "Un dato inválido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    public async Task Update_InvalidCupo_Returns400()
    {
        var grupo = await Data.CreateGrupoAsync();
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertValidationAsync(await admin.Client.PutJsonAsync(Path(grupo.Id), Same(grupo) with { Cupo = 0 }), "Cupo");
    }

    [Fact(DisplayName = "Un grupo inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Update_Unknown_Returns404()
    {
        var grupo = await Data.CreateGrupoAsync();
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.PutJsonAsync(Path(999999), Same(grupo)), HttpStatusCode.NotFound);
    }
}
