namespace Matricula.Application.Email;

/// <summary>
/// Cómo terminó un envío de <see cref="EmailDispatcher"/>. El tope (RN-54) se distingue de un fallo para que el
/// cliente no invite a reintentar algo que no saldrá hasta el día siguiente (COR-12, C-02).
/// </summary>
public enum EmailSendResult
{
    /// <summary>El servidor de correo aceptó el mensaje.</summary>
    Sent,

    /// <summary>El envío falló; quedó en el registro de errores y se puede reintentar.</summary>
    Failed,

    /// <summary>No se intentó: se agotó el tope diario, en total o del destinatario (RN-54). No es un error.</summary>
    QuotaExceeded,
}
