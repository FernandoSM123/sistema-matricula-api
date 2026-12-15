namespace Matricula.Infrastructure.Seed;

/// <summary>
/// Datos del primer administrador, el propietario (RN-53). Los datos personales son genéricos y se corrigen después
/// (RF-55); la contraseña va solo en user-secrets o variables de entorno y solo se usa al crear la cuenta.
/// </summary>
public class AdminSeedOptions
{
    public const string SectionName = "AdminSeed";

    public string Correo { get; init; } = "admin@instituto.local";
    public string Cedula { get; init; } = "000000000";
    public string Nombre { get; init; } = "John";
    public string Apellidos { get; init; } = "Doe";
    public string Telefono { get; init; } = "00000000";
    public string? Password { get; init; }
}
