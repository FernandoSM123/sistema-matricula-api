namespace Matricula.Application.Common.Pagination;

/// <summary>
/// Filtro por estado de los listados con registros activos e inactivos (RN-41, COR-07). Por defecto, Activos.
/// </summary>
public enum EstadoFilter
{
    Activos,
    Inactivos,
    Todos,
}
