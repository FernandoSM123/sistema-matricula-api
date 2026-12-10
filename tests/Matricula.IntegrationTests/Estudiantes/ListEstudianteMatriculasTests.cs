using System.Net;

using Matricula.Application.Common.Pagination;
using Matricula.Application.Matriculas;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Estudiantes;

/// <summary>
/// <c>GET /api/v1/estudiantes/{id}/matriculas</c>: historial de matrículas de un estudiante, activas y retiradas (RF-54).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-07-matriculas.md</c>. Matriz: sección B, fila 21.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListEstudianteMatriculasTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/estudiantes/{id}/matriculas";

    [Theory(DisplayName = "Devuelve el historial con activas y retiradas, con filtros por estado, periodo y search, y paginación")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [InlineData("", 3)]
    [InlineData("?estado=Retirada", 1)]
    [InlineData("periodo", 1)]
    [InlineData("?search=redes", 1)]
    [InlineData("?page=2&pageSize=2", 1)]
    public async Task List_Historial(string filtro, int esperados)
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var pasado = await Data.CreatePeriodoAsync(inicioMatricula: -200, finMatricula: -190, inicioClases: -189, finClases: -100, limiteRetiro: -150);
        var redes = await Data.CreateCursoAsync(nombre: "Redes");
        await Data.CreateMatriculaAsync(estudiante, await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cursoId: redes.Id));
        var retirada = await Data.CreateMatriculaAsync(estudiante, await Data.CreateGrupoAbiertoAsync());
        await Data.WithdrawMatriculaAsync(retirada, MotivoRetiro.CambioGrupo);
        await Data.CreateMatriculaAsync(estudiante, await Data.CreateGrupoAsync(EstadoGrupo.Finalizado, periodoId: pasado.Id));
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), await Data.CreateGrupoAbiertoAsync());
        var admin = await Auth.AsAdministradorAsync();
        var query = filtro == "periodo" ? $"?periodoId={pasado.Id}" : filtro;

        var pagina = await (await admin.Client.GetPathAsync($"/api/v1/estudiantes/{estudiante.Id}/matriculas{query}")).ReadAsAsync<PagedResult<MatriculaResponse>>();

        Assert.Equal(esperados, pagina.Items.Count);
        Assert.All(pagina.Items, m => Assert.Equal(estudiante.Id, m.EstudianteId));
    }

    [Fact(DisplayName = "Un estado de matrícula desconocido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    public async Task List_UnknownEstado_Returns400()
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertValidationAsync(
            await admin.Client.GetPathAsync($"/api/v1/estudiantes/{estudiante.Id}/matriculas?estado=Suspendida"), "Estado");
    }

    [Fact(DisplayName = "Un estudiante inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task List_UnknownEstudiante_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.GetPathAsync("/api/v1/estudiantes/999999/matriculas"), HttpStatusCode.NotFound);
    }
}
