using System.Net;
using System.Text.Json;

using Matricula.Application.CambiosEstado;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.CambiosEstado;

/// <summary>
/// <c>POST /api/v1/periodos/{id}/cambios-estado/{proceso}</c>: cambia en lote los grupos confirmados (RF-61). Los que
/// ya no cumplen se omiten con su motivo; en el inicio, los grupos sin matrículas se cancelan.
/// Puede llamarlo: Administrador. Spec: <c>specs/SPEC-13-cambios-estado.md</c>. Matriz: sección B, fila 62.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ExecuteCambioEstadoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/periodos/{id}/cambios-estado/{proceso}";
    private static readonly string[] CodigosPerdedora = ["CONCURRENCIA"];

    private static string Path(int periodoId, string proceso) => $"/api/v1/periodos/{periodoId}/cambios-estado/{proceso}";

    private async Task<EstadoGrupo> EstadoAsync(int grupoId) =>
        await Db.QueryAsync(db => db.Grupos.Where(g => g.Id == grupoId).Select(g => g.Estado).SingleAsync());

    [Fact(DisplayName = "Apertura: cambia los confirmados y omite, con su motivo, los de otro estado, otro periodo, inexistentes o sin horarios")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-61")]
    public async Task Execute_Apertura_ChangesAndSkips()
    {
        var periodo = await Data.CreatePeriodoAsync();
        var valido = await Data.CreateGrupoAsync(periodoId: periodo.Id);
        var sinHorario = await Data.CreateGrupoAsync(periodoId: periodo.Id, horarios: []);
        var abierto = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: periodo.Id);
        var ajeno = await Data.CreateGrupoAsync();
        var admin = await Auth.AsAdministradorAsync();

        var resultado = await (await admin.Client.PostJsonAsync(Path(periodo.Id, "apertura"),
                new ExecuteCambioEstadoRequest([valido.Id, sinHorario.Id, abierto.Id, ajeno.Id, 999999])))
            .ReadAsAsync<CambioEstadoResultResponse>();

        var cambiado = Assert.Single(resultado.Cambiados);
        Assert.Equal((valido.Id, EstadoGrupo.Abierto), (cambiado.GrupoId, cambiado.EstadoNuevo));
        Assert.Empty(resultado.Cancelados);
        var motivos = resultado.Omitidos.ToDictionary(o => o.GrupoId, o => o.Motivo);
        Assert.Equal("El grupo no tiene horarios.", motivos[sinHorario.Id]);
        Assert.Equal("El grupo ya no está en estado Planificado.", motivos[abierto.Id]);
        Assert.Equal("El grupo no es de este periodo.", motivos[ajeno.Id]);
        Assert.Equal("No existe el grupo.", motivos[999999]);
        Assert.Equal(EstadoGrupo.Abierto, await EstadoAsync(valido.Id));
        Assert.Equal(EstadoGrupo.Planificado, await EstadoAsync(sinHorario.Id));
        Assert.Equal(EstadoGrupo.Planificado, await EstadoAsync(ajeno.Id));
    }

    [Fact(DisplayName = "Inicio: los grupos con matrículas pasan a En curso y los vacíos se cancelan")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-61")]
    public async Task Execute_Inicio_CancelsEmpty()
    {
        var periodo = await Data.CreatePeriodoAsync();
        var conMatriculas = await Data.CreateGrupoAsync(EstadoGrupo.Cerrado, periodoId: periodo.Id);
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), conMatriculas);
        var vacio = await Data.CreateGrupoAsync(EstadoGrupo.Cerrado, periodoId: periodo.Id);
        var admin = await Auth.AsAdministradorAsync();

        var resultado = await (await admin.Client.PostJsonAsync(Path(periodo.Id, "inicio"), new ExecuteCambioEstadoRequest([conMatriculas.Id, vacio.Id])))
            .ReadAsAsync<CambioEstadoResultResponse>();

        Assert.Equal((conMatriculas.Id, EstadoGrupo.EnCurso), (Assert.Single(resultado.Cambiados).GrupoId, await EstadoAsync(conMatriculas.Id)));
        Assert.Equal((vacio.Id, EstadoGrupo.Cancelado), (Assert.Single(resultado.Cancelados).GrupoId, await EstadoAsync(vacio.Id)));
    }

    [Theory(DisplayName = "Cierre y finalización llevan sus grupos al estado destino")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [InlineData("cierre", EstadoGrupo.Abierto, EstadoGrupo.Cerrado)]
    [InlineData("finalizacion", EstadoGrupo.EnCurso, EstadoGrupo.Finalizado)]
    public async Task Execute_CierreAndFinalizacion(string proceso, EstadoGrupo origen, EstadoGrupo destino)
    {
        var periodo = await Data.CreatePeriodoAsync();
        var grupo = await Data.CreateGrupoAsync(origen, periodoId: periodo.Id);
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(periodo.Id, proceso), new ExecuteCambioEstadoRequest([grupo.Id]))).ShouldBeAsync(HttpStatusCode.OK);

        Assert.Equal(destino, await EstadoAsync(grupo.Id));
    }

    [Fact(DisplayName = "Deja un registro de auditoría por grupo cambiado, todos con el mismo operacionId (RN-42)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-42")]
    public async Task Execute_AuditsEachGrupoWithSameOperacion()
    {
        var periodo = await Data.CreatePeriodoAsync();
        var g1 = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: periodo.Id);
        var g2 = await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: periodo.Id);
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Path(periodo.Id, "cierre"), new ExecuteCambioEstadoRequest([g1.Id, g2.Id]))).ShouldBeAsync(HttpStatusCode.OK);

        var registros = await Db.QueryAsync(db => db.Set<RegistroAuditoria>()
            .Where(r => r.Entidad == nameof(Grupo) && r.Accion == AccionAuditoria.Modificacion && r.UsuarioId == admin.UsuarioId)
            .ToListAsync());
        Assert.Equal(new[] { g1.Id, g2.Id }.Order(), registros.Select(r => r.EntidadId).Order());
        Assert.Single(registros.Select(r => r.OperacionId).Distinct());
        Assert.All(registros, r => Assert.Contains("\"estado\"", r.Cambios, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Dos ejecuciones simultáneas del mismo lote no cambian un grupo dos veces")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "CONCURRENCIA")]
    public async Task Execute_Concurrently_ChangesEachGrupoOnce()
    {
        // Nota 3 de la matriz: el 409 CONCURRENCIA no se provoca de forma estable porque las ejecuciones suelen
        // serializarse; la que llega segunda omite los grupos. En cualquier orden, cada grupo cambia una sola vez.
        var periodo = await Data.CreatePeriodoAsync();
        var ids = new List<int>();
        for (var i = 0; i < 5; i++)
        {
            ids.Add((await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: periodo.Id)).Id);
        }
        var admin = await Auth.AsAdministradorAsync();

        var respuestas = await Task.WhenAll(
            admin.Client.PostJsonAsync(Path(periodo.Id, "cierre"), new ExecuteCambioEstadoRequest(ids)),
            admin.Client.PostJsonAsync(Path(periodo.Id, "cierre"), new ExecuteCambioEstadoRequest(ids)));

        var cambiados = 0;
        foreach (var respuesta in respuestas)
        {
            if (respuesta.StatusCode == HttpStatusCode.OK)
            {
                cambiados += (await respuesta.ReadAsAsync<CambioEstadoResultResponse>()).Cambiados.Count;
            }
            else
            {
                Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
                using var problem = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
                Assert.Contains(problem.RootElement.GetProperty("code").GetString(), CodigosPerdedora);
            }
            respuesta.Dispose();
        }
        Assert.Equal(ids.Count, cambiados);
        foreach (var id in ids)
        {
            Assert.Equal(EstadoGrupo.Cerrado, await EstadoAsync(id));
        }
    }

    [Theory(DisplayName = "Una lista vacía, ausente, con repetidos, con ids no positivos o de más de 500 responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("vacia")]
    [InlineData("ausente")]
    [InlineData("repetidos")]
    [InlineData("cero")]
    [InlineData("larga")]
    public async Task Execute_InvalidList_Returns400(string caso)
    {
        var periodo = await Data.CreatePeriodoAsync();
        var admin = await Auth.AsAdministradorAsync();
        IReadOnlyList<int>? ids = caso switch
        {
            "vacia" => [],
            "ausente" => null,
            "repetidos" => [1, 1],
            "cero" => [0],
            _ => Enumerable.Range(1, 501).ToList(),
        };

        await ProblemDetailsAssertions.AssertValidationAsync(
            await admin.Client.PostJsonAsync(Path(periodo.Id, "cierre"), new ExecuteCambioEstadoRequest(ids)), "GrupoIds");
    }

    [Fact(DisplayName = "Un periodo inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Execute_UnknownPeriodo_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(
            await admin.Client.PostJsonAsync(Path(999999, "cierre"), new ExecuteCambioEstadoRequest([1])), HttpStatusCode.NotFound);
    }
}
