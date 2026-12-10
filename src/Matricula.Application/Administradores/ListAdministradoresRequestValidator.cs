using FluentValidation;
using Matricula.Application.Common.Pagination;

namespace Matricula.Application.Administradores;

/// <summary>COR-07: el filtro por estado.</summary>
public class ListAdministradoresRequestValidator : AbstractValidator<ListAdministradoresRequest>
{
    public ListAdministradoresRequestValidator()
    {
        RuleFor(r => r.Estado).ValidEstado();
    }
}
