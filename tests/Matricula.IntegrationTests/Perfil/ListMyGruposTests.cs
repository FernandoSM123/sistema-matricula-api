using Matricula.Application.Common.Pagination;
using Matricula.Application.Grupos;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Perfil;

/// <summary>
/// <c>GET /api/v1/me/grupos</c>: los grupos del profesor que inició sesión, en todos los estados (RF-26).
/// Puede llamarlo: Profesor. Spec: <c>specs/SPEC-06-grupos.md</c>. Matriz: sección B, fila 18.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListMyGruposTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/me/grupos";

    [Theory(DisplayName = "Lista solo sus grupos, en todos los estados, con filtros por periodo y search (NRC o curso), y paginación")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [InlineData("", 3)]
    [InlineData("periodo", 1)]
    [InlineData("?search=redes", 1)]
    [InlineData("nrc", 1)]
    [InlineData("?page=2&pageSize=2", 1)]
    public async Task List_MyGrupos(string filtro, int esperados)
    {
        var profesor = await Auth.AsProfesorAsync();
        var futuro = await Data.CreatePeriodoAsync(inicioMatricula: 100, finMatricula: 110, inicioClases: 111, finClases: 200, limiteRetiro: 150);
        var redes = await Data.CreateCursoAsync(nombre: "Redes");
        var planificado = await Data.CreateGrupoAsync(EstadoGrupo.Planificado, profesorId: profesor.PersonaId, periodoId: futuro.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.EnCurso, profesorId: profesor.PersonaId, cursoId: redes.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.Finalizado, profesorId: profesor.PersonaId);
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto);   // de otro profesor
        var query = filtro switch
        {
            "periodo" => $"?periodoId={futuro.Id}",
            "nrc" => $"?search={planificado.Nrc}",
            _ => filtro,
        };

        var pagina = await (await profesor.Client.GetPathAsync($"/api/v1/me/grupos{query}")).ReadAsAsync<PagedResult<GrupoResponse>>();

        Assert.Equal(esperados, pagina.Items.Count);
        Assert.All(pagina.Items, g => Assert.Equal(profesor.PersonaId, g.ProfesorId));
    }
}
