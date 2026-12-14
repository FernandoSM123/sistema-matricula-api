using Matricula.Application.Abstractions;
using Matricula.Infrastructure.Email;
using Microsoft.Extensions.Options;

namespace Matricula.UnitTests.Email;

public class MemoryEmailQuotaTests
{
    private readonly ManualLocalClock _clock = new(new DateOnly(2026, 12, 14));

    [Fact(DisplayName = "Permite hasta el tope por destinatario y después rechaza a ese destinatario (RN-54)")]
    public void TryConsume_PerRecipientCap_RejectsThatRecipient()
    {
        var cuota = Create(total: 10, porDestinatario: 3);

        Assert.Equal([true, true, true, false], Enumerable.Range(0, 4).Select(_ => cuota.TryConsume("ana@pruebas.local")));
        Assert.True(cuota.TryConsume("beto@pruebas.local"));
    }

    [Fact(DisplayName = "El destinatario se cuenta sin importar mayúsculas ni espacios (RN-54)")]
    public void TryConsume_SameRecipientDifferentCase_CountsTogether()
    {
        var cuota = Create(total: 10, porDestinatario: 2);

        Assert.True(cuota.TryConsume("Ana@Pruebas.local"));
        Assert.True(cuota.TryConsume(" ana@pruebas.LOCAL "));
        Assert.False(cuota.TryConsume("ana@pruebas.local"));
    }

    [Fact(DisplayName = "Con el tope diario total alcanzado rechaza a cualquier destinatario (RN-54)")]
    public void TryConsume_DailyTotalReached_RejectsEveryone()
    {
        var cuota = Create(total: 2, porDestinatario: 2);

        Assert.True(cuota.TryConsume("ana@pruebas.local"));
        Assert.True(cuota.TryConsume("beto@pruebas.local"));
        Assert.False(cuota.TryConsume("carla@pruebas.local"));
    }

    [Fact(DisplayName = "Un intento rechazado no consume cupo")]
    public void TryConsume_Rejected_DoesNotConsume()
    {
        var cuota = Create(total: 2, porDestinatario: 1);

        Assert.True(cuota.TryConsume("ana@pruebas.local"));
        Assert.False(cuota.TryConsume("ana@pruebas.local"));
        Assert.False(cuota.TryConsume("ana@pruebas.local"));

        // Si los rechazos contaran para el total, beto ya no tendría cupo.
        Assert.True(cuota.TryConsume("beto@pruebas.local"));
    }

    [Fact(DisplayName = "Al cambiar el día local los contadores vuelven a cero (RN-54)")]
    public void TryConsume_NextDay_ResetsCounters()
    {
        var cuota = Create(total: 1, porDestinatario: 1);
        Assert.True(cuota.TryConsume("ana@pruebas.local"));
        Assert.False(cuota.TryConsume("beto@pruebas.local"));

        _clock.Hoy = _clock.Hoy.AddDays(1);

        Assert.True(cuota.TryConsume("ana@pruebas.local"));
    }

    [Fact(DisplayName = "Reset vacía los contadores del día")]
    public void Reset_ClearsCounters()
    {
        var cuota = Create(total: 1, porDestinatario: 1);
        Assert.True(cuota.TryConsume("ana@pruebas.local"));

        cuota.Reset();

        Assert.True(cuota.TryConsume("ana@pruebas.local"));
    }

    // Filas: los valores por defecto, iguales, cero, negativo y por destinatario mayor que el total.
    [Theory(DisplayName = "Los topes son válidos si son mayores que cero y el de destinatario no pasa al total")]
    [InlineData(50, 3, true)]
    [InlineData(5, 5, true)]
    [InlineData(0, 0, false)]
    [InlineData(50, -1, false)]
    [InlineData(2, 3, false)]
    public void IsValid_Limits_ReturnsExpected(int total, int porDestinatario, bool esperado)
    {
        var opciones = new EmailLimitOptions { DailyTotal = total, DailyPerRecipient = porDestinatario };

        Assert.Equal(esperado, opciones.IsValid());
    }

    private MemoryEmailQuota Create(int total, int porDestinatario) =>
        new(Options.Create(new EmailLimitOptions { DailyTotal = total, DailyPerRecipient = porDestinatario }), _clock);

    private sealed class ManualLocalClock(DateOnly hoy) : ILocalClock
    {
        public DateOnly Hoy { get; set; } = hoy;

        public DateOnly Today() => Hoy;

        public (DateTimeOffset? Inicio, DateTimeOffset? Fin) ToUtcRange(DateOnly? desde, DateOnly? hasta) =>
            throw new NotSupportedException();
    }
}
