using System.Net;

using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Fundacion;

/// <summary>
/// <c>GET /health</c>: el health check de la API, anónimo y fuera de <c>/api/v1</c> (módulo fundacion).
/// Matriz: <c>tasks/14-pruebas-integracion/cobertura.md</c>, sección C, fila "Health check".
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class HealthCheckTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact(DisplayName = "El health check responde 200 sin token")]
    [Trait(TestTraits.Endpoint, "GET /health")]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Health_WithoutToken_ReturnsOk()
    {
        using var client = CreateAnonymousClient();

        var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
