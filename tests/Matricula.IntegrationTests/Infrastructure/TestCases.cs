namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Tipos de caso de la matriz de cobertura (<c>tasks/14-pruebas-integracion/cobertura.md</c>), como valores del trait
/// <see cref="TestTraits.Case"/>.
/// </summary>
public static class TestCases
{
    /// <summary>Respuesta correcta: status, forma del cuerpo y, en las escrituras, el cambio en la BD.</summary>
    public const string HappyPath = nameof(HappyPath);

    /// <summary>Sin token: <c>401</c>.</summary>
    public const string Unauthenticated = nameof(Unauthenticated);

    /// <summary>Rol sin permiso o recurso ajeno (RN-18): <c>403</c>.</summary>
    public const string Forbidden = nameof(Forbidden);

    /// <summary>Token de una contraseña temporal con el cambio pendiente (RN-24): <c>403</c>.</summary>
    public const string PasswordChangePending = nameof(PasswordChangePending);

    /// <summary>Datos que rechaza el validador: <c>400</c>.</summary>
    public const string Validation = nameof(Validation);

    /// <summary>Recurso inexistente: <c>404</c>.</summary>
    public const string NotFound = nameof(NotFound);

    /// <summary>Regla de negocio incumplida (o su excepción permitida), normalmente <c>409</c> con su <c>code</c>.</summary>
    public const string BusinessRule = nameof(BusinessRule);

    /// <summary>Paginación, búsqueda y filtros de un listado.</summary>
    public const string Listing = nameof(Listing);

    /// <summary>Efectos fuera de la respuesta: correos, auditoría, sesiones, contadores.</summary>
    public const string SideEffect = nameof(SideEffect);

    /// <summary>Piezas de la propia infraestructura de pruebas, sin endpoint.</summary>
    public const string Infrastructure = nameof(Infrastructure);
}
