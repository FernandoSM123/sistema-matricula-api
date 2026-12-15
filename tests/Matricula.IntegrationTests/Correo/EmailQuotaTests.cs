using System.Net;
using System.Net.Http.Headers;

using Matricula.Application.Auth;
using Matricula.Application.Cuentas;
using Matricula.Application.Estudiantes;
using Matricula.Domain.Entities;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Correo;

/// <summary>
/// Topes diarios de correos (RN-54): al pasar el tope total o el del destinatario, el correo no se envía, la operación
/// se completa igual y no queda un registro de error. La factory usa topes altos; cada prueba levanta una API aparte
/// con topes bajos (<c>WithWebHostBuilder</c>), que comparte la BD, el correo falso y el reloj, pero tiene su propia
/// cuota y su propia clave JWT: por eso las sesiones se abren contra esa API.
/// Reglas: RN-54. Spec: <c>specs/SPEC-15-modo-demo.md</c> (punto 5). Matriz: sección C, topes de correo.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class EmailQuotaTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact(DisplayName = "Al pasar el tope por destinatario el reenvío responde correoEnviado false con topeCorreoAlcanzado true y no registra un error (RN-54, COR-12)")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/usuarios/{id}/reenviar-temporal")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-54")]
    public async Task Resend_PerRecipientCapReached_ReturnsCorreoEnviadoFalse()
    {
        await using var api = WithLimits(total: 10, porDestinatario: 2);
        var admin = await LoginAsAdministradorAsync(api);
        var estudiante = await Data.CreateEstudianteAsync();

        var enviados = new List<bool>();
        for (var i = 0; i < 3; i++)
        {
            enviados.Add(await ResendAsync(admin, estudiante.UsuarioId));
        }

        Assert.Equal([true, true, false], enviados);
        Assert.Equal(2, Email.SentTo(estudiante.Usuario.Correo).Count);
        Assert.False(await Db.QueryAsync(db => db.Set<RegistroError>().AnyAsync()));
    }

    [Fact(DisplayName = "Al pasar el tope total el olvido responde lo mismo y no envía nada (RN-54, RN-28)")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/auth/olvido-contrasena")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-54")]
    public async Task Forgot_DailyTotalReached_SameResponseWithoutEmail()
    {
        await using var api = WithLimits(total: 2, porDestinatario: 2);
        var admin = await LoginAsAdministradorAsync(api);
        var uno = await Data.CreateEstudianteAsync();
        var otro = await Data.CreateEstudianteAsync();
        Assert.True(await ResendAsync(admin, uno.UsuarioId));
        Assert.True(await ResendAsync(admin, otro.UsuarioId));
        var tercero = await Data.CreateEstudianteAsync();

        using var anonimo = api.CreateClient();
        var respuesta = await (await anonimo.PostJsonAsync("/api/v1/auth/olvido-contrasena", new ForgotPasswordRequest(tercero.Usuario.Correo)))
            .ReadAsAsync<MessageResponse>();

        Assert.Equal(AuthService.ForgotPasswordMessage, respuesta.Mensaje);
        Assert.Empty(Email.SentTo(tercero.Usuario.Correo));
        Assert.False(await Db.QueryAsync(db => db.Set<RegistroError>().AnyAsync()));
    }

    [Fact(DisplayName = "Al pasar el tope total la cuenta se crea con correoEnviado false y topeCorreoAlcanzado true (RN-54, COR-12)")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/estudiantes")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-54")]
    public async Task Create_DailyTotalReached_ReturnsTopeCorreoAlcanzado()
    {
        await using var api = WithLimits(total: 1, porDestinatario: 1);
        var admin = await LoginAsAdministradorAsync(api);
        Assert.True(await ResendAsync(admin, (await Data.CreateEstudianteAsync()).UsuarioId));

        var response = await admin.PostJsonAsync("/api/v1/estudiantes",
            new CreateEstudianteRequest("CED-TOPE", "Tomas", "Tope", "8888-3333", "tomas@pruebas.local", null, null));

        var creado = await response.ReadAsAsync<EstudianteCreatedResponse>(HttpStatusCode.Created);
        Assert.False(creado.CorreoEnviado);
        Assert.True(creado.TopeCorreoAlcanzado);
        Assert.Empty(Email.SentTo("tomas@pruebas.local"));
        Assert.False(await Db.QueryAsync(db => db.Set<RegistroError>().AnyAsync()));
    }

    [Fact(DisplayName = "Al día siguiente vuelve a haber cupo (RN-54)")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/usuarios/{id}/reenviar-temporal")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-54")]
    public async Task Resend_NextDay_SendsAgain()
    {
        await using var api = WithLimits(total: 1, porDestinatario: 1);
        var admin = await LoginAsAdministradorAsync(api);
        var estudiante = await Data.CreateEstudianteAsync();
        Assert.True(await ResendAsync(admin, estudiante.UsuarioId));
        Assert.False(await ResendAsync(admin, estudiante.UsuarioId));

        Clock.Advance(TimeSpan.FromDays(1));
        // El token sigue sirviendo: la validación del JWT usa el reloj real, no el de pruebas.

        Assert.True(await ResendAsync(admin, estudiante.UsuarioId));
    }

    [Fact(DisplayName = "Con un tope por destinatario mayor que el total la API no arranca y el error nombra la sección (RN-54)")]
    [Trait(TestTraits.Case, TestCases.Infrastructure)]
    [Trait(TestTraits.Rule, "RN-54")]
    public async Task Startup_PerRecipientAboveTotal_Fails()
    {
        await using var api = WithLimits(total: 2, porDestinatario: 3);

        var error = Assert.ThrowsAny<Exception>(() => api.CreateClient());

        Assert.Contains("EmailLimits", error.ToString(), StringComparison.Ordinal);
    }

    private WebApplicationFactory<Program> WithLimits(int total, int porDestinatario) =>
        Factory.WithWebHostBuilder(b => b
            .UseSetting("EmailLimits:DailyTotal", total.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .UseSetting("EmailLimits:DailyPerRecipient", porDestinatario.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    private async Task<HttpClient> LoginAsAdministradorAsync(WebApplicationFactory<Program> api)
    {
        var administrador = await Data.CreateAdministradorAsync();
        var client = api.CreateClient();
        var token = await (await client.PostJsonAsync("/api/v1/auth/login", new LoginRequest(administrador.Usuario.Correo, TestDataBuilder.Password)))
            .ReadAsAsync<TokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return client;
    }

    private static async Task<bool> ResendAsync(HttpClient admin, int usuarioId)
    {
        var respuesta = await ResendWithDetailAsync(admin, usuarioId);
        // COR-12: el tope se informa aparte; nunca a la vez que un envío.
        Assert.NotEqual(respuesta.CorreoEnviado, respuesta.TopeCorreoAlcanzado);
        return respuesta.CorreoEnviado;
    }

    private static async Task<ResendTemporaryPasswordResponse> ResendWithDetailAsync(HttpClient admin, int usuarioId)
    {
        var response = await admin.PostJsonAsync($"/api/v1/usuarios/{usuarioId}/reenviar-temporal", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsAsync<ResendTemporaryPasswordResponse>();
    }
}
