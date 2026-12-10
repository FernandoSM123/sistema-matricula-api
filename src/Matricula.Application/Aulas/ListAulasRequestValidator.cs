using FluentValidation;
using Matricula.Application.Common.Pagination;

namespace Matricula.Application.Aulas;

/// <summary>COR-07: el filtro por estado.</summary>
public class ListAulasRequestValidator : AbstractValidator<ListAulasRequest>
{
    public ListAulasRequestValidator()
    {
        RuleFor(r => r.Estado).ValidEstado();
    }
}
