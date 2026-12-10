using System.Net;

using Matricula.Application.Auth;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Auth;

/// <summary>
/// <c>POST /api/v1/auth/cambiar-contrasena</c>: cambio de la contraseña propia con la actual (RF-09).
/// Pueden llamarlo: Administrador, Profesor y Estudiante. Reglas: RF-09, RN-25, RN-26, RN-33, RN-52.
/// Spec: <c>specs/SPEC-02-acceso.md</c>. Matriz: sección B, fila 5.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ChangePasswordTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/auth/cambiar-contrasena";
    private const string Change = "/api/v1/auth/cambiar-contrasena";
    private const string Login = "/api/v1/auth/login";
    private const string NuevaContrasena = "NuevaClave2026";

    [Fact(DisplayName = "Cambia la contraseña, entrega tokens nuevos y avisa por correo (RN-33)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-09")]
    [Trait(TestTraits.Rule, "RN-33")]
    public async Task ChangePassword_Valid_ReturnsNewTokensAndNotifies()
    {
        var cuenta = await Auth.AsProfesorAsync();

        var response = await cuenta.Client.PostJsonAsync(Change, new ChangePasswordRequest(TestDataBuilder.Password, NuevaContrasena, NuevaContrasena));

        var token = await response.ReadAsAsync<TokenResponse>();
        Assert.False(token.DebeCambiarContrasena);
        Assert.NotNull(token.RefreshToken);
        Assert.Contains(Email.SentTo(cuenta.Correo), e => e.Subject == "Su contraseña fue cambiada");
        // La nueva sirve para ingresar y la anterior ya no.
        var anonimo = Auth.Anonymous();
        await (await anonimo.PostJsonAsync(Login, new LoginRequest(cuenta.Correo, NuevaContrasena))).ShouldBeAsync(HttpStatusCode.OK);
        await ProblemDetailsAssertions.AssertProblemAsync(
            await anonimo.PostJsonAsync(Login, new LoginRequest(cuenta.Correo, TestDataBuilder.Password)), HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Después del cambio, los tokens anteriores de todas las sesiones dejan de servir (RN-52)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-52")]
    public async Task ChangePassword_Valid_EndsOtherSessions()
    {
        // La misma persona tiene dos sesiones abiertas (por ejemplo, en dos equipos) y cambia la contraseña en una.
        var cuenta = await Auth.AsEstudianteAsync();
        var otraSesion = await Auth.LoginAsync(cuenta.Correo, TestDataBuilder.Password, cuenta.UsuarioId, cuenta.PersonaId);

        var token = await (await cuenta.Client.PostJsonAsync(Change, new ChangePasswordRequest(TestDataBuilder.Password, NuevaContrasena, NuevaContrasena)))
            .ReadAsAsync<TokenResponse>();

        await ProblemDetailsAssertions.AssertProblemAsync(await cuenta.Client.GetPathAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
        await ProblemDetailsAssertions.AssertProblemAsync(await otraSesion.Client.GetPathAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
        await (await Auth.ClientWithToken(token.AccessToken).GetPathAsync("/api/v1/me")).ShouldBeAsync(HttpStatusCode.OK);
    }

    [Theory(DisplayName = "Un dato inválido responde 400 (RN-26)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [Trait(TestTraits.Rule, "RN-26")]
    [InlineData("", "NuevaClave2026", "NuevaClave2026", "ContrasenaActual")]   // sin la actual
    [InlineData("Prueba2026", "Corta1", "Corta1", "NuevaContrasena")]          // menos de 8 caracteres
    [InlineData("Prueba2026", "sinmayuscula1", "sinmayuscula1", "NuevaContrasena")] // sin mayúscula
    [InlineData("Prueba2026", "SinNumeroAqui", "SinNumeroAqui", "NuevaContrasena")] // sin número
    [InlineData("Prueba2026", "NuevaClave2026", "OtraClave2026", "Confirmacion")]   // la confirmación no coincide
    public async Task ChangePassword_InvalidField_Returns400(string actual, string nueva, string confirmacion, string campo)
    {
        var cuenta = await Auth.AsEstudianteAsync();

        var response = await cuenta.Client.PostJsonAsync(Change, new ChangePasswordRequest(actual, nueva, confirmacion));

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Fact(DisplayName = "Con la contraseña actual incorrecta responde 409 (RF-09)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RF-09")]
    public async Task ChangePassword_WrongCurrent_Returns409()
    {
        var cuenta = await Auth.AsEstudianteAsync();

        var response = await cuenta.Client.PostJsonAsync(Change, new ChangePasswordRequest("Incorrecta2026", NuevaContrasena, NuevaContrasena));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RF-09");
        Assert.Empty(Email.SentTo(cuenta.Correo));
    }

    [Fact(DisplayName = "Una nueva igual a la actual responde 409 (RN-25)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-25")]
    public async Task ChangePassword_SameAsCurrent_Returns409()
    {
        var cuenta = await Auth.AsEstudianteAsync();

        var response = await cuenta.Client.PostJsonAsync(Change, new ChangePasswordRequest(
            TestDataBuilder.Password, TestDataBuilder.Password, TestDataBuilder.Password));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-25");
    }
}
