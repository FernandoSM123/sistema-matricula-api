using Matricula.Application.Common.Pagination;
using Matricula.Application.Profesores;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Profesores;

/// <summary>
/// <c>GET /api/v1/profesores</c>: listado paginado con búsqueda (también por especialidad) y filtro por estado
/// (RF-22, RN-41, COR-07). Puede llamarlo: Administrador. Spec: <c>specs/SPEC-04-profesores.md</c>. Matriz: sección B, fila 31.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListProfesoresTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/profesores";

    private async Task<TestAccount> SeedAsync()
    {
        await Data.CreateProfesorAsync(nombre: "Ana", apellidos: "Zúñiga", cedula: "CED-ANA", correo: "ana.z@pruebas.local", especialidad: "Redes");
        await Data.CreateProfesorAsync(nombre: "Bruno", apellidos: "Alfaro", cedula: "CED-BRUNO", correo: "bruno.a@pruebas.local", especialidad: null);
        await Data.CreateProfesorAsync(activo: false, nombre: "Carla", apellidos: "Mena", cedula: "CED-CARLA", correo: "carla.m@pruebas.local");
        return await Auth.AsAdministradorAsync();
    }

    private static async Task<PagedResult<ProfesorResponse>> ListAsync(TestAccount admin, string query = "") =>
        await (await admin.Client.GetPathAsync($"/api/v1/profesores{query}")).ReadAsAsync<PagedResult<ProfesorResponse>>();

    [Fact(DisplayName = "Por defecto lista solo los activos, ordenados por apellidos (RN-41)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [Trait(TestTraits.Rule, "RN-41")]
    public async Task List_Default_ReturnsActiveSortedBySurname()
    {
        var admin = await SeedAsync();

        Assert.Equal(["Alfaro", "Zúñiga"], (await ListAsync(admin)).Items.Select(p => p.Apellidos));
    }

    [Theory(DisplayName = "El filtro estado elige activos, inactivos o todos (COR-07)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [Trait(TestTraits.Rule, "COR-07")]
    [InlineData("Activos", 2)]
    [InlineData("Inactivos", 1)]
    [InlineData("Todos", 3)]
    public async Task List_EstadoFilter_ReturnsMatching(string estado, int esperados)
    {
        var admin = await SeedAsync();

        Assert.Equal(esperados, (await ListAsync(admin, $"?estado={estado}")).TotalCount);
    }

    [Theory(DisplayName = "search busca en nombre, apellidos, cédula, especialidad y correo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [InlineData("ana", "Ana")]         // nombre
    [InlineData("ALFARO", "Bruno")]    // apellidos
    [InlineData("ced-bruno", "Bruno")] // cédula
    [InlineData("redes", "Ana")]       // especialidad; Bruno no tiene y no falla por eso
    [InlineData("bruno.a@", "Bruno")]  // correo
    public async Task List_Search_FindsByEachField(string search, string nombre)
    {
        var admin = await SeedAsync();

        var pagina = await ListAsync(admin, $"?search={Uri.EscapeDataString(search)}");

        Assert.Equal(nombre, Assert.Single(pagina.Items).Nombre);
    }

    [Fact(DisplayName = "Pagina con page y pageSize")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    public async Task List_Paged_ReturnsRequestedPage()
    {
        var admin = await SeedAsync();

        var pagina = await ListAsync(admin, "?estado=Todos&page=2&pageSize=2");

        Assert.Equal(3, pagina.TotalCount);
        Assert.Equal("Zúñiga", Assert.Single(pagina.Items).Apellidos);
    }

    [Fact(DisplayName = "Un estado que no existe responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    public async Task List_UnknownEstado_Returns400()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertValidationAsync(await admin.Client.GetPathAsync("/api/v1/profesores?estado=Otro"), "Estado");
    }
}
