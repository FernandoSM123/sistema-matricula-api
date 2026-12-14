namespace Matricula.Infrastructure.Email;

/// <summary>
/// Topes diarios de correos (RN-54), sección <c>EmailLimits</c>. Se configuran también por variable de entorno
/// (<c>EmailLimits__DailyTotal</c>, <c>EmailLimits__DailyPerRecipient</c>) y se validan al arrancar con
/// <see cref="IsValid"/>.
/// </summary>
public class EmailLimitOptions
{
    public const string SectionName = "EmailLimits";

    public const string ValidationMessage =
        "'EmailLimits:DailyTotal' y 'EmailLimits:DailyPerRecipient' deben ser mayores que cero, y " +
        "'DailyPerRecipient' no puede ser mayor que 'DailyTotal'.";

    public int DailyTotal { get; init; } = 50;

    public int DailyPerRecipient { get; init; } = 3;

    public bool IsValid() => DailyTotal > 0 && DailyPerRecipient > 0 && DailyPerRecipient <= DailyTotal;
}
