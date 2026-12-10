using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Fundacion;

/// <summary>
/// La guarda de <see cref="TestDatabase"/>: las pruebas solo pueden recrear y vaciar una BD cuyo nombre termine en
/// <c>_tests</c>, para que nunca borren la de desarrollo (SPEC-14-pruebas-integracion, Alcance 1). No usa la API ni la BD:
/// solo analiza la cadena de conexión. Matriz: sección C, fila "Guarda de la BD".
/// </summary>
public class TestDatabaseGuardTests
{
    [Theory(DisplayName = "La guarda acepta una BD cuyo nombre termina en _tests")]
    [Trait(TestTraits.Case, TestCases.Infrastructure)]
    [InlineData("Host=localhost;Database=matricula_tests;Username=postgres", "matricula_tests")]
    [InlineData("Host=localhost;Database=matricula_ci_tests;Username=postgres", "matricula_ci_tests")] // otra BD de pruebas
    public void EnsureIsTestDatabase_TestsSuffix_ReturnsName(string connectionString, string esperado)
    {
        Assert.Equal(esperado, TestDatabase.EnsureIsTestDatabase(connectionString));
    }

    [Theory(DisplayName = "La guarda rechaza una BD que no es de pruebas")]
    [Trait(TestTraits.Case, TestCases.Infrastructure)]
    [InlineData("Host=localhost;Database=matricula;Username=postgres")]          // la BD de desarrollo
    [InlineData("Host=localhost;Database=matricula_tests_old;Username=postgres")] // el sufijo debe ir al final
    [InlineData("Host=localhost;Database=MATRICULA_TESTS;Username=postgres")]     // distingue mayúsculas
    [InlineData("Host=localhost;Username=postgres")]                              // sin BD
    public void EnsureIsTestDatabase_OtherDatabase_Throws(string connectionString)
    {
        var error = Assert.Throws<InvalidOperationException>(() => TestDatabase.EnsureIsTestDatabase(connectionString));

        Assert.Contains("_tests", error.Message, StringComparison.Ordinal);
    }
}
