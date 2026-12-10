using System.Net;

using Matricula.Application.Common.Pagination;
using Matricula.Application.Grupos;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Profesores;

/// <summary>
/// <c>GET /api/v1/profesores/{id}/grupos</c>: grupos de un profesor en todos los estados (RF-24).
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-06-grupos.md</c>. Matriz: sección B, fila 37.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListProfesorGruposTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/profesores/{id}/grupos";

    [Theory(DisplayName = "Lista los grupos del profesor en todos los estados, con filtros por periodo y search, y paginación")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [InlineData("", 3)]
    [InlineData("periodo", 1)]
    [InlineData("?search=redes", 1)]
    [InlineData("?page=2&pageSize=2", 1)]
    public async Task List_ProfesorGrupos(string filtro, int esperados)
    {
        var profesor = await Data.CreateProfesorAsync();
        var futuro = await Data.CreatePeriodoAsync(inicioMatricula: 100, finMatricula: 110, inicioClases: 111, finClases: 200, limiteRetiro: 150);
        var redes = await Data.CreateCursoAsync(nombre: "Redes");
        await Data.CreateGrupoAsync(EstadoGrupo.Planificado, profesorId: profesor.Id, periodoId: futuro.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto, profesorId: profesor.Id, cursoId: redes.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.Cancelado, profesorId: profesor.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto);   // de otro profesor
        var admin = await Auth.AsAdministradorAsync();
        var query = filtro == "periodo" ? $"?periodoId={futuro.Id}" : filtro;

        var pagina = await (await admin.Client.GetPathAsync($"/api/v1/profesores/{profesor.Id}/grupos{query}")).ReadAsAsync<PagedResult<GrupoResponse>>();

        Assert.Equal(esperados, pagina.Items.Count);
        Assert.All(pagina.Items, g => Assert.Equal(profesor.Id, g.ProfesorId));
    }

    [Fact(DisplayName = "Un profesor inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task List_UnknownProfesor_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.GetPathAsync("/api/v1/profesores/999999/grupos"), HttpStatusCode.NotFound);
    }
}
