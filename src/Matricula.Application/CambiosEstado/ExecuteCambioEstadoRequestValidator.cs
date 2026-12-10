using FluentValidation;

namespace Matricula.Application.CambiosEstado;

/// <summary>Supuesto 2 de la spec de cambios-estado: de 1 a 500 grupos por ejecución, sin repetidos.</summary>
public class ExecuteCambioEstadoRequestValidator : AbstractValidator<ExecuteCambioEstadoRequest>
{
    public const int MaxGrupos = 500;

    public ExecuteCambioEstadoRequestValidator()
    {
        RuleFor(r => r.GrupoIds)
            .NotEmpty().WithMessage("Indique al menos un grupo.");

        // Solo con una lista no vacía; la regla anterior ya informa la ausencia.
        RuleFor(r => r.GrupoIds!)
            .Must(ids => ids.Count <= MaxGrupos).WithMessage($"Indique como máximo {MaxGrupos} grupos.")
            .Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("Un grupo no puede repetirse.")
            .Must(ids => ids.All(id => id > 0)).WithMessage("Los ids de los grupos deben ser mayores que 0.")
            .When(r => r.GrupoIds is { Count: > 0 });
    }
}
