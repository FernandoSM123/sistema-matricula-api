using System.Net;

using Matricula.Application.Auth;
using Matricula.Domain.Entities;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Auth;

/// <summary>
/// <c>POST /api/v1/auth/logout</c>: cierra todas las sesiones de la cuenta (RF-08).
/// Puede llamarlo: cualquier cuenta con sesión, también con el cambio de contraseña pendiente.
/// Reglas: RN-46, RN-52. Spec: <c>specs/SPEC-02-acceso.md</c> y <c>specs/SPEC-12-sesiones.md</c>. Matriz: sección B, fila 6.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class LogoutTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/auth/logout";
    private const string Logout = "/api/v1/auth/logout";

    [Fact(DisplayName = "Responde 204 y los tokens y refresh tokens de todas las sesiones dejan de servir (RN-52)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-08")]
    [Trait(TestTraits.Rule, "RN-52")]
    public async Task Logout_Valid_EndsAllSessions()
    {
        // Dos sesiones de la misma cuenta: el logout de una cierra las dos.
        var cuenta = await Auth.AsEstudianteAsync();
        var otraSesion = await Auth.LoginAsync(cuenta.Correo, TestDataBuilder.Password, cuenta.UsuarioId, cuenta.PersonaId);

        await (await cuenta.Client.PostJsonAsync(Logout, null)).ShouldBeAsync(HttpStatusCode.NoContent);

        await ProblemDetailsAssertions.AssertProblemAsync(await cuenta.Client.GetPathAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
        await ProblemDetailsAssertions.AssertProblemAsync(await otraSesion.Client.GetPathAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
        foreach (var refresh in new[] { cuenta.Token.RefreshToken!, otraSesion.Token.RefreshToken! })
        {
            var response = await Auth.Anonymous().PostJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(refresh));
            await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Unauthorized, "RF-60");
        }
    }

    [Fact(DisplayName = "Con el cambio de contraseña pendiente también cierra la sesión")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Logout_TemporalAccount_EndsSession()
    {
        var temporal = await Auth.AsTemporalAsync();

        await (await temporal.Client.PostJsonAsync(Logout, null)).ShouldBeAsync(HttpStatusCode.NoContent);

        // Ya no es un 403 RN-24 sino un 401: el token dejó de valer.
        await ProblemDetailsAssertions.AssertProblemAsync(await temporal.Client.GetPathAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "No deja registro de auditoría (RN-46)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-46")]
    public async Task Logout_Valid_WritesNoAudit()
    {
        // El logout solo cambia el stamp de sesión, un dato técnico.
        var cuenta = await Auth.AsEstudianteAsync();
        var antes = await Db.QueryAsync(db => db.Set<RegistroAuditoria>().CountAsync());

        await (await cuenta.Client.PostJsonAsync(Logout, null)).ShouldBeAsync(HttpStatusCode.NoContent);

        Assert.Equal(antes, await Db.QueryAsync(db => db.Set<RegistroAuditoria>().CountAsync()));
    }
}
