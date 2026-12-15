using System.Net;

using Matricula.Application.Auth;
using Matricula.Application.Cuentas;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Usuarios;

/// <summary>
/// <c>POST /api/v1/usuarios/{id}/reenviar-temporal</c>: el administrador envía una nueva temporal de 72 horas (RF-12).
/// Puede llamarlo: Administrador. Reglas: RN-23, RN-27, RN-29, RN-48. Spec: <c>specs/SPEC-02-acceso.md</c>.
/// Matriz: sección B, fila 7.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class ResendTemporaryPasswordTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/usuarios/{id}/reenviar-temporal";
    private const string Login = "/api/v1/auth/login";

    private static string Path(int usuarioId) => $"/api/v1/usuarios/{usuarioId}/reenviar-temporal";

    [Fact(DisplayName = "Envía una temporal nueva que reemplaza a la anterior (RN-27)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-12")]
    [Trait(TestTraits.Rule, "RN-27")]
    public async Task Resend_ActiveAccount_SendsNewTemporaryAndVoidsPrevious()
    {
        // La persona perdió el correo con su temporal: el administrador le envía otra.
        var usuario = await Data.CreateUsuarioWithTemporaryPasswordAsync(Rol.Estudiante);
        var admin = await Auth.AsAdministradorAsync();

        var respuesta = await (await admin.Client.PostJsonAsync(Path(usuario.Id), null)).ReadAsAsync<ResendTemporaryPasswordResponse>();

        Assert.True(respuesta.CorreoEnviado);
        Assert.False(respuesta.TopeCorreoAlcanzado);
        var nueva = Email.LastTemporaryPasswordFor(usuario.Correo);
        var anonimo = Auth.Anonymous();
        await (await anonimo.PostJsonAsync(Login, new LoginRequest(usuario.Correo, nueva))).ShouldBeAsync(HttpStatusCode.OK);
        await ProblemDetailsAssertions.AssertProblemAsync(
            await anonimo.PostJsonAsync(Login, new LoginRequest(usuario.Correo, TestDataBuilder.TemporaryPassword)), HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "La temporal reenviada dura 72 horas (RN-23)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-23")]
    public async Task Resend_TemporaryPassword_LastsSeventyTwoHours()
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var correo = estudiante.Usuario.Correo;
        var admin = await Auth.AsAdministradorAsync();
        await (await admin.Client.PostJsonAsync(Path(estudiante.UsuarioId), null)).ShouldBeAsync(HttpStatusCode.OK);
        var temporal = Email.LastTemporaryPasswordFor(correo);
        var anonimo = Auth.Anonymous();

        // A las 71 horas todavía sirve; a las 73 ya no.
        Clock.Advance(TimeSpan.FromHours(71));
        await (await anonimo.PostJsonAsync(Login, new LoginRequest(correo, temporal))).ShouldBeAsync(HttpStatusCode.OK);
        Clock.Advance(TimeSpan.FromHours(2));
        await ProblemDetailsAssertions.AssertProblemAsync(
            await anonimo.PostJsonAsync(Login, new LoginRequest(correo, temporal)), HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "A una cuenta inactiva responde 409 y no envía nada (RN-29)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-29")]
    public async Task Resend_InactiveAccount_Returns409()
    {
        var estudiante = await Data.CreateEstudianteAsync(activo: false);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Path(estudiante.UsuarioId), null);

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-29");
        Assert.Empty(Email.SentTo(estudiante.Usuario.Correo));
    }

    [Fact(DisplayName = "Una cuenta inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Resend_UnknownAccount_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Path(999999), null);

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "Con el correo fallando responde correoEnviado = false y registra el error sin el contenido (RN-47, RN-48)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-47")]
    [Trait(TestTraits.Rule, "RN-48")]
    public async Task Resend_EmailFails_ReturnsFalseAndRecordsError()
    {
        // El servidor de correo no responde: la temporal se guarda igual y el administrador sabe que debe reenviarla.
        var estudiante = await Data.CreateEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();
        Email.FailAll = true;

        var respuesta = await (await admin.Client.PostJsonAsync(Path(estudiante.UsuarioId), null)).ReadAsAsync<ResendTemporaryPasswordResponse>();

        Assert.False(respuesta.CorreoEnviado);
        Assert.False(respuesta.TopeCorreoAlcanzado);
        var error = await Db.QueryAsync(db => db.Set<RegistroError>().SingleAsync());
        Assert.Equal(OrigenError.Correo, error.Origen);
        // Sin el cuerpo del correo, que lleva la temporal.
        Assert.DoesNotContain("<strong>", error.Mensaje + error.Descripcion + error.Detalle, StringComparison.Ordinal);
    }
}
