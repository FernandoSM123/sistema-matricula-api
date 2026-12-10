using System.Net;
using System.Text.Json;

namespace Matricula.IntegrationTests.Infrastructure;

/// <summary>
/// Verifica que un error llegue como <c>ProblemDetails</c> (RFC 9457) con el status esperado, el <c>traceId</c> y,
/// cuando corresponde, el <c>code</c> de la regla (docs/arquitectura.md §3). Devuelve el JSON para verificar más.
/// </summary>
public static class ProblemDetailsAssertions
{
    public const string ContentType = "application/problem+json";

    public static async Task<JsonElement> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string? code = null)
    {
        ArgumentNullException.ThrowIfNull(response);

        var cuerpo = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"Se esperaba {(int)status} y llegó {(int)response.StatusCode}: {cuerpo}");
        Assert.Equal(ContentType, response.Content.Headers.ContentType?.MediaType);

        var problem = JsonDocument.Parse(cuerpo).RootElement.Clone();
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()), "Falta el traceId.");
        if (code is not null)
        {
            Assert.True(problem.TryGetProperty("code", out var actual), $"Falta el code {code}: {cuerpo}");
            Assert.Equal(code, actual.GetString());
        }

        return problem;
    }

    /// <summary>Un <c>409</c> con el code de la regla.</summary>
    public static Task<JsonElement> AssertCodeAsync(HttpResponseMessage response, HttpStatusCode status, string code) =>
        AssertProblemAsync(response, status, code);

    /// <summary>
    /// Un <c>400</c> de validación cuyo <c>errors</c> incluye cada campo indicado. Las claves se comparan sin
    /// distinguir mayúsculas y sin el prefijo <c>$.</c>: el validador las nombra como la propiedad (<c>Correo</c>) y,
    /// cuando el JSON no se puede leer (un tipo equivocado), el framework las da como ruta JSON (<c>$.capacidad</c>).
    /// </summary>
    public static async Task<JsonElement> AssertValidationAsync(HttpResponseMessage response, params string[] campos)
    {
        ArgumentNullException.ThrowIfNull(campos);

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest);
        var errores = problem.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToList();
        foreach (var campo in campos)
        {
            Assert.True(
                errores.Any(e => string.Equals(
                    e.StartsWith("$.", StringComparison.Ordinal) ? e[2..] : e, campo, StringComparison.OrdinalIgnoreCase)),
                $"Se esperaba un error en '{campo}' y llegaron: {string.Join(", ", errores)}");
        }

        return problem;
    }
}
