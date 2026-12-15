using System.Net;

using Matricula.Application.Auth;
using Matricula.Application.Estudiantes;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Auth;

/// <summary>
/// <c>POST /api/v1/auth/cambio-obligatorio</c>: quien ingresó con una temporal define su contraseña (RF-07).
/// Puede llamarlo: una cuenta con el cambio pendiente; con otra responde <c>403</c> (matriz de acceso, nota 1).
/// Reglas: RN-23, RN-24, RN-25, RN-26, RN-33. Spec: <c>specs/SPEC-02-acceso.md</c>. Matriz: sección B, fila 4.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class RequiredPasswordChangeTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/auth/cambio-obligatorio";
    private const string Change = "/api/v1/auth/cambio-obligatorio";
    private const string Login = "/api/v1/auth/login";
    private const string NuevaContrasena = "NuevaClave2026";

    [Fact(DisplayName = "Flujo completo de una cuenta nueva: correo, ingreso con la temporal, cambio obligatorio y aviso (RN-24, RN-33)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-07")]
    [Trait(TestTraits.Rule, "RN-24")]
    [Trait(TestTraits.Rule, "RN-33")]
    public async Task RequiredChange_NewAccountFullFlow_Works()
    {
        var anonimo = Auth.Anonymous();

        // 1. Un administrador crea la cuenta; la temporal solo viaja por correo.
        var admin = await Auth.AsAdministradorAsync();
        var creado = await (await admin.Client.PostJsonAsync("/api/v1/estudiantes", new CreateEstudianteRequest(
                "1-1111-1111", "Lucía", "Mora", "88881111", "lucia@pruebas.local", null, null)))
            .ReadAsAsync<EstudianteCreatedResponse>(HttpStatusCode.Created);
        Assert.True(creado.CorreoEnviado);
        Assert.False(creado.TopeCorreoAlcanzado);
        var temporal = Email.LastTemporaryPasswordFor("lucia@pruebas.local");

        // 2. Ingresa con la temporal: el token tiene el cambio pendiente.
        var conTemporal = await (await anonimo.PostJsonAsync(Login, new LoginRequest("lucia@pruebas.local", temporal)))
            .ReadAsAsync<TokenResponse>();
        Assert.True(conTemporal.DebeCambiarContrasena);
        var clienteTemporal = Auth.ClientWithToken(conTemporal.AccessToken);

        // 3. Con ese token no puede usar el sistema (RN-24).
        await ProblemDetailsAssertions.AssertCodeAsync(await clienteTemporal.GetPathAsync("/api/v1/me"), HttpStatusCode.Forbidden, "RN-24");

        // 4. Define su contraseña: recibe un token sin el cambio pendiente y con refresh token.
        var definitivo = await (await clienteTemporal.PostJsonAsync(Change, new RequiredPasswordChangeRequest(NuevaContrasena, NuevaContrasena)))
            .ReadAsAsync<TokenResponse>();
        Assert.False(definitivo.DebeCambiarContrasena);
        Assert.NotNull(definitivo.RefreshToken);

        // 5. Recibe el aviso del cambio (RN-33).
        Assert.Contains(Email.SentTo("lucia@pruebas.local"), e => e.Subject == "Su contraseña fue cambiada");

        // 6. El token de la temporal dejó de servir y el nuevo sí sirve.
        await ProblemDetailsAssertions.AssertProblemAsync(await clienteTemporal.GetPathAsync("/api/v1/me"), HttpStatusCode.Unauthorized);
        await (await Auth.ClientWithToken(definitivo.AccessToken).GetPathAsync("/api/v1/me")).ShouldBeAsync(HttpStatusCode.OK);

        // 7. Ingresa con la nueva; la temporal quedó anulada.
        await (await anonimo.PostJsonAsync(Login, new LoginRequest("lucia@pruebas.local", NuevaContrasena))).ShouldBeAsync(HttpStatusCode.OK);
        await ProblemDetailsAssertions.AssertProblemAsync(
            await anonimo.PostJsonAsync(Login, new LoginRequest("lucia@pruebas.local", temporal)), HttpStatusCode.Unauthorized);
    }

    [Theory(DisplayName = "Una contraseña que no cumple la política o una confirmación distinta responde 400 (RN-26)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [Trait(TestTraits.Rule, "RN-26")]
    [InlineData("Corta1", "Corta1", "NuevaContrasena")]                   // menos de 8 caracteres
    [InlineData("sinmayuscula1", "sinmayuscula1", "NuevaContrasena")]     // sin mayúscula
    [InlineData("SinNumeroAqui", "SinNumeroAqui", "NuevaContrasena")]     // sin número
    [InlineData("NuevaClave2026", "OtraClave2026", "Confirmacion")]       // la confirmación no coincide
    [InlineData("NuevaClave2026", "", "Confirmacion")]                    // sin confirmación
    public async Task RequiredChange_InvalidPassword_Returns400(string nueva, string confirmacion, string campo)
    {
        var temporal = await Auth.AsTemporalAsync();

        var response = await temporal.Client.PostJsonAsync(Change, new RequiredPasswordChangeRequest(nueva, confirmacion));

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Fact(DisplayName = "Con la temporal vencida responde 409 (RN-23)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-23")]
    public async Task RequiredChange_ExpiredTemporary_Returns409()
    {
        // Ingresó a tiempo, pero completa el cambio después de las 72 horas. El token sigue siendo válido porque se
        // valida con el reloj real; la API ve la temporal vencida con su reloj adelantado.
        var temporal = await Auth.AsTemporalAsync();
        Clock.Advance(TimeSpan.FromHours(73));

        var response = await temporal.Client.PostJsonAsync(Change, new RequiredPasswordChangeRequest(NuevaContrasena, NuevaContrasena));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-23");
    }

    [Fact(DisplayName = "Una nueva igual a la temporal responde 409 (RN-25)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-25")]
    public async Task RequiredChange_SameAsTemporary_Returns409()
    {
        var temporal = await Auth.AsTemporalAsync();

        var response = await temporal.Client.PostJsonAsync(Change, new RequiredPasswordChangeRequest(
            TestDataBuilder.TemporaryPassword, TestDataBuilder.TemporaryPassword));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-25");
    }

    [Fact(DisplayName = "Una nueva igual a la contraseña actual responde 409 (RN-25)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-25")]
    public async Task RequiredChange_SameAsCurrent_Returns409()
    {
        // La cuenta tiene contraseña definitiva y pidió una temporal por olvido: ingresa con la temporal e intenta
        // "cambiar" a la misma definitiva de antes.
        var estudiante = await Data.CreateEstudianteAsync();
        var correo = estudiante.Usuario.Correo;
        var anonimo = Auth.Anonymous();
        await (await anonimo.PostJsonAsync("/api/v1/auth/olvido-contrasena", new ForgotPasswordRequest(correo))).ShouldBeAsync(HttpStatusCode.OK);
        var token = await (await anonimo.PostJsonAsync(Login, new LoginRequest(correo, Email.LastTemporaryPasswordFor(correo))))
            .ReadAsAsync<TokenResponse>();

        var response = await Auth.ClientWithToken(token.AccessToken).PostJsonAsync(
            Change, new RequiredPasswordChangeRequest(TestDataBuilder.Password, TestDataBuilder.Password));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-25");
    }

    [Fact(DisplayName = "Con una cuenta sin cambio pendiente responde 403 desde el servicio")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Forbidden)]
    public async Task RequiredChange_WithoutPendingChange_Returns403()
    {
        // La política admite cualquier token (nota 1 de la matriz de acceso); el servicio rechaza al que no tiene
        // cambio pendiente, y no toca la contraseña.
        var estudiante = await Auth.AsEstudianteAsync();

        var response = await estudiante.Client.PostJsonAsync(Change, new RequiredPasswordChangeRequest(NuevaContrasena, NuevaContrasena));

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.Forbidden);
        await (await Auth.Anonymous().PostJsonAsync(Login, new LoginRequest(estudiante.Correo, TestDataBuilder.Password)))
            .ShouldBeAsync(HttpStatusCode.OK);
    }
}
