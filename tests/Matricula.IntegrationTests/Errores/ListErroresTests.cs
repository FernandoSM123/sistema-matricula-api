using Matricula.Application.Common.Pagination;
using Matricula.Application.Errores;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Errores;

/// <summary>
/// <c>GET /api/v1/errores</c>: registro de errores, del más reciente al más antiguo, sin el detalle técnico (RF-60).
/// Las fechas de los filtros son locales del instituto. Puede llamarlo: Administrador.
/// Spec: <c>specs/SPEC-registro-errores.md</c>. Matriz: sección B, fila 78.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListErroresTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/errores";
    private const string TraceId = "4bf92f3577b34da6a3ce929d0e0e4736";

    // 2026-03-10 05:00 UTC son las 23:00 del 9 de marzo en Costa Rica; 07:00 UTC, la 01:00 del 10.
    private static readonly DateTimeOffset NueveNoche = new(2026, 3, 10, 5, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset DiezMadrugada = new(2026, 3, 10, 7, 0, 0, TimeSpan.Zero);

    private async Task SeedAsync()
    {
        await Data.CreateRegistroErrorAsync(NueveNoche, OrigenError.Peticion, "Timeout de la base", "/api/v1/grupos", TraceId);
        await Data.CreateRegistroErrorAsync(DiezMadrugada, OrigenError.Correo, "Servidor SMTP caído", ruta: null);
    }

    private async Task<PagedResult<RegistroErrorResponse>> ListAsync(string query = "")
    {
        var admin = await Auth.AsAdministradorAsync();
        return await (await admin.Client.GetPathAsync($"/api/v1/errores{query}")).ReadAsAsync<PagedResult<RegistroErrorResponse>>();
    }

    [Fact(DisplayName = "Lista del más reciente al más antiguo, sin el detalle técnico")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task List_NewestFirst_WithoutDetalle()
    {
        await SeedAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.GetPathAsync("/api/v1/errores");

        Assert.DoesNotContain("\"detalle\"", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        var pagina = await response.ReadAsAsync<PagedResult<RegistroErrorResponse>>();
        Assert.Equal(["Servidor SMTP caído", "Timeout de la base"], pagina.Items.Select(e => e.Mensaje));
        Assert.Equal(typeof(InvalidOperationException).FullName, pagina.Items[0].TipoExcepcion);
    }

    [Theory(DisplayName = "Filtra por fecha local, origen, traceId (completo o de 32 caracteres) y search (mensaje, tipo o ruta)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [InlineData("?desde=2026-03-09&hasta=2026-03-09", "Timeout de la base")]   // las 23:00 del 9 en Costa Rica
    [InlineData("?desde=2026-03-10", "Servidor SMTP caído")]
    [InlineData("?origen=Correo", "Servidor SMTP caído")]
    [InlineData("?traceId=4BF92F3577B34DA6A3CE929D0E0E4736", "Timeout de la base")]
    [InlineData("?traceId=00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01", "Timeout de la base")]
    [InlineData("?search=smtp", "Servidor SMTP caído")]
    [InlineData("?search=/grupos", "Timeout de la base")]
    [InlineData("?page=2&pageSize=1", "Timeout de la base")]
    public async Task List_Filters_ReturnMatching(string query, string mensaje)
    {
        await SeedAsync();

        Assert.Equal(mensaje, Assert.Single((await ListAsync(query)).Items).Mensaje);
    }

    [Fact(DisplayName = "search también busca en el tipo de excepción")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    public async Task List_SearchByTipo_FindsAll()
    {
        await SeedAsync();

        Assert.Equal(2, (await ListAsync("?search=invalidoperation")).TotalCount);
    }

    [Theory(DisplayName = "Un rango invertido, un origen desconocido o un traceId inválido responden 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("?desde=2026-03-10&hasta=2026-03-09", "Hasta")]
    [InlineData("?origen=Disco", "Origen")]
    [InlineData("?traceId=abc", "TraceId")]
    [InlineData("?traceId=00000000000000000000000000000000", "TraceId")]   // W3C: el trace id de ceros es inválido
    [InlineData("?traceId=00-4bf92f3577b34da6a3ce929d0e0e4736-xx-01", "TraceId")]
    public async Task List_InvalidFilter_Returns400(string query, string campo)
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertValidationAsync(await admin.Client.GetPathAsync($"/api/v1/errores{query}"), campo);
    }
}
