using System.Globalization;
using System.Net;
using System.Text.Json;

using Matricula.Application.Auditoria;
using Matricula.Application.Common.Pagination;
using Matricula.Application.Cursos;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Auditoria;

/// <summary>
/// <c>GET /api/v1/auditoria</c>: consulta de la auditoría, del más reciente al más antiguo, con <c>cambios</c> como
/// objeto JSON (RF-59). Las fechas de los filtros son locales del instituto. Puede llamarlo: Administrador.
/// Spec: <c>specs/SPEC-08-auditoria.md</c>. Matriz: sección B, fila 77.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListAuditoriaTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/auditoria";

    private static CreateCursoRequest Curso(string codigo) => new(codigo, $"Curso {codigo}", null, 10, 100m, NivelCurso.Basico);

    private static async Task<PagedResult<RegistroAuditoriaResponse>> ListAsync(TestAccount admin, string query) =>
        await (await admin.Client.GetPathAsync($"/api/v1/auditoria{query}")).ReadAsAsync<PagedResult<RegistroAuditoriaResponse>>();

    private static async Task<CursoResponse> CreateCursoAsync(TestAccount admin, string codigo) =>
        await (await admin.Client.PostJsonAsync("/api/v1/cursos", Curso(codigo))).ReadAsAsync<CursoResponse>(HttpStatusCode.Created);

    [Fact(DisplayName = "Lista del más reciente al más antiguo, con cambios como objeto JSON")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task List_NewestFirst_WithCambiosObject()
    {
        var admin = await Auth.AsAdministradorAsync();
        var primero = await CreateCursoAsync(admin, "A-1");
        var segundo = await CreateCursoAsync(admin, "A-2");

        var pagina = await ListAsync(admin, "?entidad=Curso");

        Assert.Equal(new[] { segundo.Id, primero.Id }, pagina.Items.Select(r => r.EntidadId));
        Assert.Equal(JsonValueKind.Object, pagina.Items[0].Cambios.ValueKind);
        Assert.Equal("A-2", pagina.Items[0].Cambios.GetProperty("codigo").GetString());
        Assert.Equal((admin.UsuarioId, Rol.Administrador), (pagina.Items[0].UsuarioId!.Value, pagina.Items[0].UsuarioRol!.Value));
    }

    [Theory(DisplayName = "Filtra por entidad (sin distinguir mayúsculas) e id, usuario, acción, operación y search (correo del autor)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [InlineData("entidad")]
    [InlineData("usuario")]
    [InlineData("accion")]
    [InlineData("operacion")]
    [InlineData("search")]
    public async Task List_Filters_ReturnMatching(string filtro)
    {
        // El curso buscado lo crea y elimina un administrador; otro administrador crea un segundo curso.
        var admin = await Auth.AsAdministradorAsync();
        var otroAdmin = await Auth.NewAdministradorAsync();
        var buscado = await CreateCursoAsync(admin, "B-1");
        await (await admin.Client.DeletePathAsync($"/api/v1/cursos/{buscado.Id}")).ShouldBeAsync(HttpStatusCode.NoContent);
        await CreateCursoAsync(otroAdmin, "B-2");
        var eliminacion = Assert.Single((await ListAsync(admin, "?entidad=Curso&accion=Eliminacion")).Items);
        var query = filtro switch
        {
            "entidad" => $"?entidad=cUrSo&entidadId={buscado.Id}",
            "usuario" => $"?entidad=Curso&usuarioId={admin.UsuarioId}",
            "accion" => "?entidad=Curso&accion=Eliminacion",
            "operacion" => $"?operacionId={eliminacion.OperacionId.ToUpperInvariant()}",
            _ => $"?entidad=Curso&search={Uri.EscapeDataString(admin.Correo.ToUpperInvariant())}",
        };

        var pagina = await ListAsync(admin, query);

        Assert.All(pagina.Items, r => Assert.Equal(buscado.Id, r.EntidadId));
        Assert.Equal(filtro is "accion" or "operacion" ? 1 : 2, pagina.TotalCount);
    }

    [Fact(DisplayName = "desde y hasta son fechas locales, y hasta incluye su día completo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    public async Task List_DateRange_UsesLocalDays()
    {
        var admin = await Auth.AsAdministradorAsync();
        var hoy = Data.Today;
        var deHoy = await CreateCursoAsync(admin, "C-1");
        Clock.Advance(TimeSpan.FromDays(2));
        var posterior = await CreateCursoAsync(admin, "C-2");

        var hastaHoy = await ListAsync(admin, $"?entidad=Curso&hasta={hoy.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        var desdeManana = await ListAsync(admin, $"?entidad=Curso&desde={hoy.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");

        Assert.Equal(deHoy.Id, Assert.Single(hastaHoy.Items).EntidadId);
        Assert.Equal(posterior.Id, Assert.Single(desdeManana.Items).EntidadId);
    }

    [Fact(DisplayName = "Pagina con page y pageSize")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    public async Task List_Paged()
    {
        var admin = await Auth.AsAdministradorAsync();
        var primero = await CreateCursoAsync(admin, "D-1");
        await CreateCursoAsync(admin, "D-2");
        await CreateCursoAsync(admin, "D-3");

        var pagina = await ListAsync(admin, "?entidad=Curso&page=2&pageSize=2");

        Assert.Equal(3, pagina.TotalCount);
        Assert.Equal(primero.Id, Assert.Single(pagina.Items).EntidadId);
    }

    [Theory(DisplayName = "Una entidad desconocida, un id sin entidad, ids no positivos, un rango invertido o un operacionId largo responden 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("?entidad=Factura", "Entidad")]
    [InlineData("?entidadId=5", "EntidadId")]
    [InlineData("?entidad=Curso&entidadId=0", "EntidadId")]
    [InlineData("?usuarioId=0", "UsuarioId")]
    [InlineData("?accion=Lectura", "Accion")]
    [InlineData("?desde=2026-05-10&hasta=2026-05-09", "Hasta")]
    [InlineData("?operacionId=000000000000000000000000000000000", "OperacionId")]   // 33 caracteres
    public async Task List_InvalidFilter_Returns400(string query, string campo)
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertValidationAsync(await admin.Client.GetPathAsync($"/api/v1/auditoria{query}"), campo);
    }
}
