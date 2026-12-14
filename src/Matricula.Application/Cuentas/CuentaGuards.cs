using Matricula.Application.Abstractions;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.Domain.Exceptions;

namespace Matricula.Application.Cuentas;

public static class CuentaGuards
{
    /// <summary>
    /// RN-53: rechaza con 409 cualquier cambio sobre una cuenta de demostración, y sobre la del propietario si no lo
    /// hace él mismo. Va antes de cualquier otra verificación, para que el rechazo no dependa del estado de la cuenta.
    /// </summary>
    public static void EnsureCanBeChanged(this Usuario usuario, ICurrentUser currentUser)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(currentUser);

        if (!usuario.CanBeChangedBy(currentUser.UsuarioId))
        {
            throw new BusinessRuleException("RN-53", usuario.Proteccion == ProteccionCuenta.Demo
                ? "Las cuentas de demostración no se pueden modificar."
                : "La cuenta del propietario solo la puede modificar él mismo.");
        }
    }
}
