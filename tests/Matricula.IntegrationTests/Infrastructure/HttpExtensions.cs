using System.Net;
using System.Net.Http.Json;

namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Atajos para las peticiones de las pruebas: las rutas se escriben literales (<c>"/api/v1/me"</c>), como en la matriz,
/// y los cuerpos se envían y se leen con <see cref="TestJson.Options"/> (enums como texto, como los espera la API).
/// </summary>
public static class HttpExtensions
{
    public static Task<HttpResponseMessage> GetPathAsync(this HttpClient client, string path)
    {
        ArgumentNullException.ThrowIfNull(client);
        return client.GetAsync(new Uri(path, UriKind.Relative));
    }

    public static Task<HttpResponseMessage> PostJsonAsync(this HttpClient client, string path, object? body)
    {
        ArgumentNullException.ThrowIfNull(client);
        return client.PostAsJsonAsync(new Uri(path, UriKind.Relative), body ?? new { }, TestJson.Options);
    }

    public static Task<HttpResponseMessage> PutJsonAsync(this HttpClient client, string path, object body)
    {
        ArgumentNullException.ThrowIfNull(client);
        return client.PutAsJsonAsync(new Uri(path, UriKind.Relative), body, TestJson.Options);
    }

    public static Task<HttpResponseMessage> DeletePathAsync(this HttpClient client, string path)
    {
        ArgumentNullException.ThrowIfNull(client);
        return client.DeleteAsync(new Uri(path, UriKind.Relative));
    }

    /// <summary>Falla la prueba, con el cuerpo en el mensaje, si el status no es el esperado.</summary>
    public static async Task<HttpResponseMessage> ShouldBeAsync(this HttpResponseMessage response, HttpStatusCode status)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (response.StatusCode != status)
        {
            Assert.Fail($"Se esperaba {(int)status} y llegó {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }

        return response;
    }

    /// <summary>Verifica el status y lee el cuerpo.</summary>
    public static async Task<T> ReadAsAsync<T>(this HttpResponseMessage response, HttpStatusCode status = HttpStatusCode.OK)
    {
        await response.ShouldBeAsync(status);
        return (await response.Content.ReadFromJsonAsync<T>(TestJson.Options))!;
    }
}
