using System.Net;

using Matricula.Application.Auth;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Auth;

/// <summary>
/// <c>POST /api/v1/auth/olvido-contrasena</c>: envía una contraseña temporal de 1 hora (RF-10).
/// Puede llamarlo: Anónimo. Reglas: RN-23, RN-27, RN-28, RN-29, RN-32; el <c>429</c> está en <c>RateLimitTests</c>.
/// Spec: <c>specs/SPEC-02-acceso.md</c>. Matriz: sección B, fila 3.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ForgotPasswordTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/auth/olvido-contrasena";
    private const string Forgot = "/api/v1/auth/olvido-contrasena";
    private const string Login = "/api/v1/auth/login";

    [Fact(DisplayName = "Envía por correo una temporal que permite ingresar con el cambio pendiente")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-10")]
    public async Task Forgot_ActiveAccount_SendsWorkingTemporaryPassword()
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var correo = estudiante.Usuario.Correo;
        var client = Auth.Anonymous();

        var respuesta = await (await client.PostJsonAsync(Forgot, new ForgotPasswordRequest(correo))).ReadAsAsync<MessageResponse>();

        Assert.Equal(AuthService.ForgotPasswordMessage, respuesta.Mensaje);
        var temporal = Email.LastTemporaryPasswordFor(correo);
        var token = await (await client.PostJsonAsync(Login, new LoginRequest(correo, temporal))).ReadAsAsync<TokenResponse>();
        Assert.True(token.DebeCambiarContrasena);
    }

    [Theory(DisplayName = "Un correo vacío o sin formato responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("")]                 // vacío
    [InlineData("no-es-un-correo")]  // sin formato de correo
    public async Task Forgot_InvalidCorreo_Returns400(string correo)
    {
        var response = await Auth.Anonymous().PostJsonAsync(Forgot, new ForgotPasswordRequest(correo));

        await ProblemDetailsAssertions.AssertValidationAsync(response, "Correo");
    }

    [Fact(DisplayName = "Con un correo no registrado responde lo mismo y no envía nada (RN-28)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-28")]
    public async Task Forgot_UnknownCorreo_SameResponseWithoutEmail()
    {
        var response = await Auth.Anonymous().PostJsonAsync(Forgot, new ForgotPasswordRequest("nadie@pruebas.local"));

        // La misma respuesta que con un correo registrado: no revela qué correos existen.
        Assert.Equal(AuthService.ForgotPasswordMessage, (await response.ReadAsAsync<MessageResponse>()).Mensaje);
        Assert.Empty(Email.Sent);
    }

    [Fact(DisplayName = "Con una cuenta inactiva responde lo mismo y no envía nada (RN-29)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-29")]
    public async Task Forgot_InactiveAccount_SameResponseWithoutEmail()
    {
        var estudiante = await Data.CreateEstudianteAsync(activo: false);

        var response = await Auth.Anonymous().PostJsonAsync(Forgot, new ForgotPasswordRequest(estudiante.Usuario.Correo));

        Assert.Equal(AuthService.ForgotPasswordMessage, (await response.ReadAsAsync<MessageResponse>()).Mensaje);
        Assert.Empty(Email.Sent);
    }

    [Fact(DisplayName = "La temporal por olvido vence a la hora (RN-23)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-23")]
    public async Task Forgot_TemporaryPassword_ExpiresAfterOneHour()
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var correo = estudiante.Usuario.Correo;
        var client = Auth.Anonymous();
        await (await client.PostJsonAsync(Forgot, new ForgotPasswordRequest(correo))).ShouldBeAsync(HttpStatusCode.OK);
        var temporal = Email.LastTemporaryPasswordFor(correo);

        // 61 minutos después ya no sirve.
        Clock.Advance(TimeSpan.FromMinutes(61));
        var response = await client.PostJsonAsync(Login, new LoginRequest(correo, temporal));

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "La contraseña actual sigue funcionando después de pedir una temporal (RN-32)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-32")]
    public async Task Forgot_CurrentPassword_StillWorks()
    {
        // Así nadie puede bloquear una cuenta ajena pidiendo temporales con su correo.
        var estudiante = await Data.CreateEstudianteAsync();
        var client = Auth.Anonymous();
        await (await client.PostJsonAsync(Forgot, new ForgotPasswordRequest(estudiante.Usuario.Correo))).ShouldBeAsync(HttpStatusCode.OK);

        var response = await client.PostJsonAsync(Login, new LoginRequest(estudiante.Usuario.Correo, TestDataBuilder.Password));

        await response.ShouldBeAsync(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "Una segunda solicitud reemplaza la temporal anterior (RN-27)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-27")]
    public async Task Forgot_SecondRequest_ReplacesTemporary()
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var correo = estudiante.Usuario.Correo;
        var client = Auth.Anonymous();
        await (await client.PostJsonAsync(Forgot, new ForgotPasswordRequest(correo))).ShouldBeAsync(HttpStatusCode.OK);
        var primera = Email.LastTemporaryPasswordFor(correo);

        await (await client.PostJsonAsync(Forgot, new ForgotPasswordRequest(correo))).ShouldBeAsync(HttpStatusCode.OK);
        var segunda = Email.LastTemporaryPasswordFor(correo);

        // Solo vale la última.
        await ProblemDetailsAssertions.AssertProblemAsync(
            await client.PostJsonAsync(Login, new LoginRequest(correo, primera)), HttpStatusCode.Unauthorized);
        await (await client.PostJsonAsync(Login, new LoginRequest(correo, segunda))).ShouldBeAsync(HttpStatusCode.OK);
    }
}
