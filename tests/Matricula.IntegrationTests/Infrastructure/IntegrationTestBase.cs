namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Base de las clases de prueba: antes de cada prueba vacía la BD, el correo y el reloj, para que ninguna dependa de
/// lo que dejó otra, y al terminar libera los clientes HTTP. Da acceso a los helpers: <see cref="Data"/> prepara
/// datos, <see cref="Auth"/> da cuentas con sesión y <see cref="Db"/> lee lo que quedó guardado.
/// </summary>
public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected IntegrationTestBase(MatriculaApiFactory factory)
    {
        Factory = factory;
        Data = new TestDataBuilder(factory);
        Auth = new TestAuth(factory, Data);
        Db = new DbAssertions(factory);
    }

    protected MatriculaApiFactory Factory { get; }

    protected TestDataBuilder Data { get; }

    protected TestAuth Auth { get; }

    protected DbAssertions Db { get; }

    protected FakeEmailSender Email => Factory.Email;

    protected TestTimeProvider Clock => Factory.Clock;

    public virtual Task InitializeAsync() => Factory.ResetAsync();

    public virtual Task DisposeAsync()
    {
        Auth.Dispose();
        return Task.CompletedTask;
    }

    /// <summary>Un cliente HTTP sin token.</summary>
    protected HttpClient CreateAnonymousClient() => Factory.CreateClient();
}
