using Matricula.Domain.Enums;

namespace Matricula.Application.CambiosEstado;

/// <summary>Un grupo que cambió de estado o se canceló en una ejecución (RF-61).</summary>
public record CambioEstadoGrupoResultResponse(int GrupoId, string Nrc, EstadoGrupo EstadoNuevo);
