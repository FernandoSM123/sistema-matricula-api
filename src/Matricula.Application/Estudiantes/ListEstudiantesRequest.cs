using Matricula.Application.Common.Pagination;

namespace Matricula.Application.Estudiantes;

/// <summary>
/// <see cref="PageRequest.Search"/> busca en nombre, apellidos, cédula y correo.
/// </summary>
public class ListEstudiantesRequest : PageRequest
{
    /// <summary>RN-41: por defecto solo los activos (COR-07).</summary>
    public EstadoFilter Estado { get; set; } = EstadoFilter.Activos;
}
