namespace Matricula.Application.CambiosEstado;

/// <summary>
/// Los grupos que el administrador confirmó en la vista previa (RF-61). Anulable para que la lista omitida responda
/// 400 en lugar de llegar vacía.
/// </summary>
public record ExecuteCambioEstadoRequest(IReadOnlyList<int>? GrupoIds);
