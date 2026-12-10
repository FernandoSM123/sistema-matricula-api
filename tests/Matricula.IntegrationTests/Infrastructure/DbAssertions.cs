using Matricula.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Lecturas de la BD para verificar el efecto de una petición: cada consulta usa un <c>AppDbContext</c> de un scope
/// nuevo y sin seguimiento, así que ve lo que quedó guardado y no lo que la prueba tiene en memoria.
/// </summary>
public sealed class DbAssertions(MatriculaApiFactory factory)
{
    public async Task<T> QueryAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        ArgumentNullException.ThrowIfNull(query);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
        return await query(db);
    }

    public Task<int> CuposOcupadosAsync(int grupoId) =>
        QueryAsync(db => db.Grupos.Where(g => g.Id == grupoId).Select(g => g.CuposOcupados).SingleAsync());
}
