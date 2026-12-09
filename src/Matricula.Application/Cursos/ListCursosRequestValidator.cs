using FluentValidation;
using Matricula.Application.Common.Pagination;

namespace Matricula.Application.Cursos;

/// <summary>COR-07: el filtro por estado y el nivel, que el model binding acepta como número (?nivel=7).</summary>
public class ListCursosRequestValidator : AbstractValidator<ListCursosRequest>
{
    public ListCursosRequestValidator()
    {
        RuleFor(r => r.Estado).ValidEstado();

        RuleFor(r => r.Nivel)
            .IsInEnum().WithMessage("El nivel debe ser Basico, Intermedio o Avanzado.")
            .When(r => r.Nivel.HasValue);
    }
}
