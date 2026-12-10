using Matricula.Application.Common.Pagination;
using Matricula.Application.Matriculas;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Perfil;

/// <summary>
/// <c>GET /api/v1/me/matriculas</c>: las matrículas del estudiante que inició sesión, activas y retiradas (RF-54).
/// Puede llamarlo: Estudiante. Spec: <c>specs/SPEC-07-matriculas.md</c>. Matriz: sección B, fila 16.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ListMyMatriculasTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/me/matriculas";

    [Theory(DisplayName = "Lista solo sus matrículas, con filtros por estado, periodo y search (curso o NRC), y paginación")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    [InlineData("", 3)]
    [InlineData("?estado=Activa", 2)]
    [InlineData("?estado=Retirada", 1)]
    [InlineData("periodo", 1)]
    [InlineData("?search=redes", 1)]
    [InlineData("?page=2&pageSize=2", 1)]
    public async Task List_MyMatriculas(string filtro, int esperados)
    {
        // Una activa en Redes y una retirada este periodo, una activa en un periodo pasado y una de otro estudiante.
        var estudiante = await Auth.AsEstudianteAsync();
        var pasado = await Data.CreatePeriodoAsync(inicioMatricula: -200, finMatricula: -190, inicioClases: -189, finClases: -100, limiteRetiro: -150);
        var redes = await Data.CreateCursoAsync(nombre: "Redes");
        await Data.CreateMatriculaAsync(estudiante.PersonaId, await Data.CreateGrupoAsync(EstadoGrupo.Abierto, cursoId: redes.Id));
        var retirada = await Data.CreateMatriculaAsync(estudiante.PersonaId, await Data.CreateGrupoAbiertoAsync());
        await Data.WithdrawMatriculaAsync(retirada);
        await Data.CreateMatriculaAsync(estudiante.PersonaId, await Data.CreateGrupoAsync(EstadoGrupo.Finalizado, periodoId: pasado.Id));
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), await Data.CreateGrupoAbiertoAsync());
        var query = filtro == "periodo" ? $"?periodoId={pasado.Id}" : filtro;

        var pagina = await (await estudiante.Client.GetPathAsync($"/api/v1/me/matriculas{query}")).ReadAsAsync<PagedResult<MatriculaResponse>>();

        Assert.Equal(esperados, pagina.Items.Count);
        Assert.All(pagina.Items, m => Assert.Equal(estudiante.PersonaId, m.EstudianteId));
    }

    [Fact(DisplayName = "El periodo más reciente va primero")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Listing)]
    public async Task List_NewestPeriodoFirst()
    {
        var estudiante = await Auth.AsEstudianteAsync();
        var pasado = await Data.CreatePeriodoAsync(inicioMatricula: -200, finMatricula: -190, inicioClases: -189, finClases: -100, limiteRetiro: -150);
        var vieja = await Data.CreateMatriculaAsync(estudiante.PersonaId, await Data.CreateGrupoAsync(EstadoGrupo.Finalizado, periodoId: pasado.Id));
        var actual = await Data.CreateMatriculaAsync(estudiante.PersonaId, await Data.CreateGrupoAbiertoAsync());

        var pagina = await (await estudiante.Client.GetPathAsync("/api/v1/me/matriculas")).ReadAsAsync<PagedResult<MatriculaResponse>>();

        Assert.Equal(new[] { actual.Id, vieja.Id }, pagina.Items.Select(m => m.Id));
    }
}
