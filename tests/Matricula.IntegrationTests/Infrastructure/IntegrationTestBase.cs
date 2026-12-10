namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Base de las clases de prueba: antes de cada prueba vacía la BD, el correo y el reloj, para que ninguna dependa de
/// lo que dejó otra.
/// </summary>
public abstract class IntegrationTestBase(MatriculaApiFactory factory) : IAsyncLifetime
{
    protected MatriculaApiFactory Factory { get; } = factory;

    protected FakeEmailSender Email => Factory.Email;

    protected TestTimeProvider Clock => Factory.Clock;

    public virtual Task InitializeAsync() => Factory.ResetAsync();

    public virtual Task DisposeAsync() => Task.CompletedTask;

    /// <summary>Un cliente HTTP sin token.</summary>
    protected HttpClient CreateAnonymousClient() => Factory.CreateClient();
}
