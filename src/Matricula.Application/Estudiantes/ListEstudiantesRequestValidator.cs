using FluentValidation;
using Matricula.Application.Common.Pagination;

namespace Matricula.Application.Estudiantes;

/// <summary>COR-07: el filtro por estado.</summary>
public class ListEstudiantesRequestValidator : AbstractValidator<ListEstudiantesRequest>
{
    public ListEstudiantesRequestValidator()
    {
        RuleFor(r => r.Estado).ValidEstado();
    }
}
