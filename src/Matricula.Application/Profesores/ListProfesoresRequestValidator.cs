using FluentValidation;
using Matricula.Application.Common.Pagination;

namespace Matricula.Application.Profesores;

/// <summary>COR-07: el filtro por estado.</summary>
public class ListProfesoresRequestValidator : AbstractValidator<ListProfesoresRequest>
{
    public ListProfesoresRequestValidator()
    {
        RuleFor(r => r.Estado).ValidEstado();
    }
}
