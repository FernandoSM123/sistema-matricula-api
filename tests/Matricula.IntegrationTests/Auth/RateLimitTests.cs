using System.Net;
using System.Security.Cryptography;
using System.Text;

using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Auth;

/// <summary>
/// Límite de intentos por IP de los endpoints anónimos (docs/arquitectura.md, seguridad; <c>RateLimitPolicies</c>):
/// login 10 por minuto, olvido 5 cada 15 minutos, registro público 10 cada 15 minutos y refresh 30 por minuto. Al
/// pasarlo responde <c>429</c> con <c>Retry-After</c>. No tiene código de regla en los requerimientos.
/// Matriz: sección C, fila "Rate limiting".
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class RateLimitTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    [Theory(DisplayName = "Al pasar el límite por IP responde 429 con Retry-After")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [InlineData("/api/v1/auth/login", 10)]
    [InlineData("/api/v1/auth/olvido-contrasena", 5)]
    [InlineData("/api/v1/estudiantes/registro", 10)]
    [InlineData("/api/v1/auth/refresh", 30)]
    public async Task Endpoint_OverLimit_Returns429WithRetryAfter(string path, int limite)
    {
        // Una IP propia de esta prueba: los contadores de la API duran toda la corrida. El cuerpo vacío responde 400,
        // pero cuenta igual: el límite se aplica antes de validar.
        var ip = NewIp();
        for (var i = 0; i < limite; i++)
        {
            var permitido = await PostFromAsync(ip, path);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, permitido.StatusCode);
        }

        var response = await PostFromAsync(ip, path);

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.TooManyRequests);
        Assert.True(response.Headers.RetryAfter?.Delta > TimeSpan.Zero, "Falta el encabezado Retry-After.");
        // Otra IP no se ve afectada.
        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await PostFromAsync(NewIp(), path)).StatusCode);
    }

    private async Task<HttpResponseMessage> PostFromAsync(string ip, string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative))
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add(TestClientIpStartupFilter.HeaderName, ip);
        return await Auth.Anonymous().SendAsync(request);
    }

    private static string NewIp() =>
        $"10.{RandomNumberGenerator.GetInt32(256)}.{RandomNumberGenerator.GetInt32(256)}.{RandomNumberGenerator.GetInt32(1, 255)}";
}
