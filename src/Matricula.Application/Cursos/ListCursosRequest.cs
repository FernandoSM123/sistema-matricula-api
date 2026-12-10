using Matricula.Application.Common.Pagination;
using Matricula.Domain.Enums;

namespace Matricula.Application.Cursos;

/// <summary>
/// <see cref="PageRequest.Search"/> busca en nombre y código.
/// </summary>
public class ListCursosRequest : PageRequest
{
    public NivelCurso? Nivel { get; set; }

    /// <summary>RN-41: por defecto solo los activos (COR-07).</summary>
    public EstadoFilter Estado { get; set; } = EstadoFilter.Activos;
}
