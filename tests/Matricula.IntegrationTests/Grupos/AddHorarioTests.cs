using System.Net;
using System.Text;

using Matricula.Application.Grupos;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Grupos;

/// <summary>
/// <c>POST /api/v1/grupos/{id}/horarios</c>: agrega un bloque semanal al grupo (RF-48).
/// Puede llamarlo: Administrador. Reglas: RN-06, RN-07, RN-08, RN-14, RN-15, RF-48. Spec: <c>specs/SPEC-06-grupos.md</c>.
/// Matriz: sección B, fila 66.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class AddHorarioTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/grupos/{id}/horarios";

    private static readonly HorarioData MartesNoche = new(DiaSemana.Martes, new TimeOnly(18, 0), new TimeOnly(20, 0));

    private static string Path(int id) => $"/api/v1/grupos/{id}/horarios";

    private static AddHorarioRequest Bloque(DiaSemana dia, int inicio, int fin) => new(dia, new TimeOnly(inicio, 0), new TimeOnly(fin, 0));

    [Fact(DisplayName = "Agrega el bloque y responde 201 con el grupo y sus horarios ordenados por día y hora (COR-05)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "COR-05")]
    public async Task Add_Valid_Returns201WithSortedHorarios()
    {
        // El grupo ya tiene el lunes de 8 a 10; el bloque del domingo se agrega antes que el del miércoles.
        var grupo = await Data.CreateGrupoAsync();
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(grupo.Id), Bloque(DiaSemana.Domingo, 9, 11))).ShouldBeAsync(HttpStatusCode.Created);
        var response = await admin.Client.PostJsonAsync(Path(grupo.Id), Bloque(DiaSemana.Miercoles, 14, 16));

        var detalle = await response.ReadAsAsync<GrupoDetailResponse>(HttpStatusCode.Created);
        Assert.Equal([DiaSemana.Lunes, DiaSemana.Miercoles, DiaSemana.Domingo], detalle.Horarios.Select(h => h.Dia));
        Assert.EndsWith($"/api/v1/grupos/{grupo.Id}", response.Headers.Location!.ToString(), StringComparison.Ordinal);
    }

    [Theory(DisplayName = "También se agregan bloques de Abierto a En curso, y un bloque contiguo no se traslapa (RN-14)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-14")]
    [InlineData(EstadoGrupo.Abierto)]
    [InlineData(EstadoGrupo.Cerrado)]
    [InlineData(EstadoGrupo.EnCurso)]
    public async Task Add_ActiveEstadosAndAdjacentBlock_Returns201(EstadoGrupo estado)
    {
        var grupo = await Data.CreateGrupoAsync(estado);
        var admin = await Auth.AsAdministradorAsync();

        // Lunes de 10 a 12, justo cuando termina el de 8 a 10.
        await (await admin.Client.PostJsonAsync(Path(grupo.Id), Bloque(DiaSemana.Lunes, 10, 12))).ShouldBeAsync(HttpStatusCode.Created);
    }

    [Theory(DisplayName = "Un día o una hora que faltan, un día desconocido o un fin que no es posterior al inicio responden 400 (RN-15)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [Trait(TestTraits.Rule, "RN-15")]
    [InlineData("""{ "horaInicio": "08:00", "horaFin": "10:00" }""", "Dia")]
    [InlineData("""{ "dia": "Feriado", "horaInicio": "08:00", "horaFin": "10:00" }""", "dia")]
    [InlineData("""{ "dia": "Lunes", "horaFin": "10:00" }""", "HoraInicio")]
    [InlineData("""{ "dia": "Lunes", "horaInicio": "08:00" }""", "HoraFin")]
    [InlineData("""{ "dia": "Lunes", "horaInicio": "10:00", "horaFin": "10:00" }""", "HoraFin")]   // dura cero minutos
    [InlineData("""{ "dia": "Lunes", "horaInicio": "10:00", "horaFin": "08:00" }""", "HoraFin")]   // termina antes de empezar
    public async Task Add_Invalid_Returns400(string cuerpo, string campo)
    {
        var grupo = await Data.CreateGrupoAsync();
        var admin = await Auth.AsAdministradorAsync();
        using var contenido = new StringContent(cuerpo, Encoding.UTF8, "application/json");

        await ProblemDetailsAssertions.AssertValidationAsync(await admin.Client.PostAsync(new Uri(Path(grupo.Id), UriKind.Relative), contenido), campo);
    }

    [Fact(DisplayName = "Un bloque que se traslapa con otro del mismo grupo responde 409 (RN-14)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-14")]
    public async Task Add_OverlapInGrupo_Returns409()
    {
        var grupo = await Data.CreateGrupoAsync();
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PostJsonAsync(Path(grupo.Id), Bloque(DiaSemana.Lunes, 9, 11)), HttpStatusCode.Conflict, "RN-14");
    }

    [Theory(DisplayName = "Un bloque que choca con otro grupo del profesor o del aula en el periodo responde 409 (RN-07, RN-08)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-07")]
    [Trait(TestTraits.Rule, "RN-08")]
    [InlineData(true, "RN-07")]
    [InlineData(false, "RN-08")]
    public async Task Add_ProfesorOrAulaBusy_Returns409(bool mismoProfesor, string codigo)
    {
        var periodo = await Data.CreatePeriodoAsync();
        var otro = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: periodo.Id, horarios: [MartesNoche]);
        var grupo = mismoProfesor
            ? await Data.CreateGrupoAsync(periodoId: periodo.Id, profesorId: otro.ProfesorId, horarios: [])
            : await Data.CreateGrupoAsync(periodoId: periodo.Id, aulaId: otro.AulaId, horarios: []);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PostJsonAsync(Path(grupo.Id), Bloque(DiaSemana.Martes, 19, 21)), HttpStatusCode.Conflict, codigo);
    }

    [Theory(DisplayName = "No chocan los grupos cancelados ni los de otro periodo (RN-07)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-07")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Add_NonCompetingGrupo_Returns201(bool cancelado)
    {
        var periodo = await Data.CreatePeriodoAsync();
        var otro = cancelado
            ? await Data.CreateGrupoAsync(EstadoGrupo.Cancelado, periodoId: periodo.Id, horarios: [MartesNoche])
            : await Data.CreateGrupoAsync(horarios: [MartesNoche]);
        var grupo = await Data.CreateGrupoAsync(periodoId: periodo.Id, profesorId: otro.ProfesorId, horarios: []);
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(grupo.Id), Bloque(DiaSemana.Martes, 19, 21))).ShouldBeAsync(HttpStatusCode.Created);
    }

    [Fact(DisplayName = "Un bloque que deja a un estudiante matriculado con choque de horario responde 409 (RN-06)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-06")]
    public async Task Add_ConflictForEnrolledEstudiante_Returns409()
    {
        // El estudiante está en los dos grupos; el otro tiene el martes de 18 a 20.
        var periodo = await Data.CreatePeriodoAsync();
        var grupo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: periodo.Id);
        var otro = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: periodo.Id, horarios: [MartesNoche]);
        var estudiante = await Data.CreateEstudianteAsync();
        await Data.CreateMatriculaAsync(estudiante, grupo);
        await Data.CreateMatriculaAsync(estudiante, otro);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PostJsonAsync(Path(grupo.Id), Bloque(DiaSemana.Martes, 19, 21)), HttpStatusCode.Conflict, "RN-06");
    }

    [Fact(DisplayName = "Un bloque que no choca con los demás grupos de los estudiantes matriculados se agrega (RN-06)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-06")]
    public async Task Add_NoConflictForEnrolledEstudiante_Returns201()
    {
        var periodo = await Data.CreatePeriodoAsync();
        var grupo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: periodo.Id);
        var otro = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: periodo.Id, horarios: [MartesNoche]);
        var estudiante = await Data.CreateEstudianteAsync();
        await Data.CreateMatriculaAsync(estudiante, grupo);
        await Data.CreateMatriculaAsync(estudiante, otro);
        var admin = await Auth.AsAdministradorAsync();

        var actualizado = await (await admin.Client.PostJsonAsync(Path(grupo.Id), Bloque(DiaSemana.Martes, 20, 22)))
            .ReadAsAsync<GrupoDetailResponse>(HttpStatusCode.Created);

        Assert.Equal(2, actualizado.Horarios.Count);
    }

    [Theory(DisplayName = "Un grupo Finalizado o Cancelado no admite bloques (RF-48)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RF-48")]
    [InlineData(EstadoGrupo.Finalizado)]
    [InlineData(EstadoGrupo.Cancelado)]
    public async Task Add_ClosedGrupo_Returns409(EstadoGrupo estado)
    {
        var grupo = await Data.CreateGrupoAsync(estado);
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertCodeAsync(
            await admin.Client.PostJsonAsync(Path(grupo.Id), Bloque(DiaSemana.Viernes, 8, 10)), HttpStatusCode.Conflict, "RF-48");
    }

    [Fact(DisplayName = "Un grupo inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Add_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(
            await admin.Client.PostJsonAsync(Path(999999), Bloque(DiaSemana.Lunes, 8, 10)), HttpStatusCode.NotFound);
    }
}
