using System.Net;

using Matricula.Application.Auth;
using Matricula.Application.Estudiantes;
using Matricula.Domain.Entities;
using Matricula.Domain.Enums;
using Matricula.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Matricula.IntegrationTests.Estudiantes;

/// <summary>
/// <c>POST /api/v1/estudiantes</c>: el administrador registra un estudiante con una cuenta de temporal (RF-02, RF-05).
/// Puede llamarlo: Administrador. Reglas: RN-13, RN-22, RN-39, RN-48. Spec: <c>specs/SPEC-03-estudiantes.md</c>.
/// Matriz: sección B, fila 22.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class CreateEstudianteTests(MatriculaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Endpoint = "POST /api/v1/estudiantes";
    private const string Estudiantes = "/api/v1/estudiantes";

    private static CreateEstudianteRequest Valid(string cedula = "1-0101-0101", string correo = "nuevo@pruebas.local") =>
        new(cedula, "Lucía", "Mora Díaz", "8888-0101", correo, new DateOnly(2004, 5, 17), "Alajuela");

    [Fact(DisplayName = "Crea el estudiante con fecha de registro de hoy, envía la temporal y responde 201 sin ella (RN-22)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.HappyPath)]
    [Trait(TestTraits.Rule, "RF-02")]
    [Trait(TestTraits.Rule, "RN-22")]
    public async Task Create_Valid_Returns201AndSendsTemporaryPassword()
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Estudiantes, Valid());

        var creado = await response.ReadAsAsync<EstudianteCreatedResponse>(HttpStatusCode.Created);
        Assert.True(creado.CorreoEnviado);
        Assert.False(creado.TopeCorreoAlcanzado);
        Assert.Equal(Data.Today, creado.Estudiante.FechaRegistro);
        Assert.Equal(new DateOnly(2004, 5, 17), creado.Estudiante.FechaNacimiento);
        var temporal = Email.LastTemporaryPasswordFor("nuevo@pruebas.local");
        Assert.DoesNotContain(temporal, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        await (await admin.Client.GetAsync(response.Headers.Location)).ShouldBeAsync(HttpStatusCode.OK);
        var token = await (await Auth.Anonymous().PostJsonAsync("/api/v1/auth/login", new LoginRequest("nuevo@pruebas.local", temporal)))
            .ReadAsAsync<TokenResponse>();
        Assert.Equal(Rol.Estudiante, token.Rol);
        Assert.True(token.DebeCambiarContrasena);
    }

    [Theory(DisplayName = "Un dato personal inválido responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [MemberData(nameof(DatosPersonalesData.Invalid), MemberType = typeof(DatosPersonalesData))]
    public async Task Create_InvalidDatos_Returns400(string cedula, string nombre, string apellidos, string telefono, string correo, string campo)
    {
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Estudiantes,
            new CreateEstudianteRequest(cedula, nombre, apellidos, telefono, correo, null, null));

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Theory(DisplayName = "Una fecha de nacimiento futura o anterior a 1900, o una dirección demasiado larga, responde 400")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.Validation)]
    [InlineData("mañana", 0, "FechaNacimiento")]       // futura
    [InlineData("1899-12-31", 0, "FechaNacimiento")]   // el día anterior al mínimo (1900-01-01)
    [InlineData("2004-05-17", 251, "Direccion")]       // dirección de 251 caracteres
    public async Task Create_InvalidFechaOrDireccion_Returns400(string fecha, int largoDireccion, string campo)
    {
        var admin = await Auth.AsAdministradorAsync();
        var request = Valid() with
        {
            FechaNacimiento = fecha == "mañana" ? Data.Today.AddDays(1) : DateOnly.Parse(fecha, System.Globalization.CultureInfo.InvariantCulture),
            Direccion = largoDireccion > 0 ? new string('x', largoDireccion) : null,
        };

        var response = await admin.Client.PostJsonAsync(Estudiantes, request);

        await ProblemDetailsAssertions.AssertValidationAsync(response, campo);
    }

    [Fact(DisplayName = "La cédula de otro estudiante activo responde 409 (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task Create_DuplicateCedula_Returns409()
    {
        var existente = await Data.CreateEstudianteAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Estudiantes, Valid(cedula: existente.Cedula));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-13");
    }

    [Fact(DisplayName = "La cédula de un profesor no choca: la unicidad es dentro de los estudiantes (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task Create_CedulaOfProfesor_Returns201()
    {
        // Una persona puede ser profesor y estudiante a la vez, con dos cuentas (dos correos).
        var profesor = await Data.CreateProfesorAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Estudiantes, Valid(cedula: profesor.Cedula));

        await response.ShouldBeAsync(HttpStatusCode.Created);
    }

    [Fact(DisplayName = "El correo de cualquier cuenta responde 409 (RN-13)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-13")]
    public async Task Create_DuplicateCorreo_Returns409()
    {
        var profesor = await Data.CreateProfesorAsync();
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Estudiantes, Valid(correo: profesor.Usuario.Correo));

        await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-13");
    }

    [Fact(DisplayName = "La cédula de un estudiante inactivo responde 409 con sus ids para reactivarlo (RN-39)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.BusinessRule)]
    [Trait(TestTraits.Rule, "RN-39")]
    public async Task Create_CedulaOfInactive_Returns409WithIds()
    {
        var inactivo = await Data.CreateEstudianteAsync(activo: false);
        var admin = await Auth.AsAdministradorAsync();

        var response = await admin.Client.PostJsonAsync(Estudiantes, Valid(cedula: inactivo.Cedula));

        var problem = await ProblemDetailsAssertions.AssertCodeAsync(response, HttpStatusCode.Conflict, "RN-39");
        Assert.Equal(inactivo.Id, problem.GetProperty("estudianteId").GetInt32());
        Assert.Equal(inactivo.UsuarioId, problem.GetProperty("usuarioId").GetInt32());
    }

    [Fact(DisplayName = "Con el correo fallando crea el estudiante y responde correoEnviado = false (RN-48)")]
    [Trait(TestTraits.Endpoint, Endpoint)]
    [Trait(TestTraits.Case, TestCases.SideEffect)]
    [Trait(TestTraits.Rule, "RN-48")]
    public async Task Create_EmailFails_CreatesAndReturnsFalse()
    {
        var admin = await Auth.AsAdministradorAsync();
        Email.FailAll = true;

        var creado = await (await admin.Client.PostJsonAsync(Estudiantes, Valid())).ReadAsAsync<EstudianteCreatedResponse>(HttpStatusCode.Created);

        Assert.False(creado.CorreoEnviado);
        Assert.False(creado.TopeCorreoAlcanzado);
        Assert.True(await Db.QueryAsync(db => db.Estudiantes.AnyAsync(e => e.Id == creado.Estudiante.Id)));
        Assert.Equal(OrigenError.Correo, (await Db.QueryAsync(db => db.Set<RegistroError>().SingleAsync())).Origen);
    }
}
