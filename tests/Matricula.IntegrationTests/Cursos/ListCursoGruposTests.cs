using System.Net;

using Matricula.Application.Common.Pagination;
using Matricula.Application.Grupos;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Cursos;

/// <summary>
/// <c>GET /api/v1/cursos/{id}/grupos</c>: grupos de un curso (RF-46, COR-06). El administrador ve todos los estados;
/// profesor y estudiante, solo los Abiertos. Pueden llamarlo: Administrador, Profesor y Estudiante.
/// Spec: <c>specs/SPEC-06-grupos.md</c>. Matriz: sección B, fila 46.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListCursoGruposTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/cursos/{id}/grupos";

    // Un curso con un grupo Planificado y uno Abierto en el periodo vigente, y uno Abierto en otro periodo; más un
    // grupo de otro curso que nunca debe aparecer.
    private async Task<(int CursoId, int OtroPeriodoId)> SeedAsync()
    {
        var curso = await Data.CreateCursoAsync(nombre: "Redes", codigo: "RED-201");
        var vigente = await Data.CreatePeriodoAsync();
        var otro = await Data.CreatePeriodoAsync(inicioMatricula: 100, finMatricula: 110, inicioClases: 111, finClases: 200, limiteRetiro: 150);
        await Data.CreateGrupoAsync(EstadoGrupo.Planificado, cursoId: curso.Id, periodoId: vigente.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cursoId: curso.Id, periodoId: vigente.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cursoId: curso.Id, periodoId: otro.Id);
        await Data.CreateGrupoAbiertoAsync();
        return (curso.Id, otro.Id);
    }

    private static async Task<PagedResult<GrupoResponse>> ListAsync(TestAccount cuenta, int cursoId, string query = "") =>
        await (await cuenta.Client.GetPathAsync($"/api/v1/cursos/{cursoId}/grupos{query}")).ReadAsAsync<PagedResult<GrupoResponse>>();

    [Fact(DisplayName = "El administrador ve los grupos del curso en todos los estados")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task List_Administrador_SeesAllEstados()
    {
        var (cursoId, _) = await SeedAsync();

        var pagina = await ListAsync(await Auth.AsAdministradorAsync(), cursoId);

        Assert.Equal(3, pagina.TotalCount);
        Assert.All(pagina.Items, g => Assert.Equal(cursoId, g.CursoId));
    }

    [Fact(DisplayName = "Profesor y estudiante solo ven los grupos Abiertos, aunque pidan otro estado")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task List_ProfesorOrEstudiante_SeeOnlyOpen()
    {
        var (cursoId, _) = await SeedAsync();

        foreach (var cuenta in new[] { await Auth.AsProfesorAsync(), await Auth.AsEstudianteAsync() })
        {
            var pagina = await ListAsync(cuenta, cursoId, "?estado=Planificado");
            Assert.Equal(2, pagina.TotalCount);
            Assert.All(pagina.Items, g => Assert.Equal(EstadoGrupo.Abierto, g.Estado));
        }
    }

    [Theory(DisplayName = "Filtra por periodo, estado y search (NRC, código o nombre del curso) (COR-06)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [Trait(TestTraits.Rule, "COR-06")]
    [InlineData("periodo", 1)]
    [InlineData("?estado=Planificado", 1)]
    [InlineData("?search=red-2", 3)]     // código del curso
    [InlineData("?search=redes", 3)]     // nombre del curso
    [InlineData("?search=no-existe", 0)]
    public async Task List_Filters_ReturnMatching(string query, int esperados)
    {
        var (cursoId, otroPeriodoId) = await SeedAsync();
        var filtro = query == "periodo" ? $"?periodoId={otroPeriodoId}" : query;

        Assert.Equal(esperados, (await ListAsync(await Auth.AsAdministradorAsync(), cursoId, filtro)).TotalCount);
    }

    [Fact(DisplayName = "search también encuentra por NRC (COR-06)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [Trait(TestTraits.Rule, "COR-06")]
    public async Task List_SearchByNrc_FindsGrupo()
    {
        var curso = await Data.CreateCursoAsync();
        var grupo = await Data.CreateGrupoAsync(cursoId: curso.Id);
        await Data.CreateGrupoAsync(cursoId: curso.Id);

        var pagina = await ListAsync(await Auth.AsAdministradorAsync(), curso.Id, $"?search={grupo.Nrc.ToLowerInvariant()}");

        Assert.Equal(grupo.Id, Assert.Single(pagina.Items).Id);
    }

    [Fact(DisplayName = "Un curso inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task List_UnknownCurso_Returns404()
    {
        var estudiante = await Auth.AsEstudianteAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await estudiante.Client.GetPathAsync("/api/v1/cursos/999999/grupos"), HttpStatusCode.NotFound);
    }
}
