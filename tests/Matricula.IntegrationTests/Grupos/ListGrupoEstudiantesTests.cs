using System.Net;

using Matricula.Application.Common.Pagination;
using Matricula.Application.Matriculas;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Grupos;

/// <summary>
/// <c>GET /api/v1/grupos/{id}/estudiantes</c>: lista de estudiantes del grupo (RF-50). Por defecto, las matrículas
/// activas; sin teléfono ni dirección. El profesor solo consulta sus grupos (RN-18).
/// Pueden llamarlo: Administrador y Profesor. Spec: <c>specs/SPEC-07-matriculas.md</c>. Matriz: sección B, fila 71.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListGrupoEstudiantesTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/grupos/{id}/estudiantes";

    private static string Path(int id) => $"/api/v1/grupos/{id}/estudiantes";

    // Dos matrículas activas (Zamora y Arias) y una retirada (Mora) en un grupo del profesor indicado.
    private async Task<Grupo> SeedAsync(int? profesorId = null)
    {
        var grupo = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, profesorId: profesorId);
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(nombre: "Luis", apellidos: "Zamora", cedula: "CED-LUIS"), grupo);
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(nombre: "Eva", apellidos: "Arias", cedula: "CED-EVA"), grupo);
        var retirada = await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(nombre: "Marta", apellidos: "Mora", cedula: "CED-MARTA"), grupo);
        await Data.WithdrawMatriculaAsync(retirada, MotivoRetiro.RetiroVoluntario);
        return grupo;
    }

    [Fact(DisplayName = "Lista las matrículas activas por apellidos, sin teléfono ni dirección")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task List_Default_ReturnsActiveWithoutPrivateData()
    {
        var grupo = await SeedAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.GetPathAsync(Path(grupo.Id));

        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("telefono", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("direccion", json, StringComparison.OrdinalIgnoreCase);
        var pagina = await response.ReadAsAsync<PagedResult<EstudianteGrupoResponse>>();
        Assert.Equal(["Arias", "Zamora"], pagina.Items.Select(e => e.Apellidos));
        Assert.All(pagina.Items, e => Assert.EndsWith("@pruebas.local", e.Correo, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "estado=Retirada lista las retiradas con su fecha y motivo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    public async Task List_Retiradas_ReturnsWithdrawn()
    {
        var grupo = await SeedAsync();
        var admin = await Auth.AsAdministradorAsync();

        var pagina = await (await admin.Client.GetPathAsync($"{Path(grupo.Id)}?estado=Retirada")).ReadAsAsync<PagedResult<EstudianteGrupoResponse>>();

        var retirada = Assert.Single(pagina.Items);
        Assert.Equal(("Mora", MotivoRetiro.RetiroVoluntario, (DateOnly?)Data.Today), (retirada.Apellidos, retirada.MotivoRetiro, retirada.FechaRetiro));
    }

    [Theory(DisplayName = "search busca en nombre, apellidos y cédula, y pagina")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [InlineData("?search=eva", "Arias")]
    [InlineData("?search=ZAMO", "Zamora")]
    [InlineData("?search=ced-luis", "Zamora")]
    [InlineData("?page=2&pageSize=1", "Zamora")]
    public async Task List_SearchAndPaging_ReturnMatching(string query, string apellidos)
    {
        var grupo = await SeedAsync();
        var admin = await Auth.AsAdministradorAsync();

        var pagina = await (await admin.Client.GetPathAsync($"{Path(grupo.Id)}{query}")).ReadAsAsync<PagedResult<EstudianteGrupoResponse>>();

        Assert.Equal(apellidos, Assert.Single(pagina.Items).Apellidos);
    }

    [Fact(DisplayName = "El profesor consulta su grupo y no el de otro profesor (RN-18)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Forbidden)]
    [Trait(TestTraits.Rule, "RN-18")]
    public async Task List_Profesor_OnlyOwn()
    {
        var profesor = await Auth.AsProfesorAsync();
        var suyo = await SeedAsync(profesor.PersonaId);
        var ajeno = await Data.CreateGrupoAsync(EstadoGrupo.Abierto);

        Assert.Equal(2, (await (await profesor.Client.GetPathAsync(Path(suyo.Id))).ReadAsAsync<PagedResult<EstudianteGrupoResponse>>()).TotalCount);
        await ProblemDetailsAssertions.AssertCodeAsync(await profesor.Client.GetPathAsync(Path(ajeno.Id)), HttpStatusCode.Forbidden, "RN-18");
    }

    [Fact(DisplayName = "Un estado de matrícula desconocido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    public async Task List_UnknownEstado_Returns400()
    {
        var grupo = await Data.CreateGrupoAsync();
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertValidationAsync(await admin.Client.GetPathAsync($"{Path(grupo.Id)}?estado=Suspendida"), "Estado");
    }

    [Fact(DisplayName = "Un grupo inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task List_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.GetPathAsync(Path(999999)), HttpStatusCode.NotFound);
    }
}
