namespace Matricula.Infrastructure.Seed;

/// <summary>
/// Cuentas de demostración (RF-62): una por rol, con la contraseña común <see cref="Password"/>, que va solo en
/// user-secrets o variables de entorno (<c>Demo__Password</c>). Las cédulas empiezan con 9 para no chocar con las de los
/// datos de prueba, que empiezan con 1 a 7.
/// </summary>
public class DemoOptions
{
    public const string SectionName = "Demo";

    public bool Enabled { get; init; }

    public string? Password { get; init; }

    public DemoPersonaOptions Administrador { get; init; } = new()
    {
        Correo = "admin.demo@demo.local", Cedula = "900000001", Nombre = "Adriana",
    };

    public DemoPersonaOptions Profesor { get; init; } = new()
    {
        Correo = "profesor.demo@demo.local", Cedula = "900000002", Nombre = "Pablo",
    };

    public DemoPersonaOptions Estudiante { get; init; } = new()
    {
        Correo = "estudiante.demo@demo.local", Cedula = "900000003", Nombre = "Elena",
    };
}
