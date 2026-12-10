namespace Matricula.Application.CambiosEstado;

/// <summary>Resultado de una ejecución de un cambio de estado en lote (RF-61).</summary>
public record CambioEstadoResultResponse(
    IReadOnlyList<CambioEstadoGrupoResultResponse> Cambiados,
    IReadOnlyList<CambioEstadoGrupoResultResponse> Cancelados,
    IReadOnlyList<CambioEstadoOmitidoResponse> Omitidos);
