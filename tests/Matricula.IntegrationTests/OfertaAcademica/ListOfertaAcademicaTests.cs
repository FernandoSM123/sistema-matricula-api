using Matricula.Application.Common.Pagination;
using Matricula.Application.Grupos.Queries;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.OfertaAcademica;

/// <summary>
/// <c>GET /api/v1/oferta-academica</c>: grupos Abiertos del periodo vigente, incluidos los llenos (RF-49). Es anónimo.
/// Spec: <c>specs/SPEC-06-grupos.md</c>. Matriz: sección B, fila 72.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListOfertaAcademicaTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/oferta-academica";

    private async Task<PagedResult<OfertaAcademicaResponse>> ListAsync(string query = "") =>
        await (await Auth.Anonymous().GetPathAsync($"/api/v1/oferta-academica{query}")).ReadAsAsync<PagedResult<OfertaAcademicaResponse>>();

    [Fact(DisplayName = "Lista los Abiertos del periodo vigente, incluidos los llenos, y nada más")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task List_ReturnsOpenGruposOfVigente()
    {
        var vigente = await Data.CreatePeriodoAsync();
        var futuro = await Data.CreatePeriodoAsync(inicioMatricula: 100, finMatricula: 110, inicioClases: 111, finClases: 200, limiteRetiro: 150);
        var lleno = await Data.CreateGrupoAbiertoAsync(cupo: 1, periodoId: vigente.Id);
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), lleno);
        var libre = await Data.CreateGrupoAbiertoAsync(periodoId: vigente.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.Planificado, periodoId: vigente.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.Cerrado, periodoId: vigente.Id);
        await Data.CreateGrupoAbiertoAsync(periodoId: futuro.Id);

        var pagina = await ListAsync();

        Assert.Equal(new[] { lleno.Id, libre.Id }.Order(), pagina.Items.Select(o => o.GrupoId).Order());
        Assert.Equal(0, pagina.Items.Single(o => o.GrupoId == lleno.Id).CuposDisponibles);
    }

    [Theory(DisplayName = "Filtra por curso, modalidad y search (nombre, código o NRC), y pagina")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [InlineData("curso")]
    [InlineData("modalidad")]
    [InlineData("nombre")]
    [InlineData("codigo")]
    [InlineData("nrc")]
    [InlineData("pagina")]
    public async Task List_Filters_ReturnMatching(string filtro)
    {
        // El buscado es Virtual y su curso se ordena último por nombre.
        var vigente = await Data.CreatePeriodoAsync();
        var curso = await Data.CreateCursoAsync(nombre: "Zoología", codigo: "ZOO-101");
        var buscado = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, modalidad: Modalidad.Virtual, cursoId: curso.Id, periodoId: vigente.Id);
        await Data.CreateGrupoAbiertoAsync(periodoId: vigente.Id);
        var query = filtro switch
        {
            "curso" => $"?cursoId={curso.Id}",
            "modalidad" => "?modalidad=Virtual",
            "nombre" => "?search=zoolog",
            "codigo" => "?search=ZOO-1",
            "nrc" => $"?search={buscado.Nrc.ToLowerInvariant()}",
            _ => "?page=2&pageSize=1",
        };

        Assert.Equal(buscado.Id, Assert.Single((await ListAsync(query)).Items).GrupoId);
    }

    [Fact(DisplayName = "Los horarios vienen ordenados por día y hora")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    public async Task List_HorariosSorted()
    {
        var vigente = await Data.CreatePeriodoAsync();
        HorarioData sabado = new(DiaSemana.Sabado, new TimeOnly(8, 0), new TimeOnly(12, 0));
        await Data.CreateGrupoAbiertoAsync(periodoId: vigente.Id, horarios: [sabado, HorarioData.LunesTemprano]);

        Assert.Equal([DiaSemana.Lunes, DiaSemana.Sabado], Assert.Single((await ListAsync()).Items).Horarios.Select(h => h.Dia));
    }

    [Fact(DisplayName = "Sin periodo vigente responde una lista vacía")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    public async Task List_NoVigente_ReturnsEmpty()
    {
        var futuro = await Data.CreatePeriodoAsync(inicioMatricula: 100, finMatricula: 110, inicioClases: 111, finClases: 200, limiteRetiro: 150);
        await Data.CreateGrupoAbiertoAsync(periodoId: futuro.Id);

        var pagina = await ListAsync();

        Assert.Equal(0, pagina.TotalCount);
        Assert.Empty(pagina.Items);
    }
}
