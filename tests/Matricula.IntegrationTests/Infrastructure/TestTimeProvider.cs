namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Reloj de la API en las pruebas: la hora real más un desfase que una prueba puede adelantar, por ejemplo para que
/// venza una temporal o la sesión de 8 horas. Cada prueba empieza con el desfase en cero.
/// </summary>
public sealed class TestTimeProvider : TimeProvider
{
    private long _offsetTicks;

    public TimeSpan Offset => TimeSpan.FromTicks(Interlocked.Read(ref _offsetTicks));

    public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + Offset;

    public void Advance(TimeSpan delta) => Interlocked.Add(ref _offsetTicks, delta.Ticks);

    public void Reset() => Interlocked.Exchange(ref _offsetTicks, 0);
}
