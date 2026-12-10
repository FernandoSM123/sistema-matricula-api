using Matricula.Application.Common.Pagination;
using Matricula.Application.Cursos;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Cursos;

/// <summary>
/// <c>GET /api/v1/cursos</c>: catálogo paginado con búsqueda y filtros por nivel y estado (RF-31, RN-41, COR-07).
/// Pueden llamarlo: Administrador, Profesor y Estudiante. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 40.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListCursosTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/cursos";

    // Dos activos de distinto nivel y uno inactivo.
    private async Task SeedAsync()
    {
        await Data.CreateCursoAsync(nombre: "Redes", codigo: "RED-201", nivel: NivelCurso.Intermedio);
        await Data.CreateCursoAsync(nombre: "Algoritmos", codigo: "ALG-101", nivel: NivelCurso.Basico);
        await Data.CreateCursoAsync(activo: false, nombre: "Cobol", codigo: "COB-301", nivel: NivelCurso.Avanzado);
    }

    private async Task<PagedResult<CursoResponse>> ListAsync(string query = "")
    {
        var estudiante = await Auth.AsEstudianteAsync();
        return await (await estudiante.Client.GetPathAsync($"/api/v1/cursos{query}")).ReadAsAsync<PagedResult<CursoResponse>>();
    }

    [Fact(DisplayName = "Por defecto lista solo los activos, ordenados por nombre (RN-41)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [Trait(TestTraits.Rule, "RN-41")]
    public async Task List_Default_ReturnsActiveSortedByNombre()
    {
        await SeedAsync();

        Assert.Equal(["Algoritmos", "Redes"], (await ListAsync()).Items.Select(c => c.Nombre));
    }

    [Theory(DisplayName = "Filtra por estado, nivel y search (código o nombre) (COR-07)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [Trait(TestTraits.Rule, "COR-07")]
    [InlineData("?estado=Inactivos", "COB-301")]                 // solo el inactivo
    [InlineData("?estado=Todos&nivel=Avanzado", "COB-301")]      // nivel, entre todos
    [InlineData("?nivel=Intermedio", "RED-201")]                 // nivel, entre los activos
    [InlineData("?search=alg-1", "ALG-101")]                     // código, sin distinguir mayúsculas
    [InlineData("?search=REDES", "RED-201")]                     // nombre
    public async Task List_Filters_ReturnMatching(string query, string codigo)
    {
        await SeedAsync();

        Assert.Equal(codigo, Assert.Single((await ListAsync(query)).Items).Codigo);
    }

    [Fact(DisplayName = "Pagina con page y pageSize")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    public async Task List_Paged_ReturnsRequestedPage()
    {
        await SeedAsync();

        var pagina = await ListAsync("?estado=Todos&page=2&pageSize=2");

        Assert.Equal(3, pagina.TotalCount);
        Assert.Equal("Redes", Assert.Single(pagina.Items).Nombre);
    }

    [Theory(DisplayName = "Un estado o un nivel desconocidos responden 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("?estado=Otro", "Estado")]
    [InlineData("?nivel=Experto", "Nivel")]
    [InlineData("?nivel=9", "Nivel")]   // número fuera del enum
    public async Task List_UnknownFilter_Returns400(string query, string campo)
    {
        var estudiante = await Auth.AsEstudianteAsync();

        await ProblemDetailsAssertions.AssertValidationAsync(await estudiante.Client.GetPathAsync($"/api/v1/cursos{query}"), campo);
    }
}
