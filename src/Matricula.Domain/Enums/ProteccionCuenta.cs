namespace Matricula.Domain.Enums;

/// <summary>
/// Protección de una cuenta (RN-53). Solo la asignan las siembras; ningún endpoint la cambia.
/// </summary>
public enum ProteccionCuenta
{
    /// <summary>Cuenta normal.</summary>
    Ninguna,

    /// <summary>El administrador inicial: solo él mismo puede cambiar su cuenta.</summary>
    Propietario,

    /// <summary>Cuenta de demostración (RF-62): nadie puede cambiarla, ni siquiera ella misma.</summary>
    Demo
}
