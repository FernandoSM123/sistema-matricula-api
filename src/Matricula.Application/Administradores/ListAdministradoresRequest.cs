using Matricula.Application.Common.Pagination;

namespace Matricula.Application.Administradores;

/// <summary>
/// <see cref="PageRequest.Search"/> busca en nombre, apellidos, cédula y correo.
/// </summary>
public class ListAdministradoresRequest : PageRequest
{
    /// <summary>RN-41: por defecto solo los activos (COR-07).</summary>
    public EstadoFilter Estado { get; set; } = EstadoFilter.Activos;
}