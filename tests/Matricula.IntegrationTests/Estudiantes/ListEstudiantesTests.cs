using Matricula.Application.Common.Pagination;
using Matricula.Application.Estudiantes;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Estudiantes;

/// <summary>
/// <c>GET /api/v1/estudiantes</c>: listado paginado con búsqueda y filtro por estado (RF-16, RN-41, COR-07).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-03-estudiantes.md</c>. Matriz: sección B, fila 24.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListEstudiantesTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/estudiantes";

    // Dos activos y uno inactivo con datos fáciles de buscar.
    private async Task<TestAccount> SeedAsync()
    {
        await Data.CreateEstudianteAsync(nombre: "Ana", apellidos: "Zúñiga", cedula: "CED-ANA", correo: "ana.z@pruebas.local");
        await Data.CreateEstudianteAsync(nombre: "Bruno", apellidos: "Alfaro", cedula: "CED-BRUNO", correo: "bruno.a@pruebas.local");
        await Data.CreateEstudianteAsync(activo: false, nombre: "Carla", apellidos: "Mena", cedula: "CED-CARLA", correo: "carla.m@pruebas.local");
        return await Auth.AsAdministradorAsync();
    }

    private static async Task<PagedResult<EstudianteResponse>> ListAsync(TestAccount admin, string query = "") =>
        await (await admin.Client.GetPathAsync($"/api/v1/estudiantes{query}")).ReadAsAsync<PagedResult<EstudianteResponse>>();

    [Fact(DisplayName = "Por defecto lista solo los activos, ordenados por apellidos (RN-41)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [Trait(TestTraits.Rule, "RN-41")]
    public async Task List_Default_ReturnsActiveSortedBySurname()
    {
        var admin = await SeedAsync();

        var pagina = await ListAsync(admin);

        Assert.Equal(["Alfaro", "Zúñiga"], pagina.Items.Select(e => e.Apellidos));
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

    [Theory(DisplayName = "search busca en nombre, apellidos, cédula y correo sin distinguir mayúsculas")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [InlineData("ANA", "Ana")]         // nombre
    [InlineData("alfaro", "Bruno")]    // apellidos
    [InlineData("ced-ana", "Ana")]     // cédula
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
        Assert.Equal(2, pagina.TotalPages);
        Assert.Equal("Zúñiga", Assert.Single(pagina.Items).Apellidos);
    }

    [Fact(DisplayName = "Un estado que no existe responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    public async Task List_UnknownEstado_Returns400()
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.GetPathAsync("/api/v1/estudiantes?estado=Otro");

        await ProblemDetailsAssertions.AssertValidationAsync(response, "Estado");
    }
}
