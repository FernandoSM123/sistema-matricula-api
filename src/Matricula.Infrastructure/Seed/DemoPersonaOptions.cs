namespace Matricula.Infrastructure.Seed;

/// <summary>
/// Datos de una cuenta de demostración y de su persona (RF-62). El correo usa un dominio que no recibe correo: ningún
/// flujo les envía correos (RN-53).
/// </summary>
public class DemoPersonaOptions
{
    public string Correo { get; init; } = string.Empty;
    public string Cedula { get; init; } = string.Empty;
    public string Nombre { get; init; } = string.Empty;
    public string Apellidos { get; init; } = "Demo";
    public string Telefono { get; init; } = "88880000";
}
