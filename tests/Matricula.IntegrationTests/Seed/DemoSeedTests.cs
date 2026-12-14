using System.Net;

using Matricula.Application.Auth;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.Infrastructure.Seed;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Matricula.IntegrationTests.Seed;

/// <summary>
/// Siembra de las cuentas de demostración (RF-62): una por rol, con su persona, la contraseña de <c>Demo:Password</c> y
/// la protección <c>Demo</c> (RN-53). Idempotente: solo vuelve a aplicar la contraseña si cambió.
/// Cada prueba ejecuta el servicio desde un scope, con sus propias opciones (la siembra de arranque no las crea).
/// Reglas: RF-62, RN-53. Spec: <c>specs/SPEC-15-modo-demo.md</c> (punto 3). Matriz: sección C, siembras.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class DemoSeedTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Password = "Demostracion2026";

    private static readonly DemoOptions Defaults = new();

    private static string[] Correos =>
        [Defaults.Administrador.Correo, Defaults.Profesor.Correo, Defaults.Estudiante.Correo];

    [Fact(DisplayName = "Crea una cuenta de demostración por rol, con su persona, protegida y con su contraseña (RF-62, RN-53)")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RF-62")]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task Run_Enabled_CreatesThreeProtectedAccounts()
    {
        var propietario = await Data.CreateAdministradorAsync(proteccion: ProteccionCuenta.Propietario);

        await RunDemoSeedAsync(Password);

        var cuentas = await Db.QueryAsync(db => db.Usuarios.Where(u => Correos.Contains(u.Correo)).ToListAsync());
        Assert.Equal(3, cuentas.Count);
        Assert.All(cuentas, u => Assert.Equal((ProteccionCuenta.Demo, propietario.UsuarioId), (u.Proteccion, u.CreadoPorId)));
        Assert.True(await Db.QueryAsync(db => db.Administradores.AnyAsync(a => a.Usuario.Correo == Defaults.Administrador.Correo)));
        Assert.True(await Db.QueryAsync(db => db.Profesores.AnyAsync(p => p.Usuario.Correo == Defaults.Profesor.Correo)));
        Assert.True(await Db.QueryAsync(db => db.Estudiantes.AnyAsync(e => e.Usuario.Correo == Defaults.Estudiante.Correo)));
        // Contraseña definitiva: entran directo, sin cambio obligatorio.
        foreach (var correo in Correos)
        {
            var token = await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest(correo, Password)))
                .ReadAsAsync<TokenResponse>();
            Assert.False(token.DebeCambiarContrasena);
        }
    }

    [Fact(DisplayName = "Una segunda ejecución no crea ni cambia nada")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RF-62")]
    public async Task Run_Twice_ChangesNothing()
    {
        await RunDemoSeedAsync(Password);
        var auditoriaAntes = await Db.QueryAsync(db => db.Set<RegistroAuditoria>().CountAsync());

        await RunDemoSeedAsync(Password);

        // Ni cuentas nuevas ni registros de auditoría: un arranque normal no deja rastro ni cierra sesiones.
        Assert.Equal(3, await Db.QueryAsync(db => db.Usuarios.CountAsync(u => u.Proteccion == ProteccionCuenta.Demo)));
        Assert.Equal(auditoriaAntes, await Db.QueryAsync(db => db.Set<RegistroAuditoria>().CountAsync()));
    }

    [Fact(DisplayName = "Si Demo:Password cambia, la siguiente ejecución aplica la nueva (RF-62)")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RF-62")]
    public async Task Run_PasswordChanged_UpdatesPassword()
    {
        await RunDemoSeedAsync(Password);

        await RunDemoSeedAsync("OtraDemo2027");

        var anonimo = Auth.Anonymous();
        await (await anonimo.PostJsonAsync("/api/v1/auth/login", new LoginRequest(Defaults.Estudiante.Correo, "OtraDemo2027")))
            .ShouldBeAsync(HttpStatusCode.OK);
        await ProblemDetailsAssertions.AssertProblemAsync(
            await anonimo.PostJsonAsync("/api/v1/auth/login", new LoginRequest(Defaults.Estudiante.Correo, Password)),
            HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Un correo de demostración que ya usa una cuenta normal no se toca (RN-53)")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task Run_CorreoUsedByNormalAccount_LeavesItAlone()
    {
        // Alguien se registró con el correo del estudiante demo antes de activar la demo.
        var real = await Data.CreateEstudianteAsync(correo: Defaults.Estudiante.Correo);

        await RunDemoSeedAsync(Password);

        // Sigue sin protección y con su contraseña; las otras dos cuentas sí se crean.
        Assert.Equal(ProteccionCuenta.Ninguna, await Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == real.UsuarioId).Select(u => u.Proteccion).SingleAsync()));
        await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest(real.Usuario.Correo, TestDataBuilder.Password)))
            .ShouldBeAsync(HttpStatusCode.OK);
        Assert.Equal(2, await Db.QueryAsync(db => db.Usuarios.CountAsync(u => u.Proteccion == ProteccionCuenta.Demo)));
    }

    [Fact(DisplayName = "Con Demo:Enabled apagado no hace nada")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RF-62")]
    public async Task Run_Disabled_DoesNothing()
    {
        await RunDemoSeedAsync(Password, enabled: false);

        Assert.False(await Db.QueryAsync(db => db.Usuarios.AnyAsync(u => u.Proteccion == ProteccionCuenta.Demo)));
    }

    // Filas: sin contraseña, y una que no cumple RN-26 (sin mayúscula).
    [Theory(DisplayName = "Con Demo:Enabled y sin una Demo:Password válida, la siembra falla nombrando la clave (RN-26)")]
    [InlineData(null)]
    [InlineData("demostracion2026")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-26")]
    public async Task Run_EnabledWithoutValidPassword_Throws(string? password)
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunDemoSeedAsync(password));

        Assert.Contains("Demo:Password", error.Message, StringComparison.Ordinal);
        Assert.False(await Db.QueryAsync(db => db.Usuarios.AnyAsync(u => u.Proteccion == ProteccionCuenta.Demo)));
    }

    [Fact(DisplayName = "Si la cédula de una cuenta de demostración ya existe, la siembra falla nombrando la clave (RN-13)")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task Run_CedulaInUse_Throws()
    {
        await Data.CreateProfesorAsync(cedula: Defaults.Profesor.Cedula);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunDemoSeedAsync(Password));

        Assert.Contains("Demo:Profesor:Cedula", error.Message, StringComparison.Ordinal);
    }

    private async Task RunDemoSeedAsync(string? password, bool enabled = true)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var opciones = Options.Create(new DemoOptions { Enabled = enabled, Password = password });
        await ActivatorUtilities.CreateInstance<DemoSeedService>(scope.ServiceProvider, opciones).RunAsync(CancellationToken.None);
    }
}
