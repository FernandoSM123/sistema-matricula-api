using System.Net;
using System.Text;
using System.Text.Json;

using Matricula.Application.Auth;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Auth;

/// <summary>
/// <c>POST /api/v1/auth/logout</c> en una cuenta de demostración: como la comparten muchos visitantes, cierra solo la
/// sesión del token (claim <c>sid</c>), no las demás (RN-52, ajuste de modo-demo). También verifica que el token de
/// acceso lleva <c>sid</c> con la familia de su refresh token.
/// Puede llamarlo: cualquier cuenta con sesión. Reglas: RN-52, RN-53.
/// Spec: <c>specs/SPEC-15-modo-demo.md</c> (punto 4). Matriz: sección C, logout por sesión.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class LogoutDemoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/auth/logout";

    [Fact(DisplayName = "En una cuenta de demostración el logout cierra solo la sesión actual (RN-52)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-52")]
    public async Task Logout_DemoAccount_EndsOnlyCurrentSession()
    {
        // Dos visitantes con la misma cuenta demo: A cierra sesión y B no debe notarlo.
        var demo = await Data.CreateEstudianteAsync(proteccion: ProteccionCuenta.Demo);
        var a = await Auth.LoginAsync(demo.Usuario.Correo, TestDataBuilder.Password, demo.UsuarioId, demo.Id);
        var b = await Auth.LoginAsync(demo.Usuario.Correo, TestDataBuilder.Password, demo.UsuarioId, demo.Id);

        await (await a.Client.PostJsonAsync("/api/v1/auth/logout", null)).ShouldBeAsync(HttpStatusCode.NoContent);

        // La sesión de A ya no se renueva.
        await ProblemDetailsAssertions.AssertCodeAsync(
            await Auth.Anonymous().PostJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(a.Token.RefreshToken!)),
            HttpStatusCode.Unauthorized, "RF-60");
        // La de B sigue: su token de acceso sirve y su refresh token renueva.
        await (await b.Client.GetPathAsync("/api/v1/me")).ShouldBeAsync(HttpStatusCode.OK);
        await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(b.Token.RefreshToken!)))
            .ShouldBeAsync(HttpStatusCode.OK);
        // Supuesto 2 de la spec: el token de acceso de A sirve hasta que vence, porque el stamp no cambia.
        await (await a.Client.GetPathAsync("/api/v1/me")).ShouldBeAsync(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "En una cuenta normal el logout sigue cerrando todas sus sesiones (RN-52)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-52")]
    public async Task Logout_NormalAccount_EndsAllSessions()
    {
        // La misma secuencia con una cuenta sin protección, para que el ajuste no se extienda a las demás cuentas.
        var cuenta = await Auth.AsEstudianteAsync();
        var otra = await Auth.LoginAsync(cuenta.Correo, TestDataBuilder.Password, cuenta.UsuarioId, cuenta.PersonaId);

        await (await cuenta.Client.PostJsonAsync("/api/v1/auth/logout", null)).ShouldBeAsync(HttpStatusCode.NoContent);

        await ProblemDetailsAssertions.AssertCodeAsync(
            await Auth.Anonymous().PostJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(otra.Token.RefreshToken!)),
            HttpStatusCode.Unauthorized, "RF-60");
        await ProblemDetailsAssertions.AssertProblemAsync(await otra.Client.GetPathAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "El token de acceso lleva en sid la familia de su refresh token, también tras renovar (RF-60)")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/auth/login")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RF-60")]
    public async Task Login_DefinitivePassword_AccessTokenHasSessionFamily()
    {
        var cuenta = await Auth.AsProfesorAsync();
        var familias = await Db.QueryAsync(db => db.RefreshTokens
            .Where(t => t.UsuarioId == cuenta.UsuarioId).Select(t => t.FamilyId).Distinct().ToListAsync());

        Assert.Equal(familias.Single().ToString(), ReadClaim(cuenta.Token.AccessToken, "sid"));

        // Al renovar, el token nuevo conserva la misma sesión.
        var renovado = await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(cuenta.Token.RefreshToken!)))
            .ReadAsAsync<TokenResponse>();
        Assert.Equal(familias.Single().ToString(), ReadClaim(renovado.AccessToken, "sid"));
    }

    [Fact(DisplayName = "El token de un ingreso con temporal no lleva sid (RN-24)")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/auth/login")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-24")]
    public async Task Login_TemporaryPassword_AccessTokenHasNoSessionId()
    {
        var temporal = await Auth.AsTemporalAsync();

        Assert.Null(ReadClaim(temporal.Token.AccessToken, "sid"));
    }

    // Lee un claim del payload del JWT sin validarlo: la API ya lo validó al emitirlo.
    private static string? ReadClaim(string jwt, string claim)
    {
        var payload = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
        using var json = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
        return json.RootElement.TryGetProperty(claim, out var valor) ? valor.GetString() : null;
    }
}
