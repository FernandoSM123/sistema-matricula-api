using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;

using Matricula.Application.Abstractions;
using Matricula.Application.Auth;
using Matricula.Application.Estudiantes;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.Infrastructure.Email;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Matricula.IntegrationTests.Correo;

/// <summary>
/// El envío real (<see cref="SmtpEmailSender"/>) contra un servidor que acepta la conexión y nunca responde, como un
/// puerto SMTP bloqueado por el proveedor del hosting. Con su propio plazo (<c>Smtp:TimeoutSeconds</c>), el fallo se
/// informa y queda en el registro de errores, en lugar de esperar hasta que el proxy corte la petición. Cada prueba
/// levanta una API aparte (<c>WithWebHostBuilder</c>) con su propia clave JWT: las sesiones se abren contra esa API.
/// Reglas: RF-58, RN-47. Corrección: <c>correcciones/COR-12-fallos-de-correo.md</c> (C-01). Matriz: sección C, correo.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class SmtpTimeoutTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact(DisplayName = "Un servidor SMTP que no responde se informa como fallo al vencer el plazo y queda en el registro de errores")]
    [Trait(TestTraits.Endpoint, "POST /api/v1/estudiantes")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RF-58")]
    public async Task Create_SmtpServerNotResponding_RecordsErrorAfterTimeout()
    {
        // Acepta la conexión TCP (el sistema la completa aunque nadie llame a Accept) y nunca envía el saludo SMTP.
        using var servidor = new TcpListener(IPAddress.Loopback, 0);
        servidor.Start();
        var puerto = ((IPEndPoint)servidor.LocalEndpoint).Port;
        await using var api = WithRealSmtp(puerto, timeoutSeconds: 1);
        var admin = await LoginAsAdministradorAsync(api);
        var reloj = Stopwatch.StartNew();

        var response = await admin.PostJsonAsync("/api/v1/estudiantes",
            new CreateEstudianteRequest("CED-SMTP", "Sara", "Sinrespuesta", "8888-2222", "sara@pruebas.local", null, null));

        var creado = await response.ReadAsAsync<EstudianteCreatedResponse>(HttpStatusCode.Created);
        Assert.False(creado.CorreoEnviado);
        Assert.False(creado.TopeCorreoAlcanzado);
        Assert.True(reloj.Elapsed < TimeSpan.FromSeconds(15), $"Tardó {reloj.Elapsed}: no se aplicó el plazo.");
        var error = await Db.QueryAsync(db => db.Set<RegistroError>().SingleAsync());
        Assert.Equal(OrigenError.Correo, error.Origen);
        Assert.Contains("sara@pruebas.local", error.Descripcion, StringComparison.Ordinal);
        Assert.DoesNotContain("<strong>", error.Detalle, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "Con un plazo de SMTP fuera de rango la API no arranca y el error nombra la opción")]
    [Trait(TestTraits.Case, TestCases.Infrastructure)]
    public async Task Startup_InvalidSmtpTimeout_Fails()
    {
        await using var api = WithRealSmtp(puerto: 25, timeoutSeconds: 0);

        var error = Assert.ThrowsAny<Exception>(() => api.CreateClient());

        Assert.Contains("Smtp:TimeoutSeconds", error.ToString(), StringComparison.Ordinal);
    }

    private WebApplicationFactory<Program> WithRealSmtp(int puerto, int timeoutSeconds) =>
        Factory.WithWebHostBuilder(b => b
            .UseSetting("Smtp:Host", "127.0.0.1")
            .UseSetting("Smtp:Port", puerto.ToString(CultureInfo.InvariantCulture))
            .UseSetting("Smtp:TimeoutSeconds", timeoutSeconds.ToString(CultureInfo.InvariantCulture))
            .ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddScoped<IEmailSender, SmtpEmailSender>();
            }));

    private async Task<HttpClient> LoginAsAdministradorAsync(WebApplicationFactory<Program> api)
    {
        var administrador = await Data.CreateAdministradorAsync();
        var client = api.CreateClient();
        var token = await (await client.PostJsonAsync("/api/v1/auth/login", new LoginRequest(administrador.Usuario.Correo, TestDataBuilder.Password)))
            .ReadAsAsync<TokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        return client;
    }
}
