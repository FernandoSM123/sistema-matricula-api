using System.Net;

using Matricula.Application.CambiosEstado;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.CambiosEstado;

/// <summary>
/// <c>GET /api/v1/periodos/{id}/cambios-estado/{proceso}</c>: vista previa de un cambio de estado en lote de los grupos
/// del periodo (RF-61). Clasifica los grupos en <c>aCambiar</c>, <c>aCancelar</c> y <c>excluidos</c>, y avisa si todavía
/// no llegó la fecha del proceso. No cambia nada. Puede llamarlo: Administrador.
/// Spec: <c>specs/SPEC-13-cambios-estado.md</c>. Matriz: sección B, fila 61.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class PreviewCambioEstadoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/periodos/{id}/cambios-estado/{proceso}";

    private async Task<CambioEstadoPreviewResponse> PreviewAsync(int periodoId, string proceso)
    {
        var admin = await Auth.AsAdministradorAsync();
        return await (await admin.Client.GetPathAsync($"/api/v1/periodos/{periodoId}/cambios-estado/{proceso}")).ReadAsAsync<CambioEstadoPreviewResponse>();
    }

    [Fact(DisplayName = "Apertura: los Planificados con horarios a cambiar y los sin horarios excluidos con su motivo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-61")]
    public async Task Preview_Apertura_ClassifiesGrupos()
    {
        var periodo = await Data.CreatePeriodoAsync();
        var conHorario = await Data.CreateGrupoAsync(periodoId: periodo.Id);
        var sinHorario = await Data.CreateGrupoAsync(periodoId: periodo.Id, horarios: []);
        await Data.CreateGrupoAsync(EstadoGrupo.Abierto, periodoId: periodo.Id);   // ya no está en el estado de origen
        await Data.CreateGrupoAsync();                                              // de otro periodo

        var preview = await PreviewAsync(periodo.Id, "apertura");

        Assert.Equal((ProcesoCambioEstado.Apertura, EstadoGrupo.Planificado, EstadoGrupo.Abierto, periodo.InicioMatricula),
            (preview.Proceso, preview.EstadoOrigen, preview.EstadoDestino, preview.FechaReferencia));
        Assert.Equal(conHorario.Id, Assert.Single(preview.ACambiar).GrupoId);
        Assert.Empty(preview.ACancelar);
        var excluido = Assert.Single(preview.Excluidos);
        Assert.Equal((sinHorario.Id, "El grupo no tiene horarios."), (excluido.GrupoId, excluido.Motivo));
        Assert.Null(preview.Aviso);   // la matrícula ya abrió
    }

    [Fact(DisplayName = "Inicio: los Cerrados con matrículas a cambiar y los sin matrículas a cancelar")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-61")]
    public async Task Preview_Inicio_CancelsEmptyGrupos()
    {
        var periodo = await Data.CreatePeriodoAsync();
        var conMatriculas = await Data.CreateGrupoAsync(EstadoGrupo.Cerrado, periodoId: periodo.Id);
        await Data.CreateMatriculaAsync(await Data.CreateEstudianteAsync(), conMatriculas);
        var vacio = await Data.CreateGrupoAsync(EstadoGrupo.Cerrado, periodoId: periodo.Id);

        var preview = await PreviewAsync(periodo.Id, "inicio");

        Assert.Equal((conMatriculas.Id, 1), (Assert.Single(preview.ACambiar).GrupoId, preview.ACambiar[0].CuposOcupados));
        Assert.Equal(vacio.Id, Assert.Single(preview.ACancelar).GrupoId);
        Assert.NotNull(preview.Aviso);   // las clases empiezan dentro de 11 días
    }

    [Theory(DisplayName = "Cierre y finalización toman su estado de origen y avisan si todavía no es la fecha")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-61")]
    [InlineData("cierre", EstadoGrupo.Abierto)]
    [InlineData("finalizacion", EstadoGrupo.EnCurso)]
    public async Task Preview_CierreAndFinalizacion(string proceso, EstadoGrupo origen)
    {
        var periodo = await Data.CreatePeriodoAsync();
        var grupo = await Data.CreateGrupoAsync(origen, periodoId: periodo.Id);

        var preview = await PreviewAsync(periodo.Id, proceso);

        Assert.Equal(grupo.Id, Assert.Single(preview.ACambiar).GrupoId);
        Assert.NotNull(preview.Aviso);
    }

    [Theory(DisplayName = "El aviso de la apertura aparece antes del inicio de la matrícula y después de su fin")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [InlineData(5, 15)]      // la matrícula todavía no empieza
    [InlineData(-20, -5)]    // la matrícula ya terminó
    public async Task Preview_AperturaOutsideMatricula_HasAviso(int inicioMatricula, int finMatricula)
    {
        var periodo = await Data.CreatePeriodoAsync(inicioMatricula: inicioMatricula, finMatricula: finMatricula, inicioClases: finMatricula + 1, finClases: 120, limiteRetiro: finMatricula + 1);

        Assert.NotNull((await PreviewAsync(periodo.Id, "apertura")).Aviso);
    }

    [Fact(DisplayName = "La vista previa no cambia ningún grupo ni deja registros de auditoría")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    public async Task Preview_ChangesNothing()
    {
        var periodo = await Data.CreatePeriodoAsync();
        var grupo = await Data.CreateGrupoAsync(periodoId: periodo.Id);
        await Auth.AsAdministradorAsync();
        var registros = await Db.QueryAsync(db => db.Set<RegistroAuditoria>().CountAsync());

        await PreviewAsync(periodo.Id, "apertura");

        Assert.Equal(EstadoGrupo.Planificado, await Db.QueryAsync(db => db.Grupos.Where(g => g.Id == grupo.Id).Select(g => g.Estado).SingleAsync()));
        Assert.Equal(registros, await Db.QueryAsync(db => db.Set<RegistroAuditoria>().CountAsync()));
    }

    [Fact(DisplayName = "Un proceso desconocido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    public async Task Preview_UnknownProceso_Returns400()
    {
        var periodo = await Data.CreatePeriodoAsync();
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(
            await admin.Client.GetPathAsync($"/api/v1/periodos/{periodo.Id}/cambios-estado/reapertura"), HttpStatusCode.BadRequest);
    }

    [Theory(DisplayName = "Un periodo inexistente o un proceso numérico responden 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    [InlineData(true)]
    [InlineData(false)]   // la ruta solo acepta letras: "/0" no la encuentra
    public async Task Preview_Missing_Returns404(bool periodoInexistente)
    {
        var periodo = await Data.CreatePeriodoAsync();
        var admin = await Auth.AsAdministradorAsync();
        var path = periodoInexistente ? "/api/v1/periodos/999999/cambios-estado/apertura" : $"/api/v1/periodos/{periodo.Id}/cambios-estado/0";

        var response = await admin.Client.GetPathAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
