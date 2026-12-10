using System.Net;

using Matricula.Application.Auth;
using Matricula.Application.Profesores;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Profesores;

/// <summary>
/// <c>PUT /api/v1/profesores/{id}</c>: datos personales, laborales y correo de un profesor (RF-22).
/// Puede llamarlo: Administrador. Reglas: RN-13, RN-31. Spec: <c>specs/SPEC-04-profesores.md</c>. Matriz: sección B, fila 32.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class UpdateProfesorTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "PUT /api/v1/profesores/{id}";

    private static string Path(int id) => $"/api/v1/profesores/{id}";

    private static UpdateProfesorRequest Valid(string cedula = "2-0202-0202", string correo = "nuevo@pruebas.local") =>
        new(cedula, "Rosa", "Campos", "2222-3333", correo, "Matemática", new DateOnly(2019, 8, 1));

    [Fact(DisplayName = "Actualiza los datos y el correo nuevo sirve para ingresar (RN-31)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-31")]
    public async Task Update_Valid_ChangesData()
    {
        var profesor = await Data.CreateProfesorAsync();
        var admin = await Auth.AsAdministradorAsync();

        var actualizado = await (await admin.Client.PutJsonAsync(Path(profesor.Id), Valid())).ReadAsAsync<ProfesorResponse>();

        Assert.Equal(("2-0202-0202", "Rosa", "Matemática", new DateOnly(2019, 8, 1)),
            (actualizado.Cedula, actualizado.Nombre, actualizado.Especialidad, actualizado.FechaContratacion));
        await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest("nuevo@pruebas.local", TestDataBuilder.Password)))
            .ShouldBeAsync(HttpStatusCode.OK);
    }

    [Theory(DisplayName = "Un dato personal inválido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [MemberData(nameof(DatosPersonalesData.Invalid), MemberType = typeof(DatosPersonalesData))]
    public async Task Update_InvalidDatos_Returns400(string cedula, string nombre, string apellidos, string telefono, string correo, string campo)
    {
        var profesor = await Data.CreateProfesorAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync(Path(profesor.Id), new UpdateProfesorRequest(cedula, nombre, apellidos, telefono, correo, null, null));

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Theory(DisplayName = "La cédula de otro profesor o el correo de otra cuenta responden 409 (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    [InlineData(true)]    // cédula de otro profesor
    [InlineData(false)]   // correo de otra cuenta
    public async Task Update_DuplicateOfAnother_Returns409(bool porCedula)
    {
        var profesor = await Data.CreateProfesorAsync();
        var otro = await Data.CreateProfesorAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync(Path(profesor.Id), porCedula ? Valid(cedula: otro.Cedula) : Valid(correo: otro.Usuario.Correo));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-13");
    }

    [Fact(DisplayName = "Un profesor inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Update_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        await ProblemDetailsAssertions.AssertProblemAsync(await admin.Client.PutJsonAsync(Path(999999), Valid()), HttpStatusCode.NotFound);
    }
}
