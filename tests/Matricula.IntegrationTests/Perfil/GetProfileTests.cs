using Matricula.Application.Auth;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Perfil;

/// <summary>
/// <c>GET /api/v1/me</c>: datos de la cuenta de la sesión y, según el rol, sus datos personales (RF-13, COR-01).
/// Pueden llamarlo: Administrador, Profesor y Estudiante. Spec: <c>specs/SPEC-02-acceso.md</c>. Matriz: sección B, fila 14.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class GetProfileTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "GET /api/v1/me";

    private static async Task<ProfileResponse> GetAsync(TestAccount cuenta) =>
        await (await cuenta.Client.GetPathAsync("/api/v1/me")).ReadAsAsync<ProfileResponse>();

    [Fact(DisplayName = "Un administrador ve su cuenta y sus datos personales, con personaId (COR-01)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "COR-01")]
    public async Task Profile_Administrador_ReturnsAccountAndDatos()
    {
        var cuenta = await Auth.AsAdministradorAsync();

        var perfil = await GetAsync(cuenta);

        AssertAccount(perfil, cuenta, Rol.Administrador);
        Assert.NotNull(perfil.DatosPersonales);
    }

    [Fact(DisplayName = "Un profesor ve también su especialidad (COR-01)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "COR-01")]
    public async Task Profile_Profesor_ReturnsEspecialidad()
    {
        var cuenta = await Auth.AsProfesorAsync();

        var perfil = await GetAsync(cuenta);

        AssertAccount(perfil, cuenta, Rol.Profesor);
        Assert.Equal("Programación", perfil.DatosPersonales!.Especialidad);
        Assert.Null(perfil.DatosPersonales.FechaRegistro);
    }

    [Fact(DisplayName = "Un estudiante ve también su fecha de registro (COR-01)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "COR-01")]
    public async Task Profile_Estudiante_ReturnsFechaRegistro()
    {
        var cuenta = await Auth.AsEstudianteAsync();

        var perfil = await GetAsync(cuenta);

        AssertAccount(perfil, cuenta, Rol.Estudiante);
        Assert.Equal(Data.Today, perfil.DatosPersonales!.FechaRegistro);
        Assert.Null(perfil.DatosPersonales.Especialidad);
    }

    // personaId es el id que usan las rutas de la persona (/estudiantes/{id}); usuarioId, el de /usuarios/{id}.
    private static void AssertAccount(ProfileResponse perfil, TestAccount cuenta, Rol rol)
    {
        Assert.Equal(cuenta.UsuarioId, perfil.UsuarioId);
        Assert.Equal(cuenta.PersonaId, perfil.PersonaId);
        Assert.Equal(cuenta.Correo, perfil.Correo);
        Assert.Equal(rol, perfil.Rol);
        Assert.True(perfil.Activo);
        Assert.NotNull(perfil.UltimoIngreso);
    }
}
