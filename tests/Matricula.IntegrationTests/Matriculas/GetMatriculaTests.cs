using System.Net;

using Matricula.Application.Matriculas;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Matriculas;

/// <summary>
/// <c>GET /api/v1/matriculas/{id}</c>: detalle de una matrícula (RF-54). El estudiante solo ve las suyas (RN-18).
/// Pueden llamarlo: Administrador y Estudiante. Spec: <c>specs/SPEC-07-matriculas.md</c>. Matriz: sección B, fila 74.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetMatriculaTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/matriculas/{id}";

    [Fact(DisplayName = "Devuelve el detalle con el estudiante, el grupo, el curso, el periodo y el profesor")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Get_Administrador_ReturnsDetail()
    {
        var estudiante = await Data.CreateEstudianteAsync(nombre: "Eva", apellidos: "Arias", cedula: "CED-EVA");
        var curso = await Data.CreateCursoAsync(nombre: "Redes", codigo: "RED-201");
        var periodo = await Data.CreatePeriodoAsync(nombre: "2027-I");
        var grupo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cursoId: curso.Id, periodoId: periodo.Id);
        var matricula = await Data.CreateMatriculaAsync(estudiante, grupo);
        var admin = await Auth.AsAdministradorAsync();

        var detalle = await (await admin.Client.GetPathAsync($"/api/v1/matriculas/{matricula.Id}")).ReadAsAsync<MatriculaResponse>();

        Assert.Equal(("CED-EVA", "RED-201", "Redes", "2027-I", grupo.Nrc, EstadoGrupo.Abierto),
            (detalle.EstudianteCedula, detalle.CursoCodigo, detalle.CursoNombre, detalle.PeriodoNombre, detalle.Nrc, detalle.EstadoGrupo));
        Assert.Contains("Eva", detalle.EstudianteNombre, StringComparison.Ordinal);
        Assert.Equal((EstadoMatricula.Activa, Data.Today), (detalle.Estado, detalle.FechaMatricula));
    }

    [Fact(DisplayName = "El estudiante ve su matrícula y no la de otro (RN-18)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Forbidden)]
    [Trait(TestTraits.Rule, "RN-18")]
    public async Task Get_Estudiante_OnlyOwn()
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var grupo = await Data.CreateGrupoAbiertoAsync();
        var suya = await Data.CreateMatriculaAsync(estudiante.PersonaId, grupo);
        var ajena = await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), grupo);

        await (await estudiante.Client.GetPathAsync($"/api/v1/matriculas/{suya.Id}")).ShouldBeAsync(HttpStatusCode.OK);
        await ProblemDetailsAssertions.AssertCodeAsync(
            await estudiante.Client.GetPathAsync($"/api/v1/matriculas/{ajena.Id}"), HttpStatusCode.Forbidden, "RN-18");
    }

    [Fact(DisplayName = "Una matrícula inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Get_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.GetPathAsync("/api/v1/matriculas/999999"), HttpStatusCode.NotFound);
    }
}
