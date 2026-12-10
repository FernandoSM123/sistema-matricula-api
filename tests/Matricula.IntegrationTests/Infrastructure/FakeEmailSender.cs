using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;

using Matricula.Application.Abstractions;

namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Reemplaza el envío SMTP: guarda los correos en memoria para que las pruebas lean las contraseñas temporales, que
/// solo viajan por correo (RN-23). Con <see cref="FailAll"/> simula un proveedor caído (RF-58, RN-48).
/// </summary>
public sealed partial class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<SentEmail> _sent = new();
    private readonly ConcurrentQueue<SentEmail> _failed = new();

    /// <summary>Si es verdadero, cada envío lanza una excepción, como un servidor SMTP que no responde.</summary>
    public bool FailAll { get; set; }

    public IReadOnlyList<SentEmail> Sent => [.. _sent];

    /// <summary>Los correos que se intentaron enviar con <see cref="FailAll"/> activo.</summary>
    public IReadOnlyList<SentEmail> Failed => [.. _failed];

    public Task SendAsync(string recipient, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        if (FailAll)
        {
            // Se guarda el intento para comprobar que su contenido no llega al registro de errores (RN-47).
            _failed.Enqueue(new SentEmail(recipient, subject, htmlBody));
            throw new InvalidOperationException("Fallo simulado del servidor de correo.");
        }

        _sent.Enqueue(new SentEmail(recipient, subject, htmlBody));
        return Task.CompletedTask;
    }

    public IReadOnlyList<SentEmail> SentTo(string recipient) =>
        [.. _sent.Where(e => string.Equals(e.Recipient, recipient, StringComparison.OrdinalIgnoreCase))];

    /// <summary>
    /// La contraseña temporal del último correo enviado al destinatario. Falla si no hay ninguno, para que la prueba
    /// diga qué faltó en lugar de seguir con un valor vacío.
    /// </summary>
    public string LastTemporaryPasswordFor(string recipient)
    {
        var correo = SentTo(recipient).LastOrDefault(e => TemporaryPasswordPattern().IsMatch(e.HtmlBody))
            ?? throw new InvalidOperationException($"No se envió ninguna contraseña temporal a {recipient}.");

        return WebUtility.HtmlDecode(TemporaryPasswordPattern().Match(correo.HtmlBody).Groups["temporal"].Value);
    }

    public void Reset()
    {
        _sent.Clear();
        _failed.Clear();
        FailAll = false;
    }

    // Formato de EmailTemplates.TemporaryPassword: "Su contraseña temporal es: <strong>…</strong>".
    [GeneratedRegex("temporal es: <strong>(?<temporal>[^<]+)</strong>")]
    private static partial Regex TemporaryPasswordPattern();
}

public sealed record SentEmail(string Recipient, string Subject, string HtmlBody);
