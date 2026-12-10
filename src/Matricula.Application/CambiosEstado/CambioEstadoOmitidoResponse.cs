namespace Matricula.Application.CambiosEstado;

/// <summary>
/// Un grupo que la ejecución no cambió, con el motivo (RF-61). <see cref="Nrc"/> es null si el grupo no existe.
/// </summary>
public record CambioEstadoOmitidoResponse(int GrupoId, string? Nrc, string Motivo);
