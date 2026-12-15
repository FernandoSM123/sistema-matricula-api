using System.Security.Cryptography;

using Matricula.Application.Abstractions;
using Matricula.Infrastructure.Email;
using Matricula.Infrastructure.Persistence.ErrorLog;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// La API completa en memoria, en el entorno <c>Testing</c>, sobre la BD de pruebas. Es la fixture de la colección:
/// una instancia por corrida, que recrea la BD antes de arrancar la API (el seed del administrador consulta las
/// tablas al arrancar). Reemplaza el correo y el reloj, quita la depuración de errores y da una IP a cada petición
/// (SPEC-14-pruebas-integracion, Alcance 2).
/// </summary>
public sealed class MatriculaApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    /// <summary>Contraseña del administrador inicial (propietario) que siembra la API al arrancar; no es un secreto real.</summary>
    public const string AdminSeedPassword = "Semilla2026";

    /// <summary>Contraseña de las cuentas de demostración. La siembra de arranque no las crea (Demo:Enabled = false).</summary>
    public const string DemoPassword = "Demostracion2026";

    public TestDatabase Database { get; } = new();

    public FakeEmailSender Email { get; } = new();

    public TestTimeProvider Clock { get; } = new();

    public async Task InitializeAsync() => await Database.RecreateAsync();

    // WebApplicationFactory se libera con su propio Dispose, que xUnit también llama.
    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;

    /// <summary>Deja la BD vacía, el correo sin mensajes y el reloj en la hora real.</summary>
    public async Task ResetAsync()
    {
        await Database.ResetAsync();
        Email.Reset();
        Clock.Reset();
        Services.GetRequiredService<MemoryEmailQuota>().Reset();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");

        // UseSetting llega a WebApplication.CreateBuilder, antes de AddInfrastructure, que lee la cadena de conexión
        // al registrar los servicios (supuesto 3 de la spec; lo confirma InfrastructureTests).
        builder.UseSetting("ConnectionStrings:Matricula", Database.ConnectionString);
        builder.UseSetting("Jwt:Key", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        builder.UseSetting("AdminSeed:Password", AdminSeedPassword);
        builder.UseSetting("Demo:Enabled", "false");
        builder.UseSetting("Demo:Password", DemoPassword);
        // Topes altos: la suite manda muchos correos. Los topes bajos se prueban en Correo/EmailQuotaTests (RN-54).
        builder.UseSetting("EmailLimits:DailyTotal", "100000");
        builder.UseSetting("EmailLimits:DailyPerRecipient", "100000");
        builder.UseSetting("Smtp:Host", "smtp.pruebas.invalid");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Email);

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);

            // La depuración borra registro_error al arrancar: correría en paralelo con las pruebas.
            var purga = services.Single(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(ErrorLogPurgeService));
            services.Remove(purga);

            services.AddSingleton<IStartupFilter, TestClientIpStartupFilter>();
        });
    }
}
