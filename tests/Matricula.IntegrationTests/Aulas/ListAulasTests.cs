using Matricula.Application.Aulas;
using Matricula.Application.Common.Pagination;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Aulas;

/// <summary>
/// <c>GET /api/v1/aulas</c>: listado paginado con búsqueda y filtro por estado (RF-35, RN-41, COR-07).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-05-catalogos.md</c>. Matriz: sección B, fila 48.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListAulasTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/aulas";

    // Dos activas (una sin ubicación) y una inactiva.
    private async Task<TestAccount> SeedAsync()
    {
        await Data.CreateAulaAsync(codigo: "LAB-2", ubicacion: "Edificio Norte");
        await Data.CreateAulaAsync(codigo: "AUD-1", ubicacion: null);
        await Data.CreateAulaAsync(activo: false, codigo: "BOD-9", ubicacion: "Sótano");
        return await Auth.AsAdministradorAsync();
    }

    private static async Task<PagedResult<AulaResponse>> ListAsync(TestAccount admin, string query = "") =>
        await (await admin.Client.GetPathAsync($"/api/v1/aulas{query}")).ReadAsAsync<PagedResult<AulaResponse>>();

    [Fact(DisplayName = "Por defecto lista solo las activas, ordenadas por código (RN-41)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [Trait(TestTraits.Rule, "RN-41")]
    public async Task List_Default_ReturnsActiveSortedByCodigo()
    {
        var admin = await SeedAsync();

        Assert.Equal(["AUD-1", "LAB-2"], (await ListAsync(admin)).Items.Select(a => a.Codigo));
    }

    [Theory(DisplayName = "Filtra por estado y por search (código o ubicación) (COR-07)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [Trait(TestTraits.Rule, "COR-07")]
    [InlineData("?estado=Inactivos", "BOD-9")]
    [InlineData("?search=aud", "AUD-1")]                  // código; la que no tiene ubicación no falla
    [InlineData("?search=NORTE", "LAB-2")]                // ubicación
    [InlineData("?estado=Todos&search=s%C3%B3tano", "BOD-9")]
    public async Task List_Filters_ReturnMatching(string query, string codigo)
    {
        var admin = await SeedAsync();

        Assert.Equal(codigo, Assert.Single((await ListAsync(admin, query)).Items).Codigo);
    }

    [Fact(DisplayName = "Pagina con page y pageSize")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    public async Task List_Paged_ReturnsRequestedPage()
    {
        var admin = await SeedAsync();

        var pagina = await ListAsync(admin, "?estado=Todos&page=2&pageSize=2");

        Assert.Equal(3, pagina.TotalCount);
        Assert.Equal("LAB-2", Assert.Single(pagina.Items).Codigo);
    }

    [Fact(DisplayName = "Un estado que no existe responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    public async Task List_UnknownEstado_Returns400()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertValidationAsync(await admin.Client.GetPathAsync("/api/v1/aulas?estado=Otro"), "Estado");
    }
}
