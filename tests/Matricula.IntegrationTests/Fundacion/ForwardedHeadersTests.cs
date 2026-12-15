using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

using Matricula.Application.Auth;
using Matricula.Application.Cursos;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Matricula.IntegrationTests.Fundacion;

/// <summary>
/// La API detrás del proxy de Render (SPEC-16-despliegue, punto 2 y decisión 2): con <c>FORWARDEDHEADERS_ENABLED</c>
/// (la variable <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c>), el rate limiting usa la IP de <c>X-Forwarded-For</c> y el
/// <c>Location</c> de un <c>201</c> usa el esquema de <c>X-Forwarded-Proto</c>. Sin la variable, los encabezados se
/// ignoran y un cliente no puede cambiar su IP. Las pruebas con la variable levantan una API aparte
/// (<c>WithWebHostBuilder</c>), con su propio rate limiting y su propia clave JWT.
/// Matriz: sección C, fila "Encabezados reenviados".
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ForwardedHeadersTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Login = "/api/v1/auth/login";
    private const int LoginLimit = 10;

    [Fact(DisplayName = "Con la variable el rate limiting separa a los clientes por su X-Forwarded-For")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/auth/login")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    public async Task Login_ForwardedFor_LimitsByForwardedIp()
    {
        await using var api = WithForwardedHeaders();
        using var client = api.CreateClient();
        var cliente = NewIp();

        for (var i = 0; i < LoginLimit; i++)
        {
            Assert.NotEqual(HttpStatusCode.TooManyRequests, (await PostLoginAsync(client, forwardedFor: cliente)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await PostLoginAsync(client, forwardedFor: cliente)).StatusCode);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await PostLoginAsync(client, forwardedFor: NewIp())).StatusCode);
    }

    [Fact(DisplayName = "Con la variable solo cuenta la última IP de X-Forwarded-For y el cliente no puede falsificar la suya")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/auth/login")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    public async Task Login_SpoofedForwardedFor_UsesLastIp()
    {
        await using var api = WithForwardedHeaders();
        using var client = api.CreateClient();
        var real = NewIp();

        // El proxy agrega la IP real al final; lo que el cliente puso antes se ignora (ForwardLimit = 1).
        for (var i = 0; i < LoginLimit; i++)
        {
            await PostLoginAsync(client, forwardedFor: $"{NewIp()}, {real}");
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await PostLoginAsync(client, forwardedFor: $"{NewIp()}, {real}")).StatusCode);
    }

    [Fact(DisplayName = "Con la variable el Location de un 201 usa el esquema de X-Forwarded-Proto")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/cursos")]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Create_ForwardedProtoHttps_LocationUsesHttps()
    {
        await using var api = WithForwardedHeaders();
        using var client = await LoginAsAdministradorAsync(api);
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var response = await client.PostJsonAsync("/api/v1/cursos", new CreateCursoRequest("PROXY-1", "Detrás del proxy", null, 20, 1000m, NivelCurso.Basico));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(Uri.UriSchemeHttps, response.Headers.Location?.Scheme);
    }

    [Fact(DisplayName = "Sin la variable X-Forwarded-For se ignora y el rate limiting usa la IP de la conexión")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/auth/login")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    public async Task Login_WithoutSetting_IgnoresForwardedFor()
    {
        using var client = CreateAnonymousClient();
        // Todas desde la misma conexión (como el proxy), cada una con otra IP reenviada.
        var conexion = NewIp();

        for (var i = 0; i < LoginLimit; i++)
        {
            await PostLoginAsync(client, forwardedFor: NewIp(), connectionIp: conexion);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await PostLoginAsync(client, forwardedFor: NewIp(), connectionIp: conexion)).StatusCode);
    }

    [Fact(DisplayName = "Detrás de Cloudflare el rate limiting usa CF-Connecting-IP y no la última IP de X-Forwarded-For")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/auth/login")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    public async Task Login_ClientIpHeader_LimitsByCloudflareIp()
    {
        await using var api = WithForwardedHeaders(clientIpHeader: "CF-Connecting-IP");
        using var client = api.CreateClient();
        var cliente = NewIp();

        // Como en Render: la última IP de X-Forwarded-For es la del nodo de Cloudflare y cambia en cada petición.
        for (var i = 0; i < LoginLimit; i++)
        {
            Assert.NotEqual(HttpStatusCode.TooManyRequests, (await PostLoginAsync(client, forwardedFor: NewIp(), cloudflareIp: cliente)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await PostLoginAsync(client, forwardedFor: NewIp(), cloudflareIp: cliente)).StatusCode);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await PostLoginAsync(client, forwardedFor: NewIp(), cloudflareIp: NewIp())).StatusCode);
    }

    private WebApplicationFactory<Program> WithForwardedHeaders(string? clientIpHeader = null) =>
        Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("FORWARDEDHEADERS_ENABLED", "true");
            if (clientIpHeader is not null)
            {
                b.UseSetting("ForwardedHeaders:ClientIpHeader", clientIpHeader);
            }
        });

    private async Task<HttpClient> LoginAsAdministradorAsync(WebApplicationFactory<Program> api)
    {
        var administrador = await Data.CreateAdministradorAsync();
        var client = api.CreateClient();
        var token = await (await client.PostJsonAsync(Login, new LoginRequest(administrador.Usuario.Correo, TestDataBuilder.Password)))
            .ReadAsAsync<TokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return client;
    }

    /// <summary>Un login con el cuerpo vacío: responde 400, pero cuenta para el límite, que se aplica antes de validar.</summary>
    private static async Task<HttpResponseMessage> PostLoginAsync(
        HttpClient client, string forwardedFor, string? connectionIp = null, string? cloudflareIp = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(Login, UriKind.Relative))
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        if (connectionIp is not null)
        {
            request.Headers.Add(TestClientIpStartupFilter.HeaderName, connectionIp);
        }

        if (cloudflareIp is not null)
        {
            request.Headers.Add("CF-Connecting-IP", cloudflareIp);
        }

        return await client.SendAsync(request);
    }

    // Fuera del 10.x de RateLimitTests: cada prueba usa IP propias, porque los contadores duran toda la corrida.
    private static string NewIp() =>
        $"198.51.{RandomNumberGenerator.GetInt32(256)}.{RandomNumberGenerator.GetInt32(1, 255)}";
}
