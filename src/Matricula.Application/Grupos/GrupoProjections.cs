using System.Linq.Expressions;
using Matricula.Domain.Entities;

namespace Matricula.Application.Grupos;

public static class GrupoProjections
{
    // CuposDisponibles no está mapeado: en SQL se calcula desde sus columnas.

    /// <summary>
    /// Para los listados (se traduce a SQL). Los horarios llegan sin ordenar, como en el detalle: se ordenan con
    /// <see cref="SortHorarios(GrupoResponse)"/>.
    /// </summary>
    public static readonly Expression<Func<Grupo, GrupoResponse>> ToResponseExpression = g => new GrupoResponse(
        g.Id,
        g.Nrc,
        g.CursoId,
        g.Curso.Codigo,
        g.Curso.Nombre,
        g.ProfesorId,
        g.Profesor.Nombre + " " + g.Profesor.Apellidos,
        g.PeriodoId,
        g.Periodo.Nombre,
        g.AulaId,
        g.Aula != null ? g.Aula.Codigo : null,
        g.Cupo,
        g.CuposOcupados,
        g.Cupo - g.CuposOcupados,
        g.Modalidad,
        g.Estado,
        g.Horarios.Select(h => new HorarioResponse(h.Id, h.Dia, h.HoraInicio, h.HoraFin)).ToList());

    /// <summary>
    /// Para el detalle (se traduce a SQL). Los horarios llegan sin ordenar: el día se guarda como texto y en SQL se
    /// ordenaría alfabéticamente. Se ordenan con <see cref="SortHorarios(GrupoDetailResponse)"/>.
    /// </summary>
    public static readonly Expression<Func<Grupo, GrupoDetailResponse>> ToDetailExpression = g => new GrupoDetailResponse(
        g.Id,
        g.Nrc,
        g.CursoId,
        g.Curso.Codigo,
        g.Curso.Nombre,
        g.ProfesorId,
        g.Profesor.Nombre + " " + g.Profesor.Apellidos,
        g.PeriodoId,
        g.Periodo.Nombre,
        g.AulaId,
        g.Aula != null ? g.Aula.Codigo : null,
        g.Cupo,
        g.CuposOcupados,
        g.Cupo - g.CuposOcupados,
        g.Modalidad,
        g.Estado,
        g.Horarios.Select(h => new HorarioResponse(h.Id, h.Dia, h.HoraInicio, h.HoraFin)).ToList(),
        g.FechaCreacion);

    /// <summary>
    /// Ordena los bloques de lunes a domingo (el orden de <c>DiaSemana</c>) y por hora de inicio. Es el único orden de
    /// los bloques de un grupo: lo usan el detalle, los listados y la oferta académica (COR-05).
    /// </summary>
    public static IReadOnlyList<HorarioResponse> SortHorarios(IEnumerable<HorarioResponse> horarios)
    {
        ArgumentNullException.ThrowIfNull(horarios);
        return [.. horarios.OrderBy(h => h.Dia).ThenBy(h => h.HoraInicio)];
    }

    /// <summary>
    /// Ordena los bloques del detalle con <see cref="SortHorarios(IEnumerable{HorarioResponse})"/>.
    /// </summary>
    public static GrupoDetailResponse SortHorarios(this GrupoDetailResponse detalle)
    {
        ArgumentNullException.ThrowIfNull(detalle);
        return detalle with { Horarios = SortHorarios(detalle.Horarios) };
    }

    /// <summary>
    /// Ordena los bloques de un grupo del listado con <see cref="SortHorarios(IEnumerable{HorarioResponse})"/>.
    /// </summary>
    public static GrupoResponse SortHorarios(this GrupoResponse grupo)
    {
        ArgumentNullException.ThrowIfNull(grupo);
        return grupo with { Horarios = SortHorarios(grupo.Horarios) };
    }
}
