using System.Net;

using Matricula.Application.Auth;
using Matricula.Application.Estudiantes;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Estudiantes;

/// <summary>
/// <c>PUT /api/v1/estudiantes/{id}</c>: datos personales y correo de un estudiante (RF-18).
/// Puede llamarlo: Administrador. Reglas: RN-13, RN-31. Spec: <c>specs/SPEC-03-estudiantes.md</c>. Matriz: sección B, fila 25.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class UpdateEstudianteTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "PUT /api/v1/estudiantes/{id}";

    private static string Path(int id) => $"/api/v1/estudiantes/{id}";

    private static UpdateEstudianteRequest Valid(string cedula = "2-0202-0202", string correo = "nuevo@pruebas.local") =>
        new(cedula, "Rosa", "Campos", "2222-3333", correo, new DateOnly(2003, 1, 9), "Cartago");

    [Fact(DisplayName = "Actualiza los datos sin cambiar la fecha de registro, y el correo nuevo sirve para ingresar (RN-31)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-18")]
    [Trait(TestTraits.Rule, "RN-31")]
    public async Task Update_Valid_ChangesDataButNotFechaRegistro()
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();
        // Un día después, para que una fecha de registro reescrita con "hoy" se notara.
        Clock.Advance(TimeSpan.FromDays(1));

        var actualizado = await (await admin.Client.PutJsonAsync(Path(estudiante.Id), Valid())).ReadAsAsync<EstudianteResponse>();

        Assert.Equal(("2-0202-0202", "Rosa", "Campos", "Cartago"), (actualizado.Cedula, actualizado.Nombre, actualizado.Apellidos, actualizado.Direccion));
        Assert.Equal(estudiante.FechaRegistro, actualizado.FechaRegistro);
        await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest("nuevo@pruebas.local", TestDataBuilder.Password)))
            .ShouldBeAsync(HttpStatusCode.OK);
    }

    [Theory(DisplayName = "Un dato personal inválido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [MemberData(nameof(DatosPersonalesData.Invalid), MemberType = typeof(DatosPersonalesData))]
    public async Task Update_InvalidDatos_Returns400(string cedula, string nombre, string apellidos, string telefono, string correo, string campo)
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync(Path(estudiante.Id),
            new UpdateEstudianteRequest(cedula, nombre, apellidos, telefono, correo, null, null));

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Fact(DisplayName = "Una fecha de nacimiento futura responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    public async Task Update_FutureFechaNacimiento_Returns400()
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync(Path(estudiante.Id), Valid() with { FechaNacimiento = Data.Today.AddDays(1) });

        await ProblemDetailsAssertions.AssertValidationAsync(response, "FechaNacimiento");
    }

    [Theory(DisplayName = "La cédula de otro estudiante o el correo de otra cuenta responden 409 (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    [InlineData(true)]    // cédula de otro estudiante
    [InlineData(false)]   // correo de otra cuenta
    public async Task Update_DuplicateOfAnother_Returns409(bool porCedula)
    {
        var estudiante = await Data.CreateEstudianteAsync();
        var otro = await Data.CreateEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync(Path(estudiante.Id), porCedula
            ? Valid(cedula: otro.Cedula)
            : Valid(correo: otro.Usuario.Correo));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-13");
    }

    [Fact(DisplayName = "Un estudiante inexistente responde 404")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.NotFound)]
    public async Task Update_Unknown_Returns404()
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PutJsonAsync(Path(999999), Valid());

        await ProblemDetailsAssertions.AssertProblemAsync(response, HttpStatusCode.NotFound);
    }
}
