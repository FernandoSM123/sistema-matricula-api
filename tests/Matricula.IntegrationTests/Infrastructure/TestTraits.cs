namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Claves de los traits que documentan cada prueba (decisión 3 de SPEC-14-pruebas-integracion). Permiten filtrar, por
/// ejemplo: <c>dotnet test --filter "Rule=RN-03"</c>.
/// </summary>
public static class TestTraits
{
    /// <summary>Método y ruta completa del endpoint, por ejemplo <c>POST /api/v1/matriculas</c>.</summary>
    public const string Endpoint = nameof(Endpoint);

    /// <summary>Tipo de caso de la matriz de cobertura; los valores están en <see cref="TestCases"/>.</summary>
    public const string Case = nameof(Case);

    /// <summary>Código de la regla que verifica la prueba, por ejemplo <c>RN-03</c>; puede repetirse.</summary>
    public const string Rule = nameof(Rule);
}
