namespace Matricula.Application.Abstractions;

/// <summary>
/// Topes diarios de correos (RN-54): en total y por destinatario, del día local del instituto. Lo consulta
/// <c>EmailDispatcher</c> antes de cada envío.
/// </summary>
public interface IEmailQuota
{
    /// <summary>
    /// Reserva un envío a <paramref name="destinatario"/> si quedan cupos de hoy, en total y para él. Devuelve
    /// <c>false</c> sin consumir nada si alguno de los dos se agotó.
    /// </summary>
    bool TryConsume(string destinatario);
}
