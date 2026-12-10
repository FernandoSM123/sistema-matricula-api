using System.Net;

using Matricula.Application.Grupos;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Grupos;

/// <summary>
/// <c>GET /api/v1/grupos/{id}</c>: detalle del grupo con horarios y cupos (RF-46). El profesor solo ve los suyos; el
/// estudiante, los Abiertos y los de su historial (RN-18). Pueden llamarlo: Administrador, Profesor y Estudiante.
/// Spec: <c>specs/SPEC-06-grupos.md</c>. Matriz: sección B, fila 69.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetGrupoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/grupos/{id}";

    private static string Path(int id) => $"/api/v1/grupos/{id}";

    [Fact(DisplayName = "Devuelve el detalle con nombres, cupos y horarios ordenados (COR-05)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "COR-05")]
    public async Task Get_Administrador_ReturnsDetail()
    {
        var curso = await Data.CreateCursoAsync(nombre: "Redes", codigo: "RED-201");
        var profesor = await Data.CreateProfesorAsync(nombre: "Ana", apellidos: "Solís");
        HorarioData jueves = new(DiaSemana.Jueves, new TimeOnly(8, 0), new TimeOnly(10, 0));
        var grupo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cupo: 3, cursoId: curso.Id, profesorId: profesor.Id, horarios: [jueves, HorarioData.LunesTemprano]);
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);
        var admin = await Auth.AsAdministradorAsync();

        var detalle = await (await admin.Client.GetPathAsync(Path(grupo.Id))).ReadAsAsync<GrupoDetailResponse>();

        Assert.Equal(("RED-201", "Redes", "Ana Solís"), (detalle.CursoCodigo, detalle.CursoNombre, detalle.ProfesorNombre));
        Assert.Equal((3, 1, 2), (detalle.Cupo, detalle.CuposOcupados, detalle.CuposDisponibles));
        Assert.Equal([DiaSemana.Lunes, DiaSemana.Jueves], detalle.Horarios.Select(h => h.Dia));
    }

    [Fact(DisplayName = "El profesor ve su grupo y no el de otro profesor (RN-18)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Forbidden)]
    [Trait(TestTraits.Rule, "RN-18")]
    public async Task Get_Profesor_OnlyOwn()
    {
        var profesor = await Auth.AsProfesorAsync();
        var suyo = await Data.CreateGrupoAsync(profesorId: profesor.PersonaId);
        var ajeno = await Data.CreateGrupoAsync(EstadoGrupo.Abierto);

        await (await profesor.Client.GetPathAsync(Path(suyo.Id))).ShouldBeAsync(HttpStatusCode.OK);
        await ProblemDetailsAssertions.AssertCodeAsync(await profesor.Client.GetPathAsync(Path(ajeno.Id)), HttpStatusCode.Forbidden, "RN-18");
    }

    [Theory(DisplayName = "El estudiante ve un grupo Abierto, o uno de su historial en cualquier estado; los demás responden 403 (RN-18)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Forbidden)]
    [Trait(TestTraits.Rule, "RN-18")]
    [InlineData(EstadoGrupo.Abierto, "ninguna", true)]
    [InlineData(EstadoGrupo.Planificado, "ninguna", false)]
    [InlineData(EstadoGrupo.Cancelado, "ninguna", false)]
    [InlineData(EstadoGrupo.EnCurso, "activa", true)]
    [InlineData(EstadoGrupo.Finalizado, "retirada", true)]   // la matrícula retirada también es su historial
    public async Task Get_Estudiante_Visibility(EstadoGrupo estado, string matricula, bool visible)
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var grupo = await Data.CreateGrupoAsync(estado);
        if (matricula != "ninguna")
        {
            var m = await Data.CreateMatriculaAsync(estudiante.PersonaId, grupo);
            if (matricula == "retirada")
            {
                await Data.WithdrawMatriculaAsync(m);
            }
        }

        var response = await estudiante.Client.GetPathAsync(Path(grupo.Id));

        if (visible)
        {
            await response.ShouldBeAsync(HttpStatusCode.OK);
        }
        else
        {
            await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Forbidden, "RN-18");
        }
    }

    [Fact(DisplayName = "Un grupo inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Get_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.GetPathAsync(Path(999999)), HttpStatusCode.NotFound);
    }
}
