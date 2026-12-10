using Matricula.Application.Administradores;
using Matricula.Application.Common.Pagination;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Administradores;

/// <summary>
/// <c>GET /api/v1/administradores</c>: listado paginado con búsqueda y filtro por estado (RF-55, RN-41, COR-07).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-02-acceso.md</c>. Matriz: sección B, fila 11.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListAdministradoresTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/administradores";

    // Además del de la sesión (Admin… Prueba): dos activos y uno inactivo con datos fáciles de buscar.
    private async Task<TestAccount> SeedAsync()
    {
        await Data.CreateAdministradorAsync(nombre: "Ana", apellidos: "Zúñiga", cedula: "CED-ANA", correo: "ana.z@pruebas.local");
        await Data.CreateAdministradorAsync(nombre: "Bruno", apellidos: "Alfaro", cedula: "CED-BRUNO", correo: "bruno.a@pruebas.local");
        await Data.CreateAdministradorAsync(activo: false, nombre: "Carla", apellidos: "Mena", cedula: "CED-CARLA", correo: "carla.m@pruebas.local");
        return await Auth.AsAdministradorAsync();
    }

    private static async Task<PagedResult<AdministradorResponse>> ListAsync(TestAccount admin, string query = "") =>
        await (await admin.Client.GetPathAsync($"/api/v1/administradores{query}")).ReadAsAsync<PagedResult<AdministradorResponse>>();

    [Fact(DisplayName = "Por defecto lista solo los activos, ordenados por apellidos (RN-41)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [Trait(TestTraits.Rule, "RN-41")]
    public async Task List_Default_ReturnsActiveSortedBySurname()
    {
        var admin = await SeedAsync();

        var pagina = await ListAsync(admin);

        Assert.Equal(["Alfaro", "Prueba", "Zúñiga"], pagina.Items.Select(a => a.Apellidos));
        Assert.Equal(3, pagina.TotalCount);
    }

    [Theory(DisplayName = "El filtro estado elige activos, inactivos o todos (COR-07)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [Trait(TestTraits.Rule, "COR-07")]
    [InlineData("Activos", 3)]
    [InlineData("Inactivos", 1)]
    [InlineData("Todos", 4)]
    public async Task List_EstadoFilter_ReturnsMatching(string estado, int esperados)
    {
        var admin = await SeedAsync();

        var pagina = await ListAsync(admin, $"?estado={estado}");

        Assert.Equal(esperados, pagina.TotalCount);
    }

    [Theory(DisplayName = "search busca en nombre, apellidos, cédula y correo sin distinguir mayúsculas")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [InlineData("ana", "Ana")]             // nombre
    [InlineData("ALFARO", "Bruno")]        // apellidos, en mayúsculas
    [InlineData("ced-ana", "Ana")]         // cédula
    [InlineData("bruno.a@", "Bruno")]      // correo
    public async Task List_Search_FindsByEachField(string search, string nombre)
    {
        var admin = await SeedAsync();

        var pagina = await ListAsync(admin, $"?search={Uri.EscapeDataString(search)}");

        Assert.Equal(nombre, Assert.Single(pagina.Items).Nombre);
    }

    [Fact(DisplayName = "Pagina con page y pageSize, y el total cuenta todas las páginas")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    public async Task List_Paged_ReturnsRequestedPage()
    {
        var admin = await SeedAsync();

        var pagina = await ListAsync(admin, "?page=2&pageSize=2");

        Assert.Equal(2, pagina.Page);
        Assert.Equal(2, pagina.PageSize);
        Assert.Equal(3, pagina.TotalCount);
        Assert.Equal("Zúñiga", Assert.Single(pagina.Items).Apellidos);
    }

    [Theory(DisplayName = "Un estado que no existe responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("Otro")]   // nombre desconocido
    [InlineData("9")]      // número fuera del enum
    public async Task List_UnknownEstado_Returns400(string estado)
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.GetPathAsync($"/api/v1/administradores?estado={estado}");

        await ProblemDetailsAssertions.AssertValidationAsync(response, "Estado");
    }

    [Fact(DisplayName = "Cada elemento trae el usuarioId y el correo de su cuenta")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task List_Items_IncludeAccountData()
    {
        var admin = await Auth.AsAdministradorAsync();

        var item = Assert.Single((await ListAsync(admin)).Items);

        Assert.Equal(admin.UsuarioId, item.UsuarioId);
        Assert.Equal(admin.PersonaId, item.Id);
        Assert.Equal(admin.Correo, item.Correo);
        Assert.NotNull(item.UltimoIngreso);
    }
}
