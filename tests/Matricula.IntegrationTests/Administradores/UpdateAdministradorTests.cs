using System.Net;

using Matricula.Application.Administradores;
using Matricula.Application.Auth;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Administradores;

/// <summary>
/// <c>PUT /api/v1/administradores/{id}</c>: datos personales y correo de cualquier administrador, incluido el propio
/// (RF-55). Puede llamarlo: Administrador. Reglas: RN-13, RN-31. Spec: <c>specs/SPEC-acceso.md</c>.
/// Matriz: sección B, fila 12.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class UpdateAdministradorTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "PUT /api/v1/administradores/{id}";

    private static string Path(int id) => $"/api/v1/administradores/{id}";

    [Fact(DisplayName = "Actualiza los datos y el correo nuevo sirve para ingresar (RN-31)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-31")]
    public async Task Update_Valid_ChangesDataAndLoginCorreo()
    {
        var otro = await Data.CreateAdministradorAsync();
        var correoAnterior = otro.Usuario.Correo;
        var admin = await Auth.AsAdministradorAsync();

        var actualizado = await (await admin.Client.PutJsonAsync(Path(otro.Id),
                new UpdateAdministradorRequest("2-0202-0202", "Rosa", "Campos Ruiz", "2222-3333", "rosa@pruebas.local")))
            .ReadAsAsync<AdministradorResponse>();

        Assert.Equal(("2-0202-0202", "Rosa", "Campos Ruiz", "2222-3333", "rosa@pruebas.local"),
            (actualizado.Cedula, actualizado.Nombre, actualizado.Apellidos, actualizado.Telefono, actualizado.Correo));
        // El correo de la persona es el de su cuenta: ingresa con el nuevo y ya no con el anterior.
        var anonimo = Auth.Anonymous();
        await (await anonimo.PostJsonAsync("/api/v1/auth/login", new LoginRequest("rosa@pruebas.local", TestDataBuilder.Password)))
            .ShouldBeAsync(HttpStatusCode.OK);
        await ProblemDetailsAssertions.AssertProblemAsync(
            await anonimo.PostJsonAsync("/api/v1/auth/login", new LoginRequest(correoAnterior, TestDataBuilder.Password)),
            HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Un administrador puede actualizar sus propios datos, conservando su cédula y su correo")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Update_Self_KeepingCedulaAndCorreo_Succeeds()
    {
        // Enviar su misma cédula y su mismo correo no choca consigo mismo (RN-13).
        var admin = await Auth.AsAdministradorAsync();
        var actual = await (await admin.Client.GetPathAsync(Path(admin.PersonaId))).ReadAsAsync<AdministradorResponse>();

        var actualizado = await (await admin.Client.PutJsonAsync(Path(admin.PersonaId),
                new UpdateAdministradorRequest(actual.Cedula, "Nuevo", actual.Apellidos, "7777-0000", actual.Correo)))
            .ReadAsAsync<AdministradorResponse>();

        Assert.Equal("Nuevo", actualizado.Nombre);
        Assert.Equal("7777-0000", actualizado.Telefono);
    }

    [Theory(DisplayName = "Un dato personal inválido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [MemberData(nameof(CreateAdministradorTests.InvalidDatos), MemberType = typeof(CreateAdministradorTests))]
    public async Task Update_InvalidField_Returns400(string cedula, string nombre, string apellidos, string telefono, string correo, string campo)
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync(Path(admin.PersonaId), new UpdateAdministradorRequest(cedula, nombre, apellidos, telefono, correo));

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Fact(DisplayName = "La cédula de otro administrador responde 409 (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task Update_CedulaOfAnother_Returns409()
    {
        var otro = await Data.CreateAdministradorAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync(Path(admin.PersonaId),
            new UpdateAdministradorRequest(otro.Cedula, "Ada", "Prueba", "88880000", admin.Correo));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-13");
    }

    [Fact(DisplayName = "El correo de otra cuenta responde 409 (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task Update_CorreoOfAnotherAccount_Returns409()
    {
        var profesor = await Data.CreateProfesorAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync(Path(admin.PersonaId),
            new UpdateAdministradorRequest("CED-PROPIA", "Ada", "Prueba", "88880000", profesor.Usuario.Correo));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-13");
    }

    [Fact(DisplayName = "Un administrador inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Update_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync(Path(999999),
            new UpdateAdministradorRequest("CED-X", "Ada", "Prueba", "88880000", "x@pruebas.local"));

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.NotFound);
    }
}
