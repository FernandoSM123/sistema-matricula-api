using Matricula.Domain.Enums;

namespace Matricula.Application.Grupos;

/// <summary>
/// Un grupo en los listados (RF-27, RF-34, RF-43), con sus bloques de horario (COR-05). El detalle agrega la fecha de
/// creación (<see cref="GrupoDetailResponse"/>).
/// </summary>
public record GrupoResponse(
    int Id,
    string Nrc,
    int CursoId,
    string CursoCodigo,
    string CursoNombre,
    int ProfesorId,
    string ProfesorNombre,
    int PeriodoId,
    string PeriodoNombre,
    int? AulaId,
    string? AulaCodigo,
    int Cupo,
    int CuposOcupados,
    int CuposDisponibles,
    Modalidad Modalidad,
    EstadoGrupo Estado,
    IReadOnlyList<HorarioResponse> Horarios);
