using System.Net;

using Matricula.Application.Auth;
using Matricula.Application.Profesores;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;

namespace Matricula.IntegrationTests.Profesores;

/// <summary>
/// <c>POST /api/v1/profesores</c>: el administrador registra un profesor con una cuenta de temporal (RF-21, RF-05).
/// Puede llamarlo: Administrador. Reglas: RN-13, RN-22, RN-39. Spec: <c>specs/SPEC-04-profesores.md</c>.
/// Matriz: sección B, fila 30.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class CreateProfesorTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/profesores";
    private const string Profesores = "/api/v1/profesores";

    private static CreateProfesorRequest Valid(string cedula = "1-0101-0101", string correo = "nuevo@pruebas.local") =>
        new(cedula, "Jorge", "Brenes", "8888-0101", correo, "Bases de datos", new DateOnly(2020, 2, 3));

    [Fact(DisplayName = "Crea el profesor, envía la temporal y responde 201 sin ella (RN-22)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RN-22")]
    public async Task Create_Valid_Returns201AndSendsTemporaryPassword()
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Profesores, Valid());

        var creado = await response.ReadAsAsync<ProfesorCreatedResponse>(HttpStatusCode.Created);
        Assert.True(creado.CorreoEnviado);
        Assert.False(creado.TopeCorreoAlcanzado);
        Assert.Equal(("Bases de datos", new DateOnly(2020, 2, 3)), (creado.Profesor.Especialidad, creado.Profesor.FechaContratacion));
        var temporal = Email.LastTemporaryPasswordFor("nuevo@pruebas.local");
        Assert.DoesNotContain(temporal, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        await (await admin.Client.GetAsync(response.Headers.Location)).ShouldBeAsync(HttpStatusCode.OK);
        var token = await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest("nuevo@pruebas.local", temporal)))
            .ReadAsAsync<TokenResponse>();
        Assert.Equal(Rol.Profesor, token.Rol);
    }

    [Fact(DisplayName = "La especialidad y la fecha de contratación son opcionales, y la fecha puede ser futura")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    public async Task Create_OptionalFields_Accepted()
    {
        // Un profesor contratado que empieza el mes próximo (supuesto 3 de la spec de profesores).
        var admin = await Auth.AsAdministradorAsync();

        await (await admin.Client.PostJsonAsync(Profesores, Valid() with { Especialidad = null, FechaContratacion = Data.Today.AddDays(30) }))
            .ShouldBeAsync(HttpStatusCode.Created);
    }

    [Theory(DisplayName = "Un dato personal inválido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [MemberData(nameof(DatosPersonalesData.Invalid), MemberType = typeof(DatosPersonalesData))]
    public async Task Create_InvalidDatos_Returns400(string cedula, string nombre, string apellidos, string telefono, string correo, string campo)
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Profesores, new CreateProfesorRequest(cedula, nombre, apellidos, telefono, correo, null, null));

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Theory(DisplayName = "Una especialidad demasiado larga o una contratación anterior a 1900 responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData(101, 2020, "Especialidad")]        // especialidad de 101 caracteres
    [InlineData(10, 1899, "FechaContratacion")]    // contratación en 1899
    public async Task Create_InvalidEspecialidadOrFecha_Returns400(int largoEspecialidad, int anio, string campo)
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Profesores,
            Valid() with { Especialidad = new string('x', largoEspecialidad), FechaContratacion = new DateOnly(anio, 1, 1) });

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Theory(DisplayName = "La cédula de otro profesor activo o el correo de otra cuenta responden 409 (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    [InlineData(true)]    // cédula de otro profesor
    [InlineData(false)]   // correo de una cuenta de estudiante
    public async Task Create_Duplicate_Returns409(bool porCedula)
    {
        var profesor = await Data.CreateProfesorAsync();
        var estudiante = await Data.CreateEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Profesores,
            porCedula ? Valid(cedula: profesor.Cedula) : Valid(correo: estudiante.Usuario.Correo));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-13");
    }

    [Fact(DisplayName = "La cédula de un profesor inactivo responde 409 con sus ids para reactivarlo (RN-39)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-39")]
    public async Task Create_CedulaOfInactive_Returns409WithIds()
    {
        var inactivo = await Data.CreateProfesorAsync(activo: false);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Profesores, Valid(cedula: inactivo.Cedula));

        var problem = await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-39");
        Assert.Equal(inactivo.Id, problem.GetProperty("profesorId").GetInt32());
        Assert.Equal(inactivo.UsuarioId, problem.GetProperty("usuarioId").GetInt32());
    }
}
