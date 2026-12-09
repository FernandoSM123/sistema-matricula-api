using System.Linq.Expressions;
using FluentValidation;

namespace Matricula.Application.Common.Pagination;

public static class EstadoFilterExtensions
{
    /// <summary>
    /// Filtra por <paramref name="estado"/> a partir de la expresión que dice si el registro está activo. La negación se
    /// arma sobre la misma expresión, así que EF la traduce a SQL igual que la original.
    /// </summary>
    public static IQueryable<T> WhereEstado<T>(
        this IQueryable<T> query, EstadoFilter estado, Expression<Func<T, bool>> activo)
    {
        ArgumentNullException.ThrowIfNull(activo);

        return estado switch
        {
            EstadoFilter.Activos => query.Where(activo),
            EstadoFilter.Inactivos => query.Where(
                Expression.Lambda<Func<T, bool>>(Expression.Not(activo.Body), activo.Parameters)),
            EstadoFilter.Todos => query,
            _ => throw new ArgumentOutOfRangeException(nameof(estado), estado, "Estado de filtro desconocido."),
        };
    }

    /// <summary>
    /// El model binding acepta números en el query string (?estado=7): sin esta regla, un valor fuera del enum no
    /// respondería 400.
    /// </summary>
    public static IRuleBuilderOptions<T, EstadoFilter> ValidEstado<T>(this IRuleBuilder<T, EstadoFilter> rule) =>
        rule.IsInEnum().WithMessage("El estado debe ser Activos, Inactivos o Todos.");
}
