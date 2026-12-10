using System.Net.Sockets;

using Matricula.Infrastructure.Persistence;
using Matricula.Infrastructure.Persistence.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// La BD de las pruebas de integración (<c>matricula_tests</c>): se recrea con las migraciones una vez por corrida y se
/// vacía antes de cada prueba. Nunca toca una BD cuyo nombre no termine en <see cref="RequiredSuffix"/>, para que no
/// se pueda borrar la de desarrollo por error (SPEC-14-pruebas-integracion, Alcance 1).
/// </summary>
public sealed class TestDatabase
{
    public const string ConnectionStringName = "MatriculaTests";
    public const string ConnectionStringVariable = "ConnectionStrings__MatriculaTests";
    public const string RequiredSuffix = "_tests";

    private const string DefaultConnectionString =
        "Host=localhost;Port=5432;Database=matricula_tests;Username=postgres;Password=postgres";

    // Vacía todas las tablas salvo el historial de migraciones. Lee las tablas en cada ejecución para que una tabla
    // nueva no se olvide. Es SQL manual, permitido solo aquí: limpia entre pruebas, no es código de la API (AGENTS.md).
    private const string TruncateAllSql = """
        DO $$
        DECLARE tablas text;
        BEGIN
            SELECT string_agg(format('%I', tablename), ', ')
              INTO tablas
              FROM pg_tables
             WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory';
            IF tablas IS NOT NULL THEN
                EXECUTE 'TRUNCATE TABLE ' || tablas || ' RESTART IDENTITY CASCADE';
            END IF;
        END $$;
        """;

    public TestDatabase(string? connectionString = null)
    {
        ConnectionString = connectionString ?? ResolveConnectionString();
        DatabaseName = EnsureIsTestDatabase(ConnectionString);
    }

    public string ConnectionString { get; }

    public string DatabaseName { get; }

    /// <summary>
    /// Devuelve el nombre de la BD de la cadena de conexión, o lanza si no termina en <see cref="RequiredSuffix"/>.
    /// Es lo primero que se ejecuta, antes de cualquier borrado.
    /// </summary>
    public static string EnsureIsTestDatabase(string connectionString)
    {
        var database = new NpgsqlConnectionStringBuilder(connectionString).Database;
        if (string.IsNullOrWhiteSpace(database) || !database.EndsWith(RequiredSuffix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Las pruebas de integración solo se ejecutan sobre una BD cuyo nombre termine en '{RequiredSuffix}', " +
                $"y la cadena de conexión apunta a '{database}'. Revise ConnectionStrings:{ConnectionStringName} en los " +
                $"user-secrets de la API o la variable {ConnectionStringVariable}.");
        }

        return database;
    }

    /// <summary>Borra la BD y la crea de nuevo con las migraciones, igual que en producción (nunca EnsureCreated).</summary>
    public async Task RecreateAsync()
    {
        await using var db = CreateDbContext();
        try
        {
            await db.Database.EnsureDeletedAsync();
            await db.Database.MigrateAsync();
        }
        catch (Exception e) when (IsConnectionFailure(e))
        {
            var datos = new NpgsqlConnectionStringBuilder(ConnectionString);
            throw new InvalidOperationException(
                $"No se pudo conectar a PostgreSQL en {datos.Host}:{datos.Port}. Verifique que el servicio esté " +
                $"corriendo y que el usuario '{datos.Username}' pueda crear bases de datos.", e);
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.InvalidPassword)
        {
            var datos = new NpgsqlConnectionStringBuilder(ConnectionString);
            throw new InvalidOperationException(
                $"PostgreSQL rechazó la contraseña del usuario '{datos.Username}'. Defina la cadena de conexión de " +
                $"pruebas en ConnectionStrings:{ConnectionStringName} de los user-secrets de la API o en la variable " +
                $"de entorno {ConnectionStringVariable} (ver tests/Matricula.IntegrationTests/README.md).", e);
        }
    }

    /// <summary>Vacía todas las tablas y reinicia sus identidades, para que cada prueba parta de cero.</summary>
    public async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(TruncateAllSql, connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// La variable de entorno, si existe; si no, <c>ConnectionStrings:MatriculaTests</c> de los user-secrets de la API
    /// (el mismo <c>secrets.json</c> del desarrollo); si no, el valor por defecto.
    /// </summary>
    private static string ResolveConnectionString()
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets(typeof(Program).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();
        return configuration.GetConnectionString(ConnectionStringName) ?? DefaultConnectionString;
    }

    private AppDbContext CreateDbContext()
    {
        // Las mismas opciones que AddInfrastructure, para que el esquema sea el de la API.
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        return new AppDbContext(options, new AuditCapture(new NoCurrentUser(), TimeProvider.System));
    }

    private static bool IsConnectionFailure(Exception e) =>
        e is NpgsqlException { InnerException: SocketException or TimeoutException }
        || e.InnerException is not null && IsConnectionFailure(e.InnerException);
}
