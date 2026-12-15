using Matricula.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Matricula.Infrastructure.Email;

/// <summary>
/// Cuota de correos en memoria (RN-54), registrada como singleton: cuenta los envíos del día local, en total y por
/// destinatario normalizado, y los reinicia al cambiar el día. Un reinicio de la API también la reinicia; para una
/// demo de una sola instancia basta (SPEC-15, punto 5).
/// </summary>
public sealed class MemoryEmailQuota(IOptions<EmailLimitOptions> options, ILocalClock localClock) : IEmailQuota
{
    private readonly EmailLimitOptions _options = options.Value;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, int> _porDestinatario = new(StringComparer.Ordinal);
    private DateOnly _dia;
    private int _total;

    public bool TryConsume(string destinatario)
    {
        ArgumentNullException.ThrowIfNull(destinatario);
        var clave = destinatario.Trim().ToUpperInvariant();
        var hoy = localClock.Today();

        lock (_lock)
        {
            if (hoy != _dia)
            {
                ResetCounters(hoy);
            }

            var enviados = _porDestinatario.GetValueOrDefault(clave);
            if (_total >= _options.DailyTotal || enviados >= _options.DailyPerRecipient)
            {
                return false;
            }

            _total++;
            _porDestinatario[clave] = enviados + 1;
            return true;
        }
    }

    /// <summary>Vacía los contadores. Lo usan las pruebas entre casos.</summary>
    public void Reset()
    {
        lock (_lock)
        {
            ResetCounters(default);
        }
    }

    private void ResetCounters(DateOnly dia)
    {
        _dia = dia;
        _total = 0;
        _porDestinatario.Clear();
    }
}
