using Matricula.Application.Common.Pagination;
using Matricula.Application.Grupos;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Grupos;

/// <summary>
/// <c>GET /api/v1/grupos</c>: listado de grupos (RF-46). El administrador ve todos; el profesor, solo los suyos; el
/// estudiante, solo los Abiertos (RN-18). Pueden llamarlo: Administrador, Profesor y Estudiante.
/// Spec: <c>specs/SPEC-06-grupos.md</c>. Matriz: sección B, fila 68.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListGruposTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/grupos";

    private static async Task<PagedResult<GrupoResponse>> ListAsync(TestAccount cuenta, string query = "") =>
        await (await cuenta.Client.GetPathAsync($"/api/v1/grupos{query}")).ReadAsAsync<PagedResult<GrupoResponse>>();

    [Fact(DisplayName = "El administrador ve todos los grupos, en todos los estados")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task List_Administrador_SeesAll()
    {
        await Data.CreateGrupoAsync(EstadoGrupo.Planificado);
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto);
        await Data.CreateGrupoAsync(EstadoGrupo.Cancelado);

        Assert.Equal(3, (await ListAsync(await Auth.AsAdministradorAsync())).TotalCount);
    }

    [Fact(DisplayName = "El profesor solo ve sus grupos, aunque filtre por otro profesor (RN-18)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-18")]
    public async Task List_Profesor_SeesOnlyOwn()
    {
        var profesor = await Auth.AsProfesorAsync();
        var suyo = await Data.CreateGrupoAsync(EstadoGrupo.Planificado, profesorId: profesor.PersonaId);
        var ajeno = await Data.CreateGrupoAsync(EstadoGrupo.Abierto);

        var pagina = await ListAsync(profesor, $"?profesorId={ajeno.ProfesorId}");

        Assert.Equal(suyo.Id, Assert.Single(pagina.Items).Id);
    }

    [Fact(DisplayName = "El estudiante solo ve los grupos Abiertos, aunque filtre otro estado (RN-18)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-18")]
    public async Task List_Estudiante_SeesOnlyOpen()
    {
        var abierto = await Data.CreateGrupoAsync(EstadoGrupo.Abierto);
        await Data.CreateGrupoAsync(EstadoGrupo.Planificado);
        await Data.CreateGrupoAsync(EstadoGrupo.EnCurso);

        var pagina = await ListAsync(await Auth.AsEstudianteAsync(), "?estado=Planificado");

        Assert.Equal(abierto.Id, Assert.Single(pagina.Items).Id);
    }

    [Theory(DisplayName = "Filtra por curso, profesor, periodo, estado, modalidad y search (NRC, código o nombre del curso) (COR-06)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [Trait(TestTraits.Rule, "COR-06")]
    [InlineData("curso")]
    [InlineData("profesor")]
    [InlineData("periodo")]
    [InlineData("estado")]
    [InlineData("modalidad")]
    [InlineData("nrc")]
    [InlineData("codigo")]
    [InlineData("nombre")]
    public async Task List_Filters_ReturnMatching(string filtro)
    {
        // El grupo buscado es Virtual, Abierto y de un curso con código y nombre propios; el otro no comparte nada.
        var curso = await Data.CreateCursoAsync(nombre: "Seguridad informática", codigo: "SEG-301");
        var buscado = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, modalidad: Modalidad.Virtual, cursoId: curso.Id);
        await Data.CreateGrupoAsync(EstadoGrupo.Planificado);
        var query = filtro switch
        {
            "curso" => $"?cursoId={curso.Id}",
            "profesor" => $"?profesorId={buscado.ProfesorId}",
            "periodo" => $"?periodoId={buscado.PeriodoId}",
            "estado" => "?estado=Abierto",
            "modalidad" => "?modalidad=Virtual",
            "nrc" => $"?search={buscado.Nrc.ToLowerInvariant()}",
            "codigo" => "?search=seg-3",
            _ => "?search=SEGURIDAD",
        };

        var pagina = await ListAsync(await Auth.AsAdministradorAsync(), query);

        Assert.Equal(buscado.Id, Assert.Single(pagina.Items).Id);
    }

    [Fact(DisplayName = "Ordena por periodo (el más reciente primero) y curso, pagina, y trae los horarios ordenados (COR-05)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [Trait(TestTraits.Rule, "COR-05")]
    public async Task List_SortedAndPaged_WithSortedHorarios()
    {
        var actual = await Data.CreatePeriodoAsync();
        var futuro = await Data.CreatePeriodoAsync(inicioMatricula: 100, finMatricula: 110, inicioClases: 111, finClases: 200, limiteRetiro: 150);
        var algebra = await Data.CreateCursoAsync(nombre: "Algebra");
        var biologia = await Data.CreateCursoAsync(nombre: "Biología");
        HorarioData viernes = new(DiaSemana.Viernes, new TimeOnly(8, 0), new TimeOnly(10, 0));
        var g1 = await Data.CreateGrupoAsync(periodoId: futuro.Id, cursoId: biologia.Id, horarios: [viernes, HorarioData.LunesTemprano]);
        var g2 = await Data.CreateGrupoAsync(periodoId: actual.Id, cursoId: biologia.Id);
        var g3 = await Data.CreateGrupoAsync(periodoId: actual.Id, cursoId: algebra.Id);
        var admin = await Auth.AsAdministradorAsync();

        var todos = await ListAsync(admin);
        var pagina2 = await ListAsync(admin, "?page=2&pageSize=2");

        Assert.Equal(new[] { g1.Id, g3.Id, g2.Id }, todos.Items.Select(g => g.Id));
        Assert.Equal([DiaSemana.Lunes, DiaSemana.Viernes], todos.Items[0].Horarios.Select(h => h.Dia));
        Assert.Equal(g2.Id, Assert.Single(pagina2.Items).Id);
    }

    [Theory(DisplayName = "Un estado o una modalidad desconocidos responden 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("?estado=Archivado", "Estado")]
    [InlineData("?modalidad=Remota", "Modalidad")]
    public async Task List_UnknownFilter_Returns400(string query, string campo)
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertValidationAsync(await admin.Client.GetPathAsync($"/api/v1/grupos{query}"), campo);
    }
}
