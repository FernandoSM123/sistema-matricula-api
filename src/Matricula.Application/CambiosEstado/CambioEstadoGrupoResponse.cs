using Matricula.Domain.Enums;

namespace Matricula.Application.CambiosEstado;

/// <summary>
/// Un grupo en la vista previa de un cambio de estado en lote (RF-61). <see cref="Motivo"/> solo viene en los
/// excluidos.
/// </summary>
public record CambioEstadoGrupoResponse(
    int GrupoId,
    string Nrc,
    string CursoCodigo,
    string CursoNombre,
    string ProfesorNombre,
    Modalidad Modalidad,
    int Cupo,
    int CuposOcupados,
    string? Motivo);
