using Matricula.Application.Common.Pagination;
using Matricula.Application.Periodos;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Periodos;

/// <summary>
/// <c>GET /api/v1/periodos</c>: periodos paginados, los más recientes primero, con búsqueda por nombre (RF-40).
/// Pueden llamarlo: Administrador, Profesor y Estudiante. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 56.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListPeriodosTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/periodos";

    // Tres periodos: uno pasado, el vigente y uno futuro.
    private async Task SeedAsync()
    {
        await Data.CreatePeriodoAsync(nombre: "VIGENTE");
        await Data.CreatePeriodoAsync(inicioMatricula: -200, finMatricula: -190, inicioClases: -189, finClases: -100, limiteRetiro: -150, nombre: "PASADO");
        await Data.CreatePeriodoAsync(inicioMatricula: 100, finMatricula: 110, inicioClases: 111, finClases: 200, limiteRetiro: 150, nombre: "FUTURO");
    }

    private async Task<PagedResult<PeriodoResponse>> ListAsync(string query = "")
    {
        var profesor = await Auth.AsProfesorAsync();
        return await (await profesor.Client.GetPathAsync($"/api/v1/periodos{query}")).ReadAsAsync<PagedResult<PeriodoResponse>>();
    }

    [Fact(DisplayName = "Lista todos los periodos, los más recientes primero")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    public async Task List_Default_ReturnsNewestFirst()
    {
        await SeedAsync();

        Assert.Equal(["FUTURO", "VIGENTE", "PASADO"], (await ListAsync()).Items.Select(p => p.Nombre));
    }

    [Theory(DisplayName = "search busca en el nombre sin distinguir mayúsculas")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [InlineData("pasa", "PASADO")]
    [InlineData("TURO", "FUTURO")]
    public async Task List_Search_FindsByNombre(string search, string nombre)
    {
        await SeedAsync();

        Assert.Equal(nombre, Assert.Single((await ListAsync($"?search={search}")).Items).Nombre);
    }

    [Fact(DisplayName = "Pagina con page y pageSize")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    public async Task List_Paged_ReturnsRequestedPage()
    {
        await SeedAsync();

        var pagina = await ListAsync("?page=2&pageSize=2");

        Assert.Equal(3, pagina.TotalCount);
        Assert.Equal("PASADO", Assert.Single(pagina.Items).Nombre);
    }
}
