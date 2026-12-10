using Matricula.Application.Auth;
using Matricula.Application.Estudiantes;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Perfil;

/// <summary>
/// <c>PUT /api/v1/me/datos-contacto</c>: el estudiante actualiza su teléfono y su dirección (RF-03).
/// Puede llamarlo: Estudiante. Spec: <c>specs/SPEC-03-estudiantes.md</c>. Matriz: sección B, fila 15.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class UpdateContactoTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "PUT /api/v1/me/datos-contacto";
    private const string Contacto = "/api/v1/me/datos-contacto";

    [Fact(DisplayName = "Actualiza el teléfono y la dirección sin tocar el correo ni los demás datos")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-03")]
    public async Task UpdateContacto_Valid_ChangesOnlyContact()
    {
        var cuenta = await Auth.AsEstudianteAsync();
        var antes = await (await cuenta.Client.GetPathAsync("/api/v1/me")).ReadAsAsync<ProfileResponse>();

        var perfil = await (await cuenta.Client.PutJsonAsync(Contacto, new UpdateContactoRequest("+506 7000-1234", "San José, Costa Rica")))
            .ReadAsAsync<ProfileResponse>();

        Assert.Equal("+506 7000-1234", perfil.DatosPersonales!.Telefono);
        Assert.Equal("San José, Costa Rica", perfil.DatosPersonales.Direccion);
        Assert.Equal(antes.Correo, perfil.Correo);
        Assert.Equal(
            (antes.DatosPersonales!.Cedula, antes.DatosPersonales.Nombre, antes.DatosPersonales.Apellidos),
            (perfil.DatosPersonales.Cedula, perfil.DatosPersonales.Nombre, perfil.DatosPersonales.Apellidos));
    }

    [Fact(DisplayName = "La dirección es opcional y se puede borrar")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task UpdateContacto_NullDireccion_ClearsIt()
    {
        var cuenta = await Auth.AsEstudianteAsync();
        await (await cuenta.Client.PutJsonAsync(Contacto, new UpdateContactoRequest("88881111", "Heredia"))).ReadAsAsync<ProfileResponse>();

        var perfil = await (await cuenta.Client.PutJsonAsync(Contacto, new UpdateContactoRequest("88881111", null))).ReadAsAsync<ProfileResponse>();

        Assert.Null(perfil.DatosPersonales!.Direccion);
    }

    [Theory(DisplayName = "Un teléfono o una dirección inválidos responden 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("", null, "Telefono", 0)]                  // sin teléfono
    [InlineData("8888", null, "Telefono", 0)]              // menos de 8 caracteres
    [InlineData("8888-ABCD", null, "Telefono", 0)]         // letras
    [InlineData("88881111", "x", "Direccion", 251)]     // dirección de 251 caracteres
    public async Task UpdateContacto_InvalidField_Returns400(string telefono, string? direccion, string campo, int largoDireccion)
    {
        var cuenta = await Auth.AsEstudianteAsync();
        var valor = largoDireccion > 0 ? new string('x', largoDireccion) : direccion;

        var response = await cuenta.Client.PutJsonAsync(Contacto, new UpdateContactoRequest(telefono, valor));

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }
}
