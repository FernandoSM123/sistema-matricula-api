using Matricula.Application.Common.Pagination;

namespace Matricula.Application.Profesores;

/// <summary>
/// <see cref="PageRequest.Search"/> busca en nombre, apellidos, cédula, especialidad y correo.
/// </summary>
public class ListProfesoresRequest : PageRequest
{
    /// <summary>RN-41: por defecto solo los activos (COR-07).</summary>
    public EstadoFilter Estado { get; set; } = EstadoFilter.Activos;
}
