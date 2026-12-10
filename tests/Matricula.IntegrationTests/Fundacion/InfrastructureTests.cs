using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Matricula.Application.Abstractions;
using Matricula.Application.Auth;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.Infrastructure.Persistence;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Matricula.IntegrationTests.Fundacion;

/// <summary>
/// La propia infraestructura de pruebas: que la API use la BD de pruebas, que cada prueba parta de la BD vacía, que el
/// correo falso capture los mensajes y cómo se comporta el token con el reloj adelantado. Confirma los supuestos 2 y 3
/// de SPEC-14-pruebas-integracion. Matriz: sección C.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class InfrastructureTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Contrasena = "Prueba2026";

    [Fact(DisplayName = "La API usa la BD de pruebas y no la de desarrollo")]
    [Trait(TestTraits.Case, TestCases.Infrastructure)]
    public async Task Api_DbContext_UsesTestDatabase()
    {
        // Si UseSetting llegara tarde, AddInfrastructure habría leído la cadena de appsettings (supuesto 3).
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(Factory.Database.DatabaseName, db.Database.GetDbConnection().Database);
    }

    [Fact(DisplayName = "Vaciar la BD entre pruebas borra los datos que dejó la anterior")]
    [Trait(TestTraits.Case, TestCases.Infrastructure)]
    public async Task Reset_AfterInsert_LeavesTablesEmpty()
    {
        await CreateAdministradorAsync("residuo@pruebas.local");

        await Factory.ResetAsync();

        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Usuarios.CountAsync());
        Assert.Equal(0, await db.Set<RegistroAuditoria>().CountAsync());
    }

    [Fact(DisplayName = "El correo falso captura la contraseña temporal de un olvido de contraseña")]
    [Trait(TestTraits.Case, TestCases.Infrastructure)]
    public async Task FakeEmail_ForgotPassword_CapturesTemporaryPassword()
    {
        const string correo = "olvido@pruebas.local";
        await CreateAdministradorAsync(correo);
        using var client = CreateAnonymousClient();

        var response = await client.PostAsJsonAsync(
            new Uri("/api/v1/auth/olvido-contrasena", UriKind.Relative), new ForgotPasswordRequest(correo));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(Email.LastTemporaryPasswordFor(correo)));
    }

    [Fact(DisplayName = "Un token emitido con el reloj adelantado más que el margen de 1 minuto es rechazado")]
    [Trait(TestTraits.Case, TestCases.Infrastructure)]
    public async Task Token_IssuedWithClockAdvanced_IsRejected()
    {
        // Supuesto 2: el JWT se emite con el reloj de la API (TimeProvider) pero se valida con el reloj real. Un token
        // emitido 5 minutos "en el futuro" todavía no es válido para el reloj real, así que da 401. Por eso las
        // pruebas de fechas del periodo usan datos, no el reloj (plan, "Reloj y fechas").
        const string correo = "reloj@pruebas.local";
        await CreateAdministradorAsync(correo);
        // Control: con el reloj sin adelantar, el mismo login da un token válido. Así el 401 se debe al reloj.
        Assert.Equal(HttpStatusCode.OK, await GetProfileStatusAsync(correo));
        Clock.Advance(TimeSpan.FromMinutes(5));

        var status = await GetProfileStatusAsync(correo);

        Assert.Equal(HttpStatusCode.Unauthorized, status);
    }

    private async Task<HttpStatusCode> GetProfileStatusAsync(string correo)
    {
        using var client = CreateAnonymousClient();
        var login = await client.PostAsJsonAsync(new Uri("/api/v1/auth/login", UriKind.Relative), new LoginRequest(correo, Contrasena));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = await login.Content.ReadFromJsonAsync<TokenResponse>(TestJson.Options);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);

        var response = await client.GetAsync(new Uri("/api/v1/me", UriKind.Relative));
        return response.StatusCode;
    }

    private async Task CreateAdministradorAsync(string correo)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHashService>();
        var usuario = new Usuario(correo, Rol.Administrador, OrigenRegistro.Administrador);
        usuario.SetPassword(hasher.Hash(Contrasena), Clock.GetUtcNow());
        db.Administradores.Add(new Administrador(usuario, "100000001", "Ada", "Prueba", "88880000"));
        await db.SaveChangesAsync();
    }
}
