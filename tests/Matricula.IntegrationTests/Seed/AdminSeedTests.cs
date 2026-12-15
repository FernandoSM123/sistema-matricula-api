using System.Net;

using Matricula.Application.Auth;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.Infrastructure.Seed;
using Matricula.Infrastructure.Seed.TestData;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Matricula.IntegrationTests.Seed;

/// <summary>
/// Siembra del administrador inicial, el propietario (RN-53): se crea con la contraseña definitiva de
/// <c>AdminSeed:Password</c> y la marca <c>Propietario</c>; en una BD anterior, se marca al inicial. También la siembra
/// de datos de prueba fuera de Development, que no toca la contraseña del propietario.
/// La siembra de arranque corre una sola vez por corrida y el TRUNCATE la borra, así que cada prueba ejecuta el
/// servicio desde un scope, con sus propias opciones.
/// Reglas: RN-53. Spec: <c>specs/SPEC-15-modo-demo.md</c> (puntos 2 y 6). Matriz: sección C, siembras.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class AdminSeedTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Password = "Propietario2026";
    private const string Correo = "propietario@pruebas.local";

    [Fact(DisplayName = "Sin administradores, crea al propietario con su contraseña definitiva y sin cambio obligatorio (RN-53)")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task Run_NoAdministradores_CreatesPropietarioWithDefinitivePassword()
    {
        await RunAdminSeedAsync(Password);

        var usuario = await Db.QueryAsync(db => db.Usuarios.SingleAsync(u => u.Correo == Correo));
        Assert.Equal((ProteccionCuenta.Propietario, Rol.Administrador), (usuario.Proteccion, usuario.Rol));
        Assert.Null(usuario.TempPasswordHash);
        var token = await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest(Correo, Password)))
            .ReadAsAsync<TokenResponse>();
        Assert.False(token.DebeCambiarContrasena);
    }

    [Fact(DisplayName = "Sin administradores ni AdminSeed:Password, la siembra falla con un mensaje que nombra la clave")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task Run_NoAdministradoresWithoutPassword_Throws()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAdminSeedAsync(password: null));

        Assert.Contains("AdminSeed:Password", error.Message, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "En una BD anterior, marca como propietario al administrador sin creador (RN-53)")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task Run_ExistingInitialAdministrador_MarksPropietario()
    {
        // Las cuentas de TestDataBuilder no tienen creador, como el administrador inicial de una BD anterior.
        var inicial = await Data.CreateAdministradorAsync();
        var otro = await Data.CreateAdministradorAsync();

        await RunAdminSeedAsync(Password);

        // Solo el primero; y conserva su contraseña, porque ya tenía una definitiva.
        Assert.Equal(ProteccionCuenta.Propietario, await ProteccionAsync(inicial.UsuarioId));
        Assert.Equal(ProteccionCuenta.Ninguna, await ProteccionAsync(otro.UsuarioId));
        await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest(inicial.Usuario.Correo, TestDataBuilder.Password)))
            .ShouldBeAsync(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "Un administrador inicial que solo tenía temporal recibe la contraseña de AdminSeed:Password (RN-53)")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task Run_InitialAdministradorWithOnlyTemporal_SetsPassword()
    {
        // Una BD de antes de este módulo, en la que el administrador inicial nunca hizo su primer ingreso.
        var inicial = await Data.CreateUsuarioWithTemporaryPasswordAsync(Rol.Administrador);

        await RunAdminSeedAsync(Password);

        Assert.Equal(ProteccionCuenta.Propietario, await ProteccionAsync(inicial.Id));
        var token = await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest(inicial.Correo, Password)))
            .ReadAsAsync<TokenResponse>();
        Assert.False(token.DebeCambiarContrasena);
    }

    [Fact(DisplayName = "Con un propietario ya marcado, la siembra no cambia nada")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task Run_PropietarioAlreadyMarked_ChangesNothing()
    {
        var propietario = await Data.CreateAdministradorAsync(proteccion: ProteccionCuenta.Propietario);
        var otro = await Data.CreateAdministradorAsync();
        var auditoriaAntes = await Db.QueryAsync(db => db.Set<RegistroAuditoria>().CountAsync());

        await RunAdminSeedAsync(Password);

        // Ni una marca nueva ni registros de auditoría: la siembra de cada arranque no deja rastro.
        Assert.Equal(ProteccionCuenta.Ninguna, await ProteccionAsync(otro.UsuarioId));
        Assert.Equal(auditoriaAntes, await Db.QueryAsync(db => db.Set<RegistroAuditoria>().CountAsync()));
        Assert.Equal(ProteccionCuenta.Propietario, await ProteccionAsync(propietario.UsuarioId));
    }

    [Fact(DisplayName = "Los datos de prueba se siembran fuera de Development y no cambian la contraseña del propietario")]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-53")]
    public async Task RunTestData_OutsideDevelopment_SeedsAndKeepsPropietarioPassword()
    {
        // La API de pruebas corre en el entorno Testing: antes de SPEC-15 la siembra no hacía nada aquí.
        await RunAdminSeedAsync(Password);

        await using (var scope = Factory.Services.CreateAsyncScope())
        {
            var opciones = Options.Create(new TestDataOptions
            {
                Enabled = true,
                Seed = 15,
                Password = TestDataBuilder.Password,
                Cursos = 2,
                Aulas = 1,
                Profesores = 1,
                Estudiantes = 2,
                GruposPerPeriodo = 1,
                MaxMatriculasPerEstudiante = 1,
                Errores = 0,
            });
            await ActivatorUtilities.CreateInstance<TestDataSeedService>(scope.ServiceProvider, opciones)
                .RunAsync(CancellationToken.None);
        }

        Assert.True(await Db.QueryAsync(db => db.Cursos.AnyAsync()));
        // El propietario entra con su contraseña y no con la de prueba.
        await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest(Correo, Password)))
            .ShouldBeAsync(HttpStatusCode.OK);
        await ProblemDetailsAssertions.AssertProblemAsync(
            await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest(Correo, TestDataBuilder.Password)),
            HttpStatusCode.Unauthorized);
    }

    private async Task RunAdminSeedAsync(string? password)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var opciones = Options.Create(new AdminSeedOptions { Correo = Correo, Password = password });
        await ActivatorUtilities.CreateInstance<AdminSeedService>(scope.ServiceProvider, opciones).RunAsync(CancellationToken.None);
    }

    private Task<ProteccionCuenta> ProteccionAsync(int usuarioId) =>
        Db.QueryAsync(db => db.Usuarios.Where(u => u.Id == usuarioId).Select(u => u.Proteccion).SingleAsync());
}
