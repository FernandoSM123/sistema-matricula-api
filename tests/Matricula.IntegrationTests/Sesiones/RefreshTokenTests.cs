using System.Net;

using Matricula.Application.Auth;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Sesiones;

/// <summary>
/// <c>POST /api/v1/auth/refresh</c>: renueva el token de acceso y rota el refresh token (RF-60).
/// Puede llamarlo: Anónimo (el refresh token es la credencial). Reglas: RN-50, RN-51, RN-52; todos los rechazos son
/// el mismo <c>401 RF-60</c>, para no revelar por qué terminó la sesión. El <c>429</c> está en <c>RateLimitTests</c>.
/// Spec: <c>specs/SPEC-12-sesiones.md</c>. Matriz: sección B, fila 2.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class RefreshTokenTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/auth/refresh";
    private const string Refresh = "/api/v1/auth/refresh";

    [Fact(DisplayName = "Entrega un token nuevo y rota el refresh token sin extender el fin de la sesión (RN-50, RN-51)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-50")]
    [Trait(TestTraits.Rule, "RN-51")]
    public async Task Refresh_ValidToken_RotatesWithSameSessionEnd()
    {
        var cuenta = await Auth.AsEstudianteAsync();

        var response = await RefreshAsync(cuenta.Token.RefreshToken!);

        var nuevo = await response.ReadAsAsync<TokenResponse>();

        Assert.NotEqual(cuenta.Token.RefreshToken, nuevo.RefreshToken);
        // La sesión termina cuando terminaba: renovar no la alarga (RN-50). Se compara al microsegundo: el login
        // devuelve la fecha que calculó (100 ns de precisión) y el refresh la que leyó de PostgreSQL (microsegundos).
        Assert.Equal(ToMicroseconds(cuenta.Token.RefreshExpiraEn!.Value), ToMicroseconds(nuevo.RefreshExpiraEn!.Value));
        Assert.False(nuevo.DebeCambiarContrasena);
        // El token nuevo sirve.
        await (await Auth.ClientWithToken(nuevo.AccessToken).GetPathAsync("/api/v1/me")).ShouldBeAsync(HttpStatusCode.OK);
    }

    [Theory(DisplayName = "Un refresh token vacío o demasiado largo responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData(-1)]    // ausente
    [InlineData(0)]     // vacío
    [InlineData(101)]   // más de 100 caracteres
    public async Task Refresh_InvalidToken_Returns400(int longitud)
    {
        var token = longitud < 0 ? null : new string('x', longitud);

        var response = await Auth.Anonymous().PostJsonAsync(Refresh, new { refreshToken = token });

        await ProblemDetailsAssertions.AssertValidationAsync(response, "RefreshToken");
    }

    [Fact(DisplayName = "Un refresh token que no existe responde 401 (RF-60)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RF-60")]
    public async Task Refresh_UnknownToken_Returns401()
    {
        var response = await RefreshAsync("token-que-no-existe");

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Unauthorized, "RF-60");
    }

    [Fact(DisplayName = "Reusar un refresh token ya rotado anula toda la sesión (RN-51)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-51")]
    public async Task Refresh_ReusedToken_RevokesFamily()
    {
        // r1 se rota a r2. Volver a usar r1 indica un posible robo: se anula la familia, también r2.
        var cuenta = await Auth.AsEstudianteAsync();
        var r1 = cuenta.Token.RefreshToken!;
        var r2 = (await (await RefreshAsync(r1)).ReadAsAsync<TokenResponse>()).RefreshToken!;

        var reuso = await RefreshAsync(r1);

        await ProblemDetailsAssertions.AssertCodeAsync(reuso, HttpStatusCode.Unauthorized, "RF-60");
        await ProblemDetailsAssertions.AssertCodeAsync(await RefreshAsync(r2), HttpStatusCode.Unauthorized, "RF-60");
    }

    [Fact(DisplayName = "Dos renovaciones simultáneas con el mismo refresh token: una pasa y la otra responde 401 (RN-51)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-51")]
    public async Task Refresh_ConcurrentSameToken_OnlyOneSucceeds()
    {
        // La rotación se protege con xmin: si las dos leen el token antes de que la otra guarde, una choca.
        var cuenta = await Auth.AsEstudianteAsync();
        var token = cuenta.Token.RefreshToken!;

        var respuestas = await Task.WhenAll(RefreshAsync(token), RefreshAsync(token));

        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Después del logout el refresh token ya no renueva (RN-52)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-52")]
    public async Task Refresh_AfterLogout_Returns401()
    {
        var cuenta = await Auth.AsEstudianteAsync();
        await (await cuenta.Client.PostJsonAsync("/api/v1/auth/logout", null)).ShouldBeAsync(HttpStatusCode.NoContent);

        var response = await RefreshAsync(cuenta.Token.RefreshToken!);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Unauthorized, "RF-60");
    }

    [Fact(DisplayName = "Después de cambiar la contraseña el refresh token anterior ya no renueva y el nuevo sí (RN-52)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-52")]
    public async Task Refresh_AfterPasswordChange_OldTokenReturns401()
    {
        var cuenta = await Auth.AsEstudianteAsync();
        var cambio = await (await cuenta.Client.PostJsonAsync(
                "/api/v1/auth/cambiar-contrasena", new ChangePasswordRequest(TestDataBuilder.Password, "NuevaClave2026", "NuevaClave2026")))
            .ReadAsAsync<TokenResponse>();

        var anterior = await RefreshAsync(cuenta.Token.RefreshToken!);

        await ProblemDetailsAssertions.AssertCodeAsync(anterior, HttpStatusCode.Unauthorized, "RF-60");
        await (await RefreshAsync(cambio.RefreshToken!)).ShouldBeAsync(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "Después de desactivar la cuenta el refresh token ya no renueva (RN-52)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-52")]
    public async Task Refresh_AfterDeactivation_Returns401()
    {
        var cuenta = await Auth.AsEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();
        await (await admin.Client.PostJsonAsync($"/api/v1/usuarios/{cuenta.UsuarioId}/desactivar", null)).ShouldBeAsync(HttpStatusCode.NoContent);

        var response = await RefreshAsync(cuenta.Token.RefreshToken!);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Unauthorized, "RF-60");
    }

    [Fact(DisplayName = "La sesión termina a las 8 horas del login aunque se haya renovado (RN-50)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-50")]
    public async Task Refresh_AfterSessionLifetime_Returns401()
    {
        // A las 7 horas todavía renueva; la renovación conserva el fin original, así que una hora después ya no.
        var cuenta = await Auth.AsEstudianteAsync();
        Clock.Advance(TimeSpan.FromHours(7));
        var renovado = await (await RefreshAsync(cuenta.Token.RefreshToken!)).ReadAsAsync<TokenResponse>();
        Clock.Advance(TimeSpan.FromHours(1));

        var response = await RefreshAsync(renovado.RefreshToken!);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Unauthorized, "RF-60");
    }

    private static long ToMicroseconds(DateTimeOffset fecha) => fecha.UtcTicks / 10;

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        Auth.Anonymous().PostJsonAsync(Refresh, new RefreshTokenRequest(refreshToken));
}
