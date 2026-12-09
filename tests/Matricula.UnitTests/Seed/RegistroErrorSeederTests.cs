using Bogus;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.Infrastructure.Seed.TestData;

namespace Matricula.UnitTests.Seed;

public class RegistroErrorSeederTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 9, 15, 0, 0, TimeSpan.Zero);

    private static readonly SeedAccount[] Cuentas =
    [
        new(10, Rol.Profesor, "profesor1@prueba.test"),
        new(20, Rol.Estudiante, "estudiante1@prueba.test"),
    ];

    [Fact(DisplayName = "Genera la cantidad pedida de errores vigentes más los vencidos")]
    public void Generate_Count_ReturnsCountPlusExpired()
    {
        var registros = Generate(40);

        Assert.Equal(40 + RegistroErrorSeeder.ExpiredCount, registros.Count);
    }

    [Fact(DisplayName = "Sin errores pedidos no genera ninguno, tampoco vencidos")]
    public void Generate_Zero_ReturnsEmpty()
    {
        Assert.Empty(Generate(0));
    }

    [Fact(DisplayName = "Todas las descripciones y mensajes dicen que son datos de prueba")]
    public void Generate_All_DescriptionAndMessageMarkedAsTestData()
    {
        Assert.All(Generate(200), r =>
        {
            Assert.StartsWith(RegistroErrorSeeder.Marca, r.Descripcion, StringComparison.Ordinal);
            Assert.Contains("No es un error real", r.Descripcion, StringComparison.Ordinal);
            Assert.StartsWith(RegistroErrorSeeder.Marca, r.Mensaje, StringComparison.Ordinal);
        });
    }

    [Fact(DisplayName = "Los vigentes caen en los últimos 85 días y los vencidos superan los 90 (RN-49)")]
    public void Generate_Dates_CurrentWithinRetentionAndExpiredBeyond()
    {
        var registros = Generate(200);

        var vencidos = registros.Where(r => r.Fecha < Ahora.AddDays(-90)).ToList();
        Assert.Equal(RegistroErrorSeeder.ExpiredCount, vencidos.Count);
        Assert.All(registros.Except(vencidos), r =>
            Assert.InRange(r.Fecha, Ahora.AddDays(-85), Ahora));
    }

    [Fact(DisplayName = "Los errores de correo no tienen método ni ruta, y los de petición sí, sin query string (RN-47)")]
    public void Generate_ByOrigen_RouteOnlyInRequestsWithoutQueryString()
    {
        var registros = Generate(200);

        Assert.Contains(registros, r => r.Origen == OrigenError.Correo);
        Assert.Contains(registros, r => r.Origen == OrigenError.Peticion);
        Assert.All(registros.Where(r => r.Origen == OrigenError.Correo), r =>
        {
            Assert.Null(r.Metodo);
            Assert.Null(r.Ruta);
        });
        Assert.All(registros.Where(r => r.Origen == OrigenError.Peticion), r =>
        {
            Assert.NotNull(r.Metodo);
            Assert.StartsWith("/api/v1/", r.Ruta, StringComparison.Ordinal);
            Assert.DoesNotContain("?", r.Ruta, StringComparison.Ordinal);
        });
    }

    [Fact(DisplayName = "Hay errores con usuario de las cuentas de prueba y errores anónimos")]
    public void Generate_Users_FromAccountsOrAnonymous()
    {
        var registros = Generate(200);

        Assert.Contains(registros, r => r.UsuarioId is null && r.UsuarioRol is null);
        Assert.All(registros.Where(r => r.UsuarioId is not null), r =>
            Assert.Contains(Cuentas, c => c.UsuarioId == r.UsuarioId && c.Rol == r.UsuarioRol));
    }

    [Fact(DisplayName = "El login siempre es anónimo")]
    public void Generate_Login_IsAnonymous()
    {
        Assert.All(Generate(200).Where(r => r.Ruta == "/api/v1/auth/login"), r => Assert.Null(r.UsuarioId));
    }

    [Fact(DisplayName = "El traceId tiene 32 caracteres hexadecimales en minúscula")]
    public void Generate_TraceId_Is32LowercaseHex()
    {
        Assert.All(Generate(50), r => Assert.Matches("^[0-9a-f]{32}$", r.TraceId));
    }

    [Fact(DisplayName = "El detalle trae el stack trace de la excepción")]
    public void Generate_Detalle_IncludesStackTrace()
    {
        Assert.All(Generate(50), r => Assert.Contains(" at ", r.Detalle, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Con la misma semilla genera los mismos errores")]
    public void Generate_SameSeed_SameErrors()
    {
        var primeros = Generate(30).Select(r => (r.Fecha, r.Descripcion, r.TraceId));
        var segundos = Generate(30).Select(r => (r.Fecha, r.Descripcion, r.TraceId));

        Assert.Equal(primeros, segundos);
    }

    private static List<RegistroError> Generate(int cantidad)
    {
        var faker = new Faker("es") { Random = new Randomizer(12345) };
        return new RegistroErrorSeeder(faker, Cuentas, Ahora).Generate(cantidad);
    }
}
