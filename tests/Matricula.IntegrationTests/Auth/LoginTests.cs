using System.Net;

using Matricula.Application.Auth;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Matricula.IntegrationTests.Auth;

/// <summary>
/// <c>POST /api/v1/auth/login</c>: inicio de sesión con la contraseña definitiva o con una temporal (RF-06, RF-07, RF-11).
/// Puede llamarlo: Anónimo. Reglas: RN-23, RN-24, RN-27, RN-29, RN-52; el <c>429</c> está en <c>RateLimitTests</c>.
/// Spec: <c>specs/SPEC-02-acceso.md</c> y <c>specs/SPEC-12-sesiones.md</c>. Matriz: sección B, fila 1.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class LoginTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/auth/login";
    private const string Login = "/api/v1/auth/login";

    [Fact(DisplayName = "Con la contraseña definitiva entrega el token y el refresh token")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-06")]
    public async Task Login_DefinitivePassword_ReturnsTokenAndRefreshToken()
    {
        var estudiante = await Data.CreateEstudianteAsync();

        var response = await Auth.Anonymous().PostJsonAsync(Login, new LoginRequest(estudiante.Usuario.Correo, TestDataBuilder.Password));

        var token = await response.ReadAsAsync<TokenResponse>();

        Assert.Equal(Rol.Estudiante, token.Rol);
        Assert.False(token.DebeCambiarContrasena);
        Assert.False(string.IsNullOrEmpty(token.AccessToken));
        Assert.False(string.IsNullOrEmpty(token.RefreshToken));
        Assert.NotNull(token.RefreshExpiraEn);
        // El ingreso queda registrado.
        Assert.NotNull(await Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == estudiante.UsuarioId).Select(u => u.UltimoIngreso).SingleAsync()));
    }

    [Fact(DisplayName = "Con un hash de parámetros antiguos ingresa y guarda la contraseña con un hash nuevo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RF-06")]
    public async Task Login_OutdatedHash_RehashesPassword()
    {
        // Un hash con menos iteraciones de las actuales: PasswordHasher responde SuccessRehashNeeded.
        var estudiante = await Data.CreateEstudianteAsync();
        var antiguo = new PasswordHasher<Usuario>(Options.Create(new PasswordHasherOptions { IterationCount = 1000 }))
            .HashPassword(null!, TestDataBuilder.Password);
        await Data.SetPasswordHashAsync(estudiante.UsuarioId, antiguo);
        Assert.Equal(antiguo, await Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == estudiante.UsuarioId).Select(u => u.PasswordHash).SingleAsync()));

        await (await Auth.Anonymous().PostJsonAsync(Login, new LoginRequest(estudiante.Usuario.Correo, TestDataBuilder.Password))).ShouldBeAsync(HttpStatusCode.OK);

        var nuevo = await Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == estudiante.UsuarioId).Select(u => u.PasswordHash).SingleAsync());
        Assert.NotEqual(antiguo, nuevo);
        await (await Auth.Anonymous().PostJsonAsync(Login, new LoginRequest(estudiante.Usuario.Correo, TestDataBuilder.Password))).ShouldBeAsync(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "El correo no distingue mayúsculas ni espacios al inicio o al final")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Login_CorreoWithDifferentCase_Succeeds()
    {
        var estudiante = await Data.CreateEstudianteAsync();

        var response = await Auth.Anonymous().PostJsonAsync(
            Login, new LoginRequest($"  {estudiante.Usuario.Correo.ToUpperInvariant()} ", TestDataBuilder.Password));

        await response.ShouldBeAsync(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "Con la temporal entrega un token con el cambio pendiente y sin refresh token (RN-24, RN-52)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-24")]
    [Trait(TestTraits.Rule, "RN-52")]
    public async Task Login_TemporaryPassword_ReturnsPendingChangeWithoutRefreshToken()
    {
        var usuario = await Data.CreateUsuarioWithTemporaryPasswordAsync(Rol.Profesor);

        var token = await (await Auth.Anonymous().PostJsonAsync(Login, new LoginRequest(usuario.Correo, TestDataBuilder.TemporaryPassword)))
            .ReadAsAsync<TokenResponse>();

        Assert.True(token.DebeCambiarContrasena);
        // La sesión con una temporal no se puede renovar.
        Assert.Null(token.RefreshToken);
        Assert.Null(token.RefreshExpiraEn);
    }

    [Theory(DisplayName = "Un dato inválido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("", "Prueba2026", "Correo")]                  // correo vacío
    [InlineData("no-es-un-correo", "Prueba2026", "Correo")]   // sin formato de correo
    [InlineData("ana@pruebas.local", "", "Contrasena")]       // contraseña vacía
    public async Task Login_InvalidField_Returns400(string correo, string contrasena, string campo)
    {
        var response = await Auth.Anonymous().PostJsonAsync(Login, new LoginRequest(correo, contrasena));

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Fact(DisplayName = "Una contraseña incorrecta y un correo inexistente dan el mismo 401")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    public async Task Login_WrongPasswordOrUnknownCorreo_ReturnSame401()
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var client = Auth.Anonymous();

        var incorrecta = await client.PostJsonAsync(Login, new LoginRequest(estudiante.Usuario.Correo, "Incorrecta2026"));
        var inexistente = await client.PostJsonAsync(Login, new LoginRequest("nadie@pruebas.local", "Incorrecta2026"));

        // El mismo mensaje en los dos: la respuesta no revela qué correos están registrados.
        var a = await ProblemDetailsAssertions.AssertProblemAsync(incorrecta, HttpStatusCode.Unauthorized);
        var b = await ProblemDetailsAssertions.AssertProblemAsync(inexistente, HttpStatusCode.Unauthorized);
        Assert.Equal(a.GetProperty("detail").GetString(), b.GetProperty("detail").GetString());
    }

    [Fact(DisplayName = "Una temporal vencida responde 401 (RN-23)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-23")]
    public async Task Login_ExpiredTemporaryPassword_Returns401()
    {
        // La temporal de una cuenta nueva dura 72 horas; el reloj de la API avanza 73.
        var usuario = await Data.CreateUsuarioWithTemporaryPasswordAsync(Rol.Estudiante);
        Clock.Advance(TimeSpan.FromHours(73));

        var response = await Auth.Anonymous().PostJsonAsync(Login, new LoginRequest(usuario.Correo, TestDataBuilder.TemporaryPassword));

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Una cuenta inactiva con la contraseña correcta responde 403 (RN-29)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-29")]
    public async Task Login_InactiveAccount_Returns403Rn29()
    {
        var estudiante = await Data.CreateEstudianteAsync(activo: false);

        var response = await Auth.Anonymous().PostJsonAsync(Login, new LoginRequest(estudiante.Usuario.Correo, TestDataBuilder.Password));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Forbidden, "RN-29");
    }

    [Fact(DisplayName = "Una cuenta inactiva con una contraseña incorrecta responde 401 y no revela que está inactiva (RN-29)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-29")]
    public async Task Login_InactiveAccountWrongPassword_Returns401()
    {
        var estudiante = await Data.CreateEstudianteAsync(activo: false);

        var response = await Auth.Anonymous().PostJsonAsync(Login, new LoginRequest(estudiante.Usuario.Correo, "Incorrecta2026"));

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Ingresar con la definitiva anula la temporal pendiente (RF-11, RN-27)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RF-11")]
    [Trait(TestTraits.Rule, "RN-27")]
    public async Task Login_DefinitiveWithPendingTemporary_VoidsTemporary()
    {
        // El estudiante pidió una temporal por olvido, pero recordó su contraseña y entra con ella.
        var estudiante = await Data.CreateEstudianteAsync();
        var correo = estudiante.Usuario.Correo;
        var client = Auth.Anonymous();
        await (await client.PostJsonAsync("/api/v1/auth/olvido-contrasena", new ForgotPasswordRequest(correo))).ShouldBeAsync(HttpStatusCode.OK);
        var temporal = Email.LastTemporaryPasswordFor(correo);

        await (await client.PostJsonAsync(Login, new LoginRequest(correo, TestDataBuilder.Password))).ShouldBeAsync(HttpStatusCode.OK);

        // La temporal ya no sirve.
        var response = await client.PostJsonAsync(Login, new LoginRequest(correo, temporal));
        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Iniciar sesión borra las sesiones vencidas de la cuenta")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    public async Task Login_WithExpiredSessions_RemovesThem()
    {
        // Una sesión dura 8 horas: la del primer login ya venció cuando se hace el segundo.
        var estudiante = await Data.CreateEstudianteAsync();
        var request = new LoginRequest(estudiante.Usuario.Correo, TestDataBuilder.Password);
        var client = Auth.Anonymous();
        await (await client.PostJsonAsync(Login, request)).ShouldBeAsync(HttpStatusCode.OK);
        Clock.Advance(TimeSpan.FromHours(9));

        await (await client.PostJsonAsync(Login, request)).ShouldBeAsync(HttpStatusCode.OK);

        // Solo queda el refresh token del segundo login.
        Assert.Equal(1, await Db.QueryAsync(db => db.RefreshTokens.CountAsync(t => t.UsuarioId == estudiante.UsuarioId)));
    }
}
