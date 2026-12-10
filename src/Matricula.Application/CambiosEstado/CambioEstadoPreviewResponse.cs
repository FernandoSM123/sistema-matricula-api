using Matricula.Domain.Enums;

namespace Matricula.Application.CambiosEstado;

/// <summary>
/// Vista previa de un proceso de cambio de estado en lote (RF-61): qué grupos del periodo cambiarán, cuáles se
/// cancelarán y cuáles no pueden cambiar. <see cref="Aviso"/> es null si ya llegó la fecha del proceso; no bloquea.
/// </summary>
/// <param name="ACancelar">Solo en el inicio: los grupos sin matrículas activas. Vacía en los demás procesos.</param>
public record CambioEstadoPreviewResponse(
    int PeriodoId,
    string PeriodoNombre,
    ProcesoCambioEstado Proceso,
    EstadoGrupo EstadoOrigen,
    EstadoGrupo EstadoDestino,
    DateOnly FechaReferencia,
    string? Aviso,
    IReadOnlyList<CambioEstadoGrupoResponse> ACambiar,
    IReadOnlyList<CambioEstadoGrupoResponse> ACancelar,
    IReadOnlyList<CambioEstadoGrupoResponse> Excluidos);
