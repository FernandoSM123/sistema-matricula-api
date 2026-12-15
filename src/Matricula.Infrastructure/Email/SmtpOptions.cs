namespace Matricula.Infrastructure.Email;

public class SmtpOptions
{
    public const string SectionName = "Smtp";

    public const string TimeoutValidationMessage = "La opción 'Smtp:TimeoutSeconds' debe estar entre 1 y 300.";

    public required string Host { get; init; }
    public int Port { get; init; } = 25;
    public bool UseSsl { get; init; }
    public string? User { get; init; }
    public string? Password { get; init; }
    public required string SenderEmail { get; init; }
    public string SenderName { get; init; } = "Sistema de Matrícula";

    /// <summary>
    /// Segundos que se espera al servidor en cada paso (conexión, STARTTLS, autenticación, envío). Un servidor que no
    /// responde se informa como un fallo y queda en el registro de errores, antes de que el proxy corte la petición
    /// (COR-12, C-01).
    /// </summary>
    public int TimeoutSeconds { get; init; } = 15;

    public bool HasValidTimeout() => TimeoutSeconds is >= 1 and <= 300;
}
