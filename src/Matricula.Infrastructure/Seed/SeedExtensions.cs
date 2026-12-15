using Matricula.Infrastructure.Seed.TestData;
using Microsoft.Extensions.DependencyInjection;

namespace Matricula.Infrastructure.Seed;

public static class SeedExtensions
{
    /// <summary>
    /// Ejecuta el seed del administrador inicial en su propio scope. Se llama al inicio de Program, antes de atender peticiones.
    /// </summary>
    public static async Task SeedInitialAdministradorAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AdminSeedService>().RunAsync(cancellationToken);
    }

    /// <summary>
    /// Siembra los datos de prueba en su propio scope, si están habilitados (spec datos-prueba), en cualquier entorno
    /// (SPEC-15, punto 6). Se llama después del seed del administrador, que crea al propietario.
    /// </summary>
    public static async Task SeedTestDataAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TestDataSeedService>().RunAsync(cancellationToken);
    }

    /// <summary>
    /// Crea o actualiza las cuentas de demostración en su propio scope, si están habilitadas (RF-62). Va después de los
    /// datos de prueba: sus profesor y estudiante harían que esa siembra viera la BD con datos y no se ejecutara.
    /// </summary>
    public static async Task SeedDemoAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DemoSeedService>().RunAsync(cancellationToken);
    }
}