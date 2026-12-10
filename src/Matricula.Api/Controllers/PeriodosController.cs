using Matricula.Api.Common;
using Matricula.Api.Security;
using Matricula.Application.CambiosEstado;
using Matricula.Application.Common.Pagination;
using Matricula.Application.Periodos;
using Matricula.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Matricula.Api.Controllers;

// Las políticas van por acción: un atributo de clase se sumaría al de cada una y dejaría las lecturas solo para
// administradores.
public class PeriodosController(PeriodoService periodoService, CambioEstadoService cambioEstadoService)
    : ApiControllerBase
{
    /// <summary>
    /// Registra un periodo (RF-35). Unas fechas incoherentes (RN-16) responden 400 en el campo correspondiente.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = Policies.Administrador)]
    [ProducesResponseType<PeriodoResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PeriodoResponse>> Create(
        CreatePeriodoRequest request, CancellationToken cancellationToken)
    {
        var periodo = await periodoService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = periodo.Id }, periodo);
    }

    /// <summary>
    /// Lista los periodos (RF-36), los más recientes primero; search busca en el nombre.
    /// </summary>
    [HttpGet]
    [Authorize]
    [ProducesResponseType<PagedResult<PeriodoResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<PeriodoResponse>>> List(
        [FromQuery] ListPeriodosRequest request, CancellationToken cancellationToken) =>
        Ok(await periodoService.ListAsync(request, cancellationToken));

    /// <summary>
    /// Periodo vigente según la fecha del instituto (RF-38): desde que abre su matrícula hasta el fin de clases. Si no
    /// hay ninguno responde 404. Es público, como la oferta académica, para que el visitante sepa de qué periodo es y
    /// hasta cuándo puede matricular (COR-01, B-01).
    /// </summary>
    [HttpGet("vigente")]
    [AllowAnonymous]
    [ProducesResponseType<PeriodoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PeriodoResponse>> GetVigente(CancellationToken cancellationToken) =>
        Ok(await periodoService.GetVigenteAsync(cancellationToken));

    /// <summary>
    /// Detalle de un periodo (RF-36).
    /// </summary>
    [HttpGet("{id:int}")]
    [Authorize]
    [ProducesResponseType<PeriodoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PeriodoResponse>> Get(int id, CancellationToken cancellationToken) =>
        Ok(await periodoService.GetAsync(id, cancellationToken));

    /// <summary>
    /// Modifica los datos de un periodo (RF-36), incluso si ya pasó.
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize(Policy = Policies.Administrador)]
    [ProducesResponseType<PeriodoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PeriodoResponse>> Update(
        int id, UpdatePeriodoRequest request, CancellationToken cancellationToken) =>
        Ok(await periodoService.UpdateAsync(id, request, cancellationToken));

    /// <summary>
    /// Elimina un periodo sin grupos (RF-37). Si tiene alguno, incluso cancelado, responde 409 RN-34.
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = Policies.Administrador)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await periodoService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Vista previa de un cambio de estado en lote de los grupos del periodo (RF-61): proceso apertura, cierre, inicio
    /// o finalizacion. Devuelve los grupos que cambiarían, los que se cancelarían (solo en el inicio, sin matrículas) y
    /// los excluidos con su motivo, más un aviso si todavía no llegó la fecha del proceso. No cambia nada.
    /// </summary>
    // alpha: un número no se enlaza como valor del enum (/cambios-estado/1 no es Cierre); no coincide con la ruta.
    [HttpGet("{id:int}/cambios-estado/{proceso:alpha}")]
    [Authorize(Policy = Policies.Administrador)]
    [ProducesResponseType<CambioEstadoPreviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CambioEstadoPreviewResponse>> PreviewCambioEstado(
        int id, ProcesoCambioEstado proceso, CancellationToken cancellationToken) =>
        Ok(await cambioEstadoService.PreviewAsync(id, proceso, cancellationToken));

    /// <summary>
    /// Ejecuta un cambio de estado en lote (RF-61) sobre los grupoIds que el administrador confirmó en la vista previa.
    /// Cada grupo se reevalúa: los que no existen, son de otro periodo o ya no cumplen salen en omitidos con su motivo.
    /// En el inicio, los grupos sin matrículas se cancelan. Todo se guarda junto; si otro usuario modificó un grupo
    /// mientras tanto, responde 409 CONCURRENCIA sin cambios.
    /// </summary>
    [HttpPost("{id:int}/cambios-estado/{proceso:alpha}")]
    [Authorize(Policy = Policies.Administrador)]
    [ProducesResponseType<CambioEstadoResultResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CambioEstadoResultResponse>> ExecuteCambioEstado(
        int id, ProcesoCambioEstado proceso, ExecuteCambioEstadoRequest request, CancellationToken cancellationToken) =>
        Ok(await cambioEstadoService.ExecuteAsync(id, proceso, request, cancellationToken));
}
